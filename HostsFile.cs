using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace FlashKit {
    sealed class HostProfile {
        public string Id=Guid.NewGuid().ToString("N"),Name="",Text="";
    }

    sealed class HostMapping {
        public int Offset,Length,Mark;
        public string Address {get;set;}
        public string Domains {get;set;}
        public string Source {get;set;}
        public bool Enabled {get;set;}
        public string ActionName {get{return (Enabled?"关闭 ":"开启 ")+Address+" "+Domains;}}
        public string Toggle(string text,int shift=0){
            return Enabled?text.Insert(Offset+shift,"#"):text.Remove(Mark+shift,1);
        }
    }

    // Only the active profile is in the system file. Keep the original bytes outside
    // the managed region, including the BOM and a missing final newline.
    sealed class HostsDocument {
        const string Begin="# >>> FlashKit Hosts ",End="# <<< FlashKit Hosts";
        public readonly byte[] Original;
        readonly Encoding encoding;
        readonly string nl;
        readonly string raw;
        readonly int blockStart,blockLength,activeStart;
        public readonly string SystemText,ActiveId,ActiveText;
        public HostsDocument(byte[] bytes) {
            Original=bytes;
            bool bom=bytes.Length>=3 && bytes[0]==239 && bytes[1]==187 && bytes[2]==191;
            encoding=new UTF8Encoding(bom,true);
            string text;
            try{text=encoding.GetString(bytes,bom?3:0,bytes.Length-(bom?3:0));}
            catch(DecoderFallbackException){
                if(bom)throw new FormatException("hosts 的 UTF-8 编码无效");
                encoding=Encoding.GetEncoding(Encoding.Default.CodePage,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
                text=encoding.GetString(bytes);
            }
            if(text.Contains("\0") || !Encode(text).SequenceEqual(bytes))throw new FormatException("请先将 hosts 转为 UTF-8 编码");
            raw=text;
            nl=text.Contains("\n") && !text.Contains("\r\n")?"\n":"\r\n";
            int start=text.IndexOf(Begin,StringComparison.Ordinal);
            int stop=text.IndexOf(End,StringComparison.Ordinal);
            if(start<0 && stop<0){SystemText=text;return;}
            var match=Regex.Match(text,@"(?m)^# >>> FlashKit Hosts ([a-f0-9]{32}) ([01])\r?\n((?s:.*?))^# <<< FlashKit Hosts(?:\r?\n|\z)");
            if(!match.Success || match.Index!=start || stop<start ||
                text.LastIndexOf(Begin,StringComparison.Ordinal)!=start || text.LastIndexOf(End,StringComparison.Ordinal)!=stop)
                throw new FormatException("闪启环境标记不完整，请先检查系统 hosts");
            ActiveId=match.Groups[1].Value;
            blockStart=start;blockLength=match.Length;activeStart=match.Groups[3].Index;
            ActiveText=match.Groups[3].Value.TrimEnd('\r','\n');
            string before=text.Substring(0,start),after=text.Substring(start+match.Length);
            if(match.Groups[2].Value=="1" && after.Length==0)before=Regex.Replace(before,@"\r?\n\z","");
            SystemText=before+after;
        }
        byte[] Encode(string text) {
            try{return encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();}
            catch(EncoderFallbackException){throw new FormatException("当前 hosts 编码无法表示这些字符，请先转为 UTF-8");}
        }
        static string Lines(string text,string lineBreak) {return text.Replace("\r\n","\n").Replace("\r","\n").Replace("\n",lineBreak);}
        static void Guard(string text) {
            if(text.Contains(Begin) || text.Contains(End) || text.Contains("\0"))throw new FormatException("内容包含保留的闪启环境标记或无效字符");
        }
        static bool AddressValid(string value){
            IPAddress ip;
            return IPAddress.TryParse(value,out ip) && !value.Contains("%") &&
                (ip.ToString()==value || (value.Contains(":") && !value.Contains("[")));
        }
        static bool DomainValid(string host){
            return host.Length<=253 && host.Split('.').All(p=>Regex.IsMatch(p,@"^[a-zA-Z0-9_](?:[a-zA-Z0-9_-]{0,61}[a-zA-Z0-9_])?$"));
        }
        // Record positions in the original text, including mixed CRLF/LF files.
        public static IEnumerable<HostMapping> Mappings(string text){
            int offset=0;
            foreach(string line in text.Split('\n')){
                int start=offset;offset+=line.Length+1;
                string source=line.TrimEnd('\r');
                string value=source.TrimStart(' ','\t');
                bool disabled=value.StartsWith("#");
                if(disabled)value=value.Substring(1);
                string[] fields=value.Split('#')[0].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                if(fields.Length<2 || !AddressValid(fields[0]) || fields.Skip(1).Any(h=>!DomainValid(h.TrimEnd('.'))))continue;
                yield return new HostMapping{Offset=start,Length=source.Length,Source=source,Enabled=!disabled,
                    Mark=start+source.IndexOf('#'),Address=fields[0],Domains=string.Join("  ",fields.Skip(1))};
            }
        }
        public static void CheckEnable(HostMapping row,string existing){
            if(row.Enabled)return;
            var used=new HashSet<string>(Keys(existing,false));
            foreach(var key in Keys(row.Address+" "+row.Domains,true))
                if(!used.Add(key))throw new FormatException(key.Substring(2)+" 已有同类型映射，请先关闭冲突行");
        }
        public byte[] Toggle(HostMapping row,bool inProfile){
            CheckEnable(row,raw);
            int shift=inProfile?activeStart:row.Offset>=blockStart?blockLength:0;
            return Encode(row.Toggle(raw,shift));
        }
        static IEnumerable<string> Keys(string text,bool strict) {
            int number=0;
            foreach(string source in Lines(text,"\n").Split('\n')){
                number++;
                string line=source.Split('#')[0].Trim(' ','\t');
                if(line.Length==0)continue;
                string[] fields=line.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                if(fields.Length<2 || !AddressValid(fields[0])){
                    if(strict)throw new FormatException("第 "+number+" 行需要 IP 和域名");
                    continue;
                }
                for(int i=1;i<fields.Length;i++){
                    string host=fields[i].TrimEnd('.');
                    if(!DomainValid(host)){
                        if(strict)throw new FormatException("第 "+number+" 行域名无效，请去掉协议、端口或路径");
                        continue;
                    }
                    yield return (fields[0].Contains(":")?"6 ":"4 ")+host.ToLowerInvariant();
                }
            }
        }
        public static void Validate(string text,string system=null) {
            Guard(text);
            var existing=new HashSet<string>(Keys(system??"",false));
            var names=new HashSet<string>();
            foreach(string key in Keys(text,true)){
                if(existing.Contains(key))throw new FormatException(key.Substring(2)+" 已在系统 Hosts 中配置，请先处理冲突");
                if(!names.Add(key))throw new FormatException("域名重复 · "+key.Substring(2));
            }
            if(system!=null && names.Count==0 && !Mappings(text).Any())throw new FormatException("请至少添加一条有效映射");
        }
        public byte[] Render(HostProfile profile,string editedSystem=null) {
            string text=SystemText;
            if(editedSystem!=null){
                Guard(editedSystem);
                text=Lines(editedSystem,nl);
                // Existing third-party lines can be non-standard. Validate only new lines.
                var old=new HashSet<string>(Lines(SystemText,"\n").Split('\n'));
                var lines=Lines(text,"\n").Split('\n');
                for(int i=0;i<lines.Length;i++)if(old.Contains(lines[i]))lines[i]="";
                Keys(string.Join("\n",lines),true).Count();
            }
            if(profile!=null){
                if(!Regex.IsMatch(profile.Id,@"\A[a-f0-9]{32}\z"))throw new FormatException("环境编号无效");
                Validate(profile.Text,text);
                bool extra=text.Length>0 && !text.EndsWith("\n");
                text+=(extra?nl:"")+Begin+profile.Id+(extra?" 1":" 0")+nl+
                    Lines(profile.Text.TrimEnd('\r','\n'),nl)+nl+End+nl;
            }
            return Encode(text);
        }
    }

    static class HostsFile {
        public static readonly string SystemPath=Path.Combine(Environment.SystemDirectory,@"drivers\etc\hosts");
        public static string Backup {get{return Path.Combine(Storage.Root,"hosts.previous");}}
        public static byte[] Read(string path) {
            if(new FileInfo(path).Length>4194304)throw new IOException("hosts 超过 4 MB，无法安全编辑");
            return File.ReadAllBytes(path);
        }
        static string Hash(byte[] data) {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        static void Replace(string path,string expected,byte[] data) {
            if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)
                throw new IOException("hosts 是只读文件或链接，未写入");
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    file.Write(data,0,data.Length);file.Flush(true);
                }
                if(Hash(Read(path))!=expected)throw new IOException("hosts 已被其他程序修改，请刷新后重试");
                File.Replace(temp,path,null);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        // Elevate a one-shot writer with a fixed destination. Both snapshots are
        // pinned to their hashes; no user content is evaluated as a command.
        public static int WriteElevated(string[] args) {
            if(args.Length!=3 || args.Skip(1).Any(x=>!Regex.IsMatch(x,@"\A[A-F0-9]{64}\z")))return 1;
            try{
                byte[] data=Read(Path.Combine(Storage.Root,args[2]+".tmp"));
                if(Hash(data)!=args[2])return 1;
                Replace(SystemPath,args[1],data);
                return 0;
            }catch{return 1;}
        }
        public static void Apply(string path,byte[] previous,byte[] data) {
            if(data.Length>4194304)throw new IOException("hosts 超过 4 MB");
            if(!Read(path).SequenceEqual(previous))throw new IOException("hosts 已被其他程序修改，请刷新后重试");
            if(previous.SequenceEqual(data))return;
            Directory.CreateDirectory(Storage.Root);
            string saved=Backup+".tmp";
            File.WriteAllBytes(saved,previous);
            try{
                try{Replace(path,Hash(previous),data);}
                catch(UnauthorizedAccessException){
                    if(path!=SystemPath)throw;
                    string hash=Hash(data),request=Path.Combine(Storage.Root,hash+".tmp");
                    File.WriteAllBytes(request,data);
                    try{
                        var start=new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,
                            "--write-hosts "+Hash(previous)+" "+hash){UseShellExecute=true,Verb="runas"};
                        using(var process=Process.Start(start)){
                            process.WaitForExit();
                            if(process.ExitCode!=0)throw new IOException("系统写入失败，请检查权限并刷新 hosts");
                        }
                    }finally{File.Delete(request);}
                }
                if(File.Exists(Backup))File.Replace(saved,Backup,null);else File.Move(saved,Backup);
            }finally{if(File.Exists(saved))File.Delete(saved);}
        }
    }
}
