using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Web;

namespace FlashKit {
    // Reflow only whitespace. Preserve order, duplicate keys, escaped strings and numeric precision.
    sealed class JsonLayout {
        readonly string input;
        readonly int indent;
        readonly StringBuilder output=new StringBuilder();
        int pos;
        static readonly Regex Scalar=new Regex(@"\G(?:true|false|null|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?)",RegexOptions.CultureInvariant);
        JsonLayout(string text,int spaces){input=text;indent=spaces;}
        public static string Format(string text,int spaces) {
            if(text.Length>1000000)throw new FormatException("JSON 超过 100 万字符，请分段处理");
            var parser=new JsonLayout(text,spaces);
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
            throw new FormatException("第 "+line+" 行，第 "+col+" 列 · "+reason);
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
                if(Current=='"'){pos++;output.Append(input,start,pos-start);return;}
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
        void Value(int depth) {
            if(depth>128)Error("嵌套超过 128 层");
            White();
            if(Current=='"'){Quoted();return;}
            bool obj=Take('{');
            if(obj || Take('[')) {
                char close=obj?'}':']';
                White();if(Take(close))return;
                while(true) {
                    NewLine(depth+1);
                    if(obj){
                        Quoted();White();
                        if(!Take(':'))Error("属性名后缺少冒号");
                        if(indent>0)output.Append(' ');
                    }
                    Value(depth+1);White();
                    if(Current==close){NewLine(depth);Take(close);return;}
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
