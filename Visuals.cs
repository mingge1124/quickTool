using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Markup;

namespace FlashKit {
    class Ui : Window {
        public const string Ink="#20283C", Muted="#647189", Blue="#375FE9", Mist="#EAF0FF", Line="#E7EBF2", Snow="#F5F7FB";
        public static SolidColorBrush B(string color) {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); b.Freeze(); return b;
        }
        public static LinearGradientBrush Grad(string a,string b,double angle=90) {return new LinearGradientBrush(B(a).Color,B(b).Color,angle);}
        public static TextBlock Text(string s,double size=14,string color=Ink,bool bold=false) {
            return new TextBlock {Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        public static StackPanel Stack(bool horizontal=false) {return new StackPanel {Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical};}
        public static T Add<T>(Panel p,T el,double x=0,double y=0) where T:FrameworkElement {
            p.Children.Add(el);
            if(p is Canvas) { Canvas.SetLeft(el,x); Canvas.SetTop(el,y); }
            else if(x!=0 || y!=0) el.Margin=new Thickness(x,y,0,0);
            return el;
        }
        public static Border Box(double radius,string color,UIElement child=null) {
            return new Border {CornerRadius=new CornerRadius(radius),Background=B(color),Child=child};
        }
        public static Border Keycap(string text) {
            var t=Text(text,12,"#59667D",true); t.HorizontalAlignment=HorizontalAlignment.Center;
            var k=Box(5,"#AAFFFFFF",t);
            k.BorderBrush=B("#DCE1EB"); k.BorderThickness=new Thickness(1,1,1,1.5);
            k.Padding=new Thickness(5,0,5,0); k.MinWidth=22; k.Height=22;
            k.VerticalAlignment=VerticalAlignment.Center;
            return k;
        }
        public static Path Shape(string path,string stroke="Transparent",double width=1.8,string fill="Transparent") {
            return new Path {Data=Geometry.Parse(path),Stroke=B(stroke),StrokeThickness=width,Fill=B(fill),
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        }
        public static Viewbox Glyph(string name,string color=Muted,double size=20) {
            string path;
            switch(name) {
                case "folder":path="M2 6Q2 4 4 4H10L13 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18Z M2 10H22";break;
                case "file":path="M5 2H14L20 8V22H5Z M14 2V8H20 M9 13H16 M9 17H14";break;
                case "search": path="M18 10.5A7.5 7.5 0 1 1 3 10.5A7.5 7.5 0 1 1 18 10.5 M16 16L21.5 21.5";break;
                case "close": path="M6 6L18 18M18 6L6 18";break;
                case "back": path="M11 5L4 12L11 19M5 12H21";break;
                case "settings":path="M10 2H14L14.8 4.5L17.1 5.8L19.6 5.3L21.6 8.8L19.8 10.7V13.3L21.6 15.2L19.6 18.7L17.1 18.2L14.8 19.5L14 22H10L9.2 19.5L6.9 18.2L4.4 18.7L2.4 15.2L4.2 13.3V10.7L2.4 8.8L4.4 5.3L6.9 5.8L9.2 4.5Z M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12";break;
                case "copy":path="M10 8H19Q21 8 21 10V19Q21 21 19 21H10Q8 21 8 19V10Q8 8 10 8Z M15.5 5V4Q15.5 2.5 14 2.5H5Q3 2.5 3 4.5V14Q3 16 5 16H5.5";break;
                case "plus":path="M12 4V20M4 12H20";break;
                case "fitWidth":path="M2 5V19M22 5V19M5 12H19M9 8L5 12L9 16M15 8L19 12L15 16";break;
                case "swap":path="M3 8H20L15 3M21 16H4L9 21";break;
                case "check":path="M4 12L10 18L20 6";break;
                case "right":path="M9 5L16 12L9 19";break;
                case "trash":path="M3 6H21M9 6V3H15V6M5 6L6 21H18L19 6M10 10V17M14 10V17";break;
                case "refresh":path="M21 10A9 9 0 1 0 20 16M21 4V10H15";break;
                default:path="M20 5V15H4M9 10L4 15L9 20";break;
            }
            var canvas=new Canvas{Width=24,Height=24};
            Add(canvas,Shape(path,color));
            return new Viewbox{Width=size,Height=size,Child=canvas};
        }
        public static Viewbox Tile(int i,double size=36) {
            var canvas=new Canvas {Width=40,Height=40};
            string[] top={"#56B6FF","#A38AFF","#46D7BE","#FFBE53","#FF8592","#FFCC50","#41B9BC","#9382FA","#6E92B6","#37C5A2","#56B6E4","#FF8371","#6E95FF"};
            string[] bottom={"#2764F5","#6940E6","#0AAB91","#F48125","#ED4666","#EE9528","#007D97","#584ED8","#345378","#00806D","#1167AD","#D63751","#3454EF"};
            var bg=Box(11,"White");bg.Background=Grad(top[i],bottom[i],65);bg.Width=bg.Height=40;
            Add(canvas,bg);
            switch(i) {
                case 0:
                    Add(canvas,Shape("M33 20A13 13 0 1 1 7 20A13 13 0 1 1 33 20","Transparent",0,"White"));
                    Add(canvas,Shape("M20 12V20L26 23","#367BF7",2.7));
                    break;
                case 1:
                    Add(canvas,Shape("M20 5.8Q25 9 32 10V19Q32 29 20 34Q8 29 8 19V10Q15 9 20 5.8","Transparent",0,"White"));
                    Add(canvas,Shape("M14.5 19.7L18.3 23.5L25.5 16","#7B59EB",2.9));
                    break;
                case 2:
                    for(int n=0;n<4;n++) {
                        var sq=Box(2.7,n==1?"#BEFFF1":"White");sq.Width=sq.Height=10.3;
                        if(n==1) sq.RenderTransform=new RotateTransform(12,5,5);
                        Add(canvas,sq,8+(n%2)*13.8,8+(n/2)*13.8);
                    }break;
                case 3:
                    Add(canvas,Shape("M9 13H17M13 9V17M23 13H31M10 24L16 30M16 24L10 30M23 25H31M23 29H31","White",2.6));break;
                case 4:
                    Add(canvas,Shape("M6 13H22M14 9V13M19 13Q17 21 7 25M10 16Q13 22 19 24M20 31L26 16L32 31M22 26H30","White",2.45));break;
                case 5:
                    Add(canvas,Shape("M7 11Q7 9 9 9H17L21 13H31Q33 13 33 15V28Q33 30 31 30H9Q7 30 7 28Z","Transparent",0,"White"));
                    Add(canvas,Shape("M23 21A4 4 0 1 1 15 21A4 4 0 1 1 23 21M22 24L26 28","#EB9C24",2.3));break;
                case 6:
                    Add(canvas,Shape("M16 8Q11 8 11 13V16Q11 20 7 20Q11 20 11 24V27Q11 32 16 32 M24 8Q29 8 29 13V16Q29 20 33 20Q29 20 29 24V27Q29 32 24 32","White",2.8));break;
                case 7:
                    Add(canvas,Shape("M12 14L6 20L12 26M28 14L34 20L28 26M23 9L17 31","White",2.8));break;
                case 8:
                    Add(canvas,Shape("M17 9L12 31M28 9L23 31M9 15H32M7 25H30","White",3));break;
                case 9:
                    Add(canvas,Shape("M20 15V20M10 24V20H30V24M15 8H25V15H15ZM6 24H14V31H6ZM26 24H34V31H26Z","White",2.5));break;
                case 10:
                    Add(canvas,Shape("M18 13L21 10A6.4 6.4 0 0 1 30 19L26 23Q22 27 18 23 M22 27L19 30A6.4 6.4 0 0 1 10 21L14 17Q18 13 22 17 M15 25L25 15","White",2.7));break;
                case 11:
                    Add(canvas,Shape("M10 6H23L30 13V34H10ZM23 6V14H30M20 17V28M15 23L20 28L25 23","White",2.4));break;
                case 12:
                    Add(canvas,Shape("M22 5L7 23H18L15 35L33 15H21L25 5Z","Transparent",0,"White"));break;
            }
            return new Viewbox {Width=size,Height=size,Child=canvas};
        }

        static readonly ControlTemplate ButtonSkin=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Border CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='{TemplateBinding Padding}'>
   <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
 </Border>
</ControlTemplate>");
        public static Button Click(UIElement body,Action action,string normal="Transparent",string hover=Mist,string tip=null) {
            var b=new Button{Content=body,Template=ButtonSkin,Cursor=Cursors.Hand,Background=B(normal),BorderBrush=Brushes.Transparent,
                HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new Thickness(0),FocusVisualStyle=null};
            if(tip!=null) {b.ToolTip=tip;AutomationProperties.SetName(b,tip);}
            b.MouseEnter+=delegate{b.Background=B(hover);}; b.MouseLeave+=delegate{b.Background=B(normal);};
            b.GotKeyboardFocus+=delegate{b.BorderBrush=B(Blue);}; b.LostKeyboardFocus+=delegate{b.BorderBrush=Brushes.Transparent;};
            b.Click+=delegate{action();};
            return b;
        }
        public static Button Btn(string label,Action action,double width=100,bool primary=false) {
            var b=Click(Text(label,14,primary?"White":Blue,true),action,primary?Blue:Mist,primary?"#274BD3":"#DCE6FF");
            b.Height=38;b.Width=width;AutomationProperties.SetName(b,label);return b;
        }
        public new static Button Icon(string glyph,string tip,Action action,double size=34) {
            var b=Click(Glyph(glyph,Muted,19),action,"Transparent","#E6ECF8",tip);b.Width=b.Height=size;return b;
        }
        public static TextBox Input(double size=16) {
            var t=new TextBox {FontSize=size,BorderThickness=new Thickness(0),Background=Brushes.Transparent,
                Foreground=B(Ink),CaretBrush=B(Blue),SelectionBrush=B("#93B2FF"),VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(0)};
            return t;
        }
        public static Border Field(Control control,double w,double h) {
            var b=Box(9,Snow,control); b.Width=w;b.Height=h;
            b.Padding=new Thickness(12,5,12,5);b.BorderThickness=new Thickness(1);b.BorderBrush=B(Line);
            control.GotKeyboardFocus+=delegate{b.BorderBrush=B("#92AAFF");};control.LostKeyboardFocus+=delegate{b.BorderBrush=B(Line);};
            return b;
        }
    }

    // Draw the landscape in independent vector layers so it stays sharp at high DPI.
    class Lake : FrameworkElement {
        protected override void OnRender(DrawingContext d) {
            d.PushTransform(new ScaleTransform(ActualWidth/400,ActualHeight/144));
            d.PushClip(new RectangleGeometry(new Rect(0,0,400,144),14,14));
            var sky=Ui.Grad("#B9D9FF","#FFEACD");sky.GradientStops.Add(new GradientStop(Ui.B("#E3EDFF").Color,.44));
            sky.GradientStops.Add(new GradientStop(Ui.B("#FFE1BE").Color,.69));
            d.DrawRectangle(sky,null,new Rect(0,0,400,144));
            var haze=new RadialGradientBrush(Ui.B("#FFFFE4").Color,Ui.B("#00FFF4DE").Color);
            d.DrawEllipse(haze,null,new Point(300,70),94,80);
            d.DrawEllipse(Ui.B("#FFFFF8"),null,new Point(301,69),22,22);
            Action<string,string> fill=(p,c)=>d.DrawGeometry(Ui.B(c),null,Geometry.Parse(p));
            fill("M181 56 Q194 52 209 53 Q218 42 231 48 Q246 48 252 54 L268 56Z M324 34 L338 32 Q346 24 356 28 Q361 20 373 27 L400 30V34Z","#89FFFFFF");
            fill("M0 96L50 90L110 98L158 79L170 81L204 67L216 70L223 68L280 91L319 80L355 85L399 66L403 117H0Z","#BCBFD9");
            fill("M0 83L17 81L68 94L87 92L109 89L154 99L185 92L209 94L238 84L249 85L280 94L292 96L338 81L353 72L363 73L400 50V115H0Z","#92A8D6");
            fill("M0 87L33 91L50 96L97 99L109 96L143 93L200 105L258 106L305 98L334 94L371 82L400 80V112H0Z","#688CC8");
            d.DrawRectangle(Ui.Grad("#D2DFFA","#80B2EF"),null,new Rect(0,104,400,40));
            fill("M245 104H348L323 106L335 107L283 109L325 110L310 112H278L294 110H265L309 108H278L286 106Z M279 114H319L308 116H285Z M284 118H309L293 120Z M215 111H248V112H215Z M183 116H220V117H183Z","#FFF2D7");
            fill("M0 87L25 88L58 99L87 100L120 106L157 108L200 112L143 115L0 123Z M400 79L364 93L350 100L317 106L400 108Z","#476EB1");
            fill("M0 98L98 119L160 121L170 125L231 130L204 133L127 144H0Z M400 92L350 108L328 113L365 114L306 124L250 144H400Z","#345B99");
            var rand=new Random(20);
            for(int i=0;i<125;i++) {
                double x=i<69?rand.Next(0,138):rand.Next(309,404);
                double y=x<150?101+x*.18:118-(x-310)*.18;
                double h=(.18+rand.NextDouble()*.82)*(x<150?(140-x)*.17:(x-299)*.45);
                d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(h/10,h/10));
                fill("M0 0L-2 0L-1 -3L-1.65 -3L-.65 -6L-1.05 -6L0 -10L1.05 -6L.65 -6L1.65 -3L1 -3L2 0Z","#345B99");
                d.Pop();d.Pop();
            }
            fill("M0 105Q38 109 69 125L153 144H0Z M400 103Q375 116 331 127L290 144H400Z","#203F76");
            d.DrawGeometry(null,new Pen(Ui.B("#4A669A"),1.35),Geometry.Parse("M230 34Q235 34 237 37Q238 33 244 32 M258 42Q261 42 263 44Q265 41 268 41 M253 25Q256 25 258 27Q260 24 264 24"));
            d.Pop();d.Pop();
        }
    }
}
