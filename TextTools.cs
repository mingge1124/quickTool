using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Web;

namespace FlashKit {
    sealed class JsonSyntaxError:FormatException {
        public readonly int Offset;
        public JsonSyntaxError(string message,int offset):base(message){Offset=offset;}
    }
    sealed class JsonGroup {
        public int Start,End,Depth,Count;
        public bool Object;
    }
    sealed class JsonPathError:FormatException {
        public JsonPathError(string error):base(error){}
    }
    // Reflow only whitespace. Preserve order, duplicate keys, escaped strings and numeric precision.
    sealed class JsonLayout {
        readonly string input;
        readonly int indent;
        readonly StringBuilder output=new StringBuilder();
        List<string> path;
        int matchedDepth;
        string selectedValue;
        bool expandStrings;
        int pos;
        static readonly Regex Scalar=new Regex(@"\G(?:true|false|null|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?)",RegexOptions.CultureInvariant);
        JsonLayout(string text,int spaces){input=text;indent=spaces;}
        List<JsonGroup> groups;
        public static string Format(string text,int spaces,List<JsonGroup> groups=null) {
            if(text.Length>1000000)throw new FormatException("JSON 超过 100 万字符，请分段处理");
            var parser=new JsonLayout(text,spaces){groups=groups};
            parser.Value(0);parser.White();
            if(parser.pos!=text.Length)parser.Error("结尾有多余内容");
            return parser.output.ToString();
        }
        char Current{get{return pos<input.Length?input[pos]:'\0';}}
        void Error(string reason) {
            int line=1,col=1;
            for(int i=0;i<pos;i++){
                if(input[i]=='\n'){line++;col=1;}else col++;
            }
            throw new JsonSyntaxError("第 "+line+" 行，第 "+col+" 列 · "+reason,pos);
        }
        void White(){while(Current==' '||Current=='\n'||Current=='\r'||Current=='\t')pos++;}
        void NewLine(int depth) {
            if(indent!=0)output.AppendLine().Append(' ',depth*indent);
            if(output.Length>3000000)throw new FormatException("展开结果过长，请使用压缩模式");
        }
        bool Take(char c) {
            if(Current!=c)return false;
            output.Append(c);pos++;return true;
        }
        void Quoted() {
            if(Current!='"')Error("请用双引号包裹属性名");
            int start=pos++;
            while(pos<input.Length) {
                if(Current=='"'){
                    pos++;
                    output.Append(input,start,pos-start);return;
                }
                if(Current<32)Error("字符串中存在未转义的控制字符");
                if(Current!='\\'){pos++;continue;}
                pos++;
                if(Current=='u'){
                    pos++;
                    for(int n=0;n<4;n++){
                        if(!Uri.IsHexDigit(Current))Error("Unicode 转义需要四位十六进制数");
                        pos++;
                    }
                }else{
                    if("\"\\/bfnrt".IndexOf(Current)<0)Error("无效的转义字符");
                    pos++;
                }
            }
            Error("缺少结束双引号");
        }
        // Decode exactly one JSON string layer. Do not interpret property names,
        // numbers, booleans, or arbitrary text as structured fields.
        internal static string DecodeString(string s,int start,int length) {
            int end=start+length;
            var decoded=new StringBuilder(length);
            for(int i=start;i<end;i++){
                char c=s[i];
                if(c=='"' || c<32)return null;
                if(c!='\\'){decoded.Append(c);continue;}
                if(++i>=end)return null;
                c=s[i];
                if(c=='u'){
                    int code;
                    if(i+4>=end || !int.TryParse(s.Substring(i+1,4),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out code))return null;
                    decoded.Append((char)code);i+=4;
                }else{
                    int escape="\"\\/bfnrt".IndexOf(c);
                    if(escape<0)return null;
                    decoded.Append("\"\\/\b\f\n\r\t"[escape]);
                }
            }
            return decoded.ToString();
        }
        static List<string> PathParts(string expression) {
            string s=expression.Trim();
            var parts=new List<string>();
            if(s=="" || s=="$" || s==".")return parts;
            int i=s.StartsWith("$.") || s.StartsWith("$[")?1:0;
            if(s[i]=='.')i++;
            while(i<s.Length) {
                if(s[i]=='[') {
                    i++;
                    while(i<s.Length && char.IsWhiteSpace(s[i]))i++;
                    if(i<s.Length && s[i]=='"') {
                        int start=++i;
                        while(i<s.Length && s[i]!='"') {if(s[i]=='\\')i++;i++;}
                        if(i>=s.Length)throw new JsonPathError("路径中的字段名缺少结束引号");
                        string part=DecodeString(s,start,i-start);
                        if(part==null)throw new JsonPathError("字段名包含无效的转义字符");
                        parts.Add(part);i++;
                    } else {
                        int start=i;
                        while(i<s.Length && s[i]>='0' && s[i]<='9')i++;
                        if(start==i)throw new JsonPathError("数组下标请使用非负整数，如 items[0]");
                        parts.Add(s.Substring(start,i-start));
                    }
                    while(i<s.Length && char.IsWhiteSpace(s[i]))i++;
                    if(i==s.Length || s[i++]!=']')throw new JsonPathError("缺少右方括号 ]");
                }else{
                    int start=i;
                    while(i<s.Length && s[i]!='.' && s[i]!='[' && s[i]!=']')i++;
                    if(i==start)throw new JsonPathError("路径缺少字段名");
                    parts.Add(s.Substring(start,i-start));
                }
                if(i==s.Length)break;
                if(s[i]=='[')continue;
                if(s[i++]!='.' || i==s.Length)throw new JsonPathError("请补全路径，如 data.items[0].name");
            }
            return parts;
        }
        public static string Extract(string text,string expression) {
            var parts=PathParts(expression);
            if(parts.Count==0)return text;
            if(text.Length>1000000)throw new FormatException("JSON 超过 100 万字符，请分段处理");
            text=JsonPayload.Prepare(text);
            var parser=new JsonLayout(text,0){path=parts};
            parser.Value(0,true);parser.White();
            if(parser.pos!=text.Length)parser.Error("结尾有多余内容");
            if(parser.selectedValue==null)throw new JsonPathError("未找到路径第 "+(parser.matchedDepth+1)+" 级「"+parts[parser.matchedDepth]+"」，请检查字段名或数组下标");
            return JsonPayload.Readable(parser.selectedValue);
        }
        public static string Expand(string text) {
            if(text.Length>1000000)throw new FormatException("JSON 超过 100 万字符，请分段处理");
            var parser=new JsonLayout(text,0){expandStrings=true};
            parser.Value(0);parser.White();
            if(parser.pos!=text.Length)parser.Error("结尾有多余内容");
            return JsonPayload.Readable(parser.output.ToString());
        }
        void Value(int depth,bool onPath=false) {
            White();
            int start=pos;
            if(onPath){matchedDepth=depth;selectedValue=null;}
            bool selected=onPath && depth==path.Count;
            ReadValue(depth,onPath && !selected);
            // Only open strings along the requested path unless expansion was explicitly enabled.
            if((onPath || expandStrings) && input[start]=='"'){
                string inner=JsonPayload.Unwrap(input,start,pos-start);
                if(inner!=null){
                    var nested=new JsonLayout(inner,0){path=path,expandStrings=expandStrings};
                    nested.Value(depth,onPath);
                    if(onPath){matchedDepth=nested.matchedDepth;selectedValue=nested.selectedValue;}
                    if(expandStrings){
                        output.Length-=pos-start;
                        output.Append(nested.output);
                    }
                    return;
                }
            }
            if(selected)selectedValue=input.Substring(start,pos-start);
        }
        void ReadValue(int depth,bool onPath) {
            if(depth>128)Error("嵌套超过 128 层");
            White();
            if(Current=='"'){Quoted();return;}
            bool obj=Take('{');
            if(obj || Take('[')) {
                char close=obj?'}':']';
                White();if(Take(close))return;
                JsonGroup group=null;
                if(groups!=null && indent!=0){
                    group=new JsonGroup{Start=output.Length-1,Depth=depth,Object=obj};
                    groups.Add(group);
                }
                int index=0,requested=-1;
                if(onPath && !obj && !int.TryParse(path[depth],NumberStyles.None,CultureInfo.InvariantCulture,out requested))requested=-1;
                while(true) {
                    if(group!=null)group.Count++;
                    NewLine(depth+1);
                    bool matched=onPath && !obj && index==requested;
                    if(obj){
                        int keyStart=pos+1;
                        Quoted();
                        matched=onPath && DecodeString(input,keyStart,pos-keyStart-1)==path[depth];
                        White();
                        if(!Take(':'))Error("属性名后缺少冒号");
                        if(indent>0)output.Append(' ');
                    }
                    Value(depth+1,matched);index++;White();
                    if(Current==close){NewLine(depth);Take(close);if(group!=null)group.End=output.Length;return;}
                    if(!Take(','))Error("缺少逗号或 "+close);
                    White();
                    if(Current==close)Error("最后一项后不能有逗号");
                }
            }
            Match match=Scalar.Match(input,pos);
            if(!match.Success)Error("需要有效的 JSON 值");
            output.Append(match.Value);pos+=match.Length;
        }
    }

