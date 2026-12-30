using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FlashKit {
    partial class Shell {
        MarkdownPanel markdown;
        sealed class MarkdownPanel {
            readonly Shell owner;
            readonly Grid panel=new Grid{Background=Brushes.Transparent,AllowDrop=true};
            readonly Grid workspace=new Grid{Margin=new Thickness(20,0,20,0)};
            readonly Border left,right;
            readonly TextBlock fullText=Text("",14,Blue,true);
            readonly StackPanel modes=Stack(true);
            public readonly MarkdownPreview Preview=new MarkdownPreview();
            public int Mode {get;private set;}
            public bool Full {get;private set;}
            public readonly TextBox Editor=Input(15);
            public readonly Slider Spacing=new Slider{Minimum=0,Maximum=100,Width=164,
                TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,
                SmallChange=1,LargeChange=10,VerticalAlignment=VerticalAlignment.Center,
                ToolTip="调整页边距、行距、段落间距和表格行高。可用左右方向键微调。"};
            readonly StackPanel spacingBar=Stack(true);
            readonly DispatcherTimer saveSpacing=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
            readonly Button open,paste,clear,save,view,locate;
            readonly TextBlock filename,status,hint;
            string source,output;
            public string Output {get{return output;}}
            bool busy,active;

            public MarkdownPanel(Shell shell){
                owner=shell;
                foreach(int h in new[]{66,60,0,54})panel.RowDefinitions.Add(new RowDefinition{
                    Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
                var head=Add(panel,new Grid{Background=Brushes.Transparent,Margin=new Thickness(14,0,16,0)});
                head.MouseLeftButtonDown+=(o,e)=>{
                    if(e.OriginalSource!=head)return;
                    if(e.ClickCount==2)ToggleSize();
                    else if(!Full && !owner.testing)owner.DragMove();
                };
                var title=Add(head,Stack(true));title.HorizontalAlignment=HorizontalAlignment.Left;
                Add(title,Icon("back","返回首页",()=>owner.Navigate(-1)));
                Add(title,Tile(MarkdownPage,30),10);Add(title,Text("Markdown 转 PDF",18,Ink,true),10);
                var toggle=Add(head,Box(9,Snow,modes));toggle.Padding=new Thickness(3);
                toggle.HorizontalAlignment=HorizontalAlignment.Center;toggle.VerticalAlignment=VerticalAlignment.Center;
                var buttons=Add(head,Stack(true));buttons.HorizontalAlignment=HorizontalAlignment.Right;
                var full=Add(buttons,Click(fullText,ToggleSize,Snow,Mist,"切换全屏  F11"));
                full.Width=100;full.Height=36;
                Add(buttons,Icon("settings","设置",()=>owner.Navigate(SettingsPage)),8);
                Add(buttons,Icon("close","隐藏到托盘",owner.Conceal),4);
                Add(panel,new Border{Background=B(Line),Height=1,VerticalAlignment=VerticalAlignment.Bottom});
                var toolbar=Add(panel,new DockPanel{Margin=new Thickness(20,0,20,0)});Grid.SetRow(toolbar,1);
                open=Add(toolbar,Btn("打开文件",Choose,100));
                open.ToolTip="打开 Markdown 文件  Ctrl + O";
                paste=Add(toolbar,Btn("粘贴",Paste,72),10);
                save=Add(toolbar,Btn("导出 PDF",Save,110,true),10);DockPanel.SetDock(save,Dock.Right);
                clear=Add(toolbar,Btn("清空",()=>SetText("",""),72),10);DockPanel.SetDock(clear,Dock.Right);
                DockPanel.SetDock(Add(toolbar,spacingBar,12),Dock.Right);
                BuildSpacingBar();
                filename=Add(toolbar,Text("",14,Muted),16);
                Grid.SetRow(Add(panel,workspace),2);
                workspace.ColumnDefinitions.Add(new ColumnDefinition());workspace.ColumnDefinitions.Add(new ColumnDefinition());
                var edit=new Grid();
                edit.RowDefinitions.Add(new RowDefinition{Height=new GridLength(44)});edit.RowDefinitions.Add(new RowDefinition());
                Add(edit,Text("Markdown 源文",14,Ink,true),15);
                left=Add(workspace,Box(9,"White",edit));right=Add(workspace,Box(9,"White",Preview.Root));
                Grid.SetColumn(right,1);
                foreach(var card in new[]{left,right}){card.BorderThickness=new Thickness(1);card.BorderBrush=B("#DCE2EE");}
                Editor.AcceptsReturn=true;Editor.AcceptsTab=true;
                Editor.FontFamily=new FontFamily("Consolas, Microsoft YaHei");
                Editor.TextWrapping=TextWrapping.Wrap;
                Editor.VerticalContentAlignment=VerticalAlignment.Top;
                Editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                Editor.AllowDrop=true;
                var field=Add(edit,new Grid{Background=B("#F8F9FC")});Grid.SetRow(field,1);
                Add(field,Editor);Editor.Margin=new Thickness(14,12,6,12);
                TextBlock.SetLineHeight(Editor,23);
                hint=Add(field,Text("输入或粘贴 Markdown，也可以拖入 .md 文件",15,"#8492A9"),16,13);
                hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Top;hint.TextWrapping=TextWrapping.Wrap;
                var foot=Add(panel,new DockPanel{Margin=new Thickness(22,0,20,0)});Grid.SetRow(foot,3);
                var actions=Add(foot,Stack(true));DockPanel.SetDock(actions,Dock.Right);
                view=Add(actions,Btn("打开 PDF",()=>Reveal(false),98));
                locate=Add(actions,Btn("打开目录",()=>Reveal(true),98),10);
                Add(actions,Keycap("Ctrl + Enter"),18);Add(actions,Text("导出 PDF",13,Muted),7);
                Add(actions,Keycap("Esc"),16);Add(actions,Text("返回",13,Muted),7);
                status=Add(foot,Text("",13,Muted));
                Editor.TextChanged+=delegate{Reset();Schedule();};
                panel.PreviewDragOver+=(o,e)=>{
                    e.Effects=!busy && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
                    e.Handled=true;
                };
                panel.PreviewDrop+=(o,e)=>{
                    e.Handled=true;
                    if(busy)return;
                    var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                    if(paths!=null && paths.Length==1)Load(paths[0]);
                    else Message("请一次拖入一个 Markdown 文件",true);
                };
                Mode=1;Reset();
            }
            void BuildSpacingBar(){
                Add(spacingBar,Text("紧凑",13,Muted));
                Add(spacingBar,Spacing,8);
                Spacing.Template=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
  <Grid Height='28' Background='Transparent' Cursor='Hand'>
    <Grid.Resources>
      <ControlTemplate x:Key='bar' TargetType='RepeatButton'>
        <Border Background='Transparent'>
          <Border Height='4' Background='{TemplateBinding Background}' CornerRadius='2'/>
        </Border>
      </ControlTemplate>
    </Grid.Resources>
    <Track x:Name='PART_Track'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Template='{StaticResource bar}' Background='#375FE9' Focusable='False' Command='Slider.DecreaseLarge'/>
      </Track.DecreaseRepeatButton>
      <Track.Thumb>
        <Thumb Width='16'>
          <Thumb.Template>
            <ControlTemplate TargetType='Thumb'>
              <Grid Background='Transparent'><Ellipse Height='16' Fill='White' Stroke='#375FE9' StrokeThickness='3'/></Grid>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
      <Track.IncreaseRepeatButton>
        <RepeatButton Template='{StaticResource bar}' Background='#DCE3F3' Focusable='False' Command='Slider.IncreaseLarge'/>
      </Track.IncreaseRepeatButton>
    </Track>
  </Grid>
</ControlTemplate>");
                Add(spacingBar,Text("宽松",13,Muted),8);
                System.Windows.Automation.AutomationProperties.SetName(Spacing,"排版间距");
                Spacing.Value=owner.pref.MarkdownSpacing;
                var value=Text("",14,Blue,true);
                var presets=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
                var choose=Add(spacingBar,Click(value,()=>presets.IsOpen=true,Mist,"#DCE6FF","选择排版间距"),10);
                choose.Width=62;choose.Height=32;presets.PlacementTarget=choose;
                foreach(int level in new[]{0,MarkdownPdf.DefaultSpacing,50,MarkdownPdf.StandardSpacing,100}){
                    int target=level;
                    string label=level==0?"最紧凑":level==MarkdownPdf.DefaultSpacing?"紧凑（默认）":level==50?"适中":level==MarkdownPdf.StandardSpacing?"标准":"最宽松";
                    var item=new MenuItem{Header=level+"   "+label};
                    item.Click+=delegate{Spacing.Value=target;};
                    presets.Items.Add(item);
                }
                Action update=()=>value.Text=((int)Spacing.Value)+"  ▾";
                update();
                Spacing.ValueChanged+=delegate{
                    update();Reset();Schedule();
                    saveSpacing.Stop();saveSpacing.Start();
                };
                saveSpacing.Tick+=delegate{SaveSpacing();};
                owner.Closed+=delegate{SaveSpacing();};
            }
            void SaveSpacing(){
                saveSpacing.Stop();
                int level=(int)Spacing.Value;
                if(owner.pref.MarkdownSpacing==level)return;
                owner.pref.MarkdownSpacing=level;
                owner.SavePref();
            }
            public void Show(){
                owner.OpenEditor(panel,1280,900);
                active=true;fullText.Text="全屏  F11";
                SetMode(Mode);
                Schedule(true);
            }
            public void Hide(){
                SaveSpacing();
                active=Full=false;Preview.Schedule("",null);
            }
            void Schedule(bool reset=false){
                if(active && Mode!=0)Preview.Schedule(Editor.Text,source,reset,(int)Spacing.Value);
            }
            public void SetMode(int mode){
                bool wasHidden=Mode==0;
                Mode=mode;modes.Children.Clear();
                var names=new[]{"编辑","分栏","预览"};
                for(int i=0;i<names.Length;i++){
                    int index=i;
                    var btn=Add(modes,Btn(names[i],()=>SetMode(index),68,index==mode));
                    btn.Height=32;
                    if(i==2)btn.ToolTip="切换预览与分栏  Ctrl + P";
                    if(i!=mode)btn.Background=B(Snow);
                }
                left.Visibility=mode==2?Visibility.Collapsed:Visibility.Visible;
                right.Visibility=mode==0?Visibility.Collapsed:Visibility.Visible;
                left.Margin=new Thickness(0,0,mode==1?7:0,0);
                right.Margin=new Thickness(mode==1?7:0,0,0,0);
                workspace.ColumnDefinitions[0].Width=new GridLength(mode==2?0:mode==1?42:100,GridUnitType.Star);
                workspace.ColumnDefinitions[1].Width=new GridLength(mode==0?0:mode==1?58:100,GridUnitType.Star);
                if(mode==0)Preview.Schedule("",null);
                else if(wasHidden)Schedule(true);
                if(mode!=2)Editor.Focus();else Preview.Focus();
            }
            void ToggleSize(){
                owner.ToggleEditorSize(Full);Full=!Full;fullText.Text=Full?"退出全屏":"全屏  F11";
            }
            public bool HandleKey(Key key,ModifierKeys modifiers){
                if(key==Key.F11 || (key==Key.Escape && Full))ToggleSize();
                else if(modifiers==ModifierKeys.Control && key==Key.O)Choose();
                else if(modifiers==ModifierKeys.Control && key==Key.Enter)Save();
                else if(modifiers==ModifierKeys.Control && key==Key.P)SetMode(Mode==2?1:2);
                else return false;
                return true;
            }
            void Message(string text,bool error=false){
                status.Text=text;status.ToolTip=text;status.Foreground=B(error?"#BA3545":Muted);
            }
            void Reset(){
                output=null;
                view.Visibility=locate.Visibility=Visibility.Hidden;
                hint.Visibility=Editor.Text.Length==0?Visibility.Visible:Visibility.Hidden;
                filename.Text=string.IsNullOrEmpty(source)?"Markdown 文本":Path.GetFileName(source);
                filename.ToolTip=source;
                Message("A4  ·  本地排版  ·  "+Editor.Text.Length.ToString("N0")+" 字符");
            }
            void SetText(string text,string path){
                source=path;Editor.Text=text;Editor.CaretIndex=0;Editor.ScrollToHome();
                Reset();Schedule(true);if(Mode!=2)Editor.Focus();
            }
            void Paste(){
                try {
                    if(Clipboard.ContainsFileDropList()){
                        var paths=Clipboard.GetFileDropList();
                        if(paths.Count==1)Load(paths[0]);
                        else Message("请一次粘贴一个 Markdown 文件",true);
                        return;
                    }
                    string value=Clipboard.GetText();
                    if(value.Length==0){Message("剪贴板中没有文本",true);return;}
                    SetText(value,"");
                }catch(System.Runtime.InteropServices.COMException){Message("剪贴板正忙，请重试",true);}
            }
            public void Load(string path){
                try{SetText(MarkdownPdf.Read(path),path);}
                catch(Exception ex){Message(ex.Message,true);}
            }
            public void Choose(){
                if(busy)return;
                var dialog=new OpenFileDialog{Title="打开 Markdown 文件",Filter="Markdown 文件|*.md;*.markdown;*.mdown"};
                if(dialog.ShowDialog(owner)==true)Load(dialog.FileName);
            }
            public async void Save(){
                if(busy)return;
                if(string.IsNullOrWhiteSpace(Editor.Text)){Message("请先打开文件或输入 Markdown",true);Editor.Focus();return;}
                var dialog=new SaveFileDialog{Title="导出 PDF",Filter="PDF 文件|*.pdf",DefaultExt=".pdf",
                    OverwritePrompt=true,FileName=string.IsNullOrEmpty(source)?"Markdown.pdf":Path.ChangeExtension(Path.GetFileName(source),".pdf")};
                if(!string.IsNullOrEmpty(source))dialog.InitialDirectory=Path.GetDirectoryName(source);
                if(dialog.ShowDialog(owner)!=true)return;
                await ExportTo(dialog.FileName);
            }
            public async Task ExportTo(string destination){
                string text=Editor.Text,path=source;
                int spacing=(int)Spacing.Value;
                Reset();Message("正在本地排版并生成 PDF…");
                busy=Editor.IsReadOnly=true;
                spacingBar.IsEnabled=open.IsEnabled=paste.IsEnabled=clear.IsEnabled=save.IsEnabled=false;
                try {
                    await Task.Run(()=>MarkdownPdf.Export(text,path,destination,spacing));
                    output=destination;
                    Message("已导出  "+Path.GetFileName(output));
                    status.ToolTip=output;
                    view.Visibility=locate.Visibility=Visibility.Visible;
                } catch(Exception ex){Message("导出失败："+ex.Message,true);}
                finally{
                    busy=Editor.IsReadOnly=false;
                    spacingBar.IsEnabled=open.IsEnabled=paste.IsEnabled=clear.IsEnabled=save.IsEnabled=true;
                }
            }
            void Reveal(bool folder){
                try{
                    if(!File.Exists(output)){Message("找不到导出的 PDF，请重新导出",true);return;}
                    if(folder)Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+output+"\"");
                    else Process.Start(new ProcessStartInfo(output){UseShellExecute=true});
                }catch(Exception ex){Message(ex.Message,true);}
            }
        }
    }
}
