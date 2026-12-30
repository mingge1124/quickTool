using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FlashKit {
    // Interpret a small, explicit set of curl arguments as data. Never invoke a shell
    // or expand files, environment variables, substitutions or multiple requests.
    static class CurlInput {
        static List<string> Split(string input){
            var result=new List<string>();
            var token=new StringBuilder();
            char quote='\0';
            bool started=false;
            for(int i=0;i<input.Length;i++){
                char c=input[i];
                if(quote!='\'' && c=='\\' && i+1<input.Length){
                    char next=input[i+1];
                    if(next=='\n' || next=='\r'){
                        i++;
                        if(next=='\r' && i+1<input.Length && input[i+1]=='\n')i++;
                        continue;
                    }
                    if(quote=='\0'|| next=='"' || next=='\\' || next=='$'){c=input[++i];}
                    token.Append(c);started=true;continue;
                }
                if(quote!='\0'){
                    if(c==quote)quote='\0';else token.Append(c);
                }else if(c=='\'' || c=='"'){started=true;quote=c;}
                else if(char.IsWhiteSpace(c)){
                    if(started){result.Add(token.ToString());token.Clear();started=false;}
                }else{token.Append(c);started=true;}
            }
            if(quote!='\0')throw new FormatException("cURL 引号未闭合");
            if(started)result.Add(token.ToString());
            return result;
        }
        public static HttpDraft Read(string text){
            var args=Split(text);
            var draft=new HttpDraft();
            var data=new List<string>();
            bool explicitMethod=false,asQuery=false,json=false;
            string mime="";
            for(int i=1;i<args.Count;i++){
                string key=args[i],value=null;
                if(key=="--compressed" || key=="-s" || key=="--silent" || key=="-i" || key=="--include")continue;
                if(key=="-G" || key=="--get"){asQuery=true;continue;}
                if(!key.StartsWith("-")){value=key;key="--url";}
                else if(key.StartsWith("--") && key.Contains("=")){
                    int eq=key.IndexOf('=');value=key.Substring(eq+1);key=key.Substring(0,eq);
                }else if(key.Length>2 && "XHdb".Contains(key[1])){value=key.Substring(2);key=key.Substring(0,2);}
                if(value==null){
                    if(++i>=args.Count)throw new FormatException("cURL 选项缺少参数或暂不支持");
                    value=args[i];
                }
                switch(key){
                    case "--url":
                        if(draft.Url!="")throw new FormatException("一次只支持导入一条 cURL 请求");
                        draft.Url=value;break;
                    case "-X":case "--request":
                        draft.Method=value.ToUpperInvariant();explicitMethod=true;
                        if(!HttpDraft.Methods.Contains(draft.Method))throw new FormatException("不支持该 cURL 方法");
                        break;
                    case "-H":case "--header":
                        int colon=value.IndexOf(':');
                        if(colon<1 || value.StartsWith("@"))throw new FormatException("请使用「名称: 值」形式的请求头");
                        string name=value.Substring(0,colon).Trim(),val=value.Substring(colon+1).Trim();
                        if(name.Equals("content-type",StringComparison.OrdinalIgnoreCase))mime=val.ToLowerInvariant();
                        draft.Headers.Add(new HttpField(name,val));break;
                    case "-b":case "--cookie":
                        if(!value.Contains("="))throw new FormatException("不读取外部 Cookie 文件");
                        draft.Headers.Add(new HttpField("Cookie",value));break;
                    case "-d":case "--data":case "--data-raw":case "--data-binary":case "--json":
                        if(key!="--data-raw" && value.StartsWith("@"))throw new FormatException("请直接粘贴请求体，不读取外部文件");
                        if(key=="--json")json=true;
                        data.Add(value);break;
                    default:throw new FormatException("暂不支持此 cURL 选项："+key);
                }
            }
            if(!draft.Url.StartsWith("http://",StringComparison.OrdinalIgnoreCase) && !draft.Url.StartsWith("https://",StringComparison.OrdinalIgnoreCase))
                throw new FormatException("cURL 缺少完整的 HTTP 或 HTTPS 地址");
            if(data.Count!=0){
                string content=string.Join("&",data);
                if(asQuery){
                    string original=draft.Url.Split('#')[0];
                    int q=original.IndexOf('?');
                    draft.Url=HttpField.WithQuery(draft.Url,(q>=0 && q+1<original.Length?original.Substring(q+1)+"&":"")+content);
                }else{
                    if(!explicitMethod)draft.Method="POST";
                    draft.Body=content;
                    draft.Kind=json || mime.Contains("json")?1:mime=="" || mime.Contains("x-www-form-urlencoded")?2:3;
                }
            }
            return draft;
        }
    }
}