    static class Codecs {
        public static readonly string[] Labels={"Base64","URL","Unicode","HTML"};
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        public static string ConvertText(string s,int mode,bool decode) {
            if(s.Length>1000000)throw new FormatException("原文超过 100 万字符，请分段处理");
            try {
                switch(mode){
                    case 0:
                        if(!decode)return Convert.ToBase64String(Utf8.GetBytes(s));
                        string b64=Regex.Replace(s,@"\s","").Replace('-','+').Replace('_','/');
                        if(b64.Length%4!=0 && !b64.Contains("="))b64=b64.PadRight((b64.Length+3)/4*4,'=');
                        return Utf8.GetString(Convert.FromBase64String(b64));
                    case 1:
                        if(decode) {
                            if(Regex.IsMatch(s,@"%(?![a-fA-F0-9]{2})"))throw new FormatException("百分号后需要两位十六进制数");
                            return Regex.Replace(s,@"(?:%[a-fA-F0-9]{2})+",m=>{
                                var bytes=new byte[m.Length/3];
                                for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(m.Value.Substring(i*3+1,2),16);
                                return Utf8.GetString(bytes);
                            });
                        }
                        var encoded=new StringBuilder();
                        foreach(byte b in Utf8.GetBytes(s)){
                            char c=(char)b;
                            if((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||"-_.~".Contains(c))
                                encoded.Append(c);
                            else encoded.Append('%').Append(b.ToString("X2"));
                        }
                        return encoded.ToString();
                    case 2:
                        if(decode) {
                            if(Regex.IsMatch(s,@"\\u(?![0-9a-fA-F]{4})"))throw new FormatException("请检查 \\u 后的四位十六进制数");
                            var text=Regex.Replace(s,@"\\u([0-9a-fA-F]{4})",m=>((char)int.Parse(m.Groups[1].Value,NumberStyles.HexNumber)).ToString());
                            Utf8.GetByteCount(text);return text;
                        }
                        var unicode=new StringBuilder();
                        foreach(char c in s)unicode.Append("\\u").Append(((int)c).ToString("X4"));
                        return unicode.ToString();
                    case 3:return decode?HttpUtility.HtmlDecode(s):HttpUtility.HtmlEncode(s);
                    default:throw new ArgumentOutOfRangeException("mode");
                }
            }catch(DecoderFallbackException){throw new FormatException("解码结果不是有效的 UTF-8 文本");}
            catch(EncoderFallbackException){throw new FormatException("请检查 Unicode 代理对是否完整");}
            catch(FormatException){if(mode==0)throw new FormatException("无效的 Base64 文本");throw;}
        }
    }
}
