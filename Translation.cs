using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace FlashKit {
    partial class Shell {
        DispatcherTimer translationDelay;
        Func<string,string,string,bool,CancellationToken,System.Threading.Tasks.Task<string>> requestTranslation=Translator.Translate;
        void CancelTranslation() {
            if(translationDelay!=null)translationDelay.Stop();
            var pending=online;
            online=null;
            if(pending!=null)pending.Cancel();
        }
        static readonly string[] languageNames={"自动检测","简体中文","英语","日语","韩语","法语","德语","西班牙语","繁体中文","俄语","葡萄牙语","意大利语"};
        static readonly string[] codes={"auto","zh-CN","en","ja","ko","fr","de","es","zh-TW","ru","pt","it"};
        static int Detect(string text){
            if(Regex.IsMatch(text,@"[\u3040-\u30ff]"))return 3;
            if(Regex.IsMatch(text,@"[\uac00-\ud7af]"))return 4;
            return Regex.IsMatch(text,@"[\u3400-\u9fff]")?1:2;
        }

        Button Choice(string[] names,Func<int> current,Action<int> select) {
            var caption=Text(names[current()],14,Blue,true);
            var line=new Canvas{Width=132,Height=34};
            Add(line,caption,11,7);
            var arrow=Add(line,Glyph("right",Blue,15),108,10);
            arrow.RenderTransform=new RotateTransform(90,7,7);
            var menu=new ContextMenu{FontSize=14,MinWidth=136};
            var btn=Click(line,()=>{menu.IsOpen=true;},Snow,Mist,"选择语言");
            menu.PlacementTarget=btn;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
            for(int n=0;n<names.Length;n++) {
                int i=n;
                var item=new MenuItem{Header=names[i],IsChecked=i==current()};
                item.Click+=delegate{select(i);};menu.Items.Add(item);
            }
            return btn;
        }
        void Translate(string seed) {
            Foot("立即翻译",false,"Ctrl + Enter");
            var delay=translationDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
            bool composing=false;
            int from=0,to=0;
            string[] targets=(string[])languageNames.Clone();targets[0]="中英互译";
            var src=Input();src.AcceptsReturn=true;src.TextWrapping=TextWrapping.Wrap;src.Text=seed;
            src.VerticalContentAlignment=VerticalAlignment.Top;src.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            var dst=Input();dst.IsReadOnly=true;dst.TextWrapping=TextWrapping.Wrap;dst.VerticalContentAlignment=VerticalAlignment.Top;
            dst.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;dst.AcceptsReturn=true;
            var left=Add(body,Field(src,337,213),26,65);
            var right=Add(body,Field(dst,337,213),385,65);
            left.Padding=right.Padding=new Thickness(13);
            var info=Add(body,Text("",13,Muted),27,296);
            var privacy=Add(body,Text("",13,Muted),27,322);
            var placeholder=Add(body,Text("输入或粘贴要翻译的文字",16,"#8994A8"),42,79);placeholder.IsHitTestVisible=false;
            var status=Add(body,Text("译文",16,"#8994A8"),401,79);status.IsHitTestVisible=false;status.Width=298;status.TextWrapping=TextWrapping.Wrap;
            Add(body,Icon("copy","复制译文",()=>Copy(dst.Text)),689,16);
            Add(body,Icon("close","清空原文",()=>{src.Clear();src.Focus();}),328,16);
            Func<int> source=()=>from==0?Detect(src.Text):from;
            Func<int> target=()=>to==0?(source()==1 || source()==8?2:1):to;
            var recovery=Add(body,Stack(),401,120);
            Action hideRecovery=()=>{recovery.Children.Clear();recovery.Visibility=Visibility.Collapsed;};
            Action schedule=()=>{
                delay.Stop();
                if(translationDelay==delay && !composing && !string.IsNullOrWhiteSpace(src.Text))delay.Start();
            };
            Action change=()=>{
                if(translationDelay!=delay)return;
                CancelTranslation();
                hideRecovery();
                placeholder.Visibility=src.Text==""?Visibility.Visible:Visibility.Hidden;
                string count=pref.Google?src.Text.Length+" / 1500 字符":System.Text.Encoding.UTF8.GetByteCount(src.Text)+" / 500 字节";
                info.Text=count+"    ·    "+(pref.Google && from==0?"自动检测":languageNames[source()])+" → "+languageNames[target()];
                privacy.Text="停顿 0.5 秒后自动发送至 "+(pref.Google?"Google 翻译":"MyMemory")+"。请勿输入敏感内容。";
                dst.Clear();status.Text="译文";
                schedule();
            };
            var selectors=Add(body,new Canvas{Width=510,Height=37},26,15);
            selectors.Background=null;
            Action setLanguages=null;
            setLanguages=()=>{
                selectors.Children.Clear();
                Add(selectors,Choice(languageNames,()=>from,i=>{from=i;setLanguages();}));
                Add(selectors,Choice(targets,()=>to,i=>{to=i;setLanguages();}),359,0);
                Add(selectors,Icon("swap","交换语言",()=>{
                    int a=source(),b=target();string translated=dst.Text,original=src.Text;
                    from=b;to=a;setLanguages();
                    if(translated!=""){src.Text=translated;delay.Stop();dst.Text=original;status.Text="";}
                }),159,1);
                change();src.Focus();
            };
            var service=Add(frame,new Canvas{Width=285,Height=40},331,19);
            Action setService=null;
            Action<bool> set=g=>{
                if(pref.Google==g)return;
                pref.Google=g;SavePref();setService();change();src.Focus();
            };
            setService=()=>{
                service.Children.Clear();
                Add(service,Btn("MyMemory",()=>set(false),121,!pref.Google));
                Add(service,Btn("Google",()=>set(true),96,pref.Google),128,0);
            };
            Action<string> offerRetry=message=>{
                status.Text=message;
                bool useGoogle=!pref.Google;
                string name=useGoogle?"Google":"MyMemory";
                recovery.Visibility=Visibility.Visible;
                if(useGoogle || System.Text.Encoding.UTF8.GetByteCount(src.Text)<=500) {
                    Add(recovery,Btn("改用 "+name+" 翻译",()=>{set(useGoogle);enter();},298,true));
                }
                if(pref.Google) {
                    Add(recovery,Btn("用 Google 网页翻译",()=>{
                        try {
                            var url=Translator.GoogleWeb(src.Text,codes[from],codes[target()]);
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
                            Conceal();
                        } catch(FormatException ex){Toast(ex.Message);}
                        catch{Toast("无法打开默认浏览器");}
                    },298),0,8);
                }
                Add(recovery,Text("点击后会将原文发送给对应服务。",13,Muted),0,11);
            };
            // IME pre-edit text can stay in the box while a candidate is being chosen.
            TextCompositionEventHandler beginComposition=(o,e)=>{composing=true;delay.Stop();};
            TextCompositionEventHandler finishComposition=(o,e)=>{
                if(!composing)return;
                composing=false;
                if(dst.Text=="" && online==null)schedule();
            };
            src.AddHandler(TextCompositionManager.PreviewTextInputStartEvent,beginComposition,true);
            src.AddHandler(TextCompositionManager.PreviewTextInputUpdateEvent,beginComposition,true);
            src.AddHandler(TextCompositionManager.PreviewTextInputEvent,finishComposition,true);
            src.LostKeyboardFocus+=delegate{if(composing){composing=false;schedule();}};
            src.TextChanged+=delegate{change();};
            enter=async ()=>{
                delay.Stop();
                if(translationDelay!=delay || composing || online!=null)return;
                if(src.Text.Trim()==""){Toast("请先输入原文");return;}
                if(!(pref.Google && from==0) && source()==target()){status.Text="原文和目标语言相同，请调整语种";return;}
                var cts=online=new CancellationTokenSource();
                hideRecovery();dst.Clear();status.Text="正在翻译…";
                try {
                    string value=await requestTranslation(src.Text,codes[pref.Google?from:source()],codes[target()],pref.Google,cts.Token);
                    if(!cts.IsCancellationRequested){dst.Text=value;status.Text="";}
                }catch(Translator.Limited ex){if(!cts.IsCancellationRequested)offerRetry(ex.Message);}
                catch(FormatException ex){if(!cts.IsCancellationRequested)status.Text=ex.Message;}
                catch{if(!cts.IsCancellationRequested)offerRetry((pref.Google?"Google":"MyMemory")+" 暂时无法翻译，请稍后重试。");}
                finally{if(online==cts)online=null;cts.Dispose();}
            };
            delay.Tick+=delegate{
                delay.Stop();
                if(translationDelay==delay && IsVisible && !string.IsNullOrWhiteSpace(src.Text))enter();
            };
            setLanguages();setService();
            Add(body,Btn("立即翻译",enter,122,true),600,298);
            src.Focus();src.CaretIndex=seed.Length;
        }
    }
}
