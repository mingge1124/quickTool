using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace FlashKit {
    sealed class HttpField {
        string key="",value="",raw;
        bool enabled=true;
        public Action Changed;
        public bool Enabled {get{return enabled;}set{enabled=value;Notify();}}
        public string Key {get{return key;}set{key=value??"";Notify();}}
        public string Value {get{return value;}set{this.value=value??"";Notify();}}
        public bool Empty {get{return raw==null && key=="" && value=="";}}
        void Notify(){if(Changed!=null)Changed();}
        public HttpField(){}
        public HttpField(string name,string val){key=name;value=val;}
        public HttpField(string original){
            raw=original;
            var decoded=new UrlParameter(raw,true);
            key=decoded.Key;value=decoded.Value;
        }
        public HttpField Clone(){return new HttpField(key,value){raw=raw,enabled=enabled};}
        // Keep unchanged bytes (including +, %20, escape casing and flag-only keys).
        public string Encoded(){
            if(raw==null)return Escape(key)+"="+Escape(value);
            var decoded=new UrlParameter(raw,true);
            if(key==decoded.Key && value==decoded.Value)return raw;
            var original=new UrlParameter(raw,false);
            return (key==decoded.Key?original.Key:Escape(key))+
                (!original.HasEquals && value==""?"":"="+(value==decoded.Value?original.Value:Escape(value)));
        }
        static string Escape(string text){
            // Uri.EscapeDataString has a per-call length limit on .NET Framework.
            var result=new StringBuilder();
            for(int start=0;start<text.Length;){
                int length=Math.Min(12000,text.Length-start);
                if(start+length<text.Length && char.IsHighSurrogate(text[start+length-1]))length--;
                result.Append(Uri.EscapeDataString(text.Substring(start,length)));
                start+=length;
            }
            return result.ToString();
        }
        public static string Join(IEnumerable<HttpField> rows){
            return string.Join("&",rows.Where(r=>r.Enabled && !r.Empty).Select(r=>r.Encoded()));
        }
        public static IEnumerable<HttpField> Parse(string query){
            return query.Split('&').Where(s=>s.Length!=0).Select(s=>new HttpField(s));
        }
        public static string WithQuery(string url,string query){
            int hash=url.IndexOf('#');
            string main=hash<0?url:url.Substring(0,hash);
            int q=main.IndexOf('?');
            return (q<0?main:main.Substring(0,q))+(query==""?"":"?"+query)+(hash<0?"":url.Substring(hash));
        }
        public static string WithRouteQuery(string url,string query){
            int hash=url.IndexOf('#');
            return hash<0?url:url.Substring(0,hash+1)+WithQuery(url.Substring(hash+1),query);
        }
    }

    sealed class HttpDraft {
        public static readonly string[] Methods={"GET","POST","PUT","PATCH","DELETE","HEAD","OPTIONS"};
        public static readonly string[] Types={"","application/json","application/x-www-form-urlencoded","text/plain"};
        public string Method="GET",Url="",Body="";
        public int Kind;
        public List<HttpField> Headers=new List<HttpField>();
        public HttpDraft Copy(){
            return new HttpDraft{Url=Url,Method=Method,Body=Body,Kind=Kind,Headers=Headers.Select(h=>h.Clone()).ToList()};
        }
        public static bool IsCurl(string text){
            return Regex.IsMatch(text,@"^\s*curl(?:\.exe)?\s+",RegexOptions.IgnoreCase);
        }
        public static HttpDraft FromText(string input){
            string text=(input??"").Trim();
            if(text.Length>UrlParameters.MaxLength)throw new FormatException("输入过长，请分段处理");
            if(IsCurl(text))return CurlInput.Read(text);
            var draft=new HttpDraft();
            var command=Regex.Match(text,@"^([a-z]+)\s+(https?://.+)$",RegexOptions.IgnoreCase);
            if(command.Success && Methods.Contains(command.Groups[1].Value.ToUpperInvariant())){
                draft.Method=command.Groups[1].Value.ToUpperInvariant();
                text=command.Groups[2].Value;
            }
            if(text.StartsWith("//"))text="https:"+text;
            if(text.StartsWith("?") || Regex.IsMatch(text,@"^&*[^?/\s:#&]*=")){
                int hash=text.IndexOf('#');
                text="?"+UrlParameters.Query(text).Replace("&amp;","&")+(hash<0?"":text.Substring(hash));
            }
            draft.Url=text;
            return draft;
        }
        public HttpRequestMessage Build(){
            Uri uri;
            if(Url.Length>65519 || Url.IndexOfAny(new[]{'\r','\n','\0'})>=0 ||
                !Uri.TryCreate(Url.Split('#')[0].Trim(),UriKind.Absolute,out uri) || (uri.Scheme!="http" && uri.Scheme!="https") ||
                string.IsNullOrWhiteSpace(uri.Host) || uri.UserInfo.Length>0)
                throw new FormatException("请填写完整的 http:// 或 https:// 地址，认证信息请放在请求头中");
            if(!Methods.Contains(Method))throw new FormatException("不支持该请求方法");
            if(Kind!=0 && (Method=="HEAD" || Method=="GET"))
                throw new FormatException(Method+" 请使用查询参数，或将请求体切换为「无」");
            var msg=new HttpRequestMessage(new HttpMethod(Method),uri);
            try{
                if(Kind!=0)msg.Content=new StringContent(Body,Encoding.UTF8,Types[Kind]);
                foreach(var field in Headers.Where(h=>h.Enabled && !h.Empty)){
                    string name=field.Key.Trim(),val=field.Value;
                    if(!Regex.IsMatch(name,@"\A[!#$%&'*+.^_~|A-Za-z0-9-]+\z") || val.Any(c=>char.IsControl(c) && c!='\t'))
                        throw new FormatException("请求头名称或值无效，请检查空格和换行");
                    if(new[]{"content-length","transfer-encoding","connection","host","expect","proxy-connection","upgrade"}.Contains(name.ToLowerInvariant()))
                        throw new FormatException(name+" 由客户端自动管理，请取消勾选该行");
                    if(name.Equals("Content-Type",StringComparison.OrdinalIgnoreCase)){
                        MediaTypeHeaderValue mime;
                        if(!MediaTypeHeaderValue.TryParse(val,out mime))throw new FormatException("Content-Type 格式无效");
                        if(msg.Content!=null)msg.Content.Headers.ContentType=mime;
                        else if(Method!="GET" && Method!="HEAD"){
                            msg.Content=new ByteArrayContent(new byte[0]);msg.Content.Headers.ContentType=mime;
                        }else throw new FormatException("无请求体时请取消勾选 Content-Type");
                    }else if(!msg.Headers.TryAddWithoutValidation(name,val) &&
                        (msg.Content==null || !msg.Content.Headers.TryAddWithoutValidation(name,val)))
                        throw new FormatException("无法添加请求头 "+name);
                }
                return msg;
            }catch{msg.Dispose();throw;}
        }
    }

    sealed class HttpResult {
        public int Code,Size;
        public long Milliseconds;
        public string Reason,Headers,Raw,Formatted;
        public bool Truncated,Binary;
    }
    static class HttpTransport {
        const int Limit=4*1024*1024;
        static readonly HttpClient Client=new HttpClient(new HttpClientHandler{
            AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
        }){Timeout=Timeout.InfiniteTimeSpan};
        public static async Task<HttpResult> Send(HttpDraft draft,CancellationToken token){
            using(var msg=draft.Build()){
                var watch=Stopwatch.StartNew();
                using(var response=await Client.SendAsync(msg,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false))
                using(token.Register(response.Dispose))
                using(var data=new MemoryStream()){
                    var result=new HttpResult{Code=(int)response.StatusCode,Reason=response.ReasonPhrase,
                        Headers=response.Headers.ToString()+response.Content.Headers.ToString()};
                    var type=response.Content.Headers.ContentType;
                    using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false)){
                        var buffer=new byte[16384];
                        while(data.Length<=Limit){
                            int n=await stream.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false);
                            if(n==0)break;
                            data.Write(buffer,0,n);
                        }
                    }
                    watch.Stop();token.ThrowIfCancellationRequested();
                    result.Milliseconds=watch.ElapsedMilliseconds;
                    result.Truncated=data.Length>Limit;result.Size=(int)Math.Min(Limit,data.Length);
                    var bytes=data.GetBuffer();
                    string mime=type==null?"":type.MediaType.ToLowerInvariant();
                    Encoding encoding=Encoding.UTF8;
                    if(type!=null && !string.IsNullOrEmpty(type.CharSet)){
                        try{encoding=Encoding.GetEncoding(type.CharSet.Trim('"'));}catch(ArgumentException){}
                    }
                    result.Binary=result.Size>0 && (mime.StartsWith("image/") || mime.StartsWith("audio/") ||
                        mime.StartsWith("video/") || mime=="application/octet-stream" || mime=="application/pdf" || mime=="application/zip");
                    if(result.Binary)result.Raw="二进制响应 · "+mime+"，请查看响应头";
                    else{
                        using(var reader=new StreamReader(new MemoryStream(bytes,0,result.Size),encoding,true))result.Raw=reader.ReadToEnd();
                        if(!result.Truncated && result.Raw.Length<=1000000 && (mime.Contains("json") || JsonPayload.LooksLike(result.Raw.TrimStart()))){
                            try{result.Formatted=JsonLayout.Format(result.Raw,2);}catch(FormatException){}
                        }
                    }
                    return result;
                }
            }
        }
    }
}
