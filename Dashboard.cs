using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Text.RegularExpressions;

namespace FlashKit {
    partial class Shell {
        void Home() {
            Foot("打开",true);
            var left=Add(body,new Canvas{Width=298,Height=360});
            Add(body,new Border{Width=1,Height=360,Background=B(Line)},298,0);
            var preview=Add(body,new Canvas{Width=401,Height=320},323,20);
            for(int n=0;n<names.Length;n++) {
                int i=n;bool active=choice==i;
                var row=new Canvas{Width=262,Height=28};
                Add(row,Tile(i,24),10,2);
                Add(row,Text(names[i],15,active?Blue:Ink,true),48,4);
                var keys=Add(row,Stack(true),193,4);
                Add(keys,Keycap("Alt"));Add(keys,Keycap(i==ParamsPage?"U":i==MarkdownPage?"M":((i+1)%10).ToString()),4);
                var btn=Click(row,()=>Navigate(i),active?Mist:"Transparent",active?"#E3EBFF":Snow,names[i]);
                btn.GotKeyboardFocus+=delegate{choice=i;Preview(preview);};
                Add(left,btn,16,i*30);
            }
            Preview(preview);
            move=d=>{choice=(choice+d+names.Length)%names.Length;Redraw();query.Focus();};
            enter=()=>Navigate(choice);
        }
        void Preview(Canvas p) {
            p.Children.Clear();tick=null;
            if(choice==0) {
                Add(p,new Lake{Width=401,Height=144});
                var time=Add(p,Text("",36,"#1D365C",true),20,10);
                var date=Add(p,Text("",14,"#374E72",true),22,56);
                Add(p,Text("当前时间戳",15,Ink,true),0,166);
                Add(p,Text("Unix",13,Muted),367,168);
                var sec=Output(p,0,202,401,"秒",true);
                var ms=Output(p,0,263,401,"毫秒",true);
                tick=()=>{
                    var now=DateTimeOffset.Now;
                    time.Text=now.ToString("HH:mm:ss");
                    date.Text=now.ToString("yyyy 年 M 月 d 日   dddd",new System.Globalization.CultureInfo("zh-CN"));
                    sec.Text=TimeTool.Seconds(now).ToString();ms.Text=TimeTool.Millis(now).ToString();
                };tick();return;
            }
            if(choice==2) {
                Add(p,Text("快速打开",16,Ink,true),0,4);
                int i=0;
                foreach(var a in OrderedApps("").Take(9)) {
                    var cell=new StackPanel();
                    var img=AppImage(a,31);img.HorizontalAlignment=HorizontalAlignment.Center; Add(cell,img);
                    var name=Add(cell,Text(a.Name,13),0,7);name.Width=117;name.TextAlignment=TextAlignment.Center;
                    var btn=Click(cell,()=>Launch(a),Snow,Mist,a.Name);btn.Width=127;btn.Height=82;
                    Add(p,btn,i%3*137,44+i/3*93);i++;
                }
                return;
            }
            int tool=choice;
            string title=tool==1?(tokens.Count==0?"添加验证账户":"已添加 "+tokens.Count+" 个账户"):tool==3?"输入算式，即时计算":"中英文自动互译";
            string tip=tool==1?"支持 Base32 密钥或 otpauth 链接":tool==3?"支持括号、百分比、乘方和常用函数":"停顿 0.5 秒自动翻译，Ctrl + Enter 立即翻译";
            if(tool==5){title="按名称查找文件";tip="在搜索栏输入 f 和空格，再输入文件名";}
            if(tool==6){title="格式化与校验 JSON";tip="F11 全屏查看，Ctrl + F 搜索字段或值";}
            if(tool==7){title="文本编解码";tip="Base64、URL、Unicode 和 HTML 实体";}
            if(tool==8){title="生成 UUID v4";tip="输入 uuid 回车复制，或选择批量生成";}
            if(tool==HostsPage){title="管理本机 Hosts";tip="按环境保存域名映射，一键切换或停用";}
            if(tool==ParamsPage){title="URL 参数与 HTTP 调试";tip="解析链接，或按 Alt + H 编辑并发送请求";}
            if(tool==MarkdownPage){title="Markdown 转 PDF";tip="打开文件或粘贴文本，在本机生成 A4 文档";}
            Add(p,Tile(tool,62),170,41);
            var heading=Add(p,Text(title,21,Ink,true),0,124);heading.Width=401;heading.TextAlignment=TextAlignment.Center;
            var sub=Add(p,Text(tip,14,Muted),0,167);sub.Width=401;sub.TextAlignment=TextAlignment.Center;
            Add(p,Btn("打开"+names[tool],()=>Navigate(tool),168,true),117,226);
        }
        TextBlock Output(Canvas parent,double x,double y,double w,string label,bool small=false) {
            var row=new Canvas{Width=w,Height=52};
            Add(parent,Box(10,Snow,row),x,y);
            Add(row,Text(label,14,Muted),15,16);
            int offset=small?78:156;
            var val=Add(row,Text("",small?18:17,Ink,true),offset,13);val.Width=w-offset-54;
            Add(row,Icon("copy","复制"+label,()=>Copy(val.Text)),w-44,9);
            return val;
        }

