using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace FlashKit {
    partial class Shell {
        string parameterPreview;
        uint? lastPreview;
        bool decodeParameters=true;
        ListBox parameterList;
        static bool ParameterCommand(string term){
            return new[]{"params","query","querystring","url参数","链接参数","参数解析","参数","url解析","链接解析"}.Contains(term.ToLowerInvariant());
        }
        static string ReadParameterClipboard(){
            try{return Clipboard.GetText();}
            catch(System.Runtime.InteropServices.COMException){return "";}
        }
        void PreviewParameters(uint sequence,Func<string> read){
            if(sequence==lastPreview || page!=-1 || overview || query.Text!="")return;
            string text=read();
            if(!UrlParameters.Recognize(text,true))return;
            lastPreview=sequence;
            parameterPreview=text.Trim();
            decodeParameters=true;
            Redraw();
        }
        void PasteParameters(object sender,DataObjectPastingEventArgs e){
            var text=e.DataObject.GetData(DataFormats.UnicodeText) as string;
            if(text==null || !UrlParameters.Recognize(text,false))return;
            e.CancelCommand();
            query.Text=text.Trim();query.CaretIndex=0;query.ScrollToHome();
        }
        readonly Lazy<DataTemplate> parameterTemplate=new Lazy<DataTemplate>(()=>(DataTemplate)XamlReader.Parse(@"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
 <Border BorderBrush='#E5EBF4' BorderThickness='0,0,0,1' MinHeight='34' Padding='0,4'>
  <Grid Width='684'>
   <Grid.ColumnDefinitions><ColumnDefinition Width='217'/><ColumnDefinition Width='425'/><ColumnDefinition Width='42'/></Grid.ColumnDefinitions>
   <Grid.Resources>
    <Style TargetType='Button'>
     <Setter Property='Cursor' Value='Hand'/>
     <Setter Property='Template'>
      <Setter.Value>
       <ControlTemplate TargetType='Button'>
        <Border Name='bg' Background='Transparent' CornerRadius='5'>
         <ContentPresenter VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
         <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bg' Property='Background' Value='#DDEAFF'/></Trigger>
        </ControlTemplate.Triggers>
       </ControlTemplate>
      </Setter.Value>
     </Setter>
    </Style>
   </Grid.Resources>
   <Button Tag='key' ToolTip='复制参数名' AutomationProperties.Name='复制参数名'>
    <TextBlock Text='{Binding KeyLabel}' Foreground='#007864' FontFamily='Consolas, Microsoft YaHei UI' FontSize='14'
               TextWrapping='Wrap' Margin='14,2,10,2'/>
   </Button>
   <TextBox Grid.Column='1' Text='{Binding ValueLabel,Mode=OneWay}' TextWrapping='Wrap' IsReadOnly='True' FontSize='14'
            FontFamily='Consolas, Microsoft YaHei UI' Foreground='#243551' VerticalContentAlignment='Center'
            Background='Transparent' BorderThickness='0' Padding='6,0' MaxHeight='158' VerticalScrollBarVisibility='Auto'/>
   <Button Grid.Column='2' Tag='value' ToolTip='复制参数值' AutomationProperties.Name='复制参数值'>
    <Path HorizontalAlignment='Center' Stroke='#5F7296' StrokeThickness='1.5' StrokeLineJoin='Round'
          Data='M7 7H17V18H7Z M4 14H3V3H13V4'/>
   </Button>
  </Grid>
 </Border>
</DataTemplate>"));
        void CopyParameter(string text){
            if(string.IsNullOrEmpty(text)){Toast("此项为空");return;}
            Copy(text);
        }
        void CopyAllParameters(){
            if(parameterList!=null)Copy(UrlParameters.Format(parameterList.Items.Cast<UrlParameter>()));
        }
        void ShowParameters(string source){
            bool inline=parameterPreview!=null;
            Foot("");
            if(source.Length>UrlParameters.MaxLength){
                SetPanelSize(104);Add(body,Text("输入过长，请分段处理",15,Muted),24,36);return;
            }
            System.Collections.Generic.List<UrlParameter> items;
            try{items=UrlParameters.Parse(source,decodeParameters);}
            catch(FormatException ex){SetPanelSize(104);Add(body,Text(ex.Message,15,Muted),24,36);return;}
            if(items.Count==0){
                SetPanelSize(206);
                Add(body,Tile(ParamsPage,42),353,28);
                var prompt=Add(body,Text(source==""?"粘贴链接或参数串":"链接里没有查询参数",17,Ink,true),0,85);
                prompt.Width=748;prompt.TextAlignment=TextAlignment.Center;
                var example=Add(body,Text("例如  https://example.com/?page=1&lang=zh   或   page=1&lang=zh",14,Muted),0,126);
                example.Width=748;example.TextAlignment=TextAlignment.Center;
                Add(body,Btn("HTTP 调试",()=>Navigate(HttpPage,source),126,true),311,157);
                return;
            }
            int height=Math.Max(140,Math.Min(280,items.Count*35+items.Count(x=>x.Value.Length>47 || x.Key.Length>22)*23));
            SetPanelSize(height+100);
            Foot("复制值",true);
            Add(body,Text(inline?"剪贴板参数":"查询参数",16,Ink,true),23,18);
            Add(body,Text(items.Count+" 项",14,Blue,true),inline?116:100,20);
            if(items.Any(x=>x.DecodeFailed))Add(body,Text("无效转义保留原值",12,"#A65C11"),176,21);
            else Add(body,Text("点击参数名可复制",12,Muted),176,21);
            int left=inline?302:344;
            Action<bool> change=decode=>{
                int old=parameterList.SelectedIndex;
                decodeParameters=decode;Redraw();
                if(parameterList==null)return;
                parameterList.SelectedIndex=old;
                parameterList.ScrollIntoView(parameterList.SelectedItem);
                query.Focus();
            };
            Add(body,Btn("解码值",()=>change(true),74,decodeParameters),left,10).Height=34;
            Add(body,Btn("原始值",()=>change(false),74,!decodeParameters),left+80,10).Height=34;
            var copyAll=Add(body,Btn("复制全部",CopyAllParameters,92),left+162,10);
            copyAll.Height=34;copyAll.ToolTip="按行复制所有参数    Ctrl + Enter";
            var debug=Add(body,Btn("HTTP 调试",()=>Navigate(HttpPage,source),106,true),left+270,10);
            debug.Height=34;debug.ToolTip="带入当前参数，不会自动发送    Alt + H";
            if(inline)Add(body,Icon("close","收起参数",()=>{parameterPreview=null;Redraw();query.Focus();}),692,10);
            var table=new Grid{Width=706,Height=height+32};
            var header=Add(table,new Canvas{Height=31,Background=B(Snow),VerticalAlignment=VerticalAlignment.Top});
            Add(header,Text("参数名",13,Muted,true),15,6);
            Add(header,Text("参数值",13,Muted,true),225,6);
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(0)));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
            style.Setters.Add(new Setter(UIElement.FocusableProperty,false));
            var list=parameterList=Add(table,new ListBox{Margin=new Thickness(0,31,0,0),Background=Brushes.White,
                BorderThickness=new Thickness(0),ItemTemplate=parameterTemplate.Value,ItemContainerStyle=style,
                ItemsSource=items,SelectedIndex=0});
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetIsVirtualizing(list,true);
            VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
            var frameBox=Add(body,Box(8,"White",table),20,54);
            frameBox.BorderThickness=new Thickness(1);frameBox.BorderBrush=B(Line);
            list.GotKeyboardFocus+=(sender,e)=>{
                var focused=e.OriginalSource as FrameworkElement;
                if(focused!=null && focused.DataContext is UrlParameter)list.SelectedItem=focused.DataContext;
            };
            list.AddHandler(Button.ClickEvent,new RoutedEventHandler((sender,e)=>{
                var button=e.OriginalSource as Button;
                var row=button==null?null:button.DataContext as UrlParameter;
                if(row==null)return;
                list.SelectedItem=row;
                CopyParameter((string)button.Tag=="key"?row.Key:row.Value);
                e.Handled=true;
            }));
            move=d=>{list.SelectedIndex=(list.SelectedIndex+items.Count+d)%items.Count;list.ScrollIntoView(list.SelectedItem);query.Focus();};
            enter=()=>{var row=list.SelectedItem as UrlParameter;if(row!=null)CopyParameter(row.Value);};
        }
    }
}
