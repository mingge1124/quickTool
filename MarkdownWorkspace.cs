using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace FlashKit {
    sealed class MarkdownColors:DocumentColorizingTransformer {
        static readonly Regex Markers=new Regex(@"^ {0,3}#{1,6}(?=\s|$).*|^ {0,3}>\s?.*|^ {0,3}(?:[-+*]|\d+\.) (?=\S)|\x60[^\x60]+\x60|\|",RegexOptions.CultureInvariant);
        readonly Brush heading=Ui.B("#2C55C4"),quote=Ui.B("#087E71"),code=Ui.B("#C53154"),marker=Ui.B("#7288AB");
        protected override void ColorizeLine(DocumentLine line){
            if(line.Length==0 || line.Length>16000)return;
            var source=CurrentContext.Document.GetText(line);
            foreach(Match token in Markers.Matches(source)){
                char first=token.Value.TrimStart()[0];
                Brush color=first=='#'?heading:first=='>'?quote:first=='\x60'?code:marker;
                ChangeLinePart(line.Offset+token.Index,line.Offset+token.Index+token.Length,
                    element=>element.TextRunProperties.SetForegroundBrush(color));
            }
        }
    }

    partial class Shell {
        sealed partial class MarkdownPanel {
            const double DefaultSplit=.46;
            const int DefaultSourceZoom=85;
            readonly TextBlock sourcePercent=Text("",13,Ink,true);
            int sourceZoom;
            double split=DefaultSplit;
            readonly ColumnDefinition sourceColumn=new ColumnDefinition();
            readonly ColumnDefinition previewColumn=new ColumnDefinition();
            public readonly GridSplitter Divider=new GridSplitter{
                ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,
                HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
                Background=Brushes.Transparent,Cursor=Cursors.SizeWE,KeyboardIncrement=18,
                ToolTip="拖动调整分栏宽度，双击恢复默认比例"
            };
            public double SourceWidth {get{return sourceColumn.ActualWidth;}}
            void BuildSplitter(){
                workspace.ColumnDefinitions.Add(sourceColumn);
                workspace.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                workspace.ColumnDefinitions.Add(previewColumn);
                Divider.Width=18;
                Divider.Template=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='GridSplitter'>
  <Grid Background='Transparent'>
    <Border x:Name='grip' Height='50' Width='4' CornerRadius='2' Background='#C5CFE0'/>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='grip' Property='Background' Value='#375FE9'/></Trigger>
    <Trigger Property='IsDragging' Value='True'><Setter TargetName='grip' Property='Background' Value='#375FE9'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
                Grid.SetColumn(Add(workspace,Divider),1);
                Divider.MouseDoubleClick+=(o,e)=>{SetSplit(DefaultSplit);e.Handled=true;};
            }
            public void SetSplit(double ratio){
                split=Math.Max(.15,Math.Min(.85,ratio));
                sourceColumn.Width=new GridLength(split,GridUnitType.Star);
                previewColumn.Width=new GridLength(1-split,GridUnitType.Star);
            }
            void ArrangeColumns(int mode){
                if(Mode==1 && sourceColumn.ActualWidth+previewColumn.ActualWidth>0)
                    split=sourceColumn.ActualWidth/(sourceColumn.ActualWidth+previewColumn.ActualWidth);
                Divider.Visibility=mode==1?Visibility.Visible:Visibility.Collapsed;
                sourceColumn.MinWidth=mode==1?280:0;
                previewColumn.MinWidth=mode==1?320:0;
                if(mode==1)SetSplit(split);
                else{
                    sourceColumn.Width=new GridLength(mode==2?0:1,GridUnitType.Star);
                    previewColumn.Width=new GridLength(mode==0?0:1,GridUnitType.Star);
                }
            }
            public void ZoomSource(int step){
                sourceZoom=step==0?DefaultSourceZoom:Math.Max(70,Math.Min(190,sourceZoom+step*5));
                Editor.FontSize=17*sourceZoom/100.0;
                sourcePercent.Text=sourceZoom+"%";
            }
            void BuildSourceHeader(Grid edit){
                var bar=Add(edit,new DockPanel{Margin=new Thickness(14,0,10,0)});
                var controls=Add(bar,Stack(true));DockPanel.SetDock(controls,Dock.Right);
                sourcePercent.Width=58;sourcePercent.TextAlignment=TextAlignment.Center;
                ZoomSource(0);
                var minus=Add(controls,Click(Text("−",19,Ink),()=>ZoomSource(-1),"Transparent",Mist,"缩小源码"));
                minus.Width=minus.Height=30;
                Add(controls,Click(sourcePercent,()=>ZoomSource(0),"Transparent",Mist,"恢复默认缩放 "+DefaultSourceZoom+"%")).Height=30;
                Add(controls,Icon("plus","放大源码",()=>ZoomSource(1),30));
                Editor.PreviewMouseWheel+=(o,e)=>{
                    if(Keyboard.Modifiers==ModifierKeys.Control){ZoomSource(Math.Sign(e.Delta));e.Handled=true;}
                };
                Add(bar,Text("Markdown 源文",14,Ink,true));
                var position=Add(bar,Text("行 1，列 1",13,Muted),12);
                var caret=Editor.TextArea.Caret;
                caret.PositionChanged+=delegate{position.Text="行 "+caret.Line+"，列 "+caret.Column;};
            }
        }
    }
}
