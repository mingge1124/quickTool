using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FlashKit {
    partial class Shell {
        sealed partial class MarkdownPanel {
            static readonly int[] levels={0,MarkdownPdf.DefaultSpacing,50,MarkdownPdf.StandardSpacing,100};
            static readonly string[] labels={"最紧凑","紧凑","适中","标准","最宽松"};
            readonly Canvas overlay=new Canvas{Background=Brushes.Transparent,Visibility=Visibility.Collapsed};
            readonly TextBlock presetLabel=Text("",14,Blue,true);
            readonly StackPanel options=Stack(false);
            readonly Viewbox chevron=Glyph("right",Blue,15);
            Button choose;
            Border menu;
            int highlighted;
            public bool PresetsOpen {get{return overlay.Visibility==Visibility.Visible;}}

            void BuildPresets(){
                var caption=Stack(true);
                Add(caption,presetLabel);
                chevron.RenderTransformOrigin=new Point(.5,.5);
                Add(caption,chevron,8);
                choose=Add(spacingBar,Click(caption,OpenPresets,Mist,"#DCE6FF","选择排版间距"),10);
                choose.Width=130;choose.Height=36;
                UpdatePresetLabel();

                Add(panel,overlay);Grid.SetRowSpan(overlay,4);Panel.SetZIndex(overlay,20);
                menu=Add(overlay,Box(13,"White",options));
                menu.Padding=new Thickness(7);
                menu.BorderThickness=new Thickness(1);menu.BorderBrush=B("#DFE5F1");
                menu.Effect=new DropShadowEffect{Color=B("#182C52").Color,ShadowDepth=5,BlurRadius=22,Opacity=.17};
                overlay.PreviewMouseDown+=(o,e)=>{
                    if(e.OriginalSource==overlay){ClosePresets();e.Handled=true;}
                };
                owner.Deactivated+=delegate{ClosePresets();};
                panel.SizeChanged+=delegate{
                    Spacing.Width=panel.ActualWidth<980?112:176;
                    if(PresetsOpen)PositionPresets();
                };
            }
            void UpdatePresetLabel(){
                int value=(int)Spacing.Value;
                int index=Array.IndexOf(levels,value);
                presetLabel.Text=(index<0?"自定义":labels[index])+"  "+value;
                chevron.RenderTransform=new RotateTransform(PresetsOpen?-90:90);
            }
            void PositionPresets(){
                menu.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                Point anchor=choose.TranslatePoint(new Point(choose.ActualWidth,choose.ActualHeight),panel);
                Canvas.SetLeft(menu,Math.Max(10,anchor.X-menu.DesiredSize.Width));
                Canvas.SetTop(menu,anchor.Y+7);
            }
            public void OpenPresets(){
                if(busy)return;
                options.Children.Clear();
                highlighted=0;
                for(int i=0;i<levels.Length;i++){
                    int index=i;
                    int level=levels[i];
                    if(Math.Abs(level-Spacing.Value)<Math.Abs(levels[highlighted]-Spacing.Value))highlighted=i;
                    bool selected=level==(int)Spacing.Value;
                    var row=new Canvas{Width=216,Height=42};
                    string tone=selected?Blue:Muted;
                    var icon=Add(row,Stack(false),14,20-(4+i));
                    for(int n=0;n<3;n++)Add(icon,new Border{Height=2,Width=n==2?12:18,Background=B(tone),
                        CornerRadius=new CornerRadius(1),HorizontalAlignment=HorizontalAlignment.Left},0,n==0?0:2+i);
                    Add(row,Text(labels[i],14,selected?Blue:Ink,selected),44,11);
                    if(level==MarkdownPdf.DefaultSpacing){
                        var tag=Add(row,Box(5,selected?"White":Snow,Text("默认",11,Muted)),82,12);
                        tag.Padding=new Thickness(5,1,5,1);
                    }
                    var number=Add(row,Text(level.ToString(),14,tone,true),140,11);
                    number.Width=34;number.TextAlignment=TextAlignment.Right;
                    if(selected)Add(row,Glyph("check",Blue,18),185,12);
                    var item=Add(options,Click(row,()=>SelectPreset(index),selected?Mist:"Transparent",selected?"#DDE7FF":Snow));
                    item.GotKeyboardFocus+=delegate{highlighted=index;};
                    System.Windows.Automation.AutomationProperties.SetName(item,labels[i]+" "+level);
                }
                overlay.Visibility=Visibility.Visible;
                UpdatePresetLabel();PositionPresets();
                if(Keyboard.IsKeyDown(Key.Enter) || Keyboard.IsKeyDown(Key.Space))options.Children[highlighted].Focus();
            }
            void ClosePresets(){
                if(!PresetsOpen)return;
                overlay.Visibility=Visibility.Collapsed;
                UpdatePresetLabel();choose.Focus();
            }
            void SelectPreset(int index){
                Spacing.Value=levels[index];
                ClosePresets();
            }
            bool PresetKey(Key key){
                if(key==Key.Escape){ClosePresets();return true;}
                if(key==Key.Up || key==Key.Down || key==Key.Tab){
                    int direction=key==Key.Up || (key==Key.Tab && Keyboard.Modifiers==ModifierKeys.Shift)?-1:1;
                    highlighted=(highlighted+direction+levels.Length)%levels.Length;
                    options.Children[highlighted].Focus();return true;
                }
                if(key==Key.Enter || key==Key.Space){SelectPreset(highlighted);return true;}
                ClosePresets();return false;
            }
        }
    }
}
