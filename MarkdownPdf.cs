using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

namespace FlashKit {
    static class MarkdownPdf {
        public const int DefaultSpacing=25,StandardSpacing=75;
        const int MaxBytes=4*1024*1024;
        public static string Read(string path) {
            var extension=Path.GetExtension(path).ToLowerInvariant();
            if(extension!=".md" && extension!=".markdown" && extension!=".mdown")
                throw new InvalidDataException("请选择 .md、.markdown 或 .mdown 文件");
            using(var stream=File.OpenRead(path)) {
                if(stream.Length>MaxBytes)throw new InvalidDataException("请选择不超过 4 MB 的文件");
                try {
                    using(var reader=new StreamReader(stream,new UTF8Encoding(false,true),true))
                        return reader.ReadToEnd();
                } catch(DecoderFallbackException) {
                    throw new InvalidDataException("无法读取编码，请另存为 UTF-8 后重试");
                }
            }
        }
        static string Resource(string name) {
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
                return reader.ReadToEnd();
        }
        static string Encode(string value) {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        }
        static string Html(string text,string source,string title,int spacing) {
            string root="";
            if(!string.IsNullOrEmpty(source)){
                var location=new Uri(Path.GetFullPath(source));
                if(!location.IsUnc)root=new Uri(location,".").AbsoluteUri;
            }
            double factor=(Math.Max(0,Math.Min(100,spacing))-DefaultSpacing)/(double)(StandardSpacing-DefaultSpacing);
            // Base64 keeps Markdown, file names and paths out of the HTML/JS syntax.
            return Resource("markdown-print.html").Replace("@@NONCE@@",Guid.NewGuid().ToString("N"))
                .Replace("@@SPACING@@",factor.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Replace("@@ROOT@@",Encode(root)).Replace("@@TITLE@@",Encode(title))
                .Replace("@@MD@@",Encode(text)).Replace("@@LIB@@",Resource("markdown-it.js"));
        }
        public static string[] Browsers() {
            var dirs=new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles,
                           Environment.SpecialFolder.LocalApplicationData};
            return (from app in new[]{@"Microsoft\Edge\Application\msedge.exe",@"Google\Chrome\Application\chrome.exe"}
                    from dir in dirs
                    let folder=Environment.GetFolderPath(dir)
                    where folder.Length>0
                    select Path.Combine(folder,app)).Distinct().Where(File.Exists).ToArray();
        }
        static void Print(string browser,string work,string pdf) {
            var args="--headless=new --no-first-run --no-default-browser-check --disable-extensions "+
                "--disable-background-networking --disable-sync --no-pdf-header-footer "+
                "--user-data-dir=\""+Path.Combine(work,"profile")+"\" --print-to-pdf=\""+pdf+
                "\" \""+new Uri(Path.Combine(work,"document.html")).AbsoluteUri+"\"";
            var start=new ProcessStartInfo(browser,args){UseShellExecute=false,CreateNoWindow=true,
                WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=work};
            using(var process=Process.Start(start)){
                if(!process.WaitForExit(45000)){
                    if(!process.HasExited)process.Kill();
                    throw new IOException("排版超时，请缩小文档或图片后重试");
                }
                if(process.ExitCode!=0 || !File.Exists(pdf))throw new IOException("浏览器未生成 PDF，请检查本机 Edge 或 Chrome");
            }
            using(var file=File.OpenRead(pdf)){
                var buffer=new byte[4096];
                string header=Encoding.ASCII.GetString(buffer,0,file.Read(buffer,0,buffer.Length));
                if(!header.StartsWith("%PDF-") || header.Contains("FLASHKIT_RENDER_FAILED"))
                    throw new IOException("Markdown 排版失败，请检查文档内容");
            }
        }
        static void Clean(string work) {
            for(int i=0;i<5;i++){
                try{Directory.Delete(work,true);return;}
                catch(DirectoryNotFoundException){return;}
                catch(IOException){}
                catch(UnauthorizedAccessException){}
                Thread.Sleep(150);
            }
        }
        static void Render(string text,string source,string title,int spacing,Action<string> consume) {
            if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("请先打开文件或输入 Markdown");
            if(Encoding.UTF8.GetByteCount(text)>MaxBytes)throw new InvalidDataException("Markdown 内容不能超过 4 MB");
            var browsers=Browsers();
            if(browsers.Length==0)throw new IOException("未找到 Microsoft Edge 或 Google Chrome，请先安装其中一个浏览器");
            string html=Html(text,source,title,spacing);
            foreach(string browser in browsers){
                string work=Path.Combine(Path.GetTempPath(),"FlashKit-print-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                try {
                    string pdf=Path.Combine(work,"document.pdf");
                    File.WriteAllText(Path.Combine(work,"document.html"),html,new UTF8Encoding(false));
                    try{Print(browser,work,pdf);}
                    catch(Exception ex){
                        if(browser==browsers.Last() || !(ex is IOException || ex is System.ComponentModel.Win32Exception))throw;
                        continue;
                    }
                    consume(pdf);
                    return;
                } finally {Clean(work);}
            }
        }
        public static byte[] Preview(string text,string source,int spacing) {
            byte[] bytes=null;
            Render(text,source,"Markdown",spacing,pdf=>bytes=File.ReadAllBytes(pdf));
            return bytes;
        }
        public static void Export(string text,string source,string destination,int spacing=DefaultSpacing) {
            if(!string.Equals(Path.GetExtension(destination),".pdf",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请使用 .pdf 文件扩展名");
            bool overwrite=File.Exists(destination);
            string staged=Path.Combine(Path.GetDirectoryName(destination),Guid.NewGuid().ToString("N")+".tmp");
            try {
                Render(text,source,Path.GetFileNameWithoutExtension(destination),spacing,pdf=>File.Copy(pdf,staged));
                if(overwrite)File.Replace(staged,destination,null);
                else File.Move(staged,destination);
            } finally {if(File.Exists(staged))File.Delete(staged);}
        }
    }
}
