using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Threading;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace FlashKit {
    class Check {
        public static void Expect(bool pass,string label) {
            if(!pass)throw new Exception(label);
            Console.WriteLine("OK "+label);
        }
        [STAThread] static int Main(){
            EditorDependency.Register();
            Storage.Root=Path.Combine(Path.GetTempPath(),"FlashKitTests-"+Guid.NewGuid().ToString("N"));
            try {
                VerifyTaps();
                VerifyLocalTools();
                DateTimeOffset dt;
                Expect(TimeTool.Read("1700000000000",0,false,out dt) && dt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss")=="2023-11-14 22:13:20","epoch milliseconds");
                Expect(TimeTool.Read("1970-01-01 08:00:00 +08:00",0,false,out dt) && TimeTool.Seconds(dt)==0,"specified zone");
                Expect(TimeTool.Read("-1",2,false,out dt) && TimeTool.Seconds(dt)==-1 && TimeTool.Millis(dt)==-1,"pre-epoch");
                Expect(!TimeTool.Read("999999999999999999",0,false,out dt),"range");
                Expect(MathTool.Eval("2^3^2 - sqrt(144) + 5 × 10%")=="500.5","arithmetic");
                Expect(MathTool.Eval("cos(0) + 2(3+4) + 0.1+0.2")=="15.3","functions");
                Expect(MathTool.Eval("-2^2")=="-4","negative exponent precedence");
                string echo=@"{""responseStatus"":200,""responseData"":{""translatedText"":""sample""},""matches"":[
                    {""segment"":""sample code"",""target"":""zh-CN"",""translation"":""示例代码""},
                    {""segment"":""sample"",""target"":""ja"",""translation"":""見本""},
                    {""segment"":""sample"",""target"":""zh-CN"",""translation"":""样本""}]}";
                Expect(Translator.ReadMemory(echo,"sample","zh-CN")=="样本","exact source and target candidate");
                Expect(Translator.ReadMemory(echo,"sample","ko")=="sample","no unrelated substitution");
                Expect(Translator.GoogleWeb("a & b","auto","zh-CN").Contains("a%20%26%20b"),"escaped web link");
                try {Translator.GoogleWeb("otpauth://totp/Example","auto","zh-CN");throw new Exception("sensitive URL");} catch(FormatException){}
                try { MathTool.Eval("1/0");throw new Exception("division"); }catch(FormatException){}
                var t=Token.Parse("test","GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ");
                t.Digits=8;
                Expect(t.Code(59)=="94287082" && t.Code(1111111109)=="07081804" && t.Code(20000000000L)=="65353130","RFC 6238 SHA1");
                var u=Token.Parse("","otpauth://totp/Test%3Aalice?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQGEZA&algorithm=SHA256&digits=8");
                Expect(u.Name=="Test:alice" && u.Code(59)=="46119246","otpauth URI SHA256");
                Storage.Save("mock.dat",new[]{t},true);
                Storage.Save("mock.dat",new[]{u},true);
                Expect(!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(Storage.Root,"mock.dat"))).Contains(u.Secret) && Storage.Load<List<Token>>("mock.dat",true)[0].Code(59)=="46119246","DPAPI save/reload");
                var app=new Application();var w=new Shell(null,true);w.ShowActivated=false;w.Left=-10000;w.Top=-10000;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Show();w.Verify();w.Close();
                return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            finally {string file=Path.Combine(Storage.Root,"mock.dat");if(File.Exists(file))File.Delete(file);if(Directory.Exists(Storage.Root) && !Directory.EnumerateFileSystemEntries(Storage.Root).Any())Directory.Delete(Storage.Root);}
        }
        static void VerifyLocalTools() {
            VerifyParameterParsing();
            VerifyJsonPath();
            VerifyJsonStrings();
            string json="{\"id\":12345678901234567890123456789,\"id\":-4.32E+010,\"data\":[true,null,{},\"\\u4F60\\\" \"]}";
            Expect(JsonLayout.Format(JsonLayout.Format(json,2),0)==json,"preserve precision, duplicate properties and escapes");
            foreach(var invalid in new[]{"[1,]","{\"a\": 01}","false true","{foo:1}","[\"\\x30\"]","[1e]","{","[1 2]"}) {
                try{JsonLayout.Format(invalid,2);throw new Exception("accepted bad JSON "+invalid);}
                catch(FormatException e){if(!e.Message.Contains("行"))throw;}
            }
            Expect(true,"JSON errors with location");
            const string test="闪启🌟 / & + \"' <> = 42\n\\u1234";
            for(int i=0;i<4;i++)Expect(Codecs.ConvertText(Codecs.ConvertText(test,i,false),i,true)==test,Codecs.Labels[i]+" UTF-8 round trip");
            Expect(Codecs.ConvertText("a+b %",1,false)=="a%2Bb%20%25","URL component escaping");
            try{Codecs.ConvertText("%%%!",0,true);throw new Exception("invalid Base64");}catch(FormatException){}
        }
        internal const string Body=@"{""code"":0,""message"":""\u6210\u529f"",""data"":[],""page_num"":1,""page_size"":500,""total"":0}";
        static string Quote(string value){return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(value);}
        internal static readonly string Log="{\"level\":\"INFO\",\"service.id\":\"demo\",\"code\":200,\"body\":"+Quote(Body)+"}";
        static void VerifyJsonStrings(){
            string decoded=Body.Replace(@"\u6210\u529f","成功");
            Expect(JsonLayout.Extract(Log,"body")==decoded && JsonLayout.Extract(Log,"$.body.message")=="\"成功\"","decode log body and Unicode message by path");
            Expect(JsonLayout.Extract(Log,"code")=="200" && JsonLayout.Extract(Log,"body.code")=="0" &&
                JsonLayout.Extract(Log,"body.data")=="[]" && JsonLayout.Extract(Log,"[\"service.id\"]")=="\"demo\"","distinguish outer and inner values");
            string deep="{\"records\":"+Quote(Quote("["+Log+"]"))+"}";
            Expect(JsonLayout.Extract(deep,"records.0.body.page_size")=="500" && JsonLayout.Extract(deep,"records[0].body.message")=="\"成功\"","nested encoded array and object");
            Expect(JsonLayout.Expand(deep)=="{\"records\":["+Log.Replace(Quote(Body),decoded)+"]}","expand all encoded values");
            string plain=@"{""{}"":""[not JSON]"",""n"":""001"",""t"":""true"",""u"":""\\u6210"",""path"":""C:\\temp\\file""}";
            Expect(JsonLayout.Expand(plain)==plain && JsonLayout.Extract(plain,"n")=="\"001\"","plain strings, keys and literal escapes preserved");
            try{JsonLayout.Extract(plain,"n.x");throw new Exception("matched a plain string");}catch(JsonPathError){}
            Expect(JsonClipboard.Valid(Quote(Body)) && JsonLayout.Extract(Quote(Body),"message")=="\"成功\"" &&
                !JsonClipboard.Valid(Quote("plain")) && !JsonClipboard.Valid(Quote("{oops}")),"clipboard accepts only structured string values");
            Expect(JsonPayload.LooksLike(Quote(Body)) && !JsonPayload.LooksLike(Quote("hello")) &&
                JsonLayout.Extract(Quote(Body).Trim('"'),"code")=="0","recognize quoted JSON and escaped object text");
            string marked="{\\\n&#x20; \"url\": \"https\\://example.invalid\",\\\n&#x20; \"body\": "+
                Quote(Body).Replace(@"\\u",@"\\\u").Replace("\\\"","\\\\\"")+"\\\n}";
            Expect(JsonClipboard.Valid(marked) && JsonLayout.Extract(marked,"body.message")=="\"成功\"" &&
                JsonLayout.Extract(marked,"url")=="\"https://example.invalid\"","chat-escaped log with line continuations");
        }
        static void VerifyParameterParsing(){
            string input="https://example.test/items?%E5%90%8D=%E9%97%AA%E5%90%AF&tag=a+b&tag=a%2Bb&sig=a=b==&empty=&flag&next=https%3A%2F%2Fexample.test%2F%3Fa%3D1%26b%3D2#ignored";
            var rows=UrlParameters.Parse(input,true);
            Expect(rows.Count==7 && rows[0].Key=="名" && rows[0].Value=="闪启","URL query decodes UTF-8 keys and values");
            Expect(rows[1].Value=="a b" && rows[2].Value=="a+b" && rows[2].Key=="tag" && rows[3].Value=="a=b==","duplicate keys, plus and extra equals");
            Expect(rows[4].HasEquals && rows[4].Value=="" && !rows[5].HasEquals && rows[6].Value=="https://example.test/?a=1&b=2","empty values, bare flags and nested URL");
            Expect(UrlParameters.Parse(input,false)[1].Value=="a+b" && UrlParameters.Parse("a=raw?x=1&b=2",true)[0].Value=="raw?x=1","raw mode preserves query value delimiters");
            Expect(UrlParameters.Parse("https://example.test/#/home?tab=first",true).Single().Value=="first" &&
                UrlParameters.Parse("https://example.test/#anchor",true).Count==0,"hash router and ordinary fragment");
            Expect(UrlParameters.Format(UrlParameters.Parse("?q=x%26y&amp;flag&x=&x=001",true))==
                string.Join(Environment.NewLine,new[]{"q=x&y","flag","x=","x=001"}),"copy all retains order and duplicates");
            var odd=UrlParameters.Parse("bad=%GG&name=%25E6&empty=%00",true);
            Expect(odd[0].DecodeFailed && odd[0].Value=="%GG" && odd[1].Value=="%E6" && odd[2].DecodeFailed,"invalid escaping safe, decode once");
            Expect(UrlParameters.Recognize(input,true) && UrlParameters.Recognize("id=123&name=test",true) &&
                UrlParameters.Recognize("?id=1",true) && UrlParameters.Recognize("id=1",false),"URL and raw parameter detection");
            Expect(UrlParameters.Recognize("data=hello==",false) && !UrlParameters.Recognize("1+1=",false) &&
                !UrlParameters.Recognize("aGVsbG8gd29ybGQ=",false),"separate parameter values from arithmetic and padded Base64");
            foreach(string unrelated in new[]{"ordinary words","abc=1","https://example.test","{\"url\":\"https://example.test/?x=2&y=3\"}","otpauth://totp/Demo?secret=demo&issuer=test","fy https://example.test?a=b&x=y"}){
                Expect(!UrlParameters.Recognize(unrelated,true),"ignore unrelated clipboard input");
            }
        }
        static void VerifyJsonPath() {
            const string sample="{\"data\":{\"records\":[{\"id\":90071992547409931234,\"value\":null},{\"id\":2,\"value\":true}],\"a.b\":\"中文\",\"\\u0061bc\":\"123\"},\"data2\":0}";
            Expect(JsonLayout.Extract(sample,"data.records.0.id")=="90071992547409931234","dot path preserves long numbers");
            Expect(JsonLayout.Extract(sample,"$.data.records[1].value")=="true","bracket index with root");
            Expect(JsonLayout.Extract(sample,".data.records.0.value")=="null","null is a real value");
            Expect(JsonLayout.Extract(sample,"data[\"a.b\"]")=="\"中文\"" && JsonLayout.Extract(sample,"data.abc")=="\"123\"","literal dot and escaped keys");
            Expect(JsonLayout.Extract("[1,2,3]","[1]")=="2" && JsonLayout.Extract(sample,"$")==sample,"array root and reset");
            foreach(string path in new[]{"data.unknown","data.records[9]","data.records.0.id.x","data..x","data.records[]","data.records[","data."}){
                try{JsonLayout.Extract(sample,path);throw new Exception("accepted bad path "+path);}catch(JsonPathError){}
            }
            Expect(JsonClipboard.Valid(sample) && JsonClipboard.Valid("[1,2]") && !JsonClipboard.Valid("123") && !JsonClipboard.Valid("[1,]") && !JsonClipboard.Valid("other"),"clipboard only accepts valid containers");
            int reads=0;
            var sequence=new[]{"plain text","{broken}","[1,2]","{}"}.Select(s=>new Func<System.Threading.Tasks.Task<string>>(()=>{
                reads++;return System.Threading.Tasks.Task.FromResult(s);
            }));
            var picked=JsonClipboard.FirstValid(sequence,()=>true).GetAwaiter().GetResult();
            Expect(picked=="[1,2]" && reads==3,"newest valid JSON wins; older clipboard entries not read");
        }
        static void VerifyTaps() {
            var taps=new AltTaps();
            Func<uint,uint,bool> tap=(a,b)=>{taps.Accept(true,false,false,a);return taps.Accept(true,true,false,b);};
            Expect(!tap(10,80) && tap(220,300),"double Alt");
            Expect(!tap(500,550) && !tap(1050,1120),"slow taps ignored");
            taps.Reset();
            taps.Accept(true,false,false,1500);taps.Accept(true,false,false,1900);
            Expect(!taps.Accept(true,true,false,2000) && !tap(2100,2150),"held Alt does not count");
            taps.Accept(true,false,false,2200);taps.Accept(false,false,false,2210);
            Expect(!taps.Accept(true,true,false,2250) && !tap(2300,2400),"Alt+Tab and Alt+number cancel the pair");
            taps.Accept(true,false,true,2450);
            Expect(!taps.Accept(true,true,true,2500) && !tap(2600,2650),"Ctrl+Alt ignored");
        }
    }
    partial class Shell {
        void Shot(string name) {
            UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
            bmp.Render(this);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create("Tests/"+name+".png"))enc.Save(stream);
        }
        public void Verify() {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
            Check.Expect(doubleAlt.Start(),"Windows double Alt registration");
            Check.Expect(OrderedApps("环境变量").First().SystemTool,"system tools available before discovery");
            apps=Discover(new List<string>());
            Check.Expect(apps.Count>5 && OrderedApps("jsb").Any(a=>a.Name=="记事本"),"indexed "+apps.Count+" applications");
            foreach(var term in new[]{"环境变量","编辑系统环境变量","系统环境变量","用户环境变量","hjbl","ENV","path","environment variables"}){
                var hit=OrderedApps(term).First();
                Check.Expect(hit.SystemTool && hit.Name.StartsWith("环境变量"),"resolve "+term);
            }
            Check.Expect(OrderedApps("控制面板").First().Name=="控制面板" &&
                OrderedApps("devmgmt.msc").First().Name=="设备管理器" &&
                OrderedApps("网络连接").First().Name=="网络连接","native Windows tools");
            Check.Expect(!OrderedApps("env & example").Any(a=>a.SystemTool),"no arbitrary command arguments");
            Navigate(-1,"环境变量");Shot("system-search");
            var results=body.Children.OfType<Canvas>().Single().Children.OfType<Button>().Select(b=>System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            Check.Expect(results[0].StartsWith("环境变量") && results.Last().StartsWith("翻译"),"environment settings precede translation");
            Navigate(2,"env");Shot("system-apps");
            Check.Expect(HostsButton(body,"环境变量")!=null,"environment settings available in app launcher");
            Navigate(-1);Shot("home");
            Check.Expect(Height==120 && !body.IsVisible && !footer.IsVisible && tick==null,"idle window is just the search bar");
            double anchor=Top;
            ToggleOverview();move(2);Shot("preview");
            Check.Expect(Height==532 && choice==2 && body.IsVisible,"explicit tool overview");
            query.Text="fy hello";Shot("one");
            Check.Expect(!overview && Height<532 && Height>120,"result area adjusts to number of matches");
            query.Clear();Shot("cleared");
            Check.Expect(Height==120 && Top==anchor && !body.IsVisible,"clearing returns to same compact position");
            Navigate(-1,"3 * (7 + 2)");Shot("result");
            Navigate(0,"1700000000000");Shot("time");
            Navigate(1);Shot("add");
            tokens.Add(Token.Parse("Test · Demo","JBSWY3DPEHPK3PXP"));Navigate(1);Shot("otp");
            Navigate(2);Shot("apps");
            Navigate(3,"(128 + 16) × 25%");Shot("calc");
            Navigate(4,"hello world");Shot("translate");Navigate(SettingsPage);Shot("settings");
            VerifyNewPanels();
            hot=-1;
            Check.Expect(Bind(0) || Bind(1) || Bind(2) || Bind(3),"registered hotkey "+HotName);
            Navigate(-1);
            query.Text="otpauth://totp/Test?secret=JBSWY3DPEHPK3PXP";
            Check.Expect(page==1 && query.Text=="" && !query.IsVisible,"private import from search");
            Navigate(-1);
            query.Text="fy hello";enter();
            Check.Expect(page==4 && online==null && translationDelay.IsEnabled,"search opens scheduled translation");
            WaitFor(()=>!translationDelay.IsEnabled && online==null,15500);
            Check.Expect(TranslationBox(true).Text.Contains("你好"),"live automatic hello -> "+TranslationBox(true).Text);
            Shot("automatic");
            VerifyDebounce();
            VerifyTranslation();
            Navigate(-1);Shot("home");
            string probe=Path.GetFullPath("Tests/Probe.exe");
            Launch(new ProgramItem("Probe",probe));
            for(int i=0;i<50 && !File.Exists(probe+".ok");i++)Thread.Sleep(50);
            Check.Expect(!IsVisible && Height==120 && File.Exists(probe+".ok"),"application launch and compact on hide");
            File.Delete(probe+".ok");
            File.Delete(Path.Combine(Storage.Root,"settings.json"));
            UnregisterHotKey(handle,100+hot);
        }
        void VerifyMarkdown() {
            Navigate(-1,"md");enter();
            Check.Expect(page==MarkdownPage && markdown.Editor.ShowLineNumbers && markdown.Editor.WordWrap,"Markdown search opens numbered, wrapping editor");
            string path=Path.Combine(Storage.Root,"小程序接入说明.md");
            string image=Path.Combine(Storage.Root,"工具 首页.png");
            string pdf=Path.GetFullPath("Tests/markdown-test.pdf");
            string sample="# 闪启发布计划\r\n\r\n## 本周进度\r\n\r\n- [x] 完成首页搜索和快捷键配置\r\n- [x] 验证中文版式与跨页表格\r\n- [ ] 整理使用文档\r\n\r\n> 发布前请检查 Windows 版本和安装包。";
            string manual="# 小程序接入说明\r\n\r\n## 请求配置\r\n\r\n- 服务地址：`api_host`\r\n- 请求方式：`GET`\r\n\r\n### Header\r\n\r\n`Content-Type: application/json`\r\n\r\n### 注意事项\r\n\r\n**`绑定码有效期为 5 分钟，请及时使用。`**\r\n\r\n<span style=\"color:red\">过期后请重新获取。</span>\r\n\r\n---\r\n\r\n### 公共参数\r\n\r\n| 字段名 | 类型 | 是否必选 | 说明 |\r\n| --- | --- | --- | --- |\r\n| request_id | string | 是 | 请求标识 |\r\n| time | int | 是 | 时间戳 |\r\n| mode | string | 否 | 运行模式 |\r\n\r\n> 建议先在测试环境验证。";
            try {
                File.WriteAllText(path,sample,new UTF8Encoding(false));
                File.Copy("preview.png",image);
                markdown.Load(path);
                Check.Expect(Width==ScreenArea(false).Width && Height==ScreenArea(false).Height && markdown.Mode==1,"Markdown fills monitor working area");
                Check.Expect(markdown.Editor.Text==sample,"Markdown opens UTF-8 source with Chinese file name");
                if(MarkdownPdf.Browsers().Length!=0){
                    WaitFor(()=>false,540);
                    markdown.Editor.Text=manual;
                    WaitFor(()=>markdown.Preview.Ready,20000);Shot("markdown");
                    Check.Expect(markdown.Preview.Ready && markdown.Preview.Count==1,"Markdown live preview shows actual PDF page");
                    double initialPage=markdown.Preview.PageWidth,initialLine=markdown.Editor.TextArea.TextView.DefaultLineHeight;
                    Check.Expect(initialPage<=715 && Math.Abs(markdown.Editor.FontSize-14.45)<.01,"Markdown starts at 85% source and at most 90% preview");
                    for(int i=0;i<3;i++)markdown.ZoomSource(1);
                    WaitFor(()=>false,80);
                    double oldLine=markdown.Editor.TextArea.TextView.DefaultLineHeight;
                    Check.Expect(oldLine>initialLine && markdown.Preview.PageWidth==initialPage,"Markdown source zoom is independent");
                    markdown.ZoomSource(0);
                    Check.Expect(Math.Abs(markdown.Editor.FontSize-14.45)<.01,"Markdown resets source to 85%");
                    markdown.OpenPresets();WaitFor(()=>false,80);Shot("markdown-presets");
                    Check.Expect(markdown.PresetsOpen,"Markdown spacing menu opens");
                    markdown.HandleKey(System.Windows.Input.Key.Escape,0);
                    Check.Expect(!markdown.PresetsOpen && page==MarkdownPage && markdown.Spacing.Value==25,"Markdown dismisses menu without navigation");
                    markdown.OpenPresets();
                    markdown.HandleKey(System.Windows.Input.Key.Down,0);
                    markdown.HandleKey(System.Windows.Input.Key.Enter,0);
                    Check.Expect(!markdown.PresetsOpen && markdown.Spacing.Value==50,"Markdown keyboard preset selection");
                    markdown.Spacing.Value=25;
                    WaitFor(()=>markdown.Preview.Ready,20000);
                    markdown.Preview.FitWidth();WaitFor(()=>false,80);
                    double startWidth=markdown.SourceWidth, startPage=markdown.Preview.PageWidth;
                    Check.Expect(startPage>=initialPage,"Markdown fit-to-width remains available");
                    Console.WriteLine("Markdown source line height {0} -> {1}, preview width {2} -> {3}",oldLine,initialLine,startPage,initialPage);
                    markdown.Divider.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                        PresentationSource.FromVisual(markdown.Divider),0,System.Windows.Input.Key.Right){RoutedEvent=System.Windows.Input.Keyboard.KeyDownEvent});
                    WaitFor(()=>false,80);
                    Check.Expect(markdown.SourceWidth>startWidth,"Markdown splitter handles native resizing");
                    markdown.SetSplit(.65);WaitFor(()=>false,120);
                    Check.Expect(markdown.SourceWidth>startWidth && markdown.Preview.PageWidth<startPage,"Markdown divider reallocates space to source");
                    markdown.SetMode(2);WaitFor(()=>false,60);markdown.SetMode(1);WaitFor(()=>false,100);
                    Check.Expect(markdown.SourceWidth>startWidth && markdown.Editor.Text==manual,"Markdown retains split ratio and draft");
                    markdown.SetSplit(.46);WaitFor(()=>false,100);
                    MarkdownPdf.Export(manual,path,Path.GetFullPath("Tests/markdown-style.pdf"));
                    markdown.Preview.Zoom(0);WaitFor(()=>false,60);
                    double fit=markdown.Preview.PageWidth;
                    markdown.Preview.Zoom(1);WaitFor(()=>false,60);
                    Check.Expect(markdown.Preview.PageWidth>fit,"Markdown preview zoom in");
                    markdown.Preview.Zoom(0);WaitFor(()=>false,60);
                    Check.Expect(markdown.Preview.PageWidth==fit && fit<=715,"Markdown preview resets to smaller default");
                    markdown.HandleKey(System.Windows.Input.Key.P,System.Windows.Input.ModifierKeys.Control);
                    markdown.HandleKey(System.Windows.Input.Key.F11,0);WaitFor(()=>false,250);
                    Check.Expect(markdown.Full && markdown.Mode==2 && markdown.Editor.Text==manual && markdown.Preview.PageWidth>=fit,"Markdown fullscreen preview preserves draft");
                    markdown.HandleKey(System.Windows.Input.Key.Escape,0);
                    markdown.SetMode(0);
                    Check.Expect(!markdown.Full && markdown.Preview.Count==0,"Markdown editor only stops preview");
                    markdown.SetMode(1);
                    markdown.Load(path);
                }
                Navigate(-1,"pdf");enter();
                Check.Expect(page==MarkdownPage && markdown.Editor.Text==sample,"Markdown draft survives navigation");
                bool invalid=false;
                try{MarkdownPdf.Export(" ",path,pdf);}catch(InvalidDataException){invalid=true;}
                Check.Expect(invalid,"Markdown rejects empty input");
                invalid=false;
                try{MarkdownPdf.Export(sample,path,path);}catch(InvalidDataException){invalid=true;}
                Check.Expect(invalid,"Markdown rejects non-PDF output");
                if(MarkdownPdf.Browsers().Length==0)return;
                string text=sample+"\n\n![首页](<工具 首页.png>)\n\n## 示例代码\n\n~~~js\nconst value = '"+new string('A',185)+"';\n~~~\n\n"+
                    "[帮助文档](https://example.org) · **本地导出** · ![未加载远程图片](https://example.org/test.png)\n\n"+
                    "</script><script>document.body.remove()</script>\n\n## 验收清单\n\n|序号|检查项|结果|\n|---:|:---|:---:|\n"+
                    string.Join("\n",Enumerable.Range(1,60).Select(i=>"|"+i+"|文档排版检查|通过|"))+"\n\n文档结束。";
                MarkdownPdf.Export("# Pasted text",null,pdf);
                using(var reader=new BinaryReader(File.OpenRead(pdf)))
                    Check.Expect(Encoding.ASCII.GetString(reader.ReadBytes(5))=="%PDF-","Markdown pasted text to PDF");
                markdown.Editor.Text=text;
                WaitFor(()=>false,550);
                markdown.Editor.Text=manual;
                WaitFor(()=>markdown.Preview.Ready,20000);
                Check.Expect(markdown.Preview.Ready && markdown.Preview.Count==1,"Markdown only displays newest revision");
                markdown.Editor.Text=text;
                var export=markdown.ExportTo(pdf);
                Check.Expect(markdown.Editor.IsReadOnly,"Markdown editor locked while exporting");
                WaitFor(()=>export.IsCompleted,100000);
                Check.Expect(export.IsCompleted && !export.IsFaulted && !markdown.Editor.IsReadOnly && markdown.Output==pdf,"Markdown export actions available");
                WaitFor(()=>markdown.Preview.Ready,20000);Shot("markdown-done");
                int compactPages=markdown.Preview.Count;
                Check.Expect(markdown.Spacing.Value==25 && markdown.Preview.Ready && compactPages==2,"Markdown compact preview fits 60 rows and examples on two pages");
                markdown.Preview.End();WaitFor(()=>markdown.Preview.Current==markdown.Preview.Count && markdown.Preview.Ready,5000);
                Check.Expect(markdown.Preview.Current==markdown.Preview.Count && markdown.Preview.Ready,"Markdown scroll to final page");
                Check.Expect(new FileInfo(pdf).Length>10000 && File.ReadAllText(path)==sample,"Markdown multi-page PDF replaces output and preserves source");
                markdown.Spacing.Value=75;
                Check.Expect(markdown.Output==null && !markdown.Preview.Ready,"Markdown layout invalidates previous output");
                WaitFor(()=>markdown.Preview.Ready,20000);
                Check.Expect(markdown.Preview.Ready && markdown.Preview.Count>compactPages && markdown.Editor.Text==text,"Markdown standard layout restores spacing without changing source");
                markdown.Spacing.Value=0;
                WaitFor(()=>markdown.Preview.Ready,20000);
                Check.Expect(markdown.Preview.Ready && markdown.Preview.Count<=compactPages,"Markdown minimum spacing");
                markdown.Spacing.Value=100;
                WaitFor(()=>markdown.Preview.Ready,20000);
                Check.Expect(markdown.Preview.Ready && markdown.Preview.Count>compactPages,"Markdown maximum spacing");
                markdown.Spacing.Value=31;
                markdown.Spacing.Value=63;
                WaitFor(()=>markdown.Preview.Ready,20000);
                var track=(System.Windows.Controls.Primitives.Track)markdown.Spacing.Template.FindName("PART_Track",markdown.Spacing);
                Check.Expect(track.Value==63 && track.Maximum==100 && track.Thumb.ActualWidth>0,"Markdown slider follows custom spacing");
                Check.Expect(markdown.Preview.Ready && Storage.Load<Preferences>("settings.json").MarkdownSpacing==63,"Markdown remembers custom spacing after rapid changes");
                markdown.Spacing.Value=25;
                WaitFor(()=>markdown.Preview.Ready,20000);
                Check.Expect(markdown.Preview.Ready && markdown.Preview.Count==compactPages,"Markdown compact layout restores pagination");
                markdown.Editor.Clear();
                Check.Expect(markdown.Output==null,"Markdown edits hide stale PDF actions");
                Check.Expect(markdown.Preview.Count==0,"Markdown clear discards preview");
            } finally {File.Delete(path);File.Delete(image);}
        }
        void VerifyNewPanels() {
            Navigate(-1);ToggleOverview();move(-1);Shot("overview");
            Check.Expect(choice==MarkdownPage && Height==532,"all twelve tools reachable");
            VerifyMarkdown();
            VerifyParameterPanel();
            VerifyHttp();
            VerifyHosts();
            Navigate(-1);
            string pasted="{\n  \"a\": [1, 2]\n}";
            var paste=new DataObjectPastingEventArgs(new DataObject(DataFormats.UnicodeText,pasted),false,DataFormats.UnicodeText);
            query.RaiseEvent(paste);
            Check.Expect(page==6 && paste.CommandCancelled && JsonLayout.Format(jsonView.Editor.Text,0)=="{\"a\":[1,2]}","multiline JSON paste from home");
            VerifyJsonPanel();
            Navigate(-1,"base64 你好，闪启！");enter();
            Check.Expect(page==7 && TranslationBox(true).Text==Convert.ToBase64String(Encoding.UTF8.GetBytes("你好，闪启！")),"codecs panel");
            Shot("codecs");
            Navigate(-1,"uuid 10");enter();
            var ids=TranslationBox(true).Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            Check.Expect(page==8 && ids.Length==10 && ids.Distinct().Count()==10 && ids.All(id=>Guid.Parse(id).ToString()==id && id[14]=='4'),"batch UUID v4");
            Shot("uuid");
            Navigate(5);Shot("file-empty");
            string root=Path.Combine(Storage.Root,"sample");
            string sub=Path.Combine(root,"子目录");
            Directory.CreateDirectory(sub);
            string first=Path.Combine(root,"年报 2026.txt"),second=Path.Combine(sub,"年报 2025.txt");
            try {
                File.WriteAllText(first,"");File.WriteAllText(second,"");
                var hits=new List<FileHit>();
                FileFinder.Find(".TXT",root,items=>hits.AddRange(items),CancellationToken.None);
                Check.Expect(hits.Count==2 && hits.Any(hit=>hit.FullName==second),"case insensitive extension and nested files");
                hits.Clear();
                FileFinder.Find("子目录",root,items=>hits.AddRange(items),CancellationToken.None);
                Check.Expect(hits.Count==1 && hits[0].Folder,"folder search");
                Navigate(-1);fileScope=root;
                query.Text="f ignore";query.Text="f 年报";
                WaitFor(()=>fileSearch==null,5000);
                Shot("file-results");
                Check.Expect(page==-1 && body.Children.OfType<TextBlock>().Any(t=>t.Text=="2 项"),"inline search and stale cancellation · "+query.Text+" "+string.Join(",",body.Children.OfType<TextBlock>().Select(t=>t.Text)));
                query.Clear();
                Check.Expect(Height==120 && fileSearch==null,"file search collapses to single bar");
            }finally{
                File.Delete(first);File.Delete(second);Directory.Delete(sub);Directory.Delete(root);
            }
            Navigate(-1,"f FlashKit.exe");
            WaitFor(()=>fileSearch==null,18000);
            Check.Expect(body.Children.OfType<TextBlock>().Any(t=>t.Text.Contains(" 项") && !t.Text.StartsWith("0 ")),"default scope finds workspace binary");
        }
        void VerifyParameterPanel(){
            const string sample="https://example.test/search?keyword=%E9%97%AA%E5%90%AF&start_date=2026-01-01&end_date=2026-01-31&region=east&tag=desktop&tag=windows&limit=50&page=1";
            Navigate(-1);
            PreviewParameters(1,()=>"plain text");
            Check.Expect(Height==120 && parameterList==null,"unrelated clipboard stays compact");
            PreviewParameters(2,()=>sample);
            WaitFor(()=>false,100);Shot("parameters-preview");
            Check.Expect(page==-1 && parameterList.Items.Count==8 && query.Text=="" &&
                ((UrlParameter)parameterList.SelectedItem).Value=="闪启","clipboard automatically previews URL pairs");
            Check.Expect(HostsButton(frame,"HTTP 调试")!=null,"HTTP debugger linked from clipboard preview");
            move(1);HostsClick("原始值");
            Check.Expect(parameterList.SelectedIndex==1 && ((UrlParameter)parameterList.Items[0]).Value=="%E9%97%AA%E5%90%AF","view encoded parameters");
            HostsClick("收起参数");
            PreviewParameters(2,()=>{throw new Exception("already shown");});
            Check.Expect(Height==120 && parameterList==null,"dismissed preview stays compact");
            PreviewParameters(3,()=>"id=1&mode=two");
            query.Text="uuid";query.Clear();
            Check.Expect(Height==120 && parameterList==null,"typing replaces preview");
            string param="category=desktop&path="+new string('x',125)+"&sort=desc&limit=20&offset=0";
            var paste=new DataObjectPastingEventArgs(new DataObject(DataFormats.UnicodeText,param),false,DataFormats.UnicodeText);
            query.RaiseEvent(paste);
            Check.Expect(page==ParamsPage && paste.CommandCancelled && parameterList.Items.Count==5,"home paste opens raw parameters");
            WaitFor(()=>false,80);Shot("parameters-long");
            Navigate(-1,"params "+sample);enter();WaitFor(()=>false,100);Shot("parameters");
            Check.Expect(page==ParamsPage && parameterList.Items.Count==8 && query.Text==sample,"parameter command opens local tool");
            HostsClick("HTTP 调试");WaitFor(()=>false,80);
            Check.Expect(page==HttpPage && http.Address.Text==sample && http.Query.Rows.Count==8 && !http.Busy && http.Last==null,"HTTP opens parameter table without sending");
            http.HandleKey(System.Windows.Input.Key.Escape,0);
            Check.Expect(page==ParamsPage && query.Text==sample,"HTTP returns to parameter tool");
            query.Text="https://example.test/#/operation/game/gameIndex?a=1700000000000";
            HostsClick("HTTP 调试");WaitFor(()=>false,100);
            Check.Expect(page==HttpPage && http.Route.Root.IsVisible && http.Route.Rows.Count==1 &&
                http.Route.Rows[0].Key=="a" && http.Route.Rows[0].Value=="1700000000000" &&
                http.Query.Rows[0].Empty && !http.Busy,"HTTP opens hash route parameters directly from URL preview");
            Shot("http-route");
            using(var message=http.Snapshot().Build())
                Check.Expect(message.RequestUri.AbsoluteUri=="https://example.test/","HTTP route is never part of the request URI");
            http.MoveToForm();
            Check.Expect(http.Payload.Text=="" && http.Snapshot().Method=="GET","HTTP route is not implicitly moved into a form");
            http.Route.Transfer();
            Check.Expect(http.Query.Root.IsVisible && !http.Route.Root.IsVisible && http.Query.Rows[0].Key=="a" &&
                http.Address.Text=="https://example.test/?a=1700000000000#/operation/game/gameIndex","HTTP explicit route transfer keeps the front-end path");
            http.HandleKey(System.Windows.Input.Key.Escape,0);
            query.Text="https://example.test";
            Check.Expect(parameterList==null,"link without query clears old result");
            Navigate(-1,"url a b");enter();
            Check.Expect(page==7,"existing URL codec command remains available");
        }
        static Task<string> Reply(TcpListener listener,string status,string content,string extra=""){
            return Task.Run(()=>{
                using(var client=listener.AcceptTcpClient())
                using(var stream=client.GetStream()){
                    client.ReceiveTimeout=5000;client.SendTimeout=5000;
                    var header=new StringBuilder();
                    int b;
                    while((b=stream.ReadByte())>=0){
                        header.Append((char)b);
                        if(header.Length>32000)throw new Exception("request header limit");
                        if(b==10 && header.ToString().EndsWith("\r\n\r\n"))break;
                    }
                    string head=header.ToString();
                    if(head.ToLowerInvariant().Contains("expect: 100-continue")){
                        var interim=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        stream.Write(interim,0,interim.Length);
                    }
                    string size=head.Split('\n').FirstOrDefault(s=>s.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase));
                    var body=new byte[size==null?0:int.Parse(size.Split(':')[1].Trim())];
                    for(int offset=0;offset<body.Length;){
                        int n=stream.Read(body,offset,body.Length-offset);
                        if(n==0)throw new EndOfStreamException();
                        offset+=n;
                    }
                    byte[] data=Encoding.UTF8.GetBytes(content);
                    byte[] response=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: application/json; charset=utf-8\r\n"+
                        "X-Test: local\r\n"+extra+"Content-Length: "+data.Length+"\r\nConnection: close\r\n\r\n");
                    stream.Write(response,0,response.Length);stream.Write(data,0,data.Length);
                    return head+Encoding.UTF8.GetString(body);
                }
            });
        }
        void VerifyHttp(){
            Navigate(-1,"http");enter();
            Check.Expect(page==HttpPage && !http.Busy,"HTTP search shortcut");
            http.ImportText("tag=a+b&tag=%2b&empty=&flag");
            Check.Expect(http.Address.Text=="?tag=a+b&tag=%2b&empty=&flag" && http.Query.Rows[0].Value=="a b","HTTP bare query and duplicate keys");
            http.Query.Rows[0].Value="a&b=3";
            http.Query.Rows[2].Enabled=false;
            Check.Expect(http.Address.Text=="?tag=a%26b%3D3&tag=%2b&flag","HTTP bidirectional encoding and toggles");
            http.MoveToForm();
            Check.Expect(http.Snapshot().Method=="POST" && http.Snapshot().Kind==2 && http.Payload.Text=="tag=a%26b%3D3&tag=%2b&flag" && http.Address.Text=="","HTTP converts enabled fields to POST form");
            http.Address.Text="https://example.test/path?word=%E4%B8%AD#frag";
            http.Query.Rows[0].Value="abc";
            Check.Expect(http.Address.Text=="https://example.test/path?word=abc#frag","HTTP query edit preserves hash");
            http.ImportText("https://example.test/?tag=server#!/list?tag=a+b&tag=%2b&empty=&flag#end");
            Check.Expect(http.Query.Root.IsVisible && http.Query.Rows.Count==1 && http.Route.Rows.Count==4 &&
                http.Route.Rows[0].Value=="a b" && http.Route.Rows[1].Value=="+","HTTP isolates query and hashbang route duplicates");
            http.Route.Rows[0].Enabled=false;
            http.Route.Rows[2].Value="a&b";
            http.Query.Rows[0].Value="new";
            Check.Expect(http.Address.Text=="https://example.test/?tag=new#!/list?tag=%2b&empty=a%26b&flag#end","HTTP independent route and query edits preserve suffix and encoding");
            http.Route.Transfer();
            Check.Expect(http.Address.Text=="https://example.test/?tag=new&tag=%2b&empty=a%26b&flag#!/list#end" &&
                http.Route.Rows.Count==1 && !http.Route.Rows[0].Enabled,"HTTP only checked route fields move to the query");
            http.Route.Rows[0].Enabled=true;
            Check.Expect(http.Address.Text.EndsWith("#!/list?tag=a+b#end"),"HTTP disabled route field can be restored");
            http.Address.Text="https://example.test/#section?x=1";
            Check.Expect(http.Route.Rows[0].Empty && http.Query.Rows[0].Empty && http.Query.Root.IsVisible,"HTTP ignores ordinary anchors");
            foreach(string invalid in new[]{"file:///C:/file","javascript:alert(1)","/relative","ftp://example.org"}){
                try{using(new HttpDraft{Url=invalid}.Build()){}throw new Exception("invalid URI accepted");}catch(FormatException){}
            }
            Check.Expect(true,"HTTP rejects non-web URIs");
            try{HttpDraft.FromText("curl https://example.test -d @input.json");throw new Exception("file import allowed");}catch(FormatException){}
            Check.Expect(true,"HTTP cURL cannot read local files");
            var server=new TcpListener(IPAddress.Loopback,0);
            server.Start();
            try{
                string url="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port+"/api/orders";
                string json="{\"code\":0,\"message\":\"查询成功\",\"data\":[{\"id\":9007199254740993123,\"name\":\"测试订单\",\"quantity\":2}],\"total\":1}";
                Navigate(-1,"http "+url+"?page=1&size=20&tag=one&tag=two&empty=&flag#/view?client=private");enter();
                WaitFor(()=>false,80);
                Check.Expect(!server.Pending() && http.Query.Rows.Count==6 && http.Route.Rows[0].Key=="client","HTTP no network before send");
                http.Query.Rows[3].Enabled=false;
                var captured=Reply(server,"200 OK",json);
                var task=http.Send();WaitFor(()=>task.IsCompleted && captured.IsCompleted,9000);
                Check.Expect(task.IsCompleted && !task.IsFaulted && http.Last!=null && http.Last.Code==200 &&
                    captured.IsCompleted && captured.Result.StartsWith("GET /api/orders?page=1&size=20&tag=one&empty=&flag HTTP/1.1"),"HTTP real GET and exact wire query");
                Check.Expect(http.Result.Text.Contains("9007199254740993123") && http.Result.Text.Contains("\n") && http.Last.Size==Encoding.UTF8.GetByteCount(json),"HTTP pretty response retains long IDs and UTF-8");
                WaitFor(()=>false,160);Shot("http");
                http.ShowResponse(1);Check.Expect(http.Result.Text==json,"HTTP raw response");
                http.ShowResponse(2);Check.Expect(http.Result.Text.Contains("X-Test: local"),"HTTP response headers");
                string post="{\"title\":\"接口 测试\"}";
                string cmd="curl '"+url+"' \\\n  -H 'Content-Type: application/json' -H 'X-Mode: sample' --data-raw '"+post+"'";
                Navigate(-1);
                var paste=new DataObjectPastingEventArgs(new DataObject(DataFormats.UnicodeText,cmd),false,DataFormats.UnicodeText);
                query.RaiseEvent(paste);
                var draft=http.Snapshot();
                Check.Expect(paste.CommandCancelled && page==HttpPage && !server.Pending() && draft.Method=="POST" && draft.Kind==1 && draft.Body==post,"HTTP multiline cURL import never executes");
                captured=Reply(server,"422 Unprocessable Entity","{\"error\":\"参数不完整\"}");
                task=http.Send();WaitFor(()=>task.IsCompleted && captured.IsCompleted,9000);
                Check.Expect(task.IsCompleted && captured.IsCompleted && captured.Result.EndsWith(post) && captured.Result.Contains("X-Mode: sample") &&
                    http.Last.Code==422 && http.Result.Text.Contains("参数不完整") && http.HistoryCount>=2,"HTTP JSON POST, custom header and error body");
                WaitFor(()=>false,100);Shot("http-post");
                http.History.SelectedIndex=2;
                Check.Expect(http.Snapshot().Method=="GET" && http.Query.Rows.Count==5 && http.Route.Rows[0].Value=="private" && http.Last==null && !server.Pending(),"HTTP history restores GET and route without replaying");
                http.History.SelectedIndex=1;
                Check.Expect(http.Snapshot().Method=="POST" && http.Payload.Text==post && http.Headers.Rows.Count==2 && !server.Pending(),"HTTP history restores POST with headers and body");
                http.ImportText("curl "+url+" --data 'a=1&b=test+name'");
                captured=Reply(server,"302 Found","","Location: /next\r\n");
                task=http.Send();WaitFor(()=>task.IsCompleted && captured.IsCompleted,9000);
                Check.Expect(task.IsCompleted && captured.IsCompleted && captured.Result.Contains("application/x-www-form-urlencoded") &&
                    captured.Result.EndsWith("a=1&b=test+name") && http.Last.Code==302 && !server.Pending(),"HTTP form and redirect inspection");
                http.ImportText(url);
                task=http.Send();WaitFor(()=>server.Pending(),3000);
                Check.Expect(http.Busy && server.Pending(),"HTTP awaiting response");
                using(var waiting=server.AcceptTcpClient()){
                    http.Cancel();WaitFor(()=>task.IsCompleted,4000);
                    Check.Expect(task.IsCompleted && !http.Busy && http.Last==null,"HTTP cancellation clears stale response");
                }
                http.HandleKey(System.Windows.Input.Key.F11,0);Check.Expect(http.Full,"HTTP fullscreen");
                http.HandleKey(System.Windows.Input.Key.Escape,0);
                Navigate(-1);Check.Expect(Height==120 && Content==surface,"HTTP restores launcher");
            }finally{server.Stop();}
        }
        System.Windows.Controls.Primitives.ButtonBase HostsButton(DependencyObject parent,string title){
            var button=parent as System.Windows.Controls.Primitives.ButtonBase;
            if(button!=null && System.Windows.Automation.AutomationProperties.GetName(button)==title)return button;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var result=HostsButton(VisualTreeHelper.GetChild(parent,i),title);
                if(result!=null)return result;
            }
            return null;
        }
        void HostsClick(string title){
            UpdateLayout();
            var button=HostsButton(frame,title);
            if(button==null)throw new Exception("Missing button "+title);
            button.GetType().GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(button,null);
        }
        void VerifyHosts(){
            string file=Path.Combine(Storage.Root,"hosts.test");
            const string original="# 原有配置\n127.0.0.1 localhost\n::1 localhost";
            const string dev="127.0.0.1   api.example.test\n127.0.0.1   web.example.test\n::1         web.example.test\n#127.0.0.1   admin.example.test  # 备用";
            const string staging="192.0.2.10  api.example.test\n192.0.2.11  web.example.test";
            var fixture=new HostProfile{Name="开发",Text=dev};
            foreach(string sample in new[]{"",original,"# base\r\n",original+"\n"}){
                var enc=new UTF8Encoding(true);
                var bytes=enc.GetPreamble().Concat(enc.GetBytes(sample)).ToArray();
                var doc=new HostsDocument(bytes);
                var enabled=new HostsDocument(doc.Render(fixture));
                Check.Expect(enabled.ActiveId==fixture.Id && enabled.Render(null).SequenceEqual(bytes),"hosts BOM, line endings, exact disable");
            }
            foreach(string invalid in new[]{"127.1 short","127.0.0.1 https://invalid.test","127.0.0.1 localhost","::1 duplicate.test\n::2 DUPLICATE.test","0.0.0.0","1.2.3.4 bad:123","invalid.host"," # >>> FlashKit Hosts invalid"}){
                try{HostsDocument.Validate(invalid,original);throw new Exception("accepted invalid host");}catch(FormatException){}
            }
            Check.Expect(true,"hosts conflict, address, domain and reserved marker validation");
            string mixed="# 仅说明\r\n  #   192.0.2.2\tabc.test alias.test # comment\n\t::1 abc.test\r\n# invalid";
            var mixedDoc=new HostsDocument(Encoding.UTF8.GetBytes(mixed));
            var mappings=HostsDocument.Mappings(mixedDoc.SystemText).ToList();
            Check.Expect(mappings.Count==2 && !mappings[0].Enabled && mappings[1].Enabled &&
                Encoding.UTF8.GetString(mixedDoc.Toggle(mappings[0],false))==mixed.Replace("#   192","   192"),"ignore comments, retain aliases, spacing and mixed line endings");
            var middle=new HostsDocument(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(mixedDoc.Render(fixture))+"127.0.0.1 extra.test\n"));
            Check.Expect(Encoding.UTF8.GetString(middle.Toggle(HostsDocument.Mappings(middle.SystemText).Last(),false)).EndsWith("#127.0.0.1 extra.test\n"),"toggle system row following managed block");
            try{
                File.WriteAllText(file,original,new UTF8Encoding(false));
                var before=File.ReadAllBytes(file);
                Navigate(-1,"host");enter();
                Check.Expect(page==HostsPage && hosts!=null && !hosts.Dirty && File.ReadAllBytes(file).SequenceEqual(before),"hosts search opens read-only snapshot");
                WaitFor(()=>false,100);Shot("hosts-empty");
                HostsClick("关闭 127.0.0.1 localhost");
                Check.Expect(File.ReadAllText(file)==original.Replace("127.0.0.1","#127.0.0.1"),"one click disables only the selected system line");
                HostsClick("开启 127.0.0.1 localhost");
                Check.Expect(File.ReadAllBytes(file).SequenceEqual(before),"one click restores the original line");
                HostsClick("::1 localhost");
                Check.Expect(hosts.Editor.SelectedText=="::1 localhost","click domain to select original line");
                HostsClick("返回列表");
                HostsClick("编辑原文");
                hosts.Editor.AppendText("\r\n#192.0.2.2 localhost");
                HostsClick("保存系统 Hosts");
                HostsClick("开启 192.0.2.2 localhost");
                var refused=(System.Windows.Controls.Primitives.ToggleButton)HostsButton(body,"开启 192.0.2.2 localhost");
                Check.Expect(refused.IsChecked==false && File.ReadAllText(file).EndsWith("#192.0.2.2 localhost"),"failed switch keeps both UI and hosts unchanged");
                HostsClick("还原备份");
                HostsClick("＋ 新建");hosts.Name.Text="开发环境";hosts.Editor.Text=dev;HostsClick("仅保存");
                Check.Expect(!hosts.Dirty && File.ReadAllBytes(file).SequenceEqual(before),"save profile without system changes");
                HostsClick("关闭 127.0.0.1 api.example.test");
                Check.Expect(hosts.Editor.Text.StartsWith("#127") && File.ReadAllBytes(file).SequenceEqual(before),"inactive switch changes only local profile");
                HostsClick("开启 127.0.0.1 api.example.test");
                HostsClick("＋ 新建");hosts.Name.Text="测试环境";hosts.Editor.Text=staging;HostsClick("保存并启用");
                Check.Expect(File.ReadAllText(file).Contains("192.0.2.10") && File.ReadAllBytes(HostsFile.Backup).SequenceEqual(before),"hosts enable and backup");
                HostsClick("启用 开发环境");
                var live=File.ReadAllText(file);
                Check.Expect(live.Contains("api.example.test") && !live.Contains("192.0.2.10") && live.StartsWith(original),"one-click exclusive hosts switch");
                WaitFor(()=>false,100);Shot("hosts");
                HostsClick("关闭 127.0.0.1 api.example.test");
                HostsClick("关闭 127.0.0.1 web.example.test");
                HostsClick("关闭 ::1 web.example.test");
                Check.Expect(new HostsDocument(File.ReadAllBytes(file)).ActiveText.Split('\n').All(x=>x.StartsWith("#")),"last active mapping can be disabled");
                HostsClick("开启 ::1 web.example.test");
                Check.Expect(File.ReadAllText(file).Contains("\n::1 ") && File.ReadAllText(file).Contains("#127.0.0.1   api"),"active row toggles persist");
                Navigate(-1);Navigate(HostsPage);
                Check.Expect(hosts.Name.Text=="开发环境","active profile survives reopen");
                HostsClick("停用当前环境");
                Check.Expect(File.ReadAllBytes(file).SequenceEqual(before),"restore exact system file after disable");
                HostsClick("系统 Hosts");HostsClick("编辑原文");hosts.Editor.AppendText("\r\n127.0.0.1   local.example.test");
                HostsClick("保存系统 Hosts");
                Check.Expect(File.ReadAllText(file).Contains("local.example.test"),"edit native hosts");
                HostsClick("还原备份");
                Check.Expect(File.ReadAllBytes(file).SequenceEqual(before) && File.ReadAllText(HostsFile.Backup).Contains("local.example.test"),"restore previous hosts and retain undo backup");
                File.AppendAllText(file,"\n# external");
                HostsClick("启用 测试环境");
                Check.Expect(File.ReadAllText(file).EndsWith("# external") && !File.ReadAllText(file).Contains("192.0.2.10"),"refuse stale hosts write");
                HostsClick("＋ 新建");hosts.Name.Text="未写入";hosts.Editor.Text=dev;
                HostsClick("保存并启用");
                Check.Expect(hosts.Dirty && Storage.Load<List<HostProfile>>("hosts.json").Count==2,"failed activation retains edits without changing saved environments");
                hosts.Editor.Clear();hosts.Name.Clear();
                Navigate(-1);
            }finally{
                foreach(string f in new[]{file,HostsFile.Backup,Path.Combine(Storage.Root,"hosts.json")})if(File.Exists(f))File.Delete(f);
            }
        }
        void VerifyJsonPanel() {
            string raw="{\"name\":\"闪启\",\"settings\":{\"theme\":\"light\",\"enabled\":true},\"tools\":[{\"name\":\"时间戳转换\",\"shortcut\":\"Alt + 1\"},{\"name\":\"JSON 格式化\",\"shortcut\":\"Alt + 7\"}],\"message\":\"braces } [ in a string\",\"count\":2}";
            Navigate(-1,"json "+raw);enter();
            var view=jsonView;
            Check.Expect(page==6 && view.Editor.Text.Contains(Environment.NewLine) && view.Original==raw,"JSON command auto formats");
            WaitFor(()=>false,120);Shot("json");
            string all=view.Editor.Text;
            Check.Expect(view.Folds.AllFoldings.Count()==5,"structural groups ignore brackets in strings");
            view.Fold(true);
            Check.Expect(view.Folds.AllFoldings.Count(f=>f.IsFolded)==4 && view.Editor.Text==all,"fold subtrees without modifying full text");
            Shot("folded");
            view.Find.Text="shortcut";
            Check.Expect(view.Editor.SelectedText=="shortcut" && view.Folds.AllFoldings.Count(f=>f.IsFolded)==2,"find reveals folded array and object");
            int offset=view.Editor.SelectionStart;
            view.Step(1);Check.Expect(view.Editor.SelectionStart>offset,"next match");
            view.Step(-1);Check.Expect(view.Editor.SelectionStart==offset,"previous match");
            WaitFor(()=>false,100);Shot("json-search");
            view.HandleKey(System.Windows.Input.Key.F11,0);WaitFor(()=>false,120);
            Check.Expect(view.Full && view.Original==raw && view.Find.Text=="shortcut","fullscreen preserves content and search");
            view.HandleKey(System.Windows.Input.Key.F11,0);view.Find.Clear();
            view.Fold(false);
            Check.Expect(!view.Full && !view.Folds.AllFoldings.Any(f=>f.IsFolded),"restore and expand all");
            view.View(2);Check.Expect(view.Editor.Text==raw,"compact");
            view.View(0);Check.Expect(!view.Editor.IsReadOnly && view.Editor.Text==raw,"edit original");
            view.Editor.Text="{\n\"x\": 1,}";view.View(1);
            Check.Expect(view.Mode==0 && view.Editor.Text.Contains("1,}"),"invalid JSON remains editable");
            Shot("json-error");
            string data="{\"code\":200,\"data\":{\"items\":[{\"id\":1,\"name\":\"闪启\",\"tags\":[\"快捷工具\",\"本地应用\"],\"settings\":{\"theme\":\"light\",\"enabled\":true}},{\"id\":2,\"name\":\"示例\"}]},\"more\":\"{\\\"a\\\":1}\"}";
            view.Load("");view.LoadLatest(active=>System.Threading.Tasks.Task.FromResult(data));
            Check.Expect(view.Original==data && view.Editor.Text.Contains("items"),"automatically load a clipboard JSON");
            view.PathInput.Text="data.items[0]";WaitFor(()=>view.Editor.Text.Contains("tags") && !view.Editor.Text.Contains("code"),1500);
            Check.Expect(JsonLayout.Format(view.Editor.Text,0)==JsonLayout.Extract(data,"data.items.0") && view.Folds.AllFoldings.Count()==3,"path switches to selected subtree with folds");
            Shot("json-path");
            view.PathInput.Text="data.items.1.name";view.View(1);
            Check.Expect(view.Editor.Text=="\"示例\"" && view.Original==data,"select a string by dot path");
            view.PathInput.Text="data.items.9";view.View(1);
            Check.Expect(view.Editor.Text=="" && view.Original==data,"missing path cannot copy stale result");
            view.PathInput.Clear();view.View(2);Check.Expect(view.Editor.Text==data,"reset path preserves JSON string field");
            view.Load(Check.Log);view.PathInput.Text="body";
            WaitFor(()=>view.Editor.Text.Contains("成功"),1500);
            Check.Expect(view.Editor.Text.Contains("成功") && view.Folds.AllFoldings.Count()==1 && view.Original==Check.Log,"path automatically formats embedded object");
            view.PathInput.Text="body.message";view.View(1);
            Check.Expect(view.Editor.Text=="\"成功\"","read embedded message");
            view.PathInput.Clear();view.View(3);
            Check.Expect(view.Folds.AllFoldings.Count()==2 && view.Editor.Text.Contains("成功"),"expanded log with nested folds");
            WaitFor(()=>false,100);Shot("json-body");
            view.View(2);Check.Expect(view.Editor.Text==Check.Log,"compact restores encoded values");
            view.View(0);Check.Expect(view.Editor.Text==Check.Log,"original unchanged after expansion");
            view.Load("");
            var later=new System.Threading.Tasks.TaskCompletionSource<string>();
            view.LoadLatest(active=>later.Task);view.Load(raw);later.SetResult(data);
            WaitFor(()=>false,100);
            Check.Expect(view.Original==raw,"late clipboard read does not overwrite user input");
            view.Load("["+string.Join(",",Enumerable.Repeat(raw,250))+"]");
            WaitFor(()=>view.Mode==1,5000);
            Check.Expect(view.Mode==1 && view.Folds.AllFoldings.Count()==1251,"large JSON folding");
            view.Find.Text="JSON 格式化";view.Step(-1);
            Check.Expect(view.Editor.SelectedText=="JSON 格式化" && view.Editor.SelectionStart>view.Editor.Text.Length/2,"search last nested match");
            Navigate(-1);Check.Expect(Height==120 && Width==792 && Content==surface,"restore compact launcher");
        }
        TextBox TranslationBox(bool readOnly) {
            return body.Children.OfType<Border>().Select(b=>b.Child).OfType<TextBox>().Single(f=>f.IsReadOnly==readOnly);
        }
        static void WaitFor(Func<bool> done,int timeout) {
            var wait=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(15)};
            var deadline=DateTime.UtcNow.AddMilliseconds(timeout);
            timer.Tick+=delegate{if(done() || DateTime.UtcNow>deadline)wait.Continue=false;};
            timer.Start();Dispatcher.PushFrame(wait);timer.Stop();
        }
        void VerifyDebounce() {
            var sent=new List<string>();
            var old=new System.Threading.Tasks.TaskCompletionSource<string>();
            requestTranslation=(text,from,to,g,ct)=>{
                sent.Add(text);
                return text=="old"?old.Task:System.Threading.Tasks.Task.FromResult("translated "+text);
            };
            Navigate(4);
            var src=TranslationBox(false);var dst=TranslationBox(true);
            src.Text="t";WaitFor(()=>false,220);src.Text="te";WaitFor(()=>false,175);
            src.Text="test";WaitFor(()=>false,250);
            Check.Expect(sent.Count==0,"typing restarts delay");
            WaitFor(()=>sent.Count>0,900);
            Check.Expect(sent.SequenceEqual(new[]{"test"}) && dst.Text=="translated test","one request after pause");
            src.Text="manual";enter();WaitFor(()=>false,610);
            Check.Expect(sent.Count==2 && sent.Last()=="manual","immediate action cancels scheduled request");
            src.Text="old";enter();src.Text="new";enter();old.SetResult("outdated");WaitFor(()=>false,80);
            Check.Expect(dst.Text=="translated new","stale result ignored");
            src.Text="discard";src.Clear();WaitFor(()=>false,600);
            Check.Expect(sent.Count==4 && dst.Text=="","clearing cancels delay");
            src.Text="leave";Navigate(-1);query.Text="local search";WaitFor(()=>false,620);
            Check.Expect(sent.Count==4 && translationDelay==null,"leaving cancels delay and home stays local");
            requestTranslation=Translator.Translate;
        }
        void VerifyTranslation() {
            pref.Google=true;
            Translator.Pause(true,DateTimeOffset.UtcNow.AddMinutes(1));
            Navigate(4,"test");enter();
            var retry=body.Children.OfType<StackPanel>().Single(p=>p.IsVisible);
            var btn=retry.Children.OfType<Button>().First();
            Check.Expect(pref.Google && online==null && System.Windows.Automation.AutomationProperties.GetName(btn)=="改用 MyMemory 翻译","rate limit offers opt-in retry");
            Shot("limited");
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var wait=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
            var deadline=DateTime.UtcNow.AddSeconds(16);
            timer.Tick+=delegate{if(online==null || DateTime.UtcNow>deadline) wait.Continue=false;};
            timer.Start();Dispatcher.PushFrame(wait);timer.Stop();
            var fields=body.Children.OfType<Border>().Select(b=>b.Child).OfType<TextBox>().ToList();
            var src=fields.Single(f=>!f.IsReadOnly);
            var dst=fields.Single(f=>f.IsReadOnly);
            Shot("translated");
            Check.Expect(!pref.Google && src.Text=="test" && dst.Text=="测试","live translation recovery test -> "+dst.Text);
            enter();src.Text="edited";
            Check.Expect(online==null && dst.Text=="" && !retry.IsVisible,"edit cancels pending translation and clears old result");
        }
    }
}
