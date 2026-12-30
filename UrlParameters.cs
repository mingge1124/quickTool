using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FlashKit {
    sealed class UrlParameter {
        public string Key {get;private set;}
        public string Value {get;private set;}
        public bool HasEquals {get;private set;}
        public bool DecodeFailed {get;private set;}
        public string KeyLabel {get{return Key.Length==0?"（空参数名）":Key;}}
        public string ValueLabel {get{return !HasEquals?"（无等号）":Value.Length==0?"（空值）":Value;}}
        public string Line {get{return HasEquals?Key+"="+Value:Key;}}
        public UrlParameter(string field,bool decode) {
            int pos=field.IndexOf('=');
            HasEquals=pos>=0;
            Key=HasEquals?field.Substring(0,pos):field;
            Value=HasEquals?field.Substring(pos+1):"";
            if(decode){
                Key=Decode(Key);
                Value=Decode(Value);
            }
        }
        string Decode(string text) {
            if(!text.Contains("%"))return text.Replace('+',' ');
            try{
                string value=Codecs.ConvertText(text.Replace('+',' '),1,true);
                if(!value.Contains('\0'))return value;
            }catch(FormatException){}
            DecodeFailed=true;
            return text;
        }
    }

    static class UrlParameters {
        public const int MaxLength=1000000;
        static readonly Regex Web=new Regex(@"^(?:https?:)?//[^/?#\s]+",RegexOptions.IgnoreCase);
        static readonly Regex Assignment=new Regex(@"^[\p{L}\p{N}_~.$%+\[\]-]+=",RegexOptions.CultureInvariant);

        public static string RouteQuery(string url) {
            int hash=url.IndexOf('#');
            if(hash<0)return "";
            string route=url.Substring(hash+1).Split('#')[0];
            if(!route.StartsWith("/",StringComparison.Ordinal) && !route.StartsWith("!/",StringComparison.Ordinal))return "";
            int question=route.IndexOf('?');
            return question<0?"":route.Substring(question+1);
        }

        // Extract the query before decoding, so nested URLs, %26 and %3D remain in their field.
        public static string Query(string input) {
            string text=input.Trim();
            if(text.Length==0 || text.IndexOf('\0')>=0 || text.StartsWith("otpauth:",StringComparison.OrdinalIgnoreCase))return "";
            int hash=text.IndexOf('#');
            string main=hash<0?text:text.Substring(0,hash);
            if(Assignment.IsMatch(main.TrimStart('&')) || main.StartsWith("="))return main;
            int question=main.IndexOf('?');
            if(question>=0)return main.Substring(question+1);
            if(Web.IsMatch(main) || main=="")return RouteQuery(text);
            return main;
        }
        public static bool Recognize(string input,bool automatic) {
            if(string.IsNullOrWhiteSpace(input) || input.Length>MaxLength)return false;
            string text=input.Trim();
            if(text.IndexOfAny(new[]{'\n','\r','\0'})>=0)return false;
            bool web=Web.IsMatch(text);
            bool query=text.StartsWith("?");
            string raw=text.TrimStart('&');
            int q=raw.IndexOf('?');
            bool relative=q>0 && Regex.IsMatch(raw.Substring(0,q),@"^[^\s=:&?#]+$") &&
                (raw.Substring(0,q).IndexOfAny(new[]{'/','.'})>=0 || raw.IndexOf('=',q)>=0);
            if(!web && !query && !relative && !Assignment.IsMatch(raw) &&
                !Regex.IsMatch(raw,@"^[\w.%~\[\]-]+&[\w.%~\[\]-]+="))return false;
            if(!automatic){
                if(web || query || relative || raw.Contains("&"))return true;
                // Don't intercept arithmetic or padded Base64 at the launcher.
                return !Regex.IsMatch(raw,@"^[0-9+.\-]+=") &&
                    !(raw.Length%4==0 && (raw.Length>=16 || raw.EndsWith("==")) && Regex.IsMatch(raw,@"^[a-zA-Z0-9+]+={1,2}$"));
            }
            string part=Query(text).Trim('&');
            if(part.Length==0)return false;
            if(web || query || relative)return true;
            return part.Contains("&") && part.Contains("=");
        }
        public static List<UrlParameter> Parse(string input,bool decode) {
            if(input.Length>MaxLength)throw new FormatException("输入超过 100 万字符，请分段处理");
            string query=Query(input).Replace("&amp;","&");
            var result=new List<UrlParameter>();
            foreach(string field in query.Split('&')){
                if(field=="")continue;
                if(result.Count>=10000)throw new FormatException("超过 10000 个参数，请分段处理");
                result.Add(new UrlParameter(field,decode));
            }
            return result;
        }
        public static string Format(IEnumerable<UrlParameter> rows){
            return string.Join(Environment.NewLine,rows.Select(r=>r.Line));
        }
    }
}
