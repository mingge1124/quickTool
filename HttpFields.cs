using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace FlashKit {
    partial class Shell {
        enum FieldKind { Query, Header, Route }
        sealed class FieldTable {
            static readonly DataTemplate Template=(DataTemplate)XamlReader.Parse(@"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
 <Border MinHeight='43' BorderBrush='#E5EBF4' BorderThickness='0,0,0,1' Background='White'>
  <Grid>
   <Grid.ColumnDefinitions><ColumnDefinition Width='42'/><ColumnDefinition Width='2*'/><ColumnDefinition Width='3*'/><ColumnDefinition Width='38'/></Grid.ColumnDefinitions>
   <Grid.Resources>
    <Style TargetType='TextBox'>
     <Setter Property='FontFamily' Value='Consolas, Microsoft YaHei UI'/><Setter Property='FontSize' Value='15'/>
     <Setter Property='BorderBrush' Value='Transparent'/><Setter Property='Background' Value='Transparent'/>
     <Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Padding' Value='7,6'/>
     <Setter Property='TextWrapping' Value='Wrap'/><Setter Property='MaxHeight' Value='155'/>
     <Setter Property='VerticalScrollBarVisibility' Value='Auto'/>
     <Style.Triggers>
      <DataTrigger Binding='{Binding IsChecked, ElementName=enabled}' Value='False'><Setter Property='Opacity' Value='.4'/></DataTrigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Background' Value='#F4F7FF'/></Trigger>
     </Style.Triggers>
    </Style>
   </Grid.Resources>
   <CheckBox Name='enabled' IsChecked='{Binding Enabled,Mode=TwoWay}' HorizontalAlignment='Center' VerticalAlignment='Center' ToolTip='启用或停用此行' Cursor='Hand'>
    <CheckBox.Template>
     <ControlTemplate TargetType='CheckBox'>
      <Border Padding='4' Background='Transparent'>
       <Border Name='square' CornerRadius='4' Width='16' Height='16' Background='White' BorderBrush='#AFBED7' BorderThickness='1'>
        <Path Name='tick' HorizontalAlignment='Center' VerticalAlignment='Center' Stroke='White' StrokeThickness='1.7' Data='M0 4L3 7L10 0' Visibility='Hidden'/>
       </Border>
      </Border>
      <ControlTemplate.Triggers>
       <Trigger Property='IsChecked' Value='True'>
        <Setter TargetName='square' Property='Background' Value='#375FE9'/><Setter TargetName='square' Property='BorderBrush' Value='#375FE9'/>
        <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
       </Trigger>
       <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='square' Property='BorderBrush' Value='#112559'/></Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate>
    </CheckBox.Template>
   </CheckBox>
   <TextBox Foreground='#087C67' Grid.Column='1' Text='{Binding Key,Mode=TwoWay,UpdateSourceTrigger=PropertyChanged}' AutomationProperties.Name='名称'/>
   <Border Grid.Column='2' BorderThickness='1,0,0,0' BorderBrush='#EDF0F6'>
    <TextBox Foreground='#253451' Text='{Binding Value,Mode=TwoWay,UpdateSourceTrigger=PropertyChanged}' AutomationProperties.Name='值'/>
   </Border>
   <Button Grid.Column='3' Cursor='Hand' ToolTip='删除此行' AutomationProperties.Name='删除此行'>
    <Button.Template>
     <ControlTemplate TargetType='Button'>
      <Border Background='Transparent'><Path Name='x' HorizontalAlignment='Center' VerticalAlignment='Center' Data='M0 0L10 10 M0 10L10 0' Stroke='#8390A5' StrokeThickness='1.6'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='x' Property='Stroke' Value='#D33754'/></Trigger></ControlTemplate.Triggers>
     </ControlTemplate>
    </Button.Template>
   </Button>
  </Grid>
 </Border>
</DataTemplate>");
            public readonly Grid Root=new Grid();
            public readonly ObservableCollection<HttpField> Rows=new ObservableCollection<HttpField>();
            readonly ListBox list;
            readonly TextBlock count;
            readonly FieldKind kind;
            public Action Changed;
            public Action Transfer;
            public FieldTable(FieldKind kind){
                this.kind=kind;
                bool headers=kind==FieldKind.Header,route=kind==FieldKind.Route;
                Root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(46)});
                Root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(34)});
                Root.RowDefinitions.Add(new RowDefinition());
                var bar=Add(Root,new DockPanel{Margin=new Thickness(14,0,12,0)});
                var add=Add(bar,Btn(headers?"＋ 添加请求头":"＋ 添加参数",Append,headers?110:96));add.Height=30;DockPanel.SetDock(add,Dock.Right);
                if(!headers){
                    var transfer=Add(bar,Btn(route?"转为查询参数":"转为表单",()=>Transfer(),route?108:90));transfer.Height=30;
                    transfer.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(transfer,Dock.Right);
                    transfer.ToolTip=route?"将勾选的路由参数移到 # 前，发送请求时会带上这些参数":"将 URL 查询参数移到表单请求体，GET 或 HEAD 将切换为 POST";
                }
                count=Add(bar,Text("",13,Muted));
                var head=Add(Root,new Grid{Background=B(Snow)});Grid.SetRow(head,1);
                foreach(int w in new[]{42,2,3,38})
                    head.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,w<10?GridUnitType.Star:GridUnitType.Pixel)});
                Grid.SetColumn(Add(head,Text(headers?"请求头名称":"参数名",13,Muted,true),9),1);
                Grid.SetColumn(Add(head,Text("值",13,Muted,true),9),2);
                var style=new Style(typeof(ListBoxItem));
                style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(0)));
                style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
                style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
                style.Setters.Add(new Setter(UIElement.FocusableProperty,false));
                list=Add(Root,new ListBox{BorderThickness=new Thickness(0),Background=Brushes.White,
                    ItemContainerStyle=style,ItemsSource=Rows,ItemTemplate=Template});
                Grid.SetRow(list,2);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
                VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
                list.AddHandler(Button.ClickEvent,new RoutedEventHandler((o,e)=>{
                    var btn=e.OriginalSource as Button;
                    if(btn==null || !(btn.DataContext is HttpField))return;
                    Rows.Remove((HttpField)btn.DataContext);
                    if(Rows.Count==0)Append();
                    Notify();
                }));
                Load(Enumerable.Empty<HttpField>());
            }
            void Notify(){
                int enabled=Rows.Count(r=>r.Enabled && !r.Empty);
                count.Text=kind==FieldKind.Route?"路由 "+enabled+" 项  ·  不发送":
                    "已启用 "+enabled+" 项  ·  "+(kind==FieldKind.Query?"与 URL 同步":"仅发送已勾选的请求头");
                if(Changed!=null)Changed();
            }
            void Append(){
                var row=new HttpField{Changed=Notify};
                Rows.Add(row);list.ScrollIntoView(row);
                list.UpdateLayout();
                var container=list.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
                if(container!=null)container.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
            }
            public void Load(IEnumerable<HttpField> fields){
                Rows.Clear();
                foreach(var row in fields){row.Changed=Notify;Rows.Add(row);}
                if(Rows.Count==0)Rows.Add(new HttpField{Changed=Notify});
                Notify();
            }
        }
    }
}
