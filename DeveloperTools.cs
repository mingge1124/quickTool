using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FlashKit {
    partial class Shell {
        int codecMode;
        bool decode;
        TextBox Editor(double x,double y,double width,double height,bool readOnly) {
            var box=Input(15);
            box.IsReadOnly=readOnly;box.AcceptsReturn=true;box.AcceptsTab=!readOnly;
            box.TextWrapping=TextWrapping.Wrap;
            box.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
            box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            box.VerticalContentAlignment=VerticalAlignment.Top;
            Add(body,Field(box,width,height),x,y).Padding=new Thickness(11,10,9,10);
            return box;
        }
        void TextWorkbench(bool json,string seed) {
            Foot("复制结果",false,"Ctrl + Enter");
            int spaces=2,revision=0;
            var controls=Add(body,new Canvas{Width=700,Height=39},24,14);
            var src=Editor(24,92,337,209,false);
            var dst=Editor(385,92,339,209,true);
            Add(body,Text("原文",14,Muted,true),27,62);
            Add(body,Icon("close","清空原文",()=>{src.Clear();src.Focus();},28),332,57);
            Add(body,Text("结果",14,Muted,true),388,62);
            Add(body,Icon("copy","复制结果",()=>Copy(dst.Text),28),695,57);
            var helper=Add(body,Text(json?"粘贴或输入 JSON":"输入要转换的文本",15,"#8896AC"),39,104);
            helper.IsHitTestVisible=false;
            var state=Add(body,Text("",13,Muted),26,319);state.Width=545;
            Action update=async ()=>{
                int id=++revision;
                string text=src.Text;
                helper.Visibility=text==""?Visibility.Visible:Visibility.Hidden;
                dst.Clear();state.Foreground=B(Muted);
                if(text==""){
                    state.Text=json?"自动校验语法，保留数字精度和属性顺序。":"仅在本机处理，文本编码使用 UTF-8。";return;
                }
                int style=spaces,mode=codecMode;bool reverse=decode;
                state.Text="正在转换…";
                try {
                    Func<string> work=()=>json?JsonLayout.Format(text,style):Codecs.ConvertText(text,mode,reverse);
                    string result;
                    if(text.Length>8192){
                        await Task.Delay(160);
                        if(id!=revision || !src.IsVisible)return;
                        result=await Task.Run(work);
                        if(id!=revision || !src.IsVisible)return;
                    }else result=work();
                    if(result.Length>3000000) throw new FormatException("结果过长，请分段处理");
                    dst.Text=result;
                    state.Text=(json?"JSON 校验通过":Codecs.Labels[mode]+(reverse?" 解码":" 编码"))+
                        "    ·    "+text.Length+" → "+result.Length+" 个字符";
                }catch(Exception ex){
                    if(id!=revision)return;
                    state.Text=ex is FormatException?ex.Message:"无法转换，请检查原文。";state.Foreground=B("#C3404A");
                }
            };
            Action draw=null;
            draw=()=>{
                controls.Children.Clear();
                if(json) {
                    int col=0;
                    foreach(int value in new[]{2,4,0}){
                        int n=value;
                        Add(controls,Btn(n==0?"压缩":n+" 空格缩进",()=>{spaces=n;draw();},107,spaces==n),col++*116,0);
                    }
                    Add(controls,Btn("用结果替换原文",()=>{if(dst.Text!=""){src.Text=dst.Text;src.Focus();}},145),555,0);
                }else{
                    for(int i=0;i<Codecs.Labels.Length;i++){
                        int n=i;
                        Add(controls,Btn(Codecs.Labels[n],()=>{codecMode=n;draw();},88,codecMode==n),n*95,0);
                    }
                    Add(controls,Btn("编码",()=>{decode=false;draw();},85,!decode),469,0);
                    Add(controls,Btn("解码",()=>{decode=true;draw();},85,decode),560,0);
                    Add(controls,Icon("swap","将结果放入原文并反向转换",()=>{
                        string before=dst.Text;
                        if(before==""){Toast("请先输入有效的原文");return;}
                        decode=!decode;src.Text=before;draw();
                    }),665,2);
                }
                update();src.Focus();
            };
            src.Text=seed;src.CaretIndex=seed.Length;
            src.TextChanged+=delegate{update();};
            enter=()=>{if(dst.Text=="")Toast("当前没有可复制的结果");else Copy(dst.Text);};
            Add(body,Btn("复制结果",enter,123,true),601,311);
            draw();
        }
        void Uuids(string seed) {
            Foot("复制全部");
            int count;
            if(!int.TryParse(seed,out count) || count<1 || count>100){
                count=1;
                if(seed!="")Toast("一次支持 1 到 100 个，已生成 1 个");
            }
            var values=new List<Guid>();
            Add(body,Text("数量",14,Muted,true),26,30);
            var quantity=Input(16);quantity.Text=count.ToString();quantity.MaxLength=3;
            Add(body,Field(quantity,74,38),73,21);
            var upper=Add(body,new CheckBox{Content="大写",FontSize=15,VerticalContentAlignment=VerticalAlignment.Center},199,29);
            var dash=Add(body,new CheckBox{Content="保留连字符",IsChecked=true,FontSize=15,VerticalContentAlignment=VerticalAlignment.Center},298,29);
            var dst=Editor(25,79,698,213,true);
            dst.FontSize=18;
            var status=Add(body,Text("",14,Muted),26,313);
            Action show=()=>{
                string format=dash.IsChecked==true?"D":"N";
                string all=string.Join(Environment.NewLine,values.Select(g=>g.ToString(format)));
                dst.Text=upper.IsChecked==true?all.ToUpperInvariant():all;
                status.Foreground=B(Muted);
                status.Text="UUID v4    ·    已生成 "+values.Count+" 个    ·    支持 1 到 100 个";
            };
            Action generate=()=>{
                if(!int.TryParse(quantity.Text,out count)||count<1||count>100) {
                    values.Clear();dst.Clear();status.Foreground=B("#C3404A");status.Text="请输入 1 到 100 之间的整数";return;
                }
                values.Clear();
                for(int i=0;i<count;i++)values.Add(Guid.NewGuid());
                show();
            };
            quantity.TextChanged+=delegate{generate();};
            upper.Click+=delegate{if(values.Count>0)show();};
            dash.Click+=delegate{if(values.Count>0)show();};
            Add(body,Btn("重新生成",generate,123),600,21);
            enter=()=>Copy(dst.Text);
            Add(body,Btn("复制全部",enter,123,true),600,306);
            generate();quantity.Focus();quantity.SelectAll();
        }
    }
}
