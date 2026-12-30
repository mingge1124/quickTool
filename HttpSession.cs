using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace FlashKit {
    partial class Shell {
        sealed partial class HttpPanel {
            public void MoveToForm(){
                string url=Address.Text;
                int mark=url.IndexOf('?');
                if(mark<0 || UrlParameters.Query(url).Length==0 || url.Split('#')[0].IndexOf('?')<0){
                    Message("请先添加查询参数",true);return;
                }
                if(Payload.Text.Length!=0){Message("请求体已有内容，请先清空再转换",true);return;}
                if(Headers.Rows.Any(h=>h.Enabled && h.Key.Trim().Equals("Content-Type",StringComparison.OrdinalIgnoreCase) &&
                    !h.Value.StartsWith(HttpDraft.Types[2],StringComparison.OrdinalIgnoreCase))){
                    Message("请先取消勾选与表单类型冲突的 Content-Type 请求头",true);return;
                }
                Payload.Text=url.Split('#')[0].Substring(mark+1);
                Address.Text=HttpField.WithQuery(url,"");
                if(method.Text=="GET" || method.Text=="HEAD")method.SelectedItem="POST";
                BodyType(2);Tab(2);
                Message("参数已移至表单  ·  "+method.Text+(Address.Text==""?"  ·  请补充接口地址":""));
            }
            int ParameterTab(){
                return hasRoute && !Query.Rows.Any(r=>!r.Empty)?3:0;
            }
            void MoveToQuery(){
                var selected=Route.Rows.Where(r=>r.Enabled && !r.Empty).ToList();
                if(selected.Count==0){Message("请先勾选要转为查询参数的路由参数",true);return;}
                var remaining=Route.Rows.Where(r=>!r.Enabled && !r.Empty).ToList();
                var combined=Query.Rows.Where(r=>!r.Empty).Concat(selected).ToList();
                syncing=true;
                try{
                    string url=HttpField.WithRouteQuery(Address.Text,"");
                    Address.Text=HttpField.WithQuery(url,HttpField.Join(combined));
                    Route.Load(remaining);
                    Query.Load(combined);
                    hasRoute=remaining.Count>0;
                    Tab(0);
                    Message("已将 "+selected.Count+" 项移到 # 前，发送前请确认接口地址");
                }catch(UriFormatException){Message("参数包含无效字符",true);}
                finally{syncing=false;}
            }
            void ReadQuery(){
                placeholder.Visibility=Address.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                if(syncing)return;
                syncing=true;
                try{
                    string url=Address.Text.Split('#')[0];
                    int mark=url.IndexOf('?');
                    string fields=mark<0?"":url.Substring(mark+1);
                    Query.Load(HttpField.Parse(fields));
                    Route.Load(HttpField.Parse(UrlParameters.RouteQuery(Address.Text)));
                    bool hadRoute=hasRoute;
                    hasRoute=Route.Rows.Any(r=>!r.Empty);
                    int next=tab==0 || tab==3?ParameterTab():tab;
                    if(hadRoute!=hasRoute || next!=tab)Tab(next);
                    if(url=="" && mark<0)Message("填入 HTTP 或 HTTPS 地址后发送");
                    else if(mark==0)Message("已载入参数，请在 ? 前输入接口地址");
                    else if(hasRoute)Message("路由参数仅供前端使用，发送时只会使用 # 前的地址和查询参数");
                    else if(Address.Text.Contains("#"))Message("地址中 # 后的片段不会发送给服务器");
                    else Message("Ctrl + Enter 发送  ·  超时 30 秒  ·  不自动跟随重定向");
                }finally{syncing=false;}
            }
            void WriteQuery(bool route){
                if(syncing)return;
                syncing=true;
                try{
                    string updated=route?HttpField.WithRouteQuery(Address.Text,HttpField.Join(Route.Rows)):
                        HttpField.WithQuery(Address.Text,HttpField.Join(Query.Rows));
                    Address.Text=updated;
                    Address.CaretIndex=0;Address.ScrollToHome();
                }catch(UriFormatException){Message("参数包含无效字符",true);}
                finally{syncing=false;}
            }
            void PasteUrl(object sender,DataObjectPastingEventArgs e){
                string raw=e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if(raw==null || Busy)return;
                string text=raw.Trim();
                if(HttpDraft.IsCurl(text)){e.CancelCommand();ImportText(text);return;}
                if(Address.Text.StartsWith("?") && text.IndexOfAny(new[]{'?','#'})<0 &&
                    (text.StartsWith("http://",StringComparison.OrdinalIgnoreCase)||text.StartsWith("https://",StringComparison.OrdinalIgnoreCase))){
                    e.CancelCommand();Address.Text=text+Address.Text;Address.CaretIndex=0;return;
                }
                if(UrlParameters.Recognize(text,false) && !text.Contains("://") && !text.StartsWith("/") && !text.Contains("#")){
                    e.CancelCommand();
                    Address.Text=HttpField.WithQuery(Address.Text,UrlParameters.Query(text).Replace("&amp;","&"));
                }
            }
            void Import(){
                if(Busy)return;
                try{
                    string raw=Clipboard.GetText();
                    if(!HttpDraft.IsCurl(raw)){Message("请先复制一条 cURL 命令",true);return;}
                    ImportText(raw);
                }catch(System.Runtime.InteropServices.COMException){Message("剪贴板正忙，请重试",true);}
            }
            public void ImportText(string text){
                try{Load(HttpDraft.FromText(text));}
                catch(FormatException ex){Message(ex.Message,true);}
            }
            public void Load(HttpDraft draft){
                if(Busy)return;
                method.SelectedItem=draft.Method;
                Address.Text=draft.Url;Address.CaretIndex=0;Address.ScrollToHome();
                ReadQuery();
                Headers.Load(draft.Headers);
                Payload.Text=draft.Body;
                BodyType(draft.Kind);Tab(kind==0?ParameterTab():2);
                Last=null;ShowResponse(0);metrics.Text="等待发送";metrics.Foreground=B(Muted);
                Address.Focus();
            }
            public HttpDraft Snapshot(){
                return new HttpDraft{Method=(string)method.SelectedItem,Url=Address.Text.Trim(),Kind=kind,
                    Body=Payload.Text,Headers=Headers.Rows.Where(r=>!r.Empty).Select(r=>r.Clone()).ToList()};
            }
            void Record(HttpDraft draft,HttpResult reply){
                recent.Insert(0,draft);
                History.Items.Insert(1,reply.Code+"   "+draft.Method+"   "+draft.Url.Split('?','#')[0]);
                if(recent.Count>15){recent.RemoveAt(15);History.Items.RemoveAt(16);}
                History.Items[0]="请求历史  ·  "+recent.Count;
                History.SelectedIndex=0;
            }
            void ClearHistory(){
                recent.Clear();History.Items.Clear();History.Items.Add("请求历史");History.SelectedIndex=0;
                Message("已清空内存中的请求历史");
            }
            public void Show(string seed,bool fromParameters){
                FromParameters=fromParameters;
                var area=owner.ScreenArea(false);
                owner.OpenEditor(root,area.Width,area.Height);
                active=true;fullLabel.Text="全屏  F11";
                if(seed!=""){
                    Load(new HttpDraft());ImportText(seed);
                }
                Address.Focus();
            }
            public void Hide(){
                active=Full=false;Cancel();method.IsDropDownOpen=History.IsDropDownOpen=false;
            }
            void Back(){
                if(FromParameters)owner.Navigate(ParamsPage,Address.Text);
                else owner.Navigate(-1);
            }
            void ToggleSize(){
                owner.ToggleEditorSize(Full);Full=!Full;fullLabel.Text=Full?"退出全屏":"全屏  F11";
            }
            public bool HandleKey(Key key,ModifierKeys modifiers){
                if(method.IsDropDownOpen || History.IsDropDownOpen)return false;
                if(key==Key.F11)ToggleSize();
                else if(key==Key.Escape){
                    if(Busy)Cancel();else if(Full)ToggleSize();else Back();
                }
                else if(key==Key.L && modifiers==ModifierKeys.Control){Address.Focus();Address.SelectAll();}
                else if(key==Key.Enter && modifiers==ModifierKeys.Control){if(!Busy)SendOrCancel();}
                else return false;
                return true;
            }
            void Sending(bool running){
                sendLabel.Text=running?"取消请求":"发送";
                request.IsEnabled=method.IsEnabled=History.IsEnabled=create.IsEnabled=import.IsEnabled=!running;
                Address.IsReadOnly=running;
            }
            public void Cancel(){
                if(!Busy)return;
                var current=pending;pending=null;
                current.Cancel();Sending(false);ShowResponse(0);
                metrics.Text="已取消";metrics.Foreground=B(Muted);Message("已停止等待响应");
            }
            async void SendOrCancel(){
                if(Busy)Cancel();else await Send();
            }
            public async Task Send(){
                if(Busy || !active)return;
                var draft=Snapshot();
                using(var current=new CancellationTokenSource(TimeSpan.FromSeconds(30))){
                    pending=current;
                    Last=null;Sending(true);ShowResponse(0);
                    metrics.Text="请求中…";metrics.Foreground=B(Blue);
                    Message("正在发送 "+draft.Method+" 请求  ·  Esc 取消");
                    try{
                        var reply=await Task.Run(()=>HttpTransport.Send(draft,current.Token));
                        if(pending!=current || !active)return;
                        current.Token.ThrowIfCancellationRequested();
                        Last=reply;Record(draft,reply);
                        metrics.Text=reply.Code+" "+reply.Reason+"    ·    "+reply.Milliseconds+" ms    ·    "+
                            (reply.Truncated?"≥ ":"")+reply.Size.ToString("N0")+" B";
                        metrics.Foreground=B(reply.Code>=400?"#C0394D":reply.Code>=300?"#AC6800":"#087D61");
                        Message(reply.Truncated?"响应超过 4 MB，只显示前 4 MB":reply.Code>=300 && reply.Code<400?
                            "未跟随重定向，请在响应头中查看 Location":"响应已接收  ·  历史仅保存在本次运行的内存中");
                    }catch(Exception ex){
                        if(pending!=current || !active)return;
                        metrics.Text=current.IsCancellationRequested?"请求超时（30 秒）":"请求失败";
                        metrics.Foreground=B("#C0394D");
                        Message(current.IsCancellationRequested?metrics.Text:ex.GetBaseException().Message,true);
                    }finally{
                        if(pending==current){
                            pending=null;Sending(false);ShowResponse(0);
                            if(Last==null)blank.Text=metrics.Text;
                        }
                    }
                }
            }
        }
    }
}
