using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;

namespace FlashKit {
    public class Preferences {
        public int Shortcut;
        public bool Google;
        public bool DoubleAltEnabled=true;
        public bool PreviewUrlParameters=true;
        public int MarkdownSpacing=MarkdownPdf.DefaultSpacing;
        public List<string> Paths=new List<string>();
        public List<string> Recent=new List<string>();
    }
    partial class Shell:Ui {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint code);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        readonly string[] hotNames={"Alt + Space","Ctrl + Alt + Space","Alt + Q","Ctrl + Shift + Space","Ctrl + Alt + Q"};
        readonly uint[] mods={1,3,1,6,3},keys={32,32,81,32,81};
        const int HostsPage=9,ParamsPage=10,MarkdownPage=11,SettingsPage=12,HttpPage=13;
        readonly string[] names={"时间戳转换","谷歌验证器","应用启动","计算器","翻译","文件搜索","JSON 格式化","编解码","UUID 生成","Hosts 管理","URL 参数","Markdown 转 PDF"};
        readonly string[] aliases={"时间戳转换 日期 sjc shijian riqi time unix timestamp","谷歌验证器 动态验证码 yzm yzq google authenticator otp totp 2fa","应用启动 软件快速打开 启动器 app open rj yy qd","计算器 计算 calc jsq jisuan math","翻译 中英 translate fy fanyi","文件搜索 文件夹 查找 wjss file find","json 格式化 压缩 校验 gsh","编解码 编码 解码 base64 url unicode html codec bjm","uuid guid 生成 随机标识符","hosts 管理 hosts管理 域名 映射 环境切换","url参数 链接参数 参数解析 链接解析 查询参数 网址参数 url解析 params querystring csjx","markdown 转 pdf markdown转pdf md转pdf md2pdf 文档转pdf"};
        Preferences pref=new Preferences();
        Forms.NotifyIcon tray;
        IntPtr handle;
        int hot=-1;
        readonly DoubleAlt doubleAlt;
        string HotName {get{return hot<0?"托盘唤起":hotNames[hot];}}
        string Shortcuts {get{return HotName+(doubleAlt.Enabled?"   /   双击 Alt":"");}}
        readonly EventWaitHandle signal;
        RegisteredWaitHandle listener;
        readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        const int BarHeight=76, FullBody=360, ShadowSpace=44;
        readonly Canvas frame=new Canvas{Width=748,Height=BarHeight};
        readonly Border surface;
        Border headLine,footLine;
        bool overview;
        Canvas body,footer;
        TextBox query;
        TextBlock hint;
        Border note;
        Button clear;
        DispatcherTimer toastTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2200)};
        Action tick,enter,back;
        Action<int> move;
        int page=-1,choice;
        bool exiting,testing;
        CancellationTokenSource online;
        string issue="";
        [STAThread] static void Main(string[] args) {
            if(args.Length>0 && args[0]=="--write-hosts"){Environment.ExitCode=HostsFile.WriteElevated(args);return;}
            bool background=args.Length==1 && args[0]=="--background";
            EditorDependency.Register();
            bool owner;
            using(var mutex=new Mutex(true,@"Local\FlashKit.Desktop.3",out owner))
            using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FlashKit.Show.3")) {
                if(!owner){if(!background)ev.Set();return;}
                var app=new Application();
                app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                var w=new Shell(ev,false);
                if(background){
                    // Complete the first layout before the hotkey needs to activate the search field.
                    w.ShowActivated=false;
                    w.Opacity=0;
                    w.IsHitTestVisible=false;
                    RoutedEventHandler ready=null;
                    ready=delegate{
                        w.Loaded-=ready;
                        w.Hide();w.clock.Stop();
                        w.Opacity=1;w.IsHitTestVisible=true;w.ShowActivated=true;
                    };
                    w.Loaded+=ready;
                }
                if(args.Length==1 && args[0]=="--json" && Console.IsInputRedirected) {
                    using(var reader=new StreamReader(Console.OpenStandardInput(),new System.Text.UTF8Encoding(false),true)) {
                        string source=reader.ReadToEnd();
                        w.Loaded+=delegate {
                            if(source==null)return;
                            w.Navigate(6,source);
                            if(Console.IsOutputRedirected && w.jsonView.Original==source)
                                Console.WriteLine(w.jsonView.Original.Length);
                            source=null;
                        };
                    }
                }
                app.Run(w);
            }
        }
        internal Shell(EventWaitHandle ev,bool test) {
            signal=ev; testing=test;
            doubleAlt=new DoubleAlt(()=>Dispatcher.BeginInvoke(new Action(()=>{
                if(!exiting && IsEnabled && doubleAlt.Enabled)Toggle();
            })));
            Title="闪启";Width=792;Height=BarHeight+ShadowSpace;ResizeMode=ResizeMode.NoResize;WindowStyle=WindowStyle.None;
            AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;Topmost=!test;
            WindowStartupLocation=WindowStartupLocation.Manual;
            var area=SystemParameters.WorkArea;
            Left=area.Left+(area.Width-Width)/2;
            Top=area.Top+Math.Max(0,Math.Min(area.Height/3-Height/2,area.Height-532));
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            surface=Box(19,"White",frame);
            surface.Effect=new DropShadowEffect{Color=B("#17264A").Color,BlurRadius=23,ShadowDepth=5,Opacity=.25};
            surface.Width=748;surface.Height=BarHeight;Content=surface;
            try {pref=Storage.Load<Preferences>("settings.json");} catch {issue="设置文件无法读取，已使用默认设置";}
            if(pref==null || pref.Paths==null || pref.Recent==null)pref=new Preferences();
            if(pref.Shortcut<0 || pref.Shortcut>=hotNames.Length) pref.Shortcut=0;
            LoadTokens();
            SourceInitialized+=delegate {
                handle=new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(handle).AddHook(WndProc);
                if(testing){hot=0;return;}
                int preferred=pref.Shortcut;
                if(!Bind(preferred)) {
                    for(int i=0;i<hotNames.Length;i++) if(Bind(i)) break;
                    issue="快捷键被占用，已切换为 "+HotName;
                }
                if(pref.DoubleAltEnabled && !doubleAlt.Start())issue="双击 Alt 注册失败，可使用 "+HotName;
                tray=new Forms.NotifyIcon {Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),Text="闪启  "+Shortcuts};
                tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Left) Wake();};
                var menu=new Forms.ContextMenuStrip();
                menu.Items.Add("打开闪启",null,delegate{Wake();});
                menu.Items.Add("设置",null,delegate{Wake();Navigate(SettingsPage);});
                menu.Items.Add("退出闪启",null,delegate{Quit();});
                tray.ContextMenuStrip=menu;tray.Visible=true;
                listener=ThreadPool.RegisterWaitForSingleObject(signal,(o,timeout)=>Dispatcher.BeginInvoke(new Action(Wake)),null,-1,false);
            };
            Loaded+=delegate {
                RefreshApps();
                Navigate(-1);clock.Start();
                if(issue!="") Toast(issue);
            };
            clock.Tick+=delegate{if(tick!=null)tick();};
            toastTimer.Tick+=delegate{toastTimer.Stop();if(note!=null)note.Visibility=Visibility.Collapsed;};
            PreviewKeyDown+=HandleKey;
            Deactivated+=delegate{
                if(!testing && !exiting && !choosingFolder && IsVisible && page==-1)
                    Dispatcher.BeginInvoke(new Action(()=>{if(!exiting && IsVisible && !IsActive && page==-1)Conceal();}),DispatcherPriority.Background);
            };
            Closing+=(o,e)=>{if(!exiting && !testing){e.Cancel=true;Conceal();}};
            Closed+=delegate {
                CancelFiles();
                doubleAlt.Dispose();
                CancelTranslation();translationDelay=null;
                clock.Stop(); if(listener!=null)listener.Unregister(null);
                if(tray!=null){tray.Visible=false;tray.Dispose();}
                if(hot>=0 && !testing) UnregisterHotKey(handle,100+hot);
            };
        }
        bool Bind(int i) {
            if(hot==i)return true;
            if(!RegisterHotKey(handle,100+i,mods[i]|0x4000,keys[i])) return false;
            if(hot>=0)UnregisterHotKey(handle,100+hot);
            hot=i; if(tray!=null)tray.Text="闪启  "+Shortcuts;return true;
        }
        void Toggle(){if(IsVisible && GetForegroundWindow()==handle)Conceal();else Wake();}
        IntPtr WndProc(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
            if(msg==0x312 && w.ToInt32()==100+hot) {
                Toggle();handled=true;
            }
            return IntPtr.Zero;
        }
        int wakeId;
        async void Wake() {
            int id=++wakeId;
            IntPtr previous=GetForegroundWindow();
            if(!IsVisible)Show();
            clock.Start();
            // The second Alt-up can still be closing another window's menu. WPF
            // can report IsActive even while that window owns keyboard input.
            for(int attempt=0;GetForegroundWindow()!=handle && attempt<4;attempt++){
                if(attempt>0)await System.Threading.Tasks.Task.Delay(15*attempt);
                if(id!=wakeId || exiting || !IsVisible)return;
                IntPtr current=GetForegroundWindow();
                if(current==handle)break;
                if(current!=IntPtr.Zero && current!=previous)return;
                SetForegroundWindow(handle);
            }
            if(GetForegroundWindow()!=handle)return;
            if(page==-1 && !overview && query!=null && query.Text=="" && pref.PreviewUrlParameters && !testing)
                PreviewParameters(GetClipboardSequenceNumber(),ReadParameterClipboard);
            if(jsonView!=null)jsonView.FocusEditor();
            else if(query!=null && query.IsVisible && !query.IsKeyboardFocused){
                Keyboard.Focus(query);query.SelectAll();
            }
        }
        void Conceal(){wakeId++;Hide();clock.Stop();if(hosts==null || !hosts.Dirty)Navigate(-1);}
        void Quit(){if(hosts!=null && !hosts.CanLeave())return;exiting=true;Close();}
        void SavePref(){try{Storage.Save("settings.json",pref);}catch{Toast("设置未能保存，请检查文件权限");}}
        void Toast(string s) {
            if(note==null)return;
            Canvas.SetTop(note,frame.Height==BarHeight?17:Math.Max(16,frame.Height-106));
            note.Child=Text(s,14,"White");note.Visibility=Visibility.Visible;
            note.Measure(new Size(700,80));Canvas.SetLeft(note,(748-note.DesiredSize.Width)/2);
            toastTimer.Stop();toastTimer.Start();
        }
        void Copy(string value,bool code=false) {
            if(string.IsNullOrEmpty(value))return;
            try {
                Clipboard.SetText(value);
                if(code) {
                    uint id=GetClipboardSequenceNumber();
                    var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
                    timer.Tick+=delegate{timer.Stop();try{if(GetClipboardSequenceNumber()==id) Clipboard.Clear();}catch{}};
                    timer.Start();
                }
                Toast(code?"验证码已复制，30 秒后清除":"已复制到剪贴板");
            } catch{Toast("剪贴板正忙，请重试");}
        }
        void HandleKey(object sender,KeyEventArgs e) {
            Key k=e.Key==Key.System?e.SystemKey:e.Key;
            if(Keyboard.Modifiers==ModifierKeys.Alt && k==Key.U){Navigate(ParamsPage);e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Alt && k==Key.H){Navigate(HttpPage,parameterPreview??(page==ParamsPage?query.Text:""));e.Handled=true;return;}
            if(page==HttpPage){
                if(http.HandleKey(k,Keyboard.Modifiers)){e.Handled=true;return;}
                if(Keyboard.Modifiers!=ModifierKeys.Alt)return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Alt && k==Key.M){Navigate(MarkdownPage);e.Handled=true;return;}
            if(page==MarkdownPage && markdown.HandleKey(k,Keyboard.Modifiers)){e.Handled=true;return;}
            if(parameterList!=null && k==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control){
                CopyAllParameters();e.Handled=true;return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Alt && k>=Key.D0 && k<=Key.D9){
                Navigate(k==Key.D0?HostsPage:k-Key.D1);e.Handled=true;return;
            }
            if(hosts!=null && hosts.KeyPress(k,Keyboard.Modifiers)){e.Handled=true;return;}
            if(jsonView!=null){
                if(jsonView.HandleKey(k,Keyboard.Modifiers))e.Handled=true;
                return;
            }
            if(k==Key.Escape) {
                if(parameterPreview!=null){parameterPreview=null;Redraw();query.Focus();}
                else if(back!=null) back();
                else if(page!=-1) Navigate(-1);
                else if(overview)ToggleOverview();
                else if(query.Text!="")query.Clear();else Conceal();
            } else if(page==-1 && !overview && parameterPreview==null && k==Key.Down && string.IsNullOrWhiteSpace(query.Text)) ToggleOverview();
            else if((k==Key.Down || k==Key.Up) && move!=null && !(e.OriginalSource is ComboBox)) move(k==Key.Down?1:-1);
            else if(k==Key.Enter && enter!=null && !(e.OriginalSource is Button) && !(e.OriginalSource is ComboBox) &&
                !(e.OriginalSource is TextBox && ((TextBox)e.OriginalSource).AcceptsReturn && Keyboard.Modifiers!=ModifierKeys.Control)) enter();
            else if(Keyboard.Modifiers==ModifierKeys.Control && k==Key.L && query.IsVisible){query.Focus();query.SelectAll();}
            else return;
            e.Handled=true;
        }
        void ToggleOverview() {
            parameterPreview=null;
            if(!string.IsNullOrWhiteSpace(query.Text))query.Clear();
            overview=!overview;choice=0;Redraw();query.Focus();
        }
        void SetPanelSize(int contentHeight) {
            bool compact=contentHeight==0;
            var show=compact?Visibility.Collapsed:Visibility.Visible;
            headLine.Visibility=body.Visibility=footer.Visibility=footLine.Visibility=show;
            body.Height=contentHeight;
            double bottom=BarHeight+1+contentHeight;
            Canvas.SetTop(footLine,bottom);
            Canvas.SetTop(footer,bottom+1);
            frame.Height=surface.Height=compact?BarHeight:bottom+1+footer.Height;
            Height=frame.Height+ShadowSpace;
        }
        void Navigate(int dest,string seed="") {
            if(hosts!=null && !hosts.CanLeave())return;
            bool fromParameters=page==ParamsPage || parameterPreview!=null;
            parameterPreview=null;parameterList=null;decodeParameters=true;
            if(dest==ParamsPage && seed=="" && !testing){
                string clipboard=ReadParameterClipboard();
                if(UrlParameters.Recognize(clipboard,false))seed=clipboard.Trim();
            }
            hosts=null;
            if(editorSurface!=null)LeaveEditor();
            CancelFiles();
            if(dest!=5)fileScope="";
            CancelTranslation();translationDelay=null;
            tick=enter=back=null;move=null;
            page=dest;choice=0;overview=false;frame.Children.Clear();
            if(dest==HttpPage){
                if(http==null)http=new HttpPanel(this);
                http.Show(seed,fromParameters);return;
            }
            if(dest==6){OpenJson(seed);return;}
            if(dest==MarkdownPage){
                if(markdown==null)markdown=new MarkdownPanel(this);
                markdown.Show();return;
            }
            var head=Add(frame,new Canvas{Width=748,Height=76,Background=Brushes.Transparent});
            head.MouseLeftButtonDown+=(o,e)=>{if(e.OriginalSource==head && e.LeftButton==MouseButtonState.Pressed) DragMove();};
            if(dest<0) {
                var logo=Click(Tile(SettingsPage,34),ToggleOverview,"Transparent",Snow,"显示或收起全部工具");
                logo.Width=logo.Height=44;
                Add(head,logo,15,16);
            }
            else {
                Add(head,Icon("back","返回首页  Esc",()=>{if(back!=null)back();else Navigate(-1);}),17,21);
                if(dest<names.Length)Add(head,Tile(dest,32),62,22);
                Add(head,Text(dest<names.Length?names[dest]:"设置",18,Ink,true),dest<names.Length?106:64,25);
            }
            int x=dest<0?66:220;
            var input=Add(head,new Grid{Width=627-x,Height=54},x,11);
            hint=Add(input,Text(dest<0?"搜索工具、应用或输入算式…":dest==0?"输入时间戳或日期时间":dest==1?"搜索账户":dest==2?"搜索应用或输入名称缩写":dest==3?"输入算式，如 (32 + 8) × 5":dest==5?"输入文件名、文件夹名或扩展名":"",dest<0?21:17,"#8994A8"));
            hint.Margin=new Thickness(3,0,0,0);
            query=Add(input,Input(dest<0?21:18)); query.Text=dest<4 || dest==5?seed:"";query.MaxLength=4096;
            if(dest==ParamsPage){
                hint.Text="粘贴链接或参数串，如 a=1&b=2";
                query.MaxLength=UrlParameters.MaxLength;query.Text=seed;
                DataObject.AddPastingHandler(query,PasteParameters);
            }else if(dest>=4 && dest!=5)input.Visibility=Visibility.Collapsed;
            if(dest<0)DataObject.AddPastingHandler(query,PasteHome);
            query.TextChanged+=delegate{
                if(page==-1 && query.Text.TrimStart().StartsWith("otpauth://",StringComparison.OrdinalIgnoreCase)){
                    string uri=query.Text.Trim();
                    Navigate(1);
                    if(!locked)AddAccount(uri);
                    return;
                }
                Redraw();
            };
            clear=Add(head,Icon("close","清空输入",()=>{query.Clear();query.Focus();},28),628,24);
            if(dest!=SettingsPage)Add(head,Icon("settings","设置",()=>Navigate(SettingsPage)),661,21);
            Add(head,Icon("close","隐藏到托盘",Conceal),701,21);
            headLine=Add(frame,new Border{Width=748,Height=1,Background=B(Line)},0,76);
            body=Add(frame,new Canvas{Width=748,Height=360},0,77);
            footer=Add(frame,new Canvas{Width=748,Height=50},0,438);
            footLine=Add(frame,new Border{Width=748,Height=1,Background=B(Line)},0,437);
            note=Add(frame,Box(10,"#F0222D48"),0,382);note.Padding=new Thickness(18,10,18,10);note.Visibility=Visibility.Collapsed;
            Redraw(seed);
            if(query.IsVisible){query.Focus();query.CaretIndex=dest==ParamsPage?0:query.Text.Length;}
        }
        void Foot(string action,bool arrows=false,string key="↵") {
            footer.Children.Clear();
            Add(footer,Tile(SettingsPage,23),23,13);
            Add(footer,Text("闪启",14,Ink,true),54,14);
            Add(footer,new Border{Width=1,Height=14,Background=B("#D9DFEA")},98,18);
            Add(footer,Text(Shortcuts,13,Muted),114,15);
            var strip=Add(footer,Stack(true),0,0);strip.Height=50;
            if(arrows){Add(strip,Keycap("↑"));Add(strip,Keycap("↓"),4);Add(strip,Text("选择",13,Muted),7);}
            if(action!=""){Add(strip,Keycap(key),18);Add(strip,Text(action,13,Muted),7);}
            Add(strip,Keycap("Esc"),18);Add(strip,Text("返回",13,Muted),7);
            strip.Measure(new Size(520,50)); Canvas.SetLeft(strip,725-strip.DesiredSize.Width);
        }
        void Redraw(string seed="") {
            CancelFiles();
            note.Visibility=Visibility.Collapsed;
            hint.Visibility=query.Text==""?Visibility.Visible:Visibility.Hidden;
            clear.Visibility=query.Text!="" && (page<4 || page==5 || page==ParamsPage)?Visibility.Visible:Visibility.Hidden;
            parameterList=null;
            tick=enter=null;move=null;body.Children.Clear();
            if(page==-1) {
                if(!string.IsNullOrWhiteSpace(query.Text)) {
                    parameterPreview=null;
                    overview=false;Search();
                } else if(parameterPreview!=null) {
                    ShowParameters(parameterPreview);
                } else if(overview) {
                    SetPanelSize(FullBody);Home();
                } else {
                    SetPanelSize(0);footer.Children.Clear();
                }
                return;
            }
            SetPanelSize(FullBody);
            switch(page) {
                case 0:Times();break;
                case 1:Accounts();break;
                case 2:Apps();break;
                case 3:Calc();break;
                case 4:Translate(seed);break;
                case 5:FileSearch(query.Text.Trim());break;
                case 7:CodecWorkbench(seed);break;
                case 8:Uuids(seed);break;
                case HostsPage:hosts=new HostsPanel(this);break;
                case ParamsPage:ShowParameters(query.Text);break;
                case SettingsPage:Settings();break;
            }
        }
        void Settings() {
            Foot("");
            Add(body,Text("全局唤起快捷键",17,Ink,true),30,24);
            for(int n=0;n<hotNames.Length;n++) {
                int i=n; var btn=Btn(hotNames[n],()=>{
                    if(!Bind(i)){Toast("此快捷键已被占用，请选择其他组合");return;}
                    pref.Shortcut=i;SavePref();Redraw();
                },new[]{117,155,81,172,126}[i],hot==i);
                Add(body,btn,new[]{30,157,322,413,595}[i],65);
            }
            var shortcut=Add(body,new CheckBox{Content="双击 Alt",FontSize=15,Foreground=B(Ink),
                IsChecked=doubleAlt.Enabled,VerticalContentAlignment=VerticalAlignment.Center},31,121);
            shortcut.Click+=delegate {
                if(shortcut.IsChecked==true) {
                    if(!doubleAlt.Start()){shortcut.IsChecked=false;Toast("暂时无法启用双击 Alt");return;}
                }else doubleAlt.Dispose();
                pref.DoubleAltEnabled=doubleAlt.Enabled;SavePref();Foot("");
                if(tray!=null)tray.Text="闪启  "+Shortcuts;
            };
            Add(body,Text("连续轻按两次 Alt 唤起或隐藏闪启，原组合键仍可使用。",14,Muted),152,122);
            Add(body,new Border{Width=688,Height=1,Background=B(Line)},30,165);
            Add(body,Text("数据与隐私",17,Ink,true),30,176);
            var preview=Add(body,new CheckBox{Content="唤起时自动展开剪贴板里的链接参数",FontSize=14,Foreground=B(Ink),
                IsChecked=pref.PreviewUrlParameters,VerticalContentAlignment=VerticalAlignment.Center},31,209);
            preview.Click+=delegate{pref.PreviewUrlParameters=preview.IsChecked==true;SavePref();};
            Add(body,Text("账户密钥由 Windows 当前用户加密保存。应用使用记录和设置仅存于本机。\n翻译页停顿 0.5 秒后会自动发送原文至所选服务。请勿输入密码、密钥或敏感内容。",14,Muted),30,241);
            Add(body,Btn("清空应用使用记录",()=>{pref.Recent.Clear();SavePref();Toast("已清空应用使用记录");},165),30,298);
            Add(body,Btn("退出闪启",Quit,105),613,298);
        }
    }
}
