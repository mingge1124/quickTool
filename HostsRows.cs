using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace FlashKit {
    partial class Shell {
        sealed partial class HostsPanel {
            bool showRows;
            ListBox rows;
            TextBlock summary,emptyRows;
            List<HostMapping> mappings;
            static readonly DataTemplate MappingTemplate=(DataTemplate)XamlReader.Parse(@"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
 <Border BorderThickness='0,0,0,1' BorderBrush='#E7EBF2'>
  <Grid Width='460' Height='40'>
   <Grid.ColumnDefinitions><ColumnDefinition Width='401'/><ColumnDefinition Width='59'/></Grid.ColumnDefinitions>
   <Button ToolTip='{Binding Source}' AutomationProperties.Name='{Binding Source}' Background='Transparent' Cursor='Hand'>
    <Button.Template>
     <ControlTemplate TargetType='Button'>
      <Grid Background='{TemplateBinding Background}'>
       <Grid.ColumnDefinitions><ColumnDefinition Width='145'/><ColumnDefinition/></Grid.ColumnDefinitions>
       <TextBlock Text='{Binding Address}' FontFamily='Consolas' Margin='10,0,6,0' VerticalAlignment='Center' FontSize='14' TextTrimming='CharacterEllipsis'/>
       <TextBlock Grid.Column='1' Text='{Binding Domains}' Margin='4,0,6,0' VerticalAlignment='Center' FontSize='14' TextTrimming='CharacterEllipsis'/>
      </Grid>
      <ControlTemplate.Triggers>
       <DataTrigger Binding='{Binding Enabled}' Value='False'><Setter Property='Foreground' Value='#78869A'/></DataTrigger>
       <Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='#375FE9'/></Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate>
    </Button.Template>
   </Button>
   <ToggleButton Grid.Column='1' AutomationProperties.Name='{Binding ActionName}' ToolTip='{Binding ActionName}'
                 Cursor='Hand' IsChecked='{Binding Enabled,Mode=OneWay}'>
    <ToggleButton.Template>
     <ControlTemplate TargetType='ToggleButton'>
      <Border Background='Transparent'>
       <Border Name='track' Width='38' Height='22' CornerRadius='11' Background='#A2AEC0'>
        <Ellipse Name='thumb' Fill='White' Width='16' Height='16' HorizontalAlignment='Left' Margin='3,0'/>
       </Border>
      </Border>
      <ControlTemplate.Triggers>
       <Trigger Property='IsChecked' Value='True'>
        <Setter TargetName='track' Property='Background' Value='#059879'/>
        <Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/>
       </Trigger>
       <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='track' Property='Opacity' Value='0.82'/></Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate>
    </ToggleButton.Template>
   </ToggleButton>
  </Grid>
 </Border>
</DataTemplate>");
            void ShowRows(){
                showRows=true;
                bool local=selected!=null && !Current(selected);
                var title=Add(detail,Text(Name.Text,17,Ink,true),0,21);
                title.Width=268;title.ToolTip=Name.Text;
                Add(detail,finder,291,15);
                var heading=Add(detail,new Canvas{Width=487,Height=31,Background=B(Snow)},0,63);
                Add(heading,Text("IP 地址",13,Muted,true),12,6);
                Add(heading,Text("域名",13,Muted,true),151,6);
                Add(heading,Text("启用",13,Muted,true),419,6);
                var style=new Style(typeof(ListBoxItem));
                style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(0)));
                style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
                style.Setters.Add(new Setter(UIElement.FocusableProperty,false));
                rows=Add(detail,new ListBox{Width=487,Height=206,Background=Brushes.White,BorderThickness=new Thickness(0),
                    ItemTemplate=MappingTemplate,ItemContainerStyle=style},0,94);
                ScrollViewer.SetHorizontalScrollBarVisibility(rows,ScrollBarVisibility.Disabled);
                ScrollViewer.SetVerticalScrollBarVisibility(rows,ScrollBarVisibility.Auto);
                VirtualizingPanel.SetIsVirtualizing(rows,true);
                VirtualizingPanel.SetVirtualizationMode(rows,VirtualizationMode.Recycling);
                rows.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(OnMappingClick));
                emptyRows=Add(detail,Text("",14,Muted),0,177);emptyRows.Width=487;
                emptyRows.IsHitTestVisible=false;emptyRows.TextAlignment=TextAlignment.Center;
                summary=Add(detail,Text("",13,Muted),0,315);summary.Width=180;
                Add(detail,Btn("编辑原文",()=>Select(selected,true),94),275,307);
                Add(detail,Btn("＋ 添加映射",()=>EditMapping(null),110,true),377,307);
                Canvas.SetTop(status,337);status.FontSize=12;status.Width=270;
                mappings=HostsDocument.Mappings(selected==null?doc.SystemText:selected.Text).ToList();
                FilterRows();
                Info(local?"仅保存到此环境，启用环境后生效":"切换开关立即生效，点击 IP 或域名编辑");
            }
            void FilterRows(){
                string term=search.Text.Trim();
                var hits=term==""?mappings:mappings.Where(x=>x.Source.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToList();
                rows.ItemsSource=hits;
                summary.Text="共 "+hits.Count+" 条，已开启 "+hits.Count(x=>x.Enabled)+" 条";
                emptyRows.Text=hits.Count>0?"":term==""?"还没有映射，点击下方「添加映射」":"未找到匹配的映射";
            }
            void EditMapping(HostMapping item){
                string source=selected==null?doc.SystemText:selected.Text;
                Select(selected,true);
                Editor.UpdateLayout();
                if(item==null){
                    if(Editor.Text.Length>0 && !Editor.Text.EndsWith("\n"))Editor.AppendText(Environment.NewLine);
                    Editor.CaretIndex=Editor.Text.Length;Editor.ScrollToEnd();
                    Info("新行填写 IP 和域名，例如 127.0.0.1 api.example.test");
                }else{
                    int line=source.Substring(0,item.Offset).Count(c=>c=='\n');
                    int at=Editor.GetCharacterIndexFromLineIndex(line);
                    if(at>=0){Editor.Select(at,item.Length);Editor.ScrollToLine(line);}
                }
                Editor.Focus();
            }
            void OnMappingClick(object sender,RoutedEventArgs e){
                var button=e.OriginalSource as ButtonBase;
                if(button==null)return;
                var item=button.DataContext as HostMapping;
                if(item==null)return;
                e.Handled=true;
                var toggle=button as ToggleButton;
                if(toggle==null){EditMapping(item);return;}
                // Reflect only persisted state, including when authorization was cancelled.
                toggle.SetCurrentValue(ToggleButton.IsCheckedProperty,(bool?)item.Enabled);
                Run(()=>ToggleMapping(item));
            }
            static ScrollViewer FindScroll(DependencyObject node){
                if(node is ScrollViewer)return (ScrollViewer)node;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
                    var scroll=FindScroll(VisualTreeHelper.GetChild(node,i));
                    if(scroll!=null)return scroll;
                }
                return null;
            }
            void ToggleMapping(HostMapping item){
                bool local=selected!=null && !Current(selected);
                var scroll=FindScroll(rows);
                double offset=scroll==null?0:scroll.VerticalOffset;
                if(selected==null)Write(doc.Toggle(item,false));
                else{
                    if(local)HostsDocument.CheckEnable(item,selected.Text);
                    var changed=new List<HostProfile>(profiles);
                    changed[changed.IndexOf(selected)]=new HostProfile{Id=selected.Id,Name=selected.Name,Text=item.Toggle(selected.Text)};
                    Commit(changed,local?null:doc.Toggle(item,true));
                }
                Load(selected==null?"":selected.Id);
                rows.UpdateLayout();
                var updated=FindScroll(rows);
                if(updated!=null)updated.ScrollToVerticalOffset(offset);
                Info((local?"仅此环境已保存，":"")+(item.Enabled?"已关闭 ":"已开启 ")+item.Domains);
            }
        }
    }
}
