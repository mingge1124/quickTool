using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FlashKit {
    static class JsonPayload {
        static bool Container(string s) {
            return s.Length>=2 && ((s[0]=='{' && s[s.Length-1]=='}') || (s[0]=='[' && s[s.Length-1]==']'));
        }
        public static bool LooksLike(string text) {
            return text.StartsWith("{") || text.StartsWith("[") ||
                (text.StartsWith("\"") && text.EndsWith("\"") && IsDocument(text));
        }
        static bool Valid(string text) {
            try{JsonLayout.Format(text,0);return true;}
            catch(FormatException){return false;}
        }
        // Peel quoted layers only if the final text is a complete object or array.
        public static string Unwrap(string s,int start,int length) {
            for(int n=0;n<12;n++){
                if(length<4 || s[start]!='"' || s[start+length-1]!='"')return null;
                int i=start+1;
                while(i<start+length-1 && char.IsWhiteSpace(s[i]))i++;
                if(s[i]!='{' && s[i]!='[' && s[i]!='\\')return null;
                s=JsonLayout.DecodeString(s,start+1,length-2);
                if(s==null)return null;
                s=s.Trim();
                if(Container(s))return DecodeContainer(s);
                start=0;length=s.Length;
            }
            return null;
        }
        static string DecodeContainer(string text) {
            if(Valid(text))return text;
            // Some loggers escape the quotes without adding enclosing string delimiters.
            if(!text.Contains("\\\""))return null;
            string inner=JsonLayout.DecodeString(text,0,text.Length);
            return inner!=null && Container(inner) && Valid(inner)?inner:null;
        }
        public static string Prepare(string raw) {
            if(raw.Length>1000000)return raw;
            string text=raw.Trim();
            if(text.StartsWith("\""))return Unwrap(text,0,text.Length)??raw;
            if(!Container(text))return raw;
            if(text.Contains("\\\n") || text.Contains("\\\r\n")){
                // Markdown copied from a chat can add hard breaks and escaped punctuation.
                string clean=Regex.Replace(text,@"\\(?=\r?\n)","");
                clean=Regex.Replace(clean,@"(?im)^([ \t]*)(?:&#x20;|&#32;)+","$1 ").Replace(@"\://","://");
                if(Valid(clean))return clean;
                clean=Regex.Replace(clean,@"(?<!\\)\\{2,}(?=""|u[0-9a-fA-F]{4})",m=>m.Value.Substring(1));
                if(Valid(clean))return clean;
            }
            if(Regex.IsMatch(text,@"^[\[{]\s*\\"""))return DecodeContainer(text)??raw;
            return raw;
        }
        public static bool IsDocument(string raw) {
            if(string.IsNullOrWhiteSpace(raw) || raw.Length>1000000)return false;
            string text=Prepare(raw);
            return Container(text.Trim()) && Valid(text);
        }
        public static string Readable(string json) {
            // Consume escaped backslashes in pairs so a literal \\u prefix stays literal.
            if(!json.Contains(@"\u"))return json;
            return Regex.Replace(json,@"\\\\|\\u([0-9a-fA-F]{4})",m=>{
                if(!m.Groups[1].Success)return m.Value;
                char c=(char)int.Parse(m.Groups[1].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                return c>=160 && !char.IsSurrogate(c) && !char.IsWhiteSpace(c) &&
                    char.GetUnicodeCategory(c)!=UnicodeCategory.Format?c.ToString():m.Value;
            });
        }
    }
}
