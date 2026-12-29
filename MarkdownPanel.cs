using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace FlashKit {
    partial class Shell {
        MarkdownPanel markdown;
        sealed class MarkdownPanel {
            readonly Shell owner;
            readonly Canvas panel=new Canvas{Width=748,Height=360,Background=Brushes.Transparent,AllowDrop=true};
            public readonly TextBox Editor=Input(15);
            readonly Button open,paste,clear,save,view,locate;
            readonly TextBlock filename,status,hint;
            string source,output;
            public string Output {get{return output;}}
            bool busy;

            public MarkdownPanel(Shell shell){
                owner=shell;
                open=Add(panel,Btn("打开文件",Choose,100),24,16);
                open.ToolTip="打开 Markdown 文件  Ctrl + O";
                paste=Add(panel,Btn("粘贴",Paste,72),134,16);
                filename=Add(panel,Text("",14,Muted),223,25);filename.Width=404;
                clear=Add(panel,Btn("清空",()=>SetText("",""),72),652,16);
                Editor.AcceptsReturn=true;Editor.AcceptsTab=true;
                Editor.FontFamily=new FontFamily("Consolas, Microsoft YaHei");
                Editor.TextWrapping=TextWrapping.Wrap;
                Editor.VerticalContentAlignment=VerticalAlignment.Top;
                Editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                Editor.AllowDrop=true;
                var field=Add(panel,Field(Editor,700,219),24,68);
                field.Padding=new Thickness(14,11,8,11);
                hint=Add(panel,Text("在这里输入或粘贴 Markdown，也可以拖入 .md 文件",15,"#8492A9"),40,81);
                hint.IsHitTestVisible=false;
                status=Add(panel,Text("",13,Muted),25,314);
                view=Add(panel,Btn("打开 PDF",()=>Reveal(false),98),402,304);
                locate=Add(panel,Btn("打开目录",()=>Reveal(true),98),510,304);
                save=Add(panel,Btn("导出 PDF",Save,106,true),618,304);
                Editor.TextChanged+=delegate{Reset();};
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
                Reset();
            }
            public void Show(){
                var parent=panel.Parent as Panel;
                if(parent!=null)parent.Children.Remove(panel);
                Add(owner.body,panel);
                owner.Foot("导出 PDF",false,"Ctrl + Enter");
                Editor.Focus();
            }
            void Message(string text,bool error=false){
                status.Text=text;status.ToolTip=text;status.Foreground=B(error?"#BA3545":Muted);
                status.Width=string.IsNullOrEmpty(output)?574:365;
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
                Reset();Editor.Focus();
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
                Reset();Message("正在本地排版并生成 PDF…");
                busy=Editor.IsReadOnly=true;
                open.IsEnabled=paste.IsEnabled=clear.IsEnabled=save.IsEnabled=false;
                try {
                    await Task.Run(()=>MarkdownPdf.Export(text,path,destination));
                    output=destination;
                    Message("已导出  "+Path.GetFileName(output));
                    status.ToolTip=output;
                    view.Visibility=locate.Visibility=Visibility.Visible;
                } catch(Exception ex){Message("导出失败："+ex.Message,true);}
                finally{
                    busy=Editor.IsReadOnly=false;
                    open.IsEnabled=paste.IsEnabled=clear.IsEnabled=save.IsEnabled=true;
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
