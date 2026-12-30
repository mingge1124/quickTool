using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;

namespace FlashKit {
    partial class Shell {
        HttpPanel http;
        sealed partial class HttpPanel {
            readonly Shell owner;
            readonly Grid root=new Grid{Background=Brushes.Transparent};
            readonly Grid request=new Grid(),response=new Grid(),body=new Grid();
            readonly StackPanel tabs=Stack(true),types=Stack(true),views=Stack(true);
            readonly ComboBox method=SelectBox(116);
            public readonly ComboBox History=SelectBox(218);
            readonly List<HttpDraft> recent=new List<HttpDraft>();
            public readonly TextBox Address=Input(16);
            public readonly FieldTable Query=new FieldTable(FieldKind.Query),Headers=new FieldTable(FieldKind.Header),
                Route=new FieldTable(FieldKind.Route);
            public readonly TextEditor Payload=Editor(false),Result=Editor(true);
            readonly TextBlock fullLabel=Text("全屏  F11",14,Blue,true),status=Text("",14,Muted);
            readonly TextBlock metrics=Text("",14,Muted,true),sendLabel=Text("发送",15,"White",true);
            readonly TextBlock placeholder=Text("输入完整的 http:// 或 https:// 地址",16,"#8895AC");
            readonly TextBlock blank=Text("发送请求后，在这里查看响应",16,Muted);
            readonly TextBlock tip=Text("",13,Muted);
            readonly Button send,copy,format,create,import;
            CancellationTokenSource pending;
            int tab,kind,view;
            bool syncing,active,hasRoute;
            public bool Full {get;private set;}
            public bool FromParameters;
            public HttpResult Last {get;private set;}
            public bool Busy {get{return pending!=null;}}
            public int HistoryCount {get{return recent.Count;}}
            static ComboBox SelectBox(double width){
                var box=new ComboBox{Width=width,Height=38,Foreground=B(Blue),FontSize=14,FontWeight=FontWeights.SemiBold,Cursor=Cursors.Hand};
                box.Template=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
 <Grid>
  <ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
   <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
    <Border Background='#EAF0FF' CornerRadius='8'><Path Margin='0,0,13,0' HorizontalAlignment='Right' VerticalAlignment='Center' Stroke='#375FE9' StrokeThickness='1.5' Data='M0 0L5 5L10 0'/></Border>
   </ControlTemplate></ToggleButton.Template>
  </ToggleButton>
  <TextBlock Margin='14,0,30,0' IsHitTestVisible='False' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' Text='{TemplateBinding Text}'/>
  <Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Bottom' VerticalOffset='4' IsOpen='{TemplateBinding IsDropDownOpen}' Focusable='False'>
   <Border CornerRadius='9' Background='White' BorderBrush='#D6DFEF' BorderThickness='1' Padding='5' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}' MaxWidth='510'>
    <ScrollViewer MaxHeight='340'><ItemsPresenter/></ScrollViewer>
   </Border>
  </Popup>
 </Grid>
</ControlTemplate>");
                box.ItemContainerStyle=(Style)XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ComboBoxItem'>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
  <Border Name='row' Padding='10,8' CornerRadius='6' Background='Transparent'>
   <TextBlock Text='{Binding Content,RelativeSource={RelativeSource TemplatedParent}}' TextTrimming='CharacterEllipsis'/>
  </Border>
  <ControlTemplate.Triggers>
   <Trigger Property='IsSelected' Value='True'><Setter TargetName='row' Property='Background' Value='#EAF0FF'/></Trigger>
   <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='row' Property='Background' Value='#DEE8FF'/></Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate></Setter.Value></Setter>
</Style>");
                return box;
            }
            static TextEditor Editor(bool readOnly){
                var editor=new TextEditor{IsReadOnly=readOnly,ShowLineNumbers=true,WordWrap=true,
                    FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=15,LineNumbersForeground=B("#8D9AB2"),
                    Background=B("#FAFBFE"),Foreground=B(Ink),Padding=new Thickness(9,13,10,12),
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                editor.Options.EnableHyperlinks=false;editor.Options.EnableEmailHyperlinks=false;
                foreach(FrameworkElement margin in editor.TextArea.LeftMargins)margin.Margin=new Thickness(0,0,9,0);
                editor.TextArea.TextView.LineTransformers.Add(new JsonColors());
                return editor;
            }
            static void Rows(Grid grid,params int[] sizes){
                foreach(int h in sizes)grid.RowDefinitions.Add(new RowDefinition{Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
            }
            static void Tabs(StackPanel panel,string[] names,int selected,Action<int> select){
                panel.Children.Clear();
                for(int i=0;i<names.Length;i++){
                    int n=i;
                    var b=Add(panel,Click(Text(names[i],14,n==selected?Blue:Muted,true),()=>select(n),n==selected?Mist:"Transparent",Mist),3);
                    double padding=names.Length==4?8:12;
                    b.Padding=new Thickness(padding,0,padding,0);b.Height=34;
                    System.Windows.Automation.AutomationProperties.SetName(b,names[i]);
                }
            }
            static Border Card(Grid content){
                var box=Box(11,"White",content);
                box.BorderBrush=B("#DCE3EE");box.BorderThickness=new Thickness(1);
                return box;
            }
            public HttpPanel(Shell shell){
                owner=shell;
                Rows(root,66,74,0,50);
                var top=Add(root,new DockPanel{Margin=new Thickness(14,0,16,0),Background=Brushes.Transparent});
                top.MouseLeftButtonDown+=(o,e)=>{
                    if(e.OriginalSource!=top)return;
                    if(e.ClickCount==2)ToggleSize();else if(!Full && !owner.testing)owner.DragMove();
                };
                Add(top,Icon("back","返回",Back));
                Add(top,Tile(ParamsPage,30),10);Add(top,Text("HTTP 请求调试",18,Ink,true),10);
                var actions=Add(top,Stack(true));actions.HorizontalAlignment=HorizontalAlignment.Right;
                create=Add(actions,Btn("新建请求",()=>Load(new HttpDraft()),92));
                import=Add(actions,Btn("导入 cURL",Import,104),8);
                Add(actions,History,10);
                History.Items.Add("请求历史");History.SelectedIndex=0;
                History.SelectionChanged+=delegate{
                    int i=History.SelectedIndex-1;
                    if(i>=0 && i<recent.Count){History.SelectedIndex=0;Load(recent[i].Copy());}
                };
                Add(actions,Icon("trash","清空本次会话的请求历史",ClearHistory),4);
                var fullscreen=Add(actions,Click(fullLabel,ToggleSize,Snow,Mist,"切换全屏  F11"),10);
                fullscreen.Width=100;fullscreen.Height=36;
                Add(actions,Icon("close","隐藏到托盘",owner.Conceal),8);
                Add(root,new Border{Height=1,VerticalAlignment=VerticalAlignment.Bottom,Background=B(Line)});
                var line=Add(root,new DockPanel{Margin=new Thickness(20,0,20,0)});Grid.SetRow(line,1);
                method.ItemsSource=HttpDraft.Methods;method.SelectedIndex=0;method.Height=44;Add(line,method);
                send=Add(line,Click(sendLabel,SendOrCancel,Blue,"#244AD4"),10);
                send.Height=44;send.Width=115;DockPanel.SetDock(send,Dock.Right);
                System.Windows.Automation.AutomationProperties.SetName(send,"发送或取消请求");
                var input=new Grid();
                Add(input,placeholder);placeholder.IsHitTestVisible=false;
                Add(input,Address);
                Address.MaxLength=UrlParameters.MaxLength;
                var urlBox=Add(line,Box(9,Snow,input),10);urlBox.Height=44;urlBox.Padding=new Thickness(12,0,12,0);
                urlBox.BorderBrush=B("#D7E1F0");urlBox.BorderThickness=new Thickness(1);
                Address.GotKeyboardFocus+=delegate{urlBox.BorderBrush=B("#94ABFF");};
                Address.LostKeyboardFocus+=delegate{urlBox.BorderBrush=B("#D7E1F0");};
                Address.TextChanged+=delegate{ReadQuery();};
                DataObject.AddPastingHandler(Address,PasteUrl);
                Query.Changed=()=>WriteQuery(false);
                Route.Changed=()=>WriteQuery(true);
                Query.Transfer=MoveToForm;
                Route.Transfer=MoveToQuery;
                var work=Add(root,new Grid{Margin=new Thickness(20,0,20,0)});Grid.SetRow(work,2);
                work.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=370});
                work.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
                work.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=380});
                Add(work,Card(request));Grid.SetColumn(Add(work,Card(response)),2);
                var divider=Add(work,new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,Background=Brushes.Transparent,
                    ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,Cursor=Cursors.SizeWE});
                divider.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='GridSplitter'><Grid Background='Transparent'><Border Background='#C6D0E2' Width='4' Height='48' CornerRadius='2'/></Grid></ControlTemplate>");
                Grid.SetColumn(divider,1);
                Rows(request,54,0);
                var requestTop=Add(request,new DockPanel{Margin=new Thickness(12,0,12,0)});
                Add(requestTop,Text("请求",16,Ink,true));
                Add(requestTop,tabs,12);
                foreach(var pane in new[]{Query.Root,Headers.Root,body,Route.Root})Grid.SetRow(Add(request,pane),1);
                Rows(body,48,34,0);
                var bodyBar=Add(body,new DockPanel{Margin=new Thickness(10,0,12,0)});
                format=Add(bodyBar,Btn("格式化",FormatBody,78));format.Height=32;DockPanel.SetDock(format,Dock.Right);
                Add(bodyBar,types);
                Grid.SetRow(Add(body,tip,16),1);
                Grid.SetRow(Add(body,Payload),2);
                Rows(response,54,42,0);
                var responseTop=Add(response,new DockPanel{Margin=new Thickness(12,0,12,0)});
                Add(responseTop,Text("响应",16,Ink,true));
                copy=Add(responseTop,Btn("复制",CopyResult,64));copy.Height=32;DockPanel.SetDock(copy,Dock.Right);
                Add(responseTop,views,10);
                Grid.SetRow(Add(response,Box(0,Snow,metrics)),1);metrics.Margin=new Thickness(15,0,8,0);
                Grid.SetRow(Add(response,Result),2);
                Grid.SetRow(Add(response,blank),2);blank.HorizontalAlignment=HorizontalAlignment.Center;
                var foot=Add(root,new DockPanel{Margin=new Thickness(22,0,20,0)});Grid.SetRow(foot,3);
                var keys=Add(foot,Stack(true));DockPanel.SetDock(keys,Dock.Right);
                Add(keys,Keycap("Ctrl + Enter"));Add(keys,Text("发送",13,Muted),7);Add(keys,Keycap("Esc"),16);Add(keys,Text("返回",13,Muted),7);
                Add(foot,status);
                owner.Closed+=delegate{Cancel();};
                Load(new HttpDraft());
            }
            void Tab(int index){
                tab=index;
                Tabs(tabs,hasRoute?new[]{"查询参数","请求头","请求体","路由参数"}:new[]{"查询参数","请求头","请求体"},tab,Tab);
                Query.Root.Visibility=tab==0?Visibility.Visible:Visibility.Collapsed;
                Route.Root.Visibility=tab==3?Visibility.Visible:Visibility.Collapsed;
                Headers.Root.Visibility=tab==1?Visibility.Visible:Visibility.Collapsed;
                body.Visibility=tab==2?Visibility.Visible:Visibility.Collapsed;
            }
            public void BodyType(int index){
                kind=index;
                Tabs(types,new[]{"无","JSON","表单","文本"},kind,BodyType);
                tip.Text=new[]{"当前不发送请求体","application/json  ·  UTF-8","application/x-www-form-urlencoded  ·  输入 key=value&key2=value2","text/plain  ·  UTF-8"}[kind];
                format.Visibility=kind==1?Visibility.Visible:Visibility.Collapsed;
                Payload.Visibility=kind==0?Visibility.Collapsed:Visibility.Visible;
            }
            public void ShowResponse(int index){
                view=index;
                Tabs(views,new[]{"正文","原始","响应头"},view,ShowResponse);
                string raw=Last==null?"":view==2?Last.Headers:view==1?Last.Raw:Last.Formatted??Last.Raw;
                Result.Text=raw;Result.ScrollToHome();copy.IsEnabled=raw!="";
                blank.Text=Last==null?(Busy?"正在等待响应…":"发送请求后，在这里查看响应"):"响应为空";
                blank.Visibility=raw==""?Visibility.Visible:Visibility.Collapsed;
                Result.Visibility=raw==""?Visibility.Collapsed:Visibility.Visible;
            }
            void Message(string text,bool error=false){
                status.Text=text;status.ToolTip=text;status.Foreground=B(error?"#C0394D":Muted);
            }
            void FormatBody(){
                try{Payload.Text=JsonLayout.Format(Payload.Text,2);Message("请求体已格式化");}
                catch(FormatException ex){Message(ex.Message,true);}
            }
            void CopyResult(){
                try{Clipboard.SetText(Result.Text);Message("已复制当前响应内容");}
                catch(System.Runtime.InteropServices.COMException){Message("剪贴板正忙，请重试",true);}
            }
        }
    }
}
