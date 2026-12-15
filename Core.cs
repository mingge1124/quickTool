using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyTitle("闪启")]
[assembly: System.Reflection.AssemblyProduct("FlashKit")]
[assembly: System.Reflection.AssemblyVersion("1.3.1.0")]

namespace FlashKit {
    static class EditorDependency {
        internal static void Register() {
            var assembly=new Lazy<System.Reflection.Assembly>(()=>{
                using(var stream=typeof(EditorDependency).Assembly.GetManifestResourceStream("editor.dll"))
                using(var reader=new BinaryReader(stream))
                    return System.Reflection.Assembly.Load(reader.ReadBytes((int)stream.Length));
            });
            AppDomain.CurrentDomain.AssemblyResolve+=(o,e)=>
                new System.Reflection.AssemblyName(e.Name).Name=="ICSharpCode.AvalonEdit"?assembly.Value:null;
        }
    }
    static class TimeTool {
        public static readonly DateTimeOffset Epoch = new DateTimeOffset(1970,1,1,0,0,0,TimeSpan.Zero);
        public static long Millis(DateTimeOffset t) { return (long)Math.Floor((t-Epoch).Ticks/10000m); }
        public static long Seconds(DateTimeOffset t) { return (long)Math.Floor((t-Epoch).Ticks/10000000m); }
        public static bool Read(string raw, int unit, bool utc, out DateTimeOffset time) {
            time = DateTimeOffset.Now;
            string s = raw.Trim();
            if (s.Length==0 || s=="现在" || s.ToLowerInvariant()=="now") return true;
            long n;
            if (long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n)) {
                bool ms = unit==2 || (unit==0 && s.TrimStart('-','+').Length>10);
                try { time = Epoch.AddTicks(checked(n*(ms ? 10000L : 10000000L))); return true; }
                catch (Exception) { return false; }
            }
            if (!Regex.IsMatch(s,@"^\d{4}[-/年]\d{1,2}[-/月]\d{1,2}日?($|[T ])")) return false;
            return DateTimeOffset.TryParse(s.Replace("年","-").Replace("月","-").Replace("日",""), CultureInfo.InvariantCulture,
                utc ? DateTimeStyles.AssumeUniversal : DateTimeStyles.AssumeLocal, out time);
        }
    }

    // Recursive descent, percentages are postfix /100. No scripting engine.
    sealed class MathTool {
        string input; int pos, depth;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        char Head { get { return pos<input.Length ? input[pos] : '\0'; } }
        bool Eat(char c) { if (Head!=c) return false; pos++; return true; }
        void Spaces() { while (char.IsWhiteSpace(Head)) pos++; }
        double Sum() {
            double v=Product();
            while (true) { if(Eat('+')) v+=Product(); else if(Eat('-')) v-=Product(); else return v; }
        }
        double Product() {
            double v=Power();
            while(true) {
                if(Eat('*')) v*=Power();
                else if(Eat('/')) { double d=Power(); if(d==0) throw new FormatException("除数不能为零"); v/=d; }
                else if(Head=='(' || Head=='π' || char.IsLetter(Head)) v*=Power();
                else return v;
            }
        }
        double Power() {
            if (++depth>64) throw new FormatException("嵌套层数过多");
            Spaces();
            double v;
            if(Eat('-')) v=-Power();
            else if(Eat('+')) v=Power();
            else {
                v=Atom(); Spaces();
                while(Eat('%')) { v/=100; Spaces(); }
                if(Eat('^')) v=Math.Pow(v,Power());
            }
            depth--;
            return v;
        }
        double Atom() {
            int start=pos;
            while (char.IsLetter(Head)) pos++;
            string name=input.Substring(start,pos-start);
            if(name=="π" || name=="pi") return Math.PI;
            if(name=="e") return Math.E;
            Spaces();
            if(Eat('(')) {
                double v=Sum();
                if(!Eat(')')) throw new FormatException("请补全右括号");
                switch(name) {
                    case "":return v;
                    case "sqrt":return Math.Sqrt(v);
                    case "sin":return Math.Sin(v);
                    case "cos":return Math.Cos(v);
                    case "tan":return Math.Tan(v);
                    case "abs":return Math.Abs(v);
                    case "ln":return Math.Log(v);
                    case "log":return Math.Log10(v);
                    case "round":return Math.Round(v);
                }
            }
            if(name!="") throw new FormatException("请检查函数名和括号");
            while(char.IsDigit(Head)) pos++;
            if(Eat('.')) while(char.IsDigit(Head)) pos++;
            if(Head=='e' && pos+1<input.Length && (char.IsDigit(input[pos+1]) || input[pos+1]=='-' || input[pos+1]=='+')) {
                pos++; if(Head=='-' || Head=='+') pos++;
                while(char.IsDigit(Head)) pos++;
            }
            double result;
            if(!double.TryParse(input.Substring(start,pos-start),NumberStyles.Float,Inv,out result)) throw new FormatException("请输入完整算式");
            return result;
        }
        public static string Eval(string s) {
            if (s.Length>512) throw new FormatException("算式过长");
            var parser=new MathTool {input=s.Trim().TrimEnd('=').ToLowerInvariant().Replace('×','*').Replace('÷','/').Replace('−','-').Replace('（','(').Replace('）',')')};
            double v=parser.Sum();
            if(parser.Head!='\0') throw new FormatException("请检查算式");
            if(double.IsNaN(v) || double.IsInfinity(v)) throw new FormatException("结果超出实数范围");
            return v.ToString("G15",Inv);
        }
    }

    public class Token {
        public string Name, Secret, Algorithm="SHA1";
        public int Digits=6, Period=30;
        static byte[] Decode(string s) {
            if(string.IsNullOrEmpty(s) || s.Length>1024 || !(new[]{0,2,4,5,7}).Contains(s.Length%8)) throw new FormatException("请检查 Base32 密钥长度");
            int bits=0, value=0;
            var data=new List<byte>();
            foreach(char c in s) {
                int index="ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c);
                if(index<0) throw new FormatException("密钥只支持 Base32 字符 A–Z 和 2–7");
                value=(value<<5)|index; bits+=5;
                if(bits>=8) { bits-=8; data.Add((byte)(value>>bits)); value&=(1<<bits)-1; }
            }
            if(value!=0 || data.Count<5) throw new FormatException("密钥不完整，请核对后重试");
            return data.ToArray();
        }
        public static Token Parse(string name,string secret) {
            Token t=new Token {Name=name.Trim()};
            secret=secret.Trim();
            if(secret.StartsWith("otpauth:",StringComparison.OrdinalIgnoreCase)) {
                Uri uri;
                if(!Uri.TryCreate(secret,UriKind.Absolute,out uri) || uri.Host!="totp") throw new FormatException("仅支持 otpauth://totp/ 链接");
                var q=System.Web.HttpUtility.ParseQueryString(uri.Query);
                if(t.Name=="") t.Name=Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
                if(!string.IsNullOrWhiteSpace(q["issuer"]) && !t.Name.StartsWith(q["issuer"])) t.Name=q["issuer"]+" · "+t.Name;
                secret=q["secret"]??"";
                t.Algorithm=(q["algorithm"]??"SHA1").ToUpperInvariant().Replace("-","");
                if(!new[]{"SHA1","SHA256","SHA512"}.Contains(t.Algorithm)) throw new FormatException("不支持该算法");
                if(!int.TryParse(q["period"]??"30",out t.Period) || t.Period<1 || t.Period>3600) throw new FormatException("无效的验证码周期");
                if(!int.TryParse(q["digits"]??"6",out t.Digits) || (t.Digits!=6 && t.Digits!=8)) throw new FormatException("仅支持 6 或 8 位验证码");
            }
            if(string.IsNullOrWhiteSpace(t.Name) || t.Name.Length>128) throw new FormatException("请输入 1 到 128 个字符的账户名称");
            t.Secret=Regex.Replace(secret,@"[\s-]","").TrimEnd('=').ToUpperInvariant();
            Decode(t.Secret);
            return t;
        }
        public string Code(long seconds) {
            byte[] key=Decode(Secret);
            byte[] count=BitConverter.GetBytes(seconds/Period);
            if(BitConverter.IsLittleEndian) Array.Reverse(count);
            using(HMAC h=Algorithm=="SHA512" ? (HMAC)new HMACSHA512(key) : Algorithm=="SHA256" ? (HMAC)new HMACSHA256(key) : new HMACSHA1(key)) {
                byte[] bytes=h.ComputeHash(count);
                int p=bytes[bytes.Length-1]&15;
                int n=((bytes[p]&127)<<24)|(bytes[p+1]<<16)|(bytes[p+2]<<8)|bytes[p+3];
                return (n%(Digits==6?1000000:100000000)).ToString("D"+Digits);
            }
        }
    }

    static class Storage {
        public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FlashKit");
        public static T Load<T>(string file,bool protect=false) where T:new() {
            string path=Path.Combine(Root,file);
            if(!File.Exists(path)) return new T();
            byte[] data=File.ReadAllBytes(path);
            if(protect) data=ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer().Deserialize<T>(Encoding.UTF8.GetString(data));
        }
        public static void Save(string file,object value,bool protect=false) {
            Directory.CreateDirectory(Root);
            byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(value));
            if(protect) data=ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser);
            string path=Path.Combine(Root,file), tmp=path+".tmp";
            File.WriteAllBytes(tmp,data);
            if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
        }
    }

    static class Translator {
        static readonly HttpClient Http=new HttpClient {Timeout=TimeSpan.FromSeconds(12)};
        static readonly DateTimeOffset[] pauseUntil=new DateTimeOffset[2];
        static Translator(){
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("FlashKit/1.3.1 (Windows NT 10.0; Win64; x64)");
        }
        internal sealed class Limited : Exception {
            public Limited(bool google):base((google?"Google":"MyMemory")+" 暂时限制了请求。"){}
        }
        internal static void Pause(bool google,DateTimeOffset until) {
            lock(pauseUntil)pauseUntil[google?1:0]=until;
        }
        internal static string ReadMemory(string raw,string original,string target) {
            var result=new JavaScriptSerializer().DeserializeObject(raw) as Dictionary<string,object>;
            if(result==null)throw new InvalidDataException();
            object code,quota;
            result.TryGetValue("responseStatus",out code);
            if(Convert.ToString(code)=="429" || (result.TryGetValue("quotaFinished",out quota) && true.Equals(quota)))
                throw new Limited(false);
            if(Convert.ToString(code)!="200")throw new InvalidDataException();
            var data=(Dictionary<string,object>)result["responseData"];
            string text=System.Net.WebUtility.HtmlDecode(data["translatedText"] as string);
            if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException();

            // Some translation memories rank an unchanged copy of the source first.
            // Only substitute an exact source match in the requested target script.
            string script=target.StartsWith("zh-")?@"[\u3400-\u9fff]":target=="ja"?@"[\u3040-\u30ff\u3400-\u9fff]":
                target=="ko"?@"[\uac00-\ud7af]":target=="ru"?@"[\u0400-\u04ff]":@"[A-Za-z\u00C0-\u024F]";
            object matches;
            if(text.Trim().Equals(original.Trim(),StringComparison.OrdinalIgnoreCase) &&
                !Regex.IsMatch(original,script) && result.TryGetValue("matches",out matches) && matches is object[]) {
                foreach(var item in (object[])matches) {
                    var row=item as Dictionary<string,object>;
                    object source,language,candidate;
                    if(row==null || !row.TryGetValue("segment",out source) || !row.TryGetValue("target",out language)
                        || !row.TryGetValue("translation",out candidate)) continue;
                    if(!string.Equals(Convert.ToString(language),target,StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(Convert.ToString(source).Trim(),original.Trim(),StringComparison.OrdinalIgnoreCase))continue;
                    string value=System.Net.WebUtility.HtmlDecode(Convert.ToString(candidate));
                    if(Regex.IsMatch(value,script))return value;
                }
            }
            return text;
        }
        static void Validate(string s,bool google) {
            if(string.IsNullOrWhiteSpace(s)) throw new FormatException("请先输入原文");
            if(Regex.IsMatch(s,@"otpauth(-migration)?://",RegexOptions.IgnoreCase))throw new FormatException("验证器链接不能用于在线翻译");
            if(google && s.Length>1500)throw new FormatException("Google 模式最多支持 1500 个字符");
            if(!google && Encoding.UTF8.GetByteCount(s)>500)throw new FormatException("MyMemory 单次最多支持 500 字节，请缩短原文或切换服务");
        }
        internal static string GoogleWeb(string s,string from,string to) {
            Validate(s,true);
            return "https://translate.google.com/?sl="+from+"&tl="+to+"&text="+Uri.EscapeDataString(s)+"&op=translate";
        }
        public static async Task<string> Translate(string s,string from,string to,bool google,CancellationToken ct) {
            Validate(s,google);
            lock(pauseUntil)if(pauseUntil[google?1:0]>DateTimeOffset.UtcNow)throw new Limited(google);
            string url=google ? "https://translate.googleapis.com/translate_a/single?client=gtx&dt=t&sl="+from+"&tl="+to+"&q="+Uri.EscapeDataString(s)
                : "https://api.mymemory.translated.net/get?q="+Uri.EscapeDataString(s)+"&langpair="+from+"%7C"+to;
            using(var response=await Http.GetAsync(url,ct)) {
                if((int)response.StatusCode==429) {
                    var after=response.Headers.RetryAfter;
                    var until=after!=null && after.Date.HasValue ? after.Date.Value :
                        DateTimeOffset.UtcNow+(after!=null && after.Delta.HasValue?after.Delta.Value:TimeSpan.FromMinutes(1));
                    Pause(google,until);
                    throw new Limited(google);
                }
                response.EnsureSuccessStatusCode();
                string raw=await response.Content.ReadAsStringAsync();
                if(!google) {
                    try {return ReadMemory(raw,s,to);}
                    catch(Limited){Pause(false,DateTimeOffset.UtcNow.AddMinutes(1));throw;}
                }
                var parts=(object[])new JavaScriptSerializer().DeserializeObject(raw);
                var builder=new StringBuilder();
                foreach(object[] row in (object[])parts[0]) if(row.Length>0 && row[0] is string) builder.Append(row[0]);
                if(builder.Length==0) throw new InvalidDataException();
                return builder.ToString();
            }
        }
    }
}
