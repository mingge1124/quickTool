using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Rendering;

namespace FlashKit {
    sealed class JsonColors:DocumentColorizingTransformer {
        static readonly Regex Tokens=new Regex(@"""(?:\\.|[^""\\])*""(?<property>(?=\s*:))?|-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?|true|false|null",RegexOptions.CultureInvariant);
        readonly Brush property=Ui.B("#3058BE"),value=Ui.B("#007D66"),literal=Ui.B("#9140AF"),number=Ui.B("#B04F18");
        readonly Brush match=Ui.B("#FFE690"),active=Ui.B("#FFBA53");
        public string Query="";
        public int Current=-1;
        protected override void ColorizeLine(DocumentLine line) {
            if(line.Length==0)return;
            string text=CurrentContext.Document.GetText(line);
            if(text.Length<24000)foreach(Match token in Tokens.Matches(text)){
                char c=text[token.Index];
                var color=c=='"'?(token.Groups["property"].Success?property:value):char.IsLetter(c)?literal:number;
                ChangeLinePart(line.Offset+token.Index,line.Offset+token.Index+token.Length,e=>e.TextRunProperties.SetForegroundBrush(color));
            }
            if(Query=="")return;
            if(text.Length>=24000){
                if(Current>=line.Offset && Current+Query.Length<=line.EndOffset)
                    ChangeLinePart(Current,Current+Query.Length,e=>e.TextRunProperties.SetBackgroundBrush(active));
                return;
            }
            int offset=0;
            while((offset=text.IndexOf(Query,offset,StringComparison.OrdinalIgnoreCase))>=0) {
                int pos=line.Offset+offset;
                ChangeLinePart(pos,pos+Query.Length,e=>e.TextRunProperties.SetBackgroundBrush(pos==Current?active:match));
                offset+=Query.Length;
            }
        }
    }

    partial class Shell {
        sealed class JsonPanel : IDisposable {
            readonly Shell shell;
            public readonly Grid Root=new Grid();
            public readonly TextEditor Editor=new TextEditor();
            public readonly TextBox Find=Input(14),PathInput=Input(15);
            readonly DispatcherTimer pathTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
            bool updatingPath;
            public bool HasPath {get{return !string.IsNullOrWhiteSpace(PathInput.Text) && PathInput.Text.Trim()!="$" && PathInput.Text.Trim()!=".";}}
            public readonly FoldingManager Folds;
            readonly JsonColors colors=new JsonColors();
            readonly TextBlock count=Text("",12,Muted),stats=Text("",13,Muted);
            readonly TextBlock message=Text("",13,Muted),sizeText=Text("",14,Blue,true);
            readonly TextBlock blank=Text("粘贴 JSON，自动格式化",16,"#8391A7");
            readonly StackPanel toolbar=Stack(true);
            readonly StackPanel actionsRight=Stack(true);
            readonly Button jump;
            readonly DispatcherTimer validation=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
            readonly DispatcherTimer copied=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            readonly List<int> matches=new List<int>();
            int index=-1,indent=2,revision,error=-1;
            bool pendingView;
            bool setting,disposed;
            public bool Full;
            public string Original="";
            public int Mode {get;private set;} // 0 original, 1 formatted, 2 compact, 3 expand JSON strings
            int PathMode {get{return Mode==0?1:Mode;}}
            bool transformed;
            string feedback="";
            public JsonPanel(Shell owner) {
                shell=owner;
                foreach(int height in new[]{67,57,49,0,42})Root.RowDefinitions.Add(new RowDefinition{
                    Height=height==0?new GridLength(1,GridUnitType.Star):new GridLength(height)});
                var head=Add(Root,new Grid{Background=Brushes.Transparent,Margin=new Thickness(14,0,16,0)});
                head.MouseLeftButtonDown+=(o,e)=>{
                    if(e.OriginalSource!=head)return;
                    if(e.ClickCount==2)shell.ToggleJsonSize();
                    else if(!Full && !shell.testing)shell.DragMove();
                };
                var title=Add(head,Stack(true));title.HorizontalAlignment=HorizontalAlignment.Left;
                Add(title,Icon("back","返回搜索栏",()=>shell.Navigate(-1)));
                Add(title,Tile(6,30),10);Add(title,Text("JSON 格式化",18,Ink,true),10);
                var actions=Add(head,Stack(true));actions.HorizontalAlignment=HorizontalAlignment.Right;
                var search=new Grid{Width=332,Height=36};
                var searchIcon=Add(search,Glyph("search",Muted,17));searchIcon.HorizontalAlignment=HorizontalAlignment.Left;
                searchIcon.Margin=new Thickness(11,0,0,0);
                var watermark=Add(search,Text("搜索字段或值   Ctrl + F",13,"#8591A6"));
                watermark.Margin=new Thickness(36,0,0,0);watermark.IsHitTestVisible=false;
                Add(search,Find);Find.Margin=new Thickness(33,0,163,0);
                Find.TextChanged+=delegate{watermark.Visibility=Find.Text.Length==0?Visibility.Visible:Visibility.Hidden;Search(true);};
                var navigation=Add(search,Stack(true));navigation.HorizontalAlignment=HorizontalAlignment.Right;
                Add(navigation,count);count.Width=66;count.TextAlignment=TextAlignment.Right;
                Add(navigation,Arrow(-90,"上一个  Shift + F3",()=>Step(-1)),3);
                Add(navigation,Arrow(90,"下一个  F3",()=>Step(1)));
                Add(navigation,Icon("close","清除搜索",()=>{Find.Clear();FocusEditor();},28));
                var searchBox=Add(actions,Box(9,Snow,search));searchBox.Height=36;
                searchBox.VerticalAlignment=VerticalAlignment.Center;
                var full=Add(actions,Click(sizeText,shell.ToggleJsonSize,Snow,Mist,"切换全屏  F11"),12);
                full.Width=100;full.Height=36;SizeLabel();
                Add(actions,Icon("close","隐藏到托盘",shell.Conceal),8);
                var bar=Add(Root,new Grid{Margin=new Thickness(18,0,18,0)});Grid.SetRow(bar,1);
                Root.SizeChanged+=delegate{
                    search.Width=Math.Max(198,Math.Min(410,Root.ActualWidth-456));
                    double scale=Math.Min(1,Math.Max(.55,(Root.ActualWidth-36)/980));
                    bar.LayoutTransform=scale<1?new ScaleTransform(scale,scale):Transform.Identity;
                };
                Grid.SetRow(Add(Root,new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,Background=B(Line)}),1);
                Add(bar,toolbar);toolbar.HorizontalAlignment=HorizontalAlignment.Left;
                Add(bar,actionsRight);actionsRight.HorizontalAlignment=HorizontalAlignment.Right;
                var pathBar=Add(Root,new DockPanel{Margin=new Thickness(19,0,19,10)});
                Grid.SetRow(pathBar,2);
                var reset=Btn("返回根节点",()=>{ResetPath();View(1);},112);
                DockPanel.SetDock(reset,Dock.Right);reset.Margin=new Thickness(10,0,0,0);Add(pathBar,reset);
                var pathBox=new DockPanel();
                var label=Add(pathBox,Text("子级路径",14,Blue,true),13);
                var pathField=Add(pathBox,new Grid{Margin=new Thickness(12,0,10,0)});
                var example=Add(pathField,Text("body.message   或   data.items[0].name",14,"#8290A7"));
                example.Margin=new Thickness(4,0,0,0);example.IsHitTestVisible=false;
                Add(pathField,PathInput);PathInput.MaxLength=2048;
                PathInput.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
                PathInput.ToolTip="Ctrl + L 输入路径，数组从 0 开始";
                var pathBorder=Add(pathBar,Box(9,Snow,pathBox));
                pathBorder.BorderThickness=new Thickness(1);pathBorder.BorderBrush=B(Line);
                PathInput.GotKeyboardFocus+=delegate{pathBorder.BorderBrush=B(Blue);};
                PathInput.LostKeyboardFocus+=delegate{pathBorder.BorderBrush=B(Line);};
                PathInput.TextChanged+=delegate{
                    example.Visibility=PathInput.Text==""?Visibility.Visible:Visibility.Hidden;
                    if(updatingPath)return;
                    revision++;validation.Stop();pathTimer.Stop();pathTimer.Start();
                    SetMessage("正在定位子级…",-1);
                };
                pathTimer.Tick+=delegate{View(PathMode);};
                Editor.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
                Editor.FontSize=16;Editor.ShowLineNumbers=true;Editor.LineNumbersForeground=B("#8393AC");
                Editor.Foreground=B(Ink);Editor.Background=Brushes.Transparent;Editor.Padding=new Thickness(8,10,12,10);
                Editor.Options.ConvertTabsToSpaces=true;Editor.Options.IndentationSize=2;
                Editor.Options.EnableHyperlinks=false;Editor.Options.EnableEmailHyperlinks=false;
                Editor.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
                Editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                Editor.TextArea.TextView.LineTransformers.Add(colors);
                Folds=FoldingManager.Install(Editor.TextArea);
                Editor.TextChanged+=delegate{
                    if(setting || disposed)return;
                    revision++;pendingView=false;Original=Editor.Text;
                    validation.Stop();validation.Start();
                    SetMessage(Original==""?"等待输入":"正在校验…",-1);
                    blank.Visibility=Original==""?Visibility.Visible:Visibility.Hidden;
                    if(Find.Text!="")Search(false);
                    UpdateStats();
                };
                DataObject.AddPastingHandler(Editor.TextArea,OnPaste);
                var workspace=new Grid();
                Add(workspace,Editor);
                Add(workspace,blank);blank.IsHitTestVisible=false;blank.VerticalAlignment=VerticalAlignment.Top;
                blank.Margin=new Thickness(62,11,0,0);
                var well=Add(Root,Box(10,"#F7F9FD",workspace));Grid.SetRow(well,3);
                well.Margin=new Thickness(18,0,18,0);well.BorderBrush=B(Line);well.BorderThickness=new Thickness(1);
                var bottom=Add(Root,new DockPanel{Margin=new Thickness(23,0,24,0)});Grid.SetRow(bottom,4);
                DockPanel.SetDock(stats,Dock.Right);Add(bottom,stats);
                jump=Btn("定位错误",Jump,86);DockPanel.SetDock(jump,Dock.Right);jump.Height=28;jump.Margin=new Thickness(0,0,18,0);
                Add(bottom,jump);
                Add(bottom,message);
                validation.Tick+=delegate{validation.Stop();ValidateOriginal();};
                copied.Tick+=delegate{copied.Stop();message.Text=feedback;};
            }
            static Button Arrow(double rotation,string tip,Action run) {
                var glyph=Glyph("right",Muted,16);
                glyph.RenderTransform=new RotateTransform(rotation,8,8);
                var btn=Click(glyph,run,"Transparent",Mist,tip);btn.Width=32;btn.Height=32;return btn;
            }
            public void SizeLabel(){sizeText.Text=Full?"退出全屏":"全屏  F11";}
            public void FocusEditor(){Editor.TextArea.Focus();}
            void DrawToolbar(){
                toolbar.Children.Clear();
                string[] tabs={"原文","格式化","压缩","解析字符串"};
                for(int i=0;i<tabs.Length;i++){
                    int m=i;
                    Add(toolbar,Btn(tabs[m],()=>View(m),m==3?106:m==1?74:59,Mode==m),i==0?0:5);
                }
                actionsRight.Children.Clear();
                Add(actionsRight,Icon("trash","清空",()=>Load("")));
                if(HasPath || transformed)Add(actionsRight,Btn("复制原文",()=>CopyText(Original,"已复制原文"),90),6);
                Add(actionsRight,Btn(HasPath?"复制子级":transformed?"复制结果":"复制全文",CopyAll,96,true),7);
                Add(toolbar,new Border{Width=1,Height=20,Background=B("#CED6E4")},12);
                Add(toolbar,Btn(indent+" 空格",()=>{indent=indent==2?4:2;Editor.Options.IndentationSize=indent;View(Mode==3?3:1);},73),12);
                Add(toolbar,Btn("折叠子项",()=>Fold(true),86),6);
                Add(toolbar,Btn("全部展开",()=>Fold(false),86),6);
                Add(toolbar,Btn("自动换行",()=>{
                    Editor.WordWrap=!Editor.WordWrap;DrawToolbar();FocusEditor();
                },86,Editor.WordWrap),6);
            }
            void UpdateStats(){
                stats.Text=Editor.Document.LineCount.ToString("N0")+" 行    "+Editor.Document.TextLength.ToString("N0")+" 字符";
            }
            void SetMessage(string text,int at,bool failed=false){
                error=at;feedback=text;copied.Stop();
                message.Text=text;message.Foreground=B(failed?"#C3404A":Muted);
                jump.Visibility=at<0?Visibility.Collapsed:Visibility.Visible;
            }
            void Jump() {
                if(error<0)return;
                FocusEditor();Reveal(error,Math.Min(1,Editor.Document.TextLength-error));
            }
            void CopyAll(){
                if(pathTimer.IsEnabled){View(PathMode);}
                if(pendingView || (HasPath && Editor.Document.TextLength==0))return;
                CopyText(Editor.Text,HasPath?"已复制子级":transformed?"已复制结果":"已复制全文");
            }
            void CopyText(string text,string confirmation){
                if(text.Length==0){SetMessage("请先输入 JSON",-1);return;}
                try{Clipboard.SetText(text);message.Text=confirmation;}catch{message.Text="剪贴板正忙，请重试";}
                copied.Stop();copied.Start();
            }
            void OnPaste(object sender,DataObjectPastingEventArgs e) {
                if(Mode==0 && Editor.SelectionLength!=Editor.Document.TextLength)return;
                if(!e.DataObject.GetDataPresent(DataFormats.UnicodeText))return;
                var data=e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if(data==null)return;
                e.CancelCommand();Load(data);
            }
            void ResetPath(){
                pathTimer.Stop();updatingPath=true;PathInput.Clear();updatingPath=false;
            }
            public async void LoadLatest(Func<Func<bool>,Task<string>> get) {
                int id=revision;
                Func<bool> active=()=>!disposed && id==revision && Original.Length==0;
                string text=await get(active);
                if(active() && text!=null)Load(text);
            }
            public void Load(string raw) {
                ResetPath();
                Original=raw;
                Find.Clear();View(string.IsNullOrWhiteSpace(raw)?0:1);
            }
            async void ValidateOriginal() {
                int id=revision;string raw=Original;
                if(raw=="")return;
                try {
                    await Task.Run(()=>JsonLayout.Format(JsonPayload.Prepare(raw),0));
                    if(id==revision)SetMessage("校验通过    ·    点击「格式化」查看结构",-1);
                }catch(FormatException ex){if(id==revision)ShowIssue(ex);}
            }
            void ShowIssue(FormatException ex){
                var issue=ex as JsonSyntaxError;
                SetMessage(ex.Message,issue==null?-1:issue.Offset,true);
            }
            public async void View(int mode,bool collapse=false) {
                bool keepFocus=PathInput.IsKeyboardFocusWithin;
                pendingView=false;
                pathTimer.Stop();validation.Stop();
                if(mode==0)ResetPath();
                int id=++revision;
                string raw=Original;
                if(string.IsNullOrWhiteSpace(raw))mode=0;
                int spaces=mode==1 || mode==3?indent:0;
                string path=PathInput.Text;
                bool child=HasPath,converted=false;
                Func<string> source=()=>{
                    string value=child?JsonLayout.Extract(raw,path):JsonPayload.Prepare(raw);
                    converted=mode==3 || value!=raw;
                    if(mode==3)return JsonLayout.Expand(value);
                    return converted && !child?JsonPayload.Readable(value):value;
                };
                var groups=new List<JsonGroup>();
                string display=raw;
                FormatException failure=null;
                if(mode!=0) {
                    try {
                        if(raw.Length>24000){
                            pendingView=true;
                            SetMessage("正在格式化…",-1);
                            display=await Task.Run(()=>JsonLayout.Format(source(),spaces,groups));
                            if(id!=revision)return;
                        }else display=JsonLayout.Format(source(),spaces,groups);
                    }catch(JsonPathError ex){
                        if(id!=revision)return;
                        display="";failure=ex;groups.Clear();
                    }catch(FormatException ex){
                        if(id!=revision)return;
                        mode=0;failure=ex;groups.Clear();
                    }
                }
                pendingView=false;setting=true;
                try {
                    Mode=mode;transformed=mode!=0 && converted;Folds.Clear();
                    Editor.IsReadOnly=mode!=0;
                    Editor.Text=display;
                    Editor.CaretOffset=0;Editor.ScrollToHome();
                    if(mode==1 || mode==3){
                        Folds.UpdateFoldings(groups.Select(g=>new NewFolding(g.Start,g.End){
                            Name=g.Object?"{ "+g.Count+" 个字段 }":"[ "+g.Count+" 项 ]",
                            DefaultClosed=collapse && g.Depth>0
                        }),-1);
                    }
                    blank.Visibility=raw==""?Visibility.Visible:Visibility.Hidden;
                    DrawToolbar();UpdateStats();
                    if(failure!=null)ShowIssue(failure);
                    else if(mode==0){
                        SetMessage(raw==""?"粘贴后自动格式化    ·    数据仅在本机处理":"原文可编辑    ·    Ctrl + Shift + F 格式化",-1);
                        if(raw!="")validation.Start();
                    }else if(child)SetMessage("当前仅显示所选子级    ·    返回根节点可查看全文",-1);
                    else if(mode==3)SetMessage("已展开有效的 JSON 字符串    ·    复制结果将使用展开后的结构",-1);
                    else if(transformed)SetMessage("已解析转义内容    ·    点击「原文」查看原始输入",-1);
                    else SetMessage(mode==1?"校验通过    ·    子级路径可直接读取 JSON 字符串中的字段":"已压缩为一行",-1);
                    Search(true);if(!keepFocus)FocusEditor();
                }finally{setting=false;}
            }
            public void Fold(bool close) {
                if(Mode!=1 && Mode!=3){View(1,close);return;}
                Editor.Select(0,0);Editor.CaretOffset=0;
                foreach(var group in Folds.AllFoldings)group.IsFolded=close && group.StartOffset!=0;
                if(close)Editor.ScrollToHome();
                FocusEditor();
            }
            void Search(bool select) {
                matches.Clear();index=-1;
                string term=Find.Text;
                colors.Query=term;colors.Current=-1;
                if(term!=""){
                    string text=Editor.Text;
                    int pos=0;
                    while((pos=text.IndexOf(term,pos,StringComparison.OrdinalIgnoreCase))>=0) {
                        matches.Add(pos);pos+=term.Length;
                    }
                }
                if(matches.Count>0 && select)Step(1);
                else {
                    count.Text=term==""?"":matches.Count==0?"无匹配":matches.Count.ToString();
                    if(select && Editor.SelectionLength!=0)Editor.Select(Editor.SelectionStart,0);
                    Editor.TextArea.TextView.Redraw();
                }
            }
            public void Step(int d){
                if(matches.Count==0){Find.Focus();return;}
                index=index<0 && d<0?matches.Count-1:(index+d+matches.Count)%matches.Count;
                count.Text=(index+1)+"/"+matches.Count;
                colors.Current=matches[index];
                Reveal(colors.Current,Find.Text.Length);
                Editor.TextArea.TextView.Redraw();
            }
            void Reveal(int offset,int length){
                foreach(var section in Folds.GetFoldingsContaining(offset).ToList())section.IsFolded=false;
                var location=Editor.Document.GetLocation(offset);
                Editor.Select(offset,length);
                Editor.ScrollTo(location.Line,location.Column);
            }
            public bool HandleKey(Key key,ModifierKeys mods) {
                if(key==Key.Escape) {
                    if(Find.IsKeyboardFocusWithin || Find.Text!=""){Find.Clear();FocusEditor();}
                    else if(PathInput.IsKeyboardFocusWithin || PathInput.Text!=""){ResetPath();View(1);FocusEditor();}
                    else if(Full)shell.ToggleJsonSize();
                    else shell.Navigate(-1);
                }else if(key==Key.L && mods==ModifierKeys.Control){PathInput.Focus();PathInput.SelectAll();}
                else if(key==Key.Enter && PathInput.IsKeyboardFocusWithin && mods==ModifierKeys.None)View(PathMode);
                else if(key==Key.F11)shell.ToggleJsonSize();
                else if(key==Key.F && mods==ModifierKeys.Control){
                    string text=Editor.SelectedText;
                    if(text.Length>0 && text.Length<200 && text.IndexOfAny(new[]{'\r','\n'})<0)Find.Text=text;
                    Find.Focus();Find.SelectAll();
                }else if(key==Key.F3 || (key==Key.Enter && Find.IsKeyboardFocusWithin && !mods.HasFlag(ModifierKeys.Control)))Step(mods.HasFlag(ModifierKeys.Shift)?-1:1);
                else if(key==Key.F && mods==(ModifierKeys.Control|ModifierKeys.Shift))View(1);
                else if(key==Key.Enter && mods==ModifierKeys.Control)CopyAll();
                else if(key==Key.V && mods==ModifierKeys.Control && Mode!=0 && !PathInput.IsKeyboardFocusWithin && !Find.IsKeyboardFocusWithin) {
                    try{if(Clipboard.ContainsText())Load(Clipboard.GetText());}catch{SetMessage("剪贴板正忙，请重试",-1);}
                }else return false;
                return true;
            }
            public void Dispose(){
                disposed=true;revision++;
                validation.Stop();pathTimer.Stop();copied.Stop();
                FoldingManager.Uninstall(Folds);
            }
        }
    }
}