        class MatchItem {
            public int Tool;
            public string Name,Info;
            public ProgramItem Program;
            public Action Run;
        }
        void PasteHome(object sender,DataObjectPastingEventArgs e) {
            if(!e.DataObject.GetDataPresent(DataFormats.UnicodeText))return;
            var box=(TextBox)sender;
            string prefix=box.Text.Remove(box.SelectionStart,box.SelectionLength).Trim();
            string raw=(e.DataObject.GetData(DataFormats.UnicodeText) as string??"").Trim();
            if((prefix=="" && HttpDraft.IsCurl(raw)) || (prefix.Equals("http",StringComparison.OrdinalIgnoreCase) && (HttpDraft.IsCurl(raw)||UrlParameters.Recognize(raw,false)))){
                e.CancelCommand();Navigate(HttpPage,raw);
            }else if((prefix=="" || prefix.Equals("json",StringComparison.OrdinalIgnoreCase)) && JsonPayload.LooksLike(raw)){
                e.CancelCommand();Navigate(6,raw);
            }else if((prefix=="" || ParameterCommand(prefix)) && UrlParameters.Recognize(raw,false)){
                e.CancelCommand();Navigate(ParamsPage,raw);
            }
        }
        void ShowHits(List<MatchItem> items) {
            int rows=Math.Min(items.Count,6);
            SetPanelSize(20+56*rows);
            ListMatches(items,10,56*rows);
        }
        void Search() {
            var hits=new List<MatchItem>();
            string s=query.Text.Trim(), lower=s.ToLowerInvariant();
            var command=Regex.Match(s,@"^(\S+)(?:\s+(.*))?$",RegexOptions.Singleline);
            string verb=command.Groups[1].Value.ToLowerInvariant(),arg=command.Groups[2].Value;
            if(new[]{"http","https","api","接口","接口调试","请求调试","http调试","http请求","http请求调试","postman","curl","curl.exe"}.Contains(verb) ||
               (HttpDraft.Methods.Contains(verb.ToUpperInvariant()) && Regex.IsMatch(arg,@"^https?://",RegexOptions.IgnoreCase))){
                string seed=HttpDraft.IsCurl(s)||HttpDraft.Methods.Contains(verb.ToUpperInvariant())?s:arg;
                hits.Add(new MatchItem{Tool=ParamsPage,Name="HTTP 请求调试",Info="Alt + H",Run=()=>Navigate(HttpPage,seed)});
                ShowHits(hits);return;
            }
            if(ParameterCommand(verb) || UrlParameters.Recognize(s,false)){
                string source=ParameterCommand(verb)?arg:s;
                hits.Add(new MatchItem{Tool=ParamsPage,Name="URL 参数解析",Info="本地解析",Run=()=>Navigate(ParamsPage,source)});
                ShowHits(hits);return;
            }
            if(new[]{"f","file","find","文件","文件搜索"}.Contains(verb)){
                if(arg!=""){SetPanelSize(FullBody);FileSearch(arg);return;}
                hits.Add(new MatchItem{Tool=5,Name=names[5],Info="输入 f 文件名",Run=()=>Navigate(5)});
            }
            if(verb=="json" || JsonPayload.LooksLike(s)){
                hits.Add(new MatchItem{Tool=6,Name=names[6],Info="本地校验",Run=()=>Navigate(6,verb=="json"?arg:s)});
                ShowHits(hits);return;
            }
            if(verb=="uuid" || verb=="guid"){
                if(arg==""){
                    string uuid=Guid.NewGuid().ToString("D");
                    hits.Add(new MatchItem{Tool=8,Name=uuid,Info="复制 UUID",Run=()=>Copy(uuid)});
                }
                hits.Add(new MatchItem{Tool=8,Name="批量生成 UUID",Info="UUID v4",Run=()=>Navigate(8,arg)});
                ShowHits(hits);return;
            }
            int codec=Array.FindIndex(Codecs.Labels,k=>k.ToLowerInvariant()==verb);
            if(verb=="b64")codec=0;
            if(codec>=0 || verb=="编解码" || verb=="编码" || verb=="解码" || verb=="codec"){
                codec=Math.Max(codec,0);
                hits.Add(new MatchItem{Tool=7,Name=Codecs.Labels[codec]+" 编解码",Info="本地转换",Run=()=>{
                    codecMode=codec;decode=verb=="解码";Navigate(7,arg);
                }});
                ShowHits(hits);return;
            }
            DateTimeOffset parsed;
            if((Regex.IsMatch(s,@"^-?(\d{10}|\d{13})$|^\d{4}[-/年]") || s=="现在" || lower=="now") && TimeTool.Read(s,0,false,out parsed)) {
                string value=Regex.IsMatch(s,@"^-?\d+$") ? parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff") : TimeTool.Seconds(parsed).ToString();
                hits.Add(new MatchItem{Tool=0,Name=value,Info="复制结果",Run=()=>Copy(value)});
                hits.Add(new MatchItem{Tool=0,Name="时间戳转换",Info="查看全部格式",Run=()=>Navigate(0,s)});
            } else if(Regex.IsMatch(s,@"^[-+\d(.π（]|^(sqrt|abs|log|sin|cos|tan|ln|round)\(|^(pi|e)($|[+\-*/^])",RegexOptions.IgnoreCase)) {
                try {
                    string val=MathTool.Eval(s);
                    if(s!=val || s.Contains("."))hits.Add(new MatchItem{Tool=3,Name="=  "+val,Info="复制结果",Run=()=>Copy(val)});
                    hits.Add(new MatchItem{Tool=3,Name="计算器",Info="继续计算",Run=()=>Navigate(3,s)});
                }catch(FormatException){}
            }
            for(int n=0;n<names.Length;n++) {
                int i=n;
                if(aliases[i].Contains(lower) && !hits.Any(h=>h.Tool==i && h.Name==names[i])) hits.Add(new MatchItem{Tool=i,Name=names[i],Info="工具",Run=()=>Navigate(i)});
            }
            bool explicitTranslate=Regex.IsMatch(lower,@"^(fy|翻译|tr)\s+");
            string src=explicitTranslate?s.Substring(s.IndexOfAny(new[]{' ','\t'})+1).Trim():s;
            var translation=new MatchItem{Tool=4,Name="翻译「"+src+"」",Info="在线翻译",Run=()=>Navigate(4,src)};
            if(explicitTranslate)hits.Insert(0,translation);
            foreach(var a in OrderedApps(s)){
                var result=new MatchItem{Program=a,Name=a.Name,Info=a.SystemTool?"系统工具":"应用",Run=()=>Launch(a)};
                if(!explicitTranslate && a.SystemTool && a.SystemAliases.Contains(lower))hits.Insert(0,result);
                else hits.Add(result);
            }
            if(!explicitTranslate)hits.Add(translation);
            ShowHits(hits);
        }
        void ListMatches(List<MatchItem> hits,int y,int height) {
            Foot("执行",true);
            if(hits.Count==0) {Add(body,Text("未找到应用，试试其他名称或添加本地程序。",15,Muted),28,135);return;}
            int count=height/56, index=0;
            var list=Add(body,new Canvas{Width=716,Height=height,Background=Brushes.Transparent},16,y);
            Action draw=()=>{
                list.Children.Clear();
                int start=Math.Max(0,Math.Min(hits.Count-count,index-count+1));
                for(int n=start;n<Math.Min(hits.Count,start+count);n++) {
                    var item=hits[n];
                    var line=new Canvas{Width=710,Height=51};
                    Add(line,item.Program==null?(FrameworkElement)Tile(item.Tool,32):AppImage(item.Program,32),13,10);
                    Add(line,Text(item.Name,16,Ink,true),60,14).Width=480;
                    var label=Add(line,Text(item.Info,13,Muted),546,16);label.TextAlignment=TextAlignment.Right;label.Width=108;
                    if(n==index)Add(line,Glyph("enter",Blue,18),672,17);
                    Add(list,Click(line,item.Run,n==index?Mist:"Transparent",n==index?"#DDE8FF":Snow,item.Name),0,(n-start)*56);
                }
                if(hits.Count>count) Add(list,new Border{Width=3,Height=Math.Max(10,height*count/hits.Count),Background=B("#C6CFE2")},714,(height-Math.Max(10,height*count/hits.Count))*start/(hits.Count-count));
            };
            draw();
            move=d=>{index=(index+d+hits.Count)%hits.Count;draw();query.Focus();};
            list.MouseWheel+=(o,e)=>{index=Math.Max(0,Math.Min(hits.Count-1,index+(e.Delta<0?1:-1)));draw();};
            enter=()=>hits[index].Run();
        }

