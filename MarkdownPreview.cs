using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace FlashKit {
    partial class Shell {
        // Only materialize the A4 pages currently in view, even for a long manual.
        sealed class MarkdownPreview {
            // The framework compiler uses Windows' split WinMD files, without SDK projections.
            static Task<T> Run<T>(IAsyncOperation<T> operation){
                var completion=new TaskCompletionSource<T>();
                operation.Completed=(op,status)=>{
                    try{completion.SetResult(op.GetResults());}
                    catch(Exception ex){completion.SetException(ex);}
                };
                return completion.Task;
            }
            static Task Run(IAsyncAction operation){
                var completion=new TaskCompletionSource<bool>();
                operation.Completed=(op,status)=>{
                    try{op.GetResults();completion.SetResult(true);}
                    catch(Exception ex){completion.SetException(ex);}
                };
                return completion.Task;
            }
            public readonly Grid Root=new Grid();
            readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B("#EDF0F6")};
            readonly Canvas pages=new Canvas();
            readonly Dictionary<int,Image> visible=new Dictionary<int,Image>();
            readonly TextBlock state=Text("",13,Muted),percent=Text("",13,Ink,true),empty=Text("",15,Muted);
            readonly DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(480)};
            PdfDocument document;
            const int PagePixels=794,DefaultZoom=90;
            double pageWidth,pageHeight;
            int zoom;
            bool fitWidth;
            int revision;
            bool rendering,pending;
            int spacing;
            string text,source;
            public int Count {get{return document==null?0:(int)document.PageCount;}}
            public bool Ready {get{return !pending && !rendering && visible.Count!=0 && visible.Values.All(i=>i.Source!=null);}}
            public double PageWidth {get{return pageWidth;}}
            public int Current {get;private set;}
            public MarkdownPreview(){
                Root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(44)});
                Root.RowDefinitions.Add(new RowDefinition());
                var bar=Add(Root,new DockPanel{Margin=new Thickness(14,0,10,0)});
                var controls=Add(bar,Stack(true));DockPanel.SetDock(controls,Dock.Right);
                var minus=Add(controls,Click(Text("−",19,Ink),()=>Zoom(-1),"Transparent",Mist,"缩小"));
                minus.Width=minus.Height=30;
                percent.Width=58;percent.TextAlignment=TextAlignment.Center;
                Add(controls,Click(percent,()=>Zoom(0),"Transparent",Mist,"恢复默认缩放 "+DefaultZoom+"%")).Height=30;
                Add(controls,Icon("plus","放大",()=>Zoom(1),30));
                Add(controls,Icon("fitWidth","适应栏宽",FitWidth,30),4);
                Add(bar,Text("预览",14,Ink,true));
                Add(bar,state,12);
                Grid.SetRow(Add(Root,scroll),1);scroll.Content=pages;
                Grid.SetRow(Add(Root,empty),1);empty.HorizontalAlignment=HorizontalAlignment.Center;
                empty.TextWrapping=TextWrapping.Wrap;empty.Margin=new Thickness(24);empty.IsHitTestVisible=false;
                scroll.ScrollChanged+=(o,e)=>{
                    if(e.ViewportWidthChange!=0)Layout();
                    else UpdatePages();
                };
                scroll.PreviewMouseWheel+=(o,e)=>{
                    if(Keyboard.Modifiers==ModifierKeys.Control){Zoom(Math.Sign(e.Delta));e.Handled=true;}
                };
                delay.Tick+=delegate{delay.Stop();Refresh();};
                Clear("输入 Markdown 后自动预览");
            }
            void Clear(string message){
                document=null;Current=0;pageHeight=0;
                pages.Children.Clear();visible.Clear();
                pages.Width=pages.Height=0;state.Text="";
                percent.Text=fitWidth?"适宽":(zoom==0?DefaultZoom:zoom)+"%";
                empty.Text=message;scroll.ScrollToHome();
            }
            public void Schedule(string value,string path,bool reset=false,int layoutSpacing=MarkdownPdf.DefaultSpacing){
                spacing=layoutSpacing;
                ++revision;delay.Stop();pending=false;text=value;source=path;
                if(string.IsNullOrWhiteSpace(value)){Clear("输入 Markdown 后自动预览");return;}
                if(reset || document==null)Clear("正在排版…");
                state.Text="更新中…";pending=true;delay.Start();
            }
            // Coalesce edits while the local print engine is busy. A stale result must
            // never replace a newer draft, a cleared editor or a different file.
            async void Refresh(){
                if(rendering || !pending)return;
                int id=revision;
                string value=text,path=source;
                int layoutSpacing=spacing;
                pending=false;rendering=true;
                try {
                    var bytes=await Task.Run(()=>MarkdownPdf.Preview(value,path,layoutSpacing));
                    if(id!=revision)return;
                    var stream=new InMemoryRandomAccessStream();
                    using(var writer=new DataWriter(stream)){
                        writer.WriteBytes(bytes);await Run<uint>(writer.StoreAsync());writer.DetachStream();
                    }
                    stream.Seek(0);
                    var pdf=await Run(PdfDocument.LoadFromStreamAsync(stream));
                    if(id!=revision)return;
                    document=pdf;
                    pages.Children.Clear();visible.Clear();empty.Text="";
                    Layout();
                }catch(Exception ex){
                    if(id==revision)Clear("预览失败："+ex.Message);
                }finally{
                    rendering=false;
                    if(pending && !delay.IsEnabled)Refresh();
                }
            }
            public void Zoom(int step){
                int current=pageWidth>0?(int)Math.Round(pageWidth*100/PagePixels):zoom==0?DefaultZoom:zoom;
                fitWidth=false;
                zoom=step==0?0:Math.Min(200,Math.Max(35,current+step*10));
                if(document==null)percent.Text=(zoom==0?DefaultZoom:zoom)+"%";
                Layout();
            }
            public void FitWidth(){
                zoom=0;fitWidth=true;
                if(document==null)percent.Text="适宽";
                Layout();
            }
            void Layout(){
                if(document==null || scroll.ViewportWidth<40)return;
                double old=pageHeight+14;
                // The default may shrink for a narrow split, but never enlarges the page.
                double limit=PagePixels*(fitWidth?200:DefaultZoom)/100.0;
                pageWidth=Math.Round(zoom==0?Math.Min(limit,scroll.ViewportWidth-28):PagePixels*zoom/100.0);
                pageHeight=Math.Round(pageWidth*297/210);
                percent.Text=Math.Round(pageWidth*100/PagePixels)+"%";
                pages.Width=Math.Max(scroll.ViewportWidth,pageWidth+28);
                pages.Height=14+Count*(pageHeight+14);
                if(old>14 && old!=pageHeight+14)
                    scroll.ScrollToVerticalOffset(scroll.VerticalOffset*(pageHeight+14)/old);
                UpdatePages();
            }
            void UpdatePages(){
                if(Count==0 || pageHeight==0 || scroll.ViewportHeight<=0)return;
                double stride=pageHeight+14;
                int start=Math.Min(Count-1,(int)(scroll.VerticalOffset/stride));
                int end=Math.Min(Count-1,(int)((scroll.VerticalOffset+scroll.ViewportHeight)/stride));
                Current=Math.Min(Count,1+(int)((scroll.VerticalOffset+scroll.ViewportHeight/2)/stride));
                if(!pending && (!rendering || visible.Count==0))state.Text=Current+" / "+Count+" 页";
                foreach(int i in visible.Keys.Where(i=>i<start || i>end).ToArray()){
                    pages.Children.Remove(visible[i]);visible.Remove(i);
                }
                for(int i=start;i<=end;i++){
                    Image image;
                    if(!visible.TryGetValue(i,out image)){
                        image=Add(pages,new Image{Stretch=Stretch.Fill});
                        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                        visible[i]=image;
                        Paint(document,i,image);
                    }
                    image.Width=pageWidth;image.Height=pageHeight;
                    Canvas.SetLeft(image,Math.Round((pages.Width-pageWidth)/2));
                    Canvas.SetTop(image,14+i*stride);
                }
            }
            async void Paint(PdfDocument pdf,int index,Image image){
                try {
                    using(var page=pdf.GetPage((uint)index))
                    using(var output=new InMemoryRandomAccessStream()){
                        await Run(page.RenderToStreamAsync(output,new PdfPageRenderOptions{DestinationWidth=1588}));
                        if(pdf!=document || image.Parent!=pages)return;
                        output.Seek(0);
                        using(var reader=new DataReader(output)){
                            uint length=await Run<uint>(reader.LoadAsync((uint)output.Size));
                            if(pdf!=document || image.Parent!=pages)return;
                            var bytes=new byte[length];reader.ReadBytes(bytes);
                            image.Source=await Task.Run(()=>{
                                var bitmap=new BitmapImage();
                                bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                                bitmap.StreamSource=new MemoryStream(bytes,false);bitmap.EndInit();bitmap.Freeze();
                                return bitmap;
                            });
                        }
                    }
                }catch(Exception ex){
                    if(pdf==document && image.Parent==pages)Clear("无法显示页面："+ex.Message);
                }
            }
            public void Focus(){scroll.Focus();}
            public void End(){scroll.ScrollToBottom();}
        }
    }
}