        int unit;
        bool utc;
        void Times() {
            Foot("复制结果");
            string[] units={"自动识别","秒","毫秒"};
            for(int n=0;n<3;n++) {
                int i=n;Add(body,Btn(units[i],()=>{unit=i;Redraw();query.Focus();},i==0?108:74,unit==i),new[]{26,144,228}[n],20);
            }
            Add(body,Btn("本地时区",()=>{utc=false;Redraw();query.Focus();},102,!utc),533,20);
            Add(body,Btn("UTC",()=>{utc=true;Redraw();query.Focus();},76,utc),645,20);
            DateTimeOffset test;
            if(!TimeTool.Read(query.Text,unit,utc,out test)) {
                Add(body,Text("无法识别此时间",19,Ink,true),28,121);
                Add(body,Text("请输入秒或毫秒时间戳，或使用 2026-12-15 08:30:00 格式。",15,Muted),28,164);
                Add(body,Btn("使用当前时间",()=>{query.Clear();query.Focus();},142),28,218);return;
            }
            var local=Output(body,26,79,695,"本地时间");
            var universal=Output(body,26,139,695,"UTC 时间");
            var sec=Output(body,26,199,695,"时间戳（秒）");
            var ms=Output(body,26,259,695,"时间戳（毫秒）");
            Add(body,Text("自动模式按 10 位以内为秒、其余为毫秒解析。清空输入可查看当前时间。",13,Muted),28,326);
            tick=()=>{
                DateTimeOffset value; if(!TimeTool.Read(query.Text,unit,utc,out value))return;
                local.Text=value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff zzz");
                universal.Text=value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff 'Z'");
                sec.Text=TimeTool.Seconds(value).ToString();ms.Text=TimeTool.Millis(value).ToString();
            };tick();
            enter=()=>Copy(Regex.IsMatch(query.Text.Trim(),@"^[+-]?\d+$")?(utc?universal:local).Text:unit==2?ms.Text:sec.Text);
        }
        void Calc() {
            Foot("复制结果");
            string value=null,display="0";bool error=false;
            if(query.Text.Trim()!="")try {value=display=MathTool.Eval(query.Text);}catch(FormatException ex){error=true;display=ex.Message;}
            var box=Add(body,Box(12,Snow),26,17);box.Width=696;box.Height=72;
            Add(body,Text("结果",14,Muted),44,43);
            var result=Add(body,Text(display,error?16:28,error?"#CF4754":Blue,true),100,error?41:32);
            result.Width=550;result.TextAlignment=TextAlignment.Right;
            Add(body,Icon("copy","复制结果",()=>Copy(value)),671,36);
            enter=()=>Copy(value);
            var labels=new[]{"(",")","%","7","8","9","÷","C","sin","cos","tan","4","5","6","×","⌫","sqrt","^","π","1","2","3","−","=","log","ln","abs","0",".","00","+","复制"};
            for(int i=0;i<labels.Length;i++) {
                string k=labels[i]; bool primary=k=="=";
                var btn=Click(Text(k,17,primary?"White":i%8<3 || i%8>5?Blue:Ink,true),()=>{
                    query.Focus();
                    if(k=="C") query.Clear();
                    else if(k=="⌫") {if(query.SelectionLength==0 && query.CaretIndex>0)query.Select(query.CaretIndex-1,1);query.SelectedText="";}
                    else if(k=="复制") Copy(value);
                    else if(k=="=") {if(value!=null){query.Text=value;query.CaretIndex=value.Length;}}
                    else {
                        int pos=query.SelectionStart;
                        string insert=k.Length>1 && k!="00"?k+"(":k;
                        query.SelectedText=insert; query.CaretIndex=pos+insert.Length;
                    }
                },primary?Blue:i%8>=6?Mist:Snow,primary?"#274BCE":"#DFE7FA",k);
                btn.Width=80;btn.Height=47;Add(body,btn,26+i%8*88,104+i/8*55);
            }
            Add(body,Text("三角函数使用弧度，% 表示除以 100。",13,Muted),28,328);
        }
    }
}
