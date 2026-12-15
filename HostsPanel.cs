using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FlashKit {
    partial class Shell {
        HostsPanel hosts;
        sealed partial class HostsPanel {
            readonly Shell shell;
            readonly string path;
            readonly StackPanel list=Stack();
            readonly TextBlock status=Text("",13,Muted),active=Text("",14,"#008066",true);
            readonly Canvas detail=new Canvas{Width=487,Height=350};
            readonly TextBox search=Input(14);
            readonly TextBlock findHint=Text("查找 IP 或域名",13,Muted);
            readonly Grid finder=new Grid{Width=196,Height=36};
            readonly StackPanel keys=Stack(true);
            public TextBox Editor,Name;
            List<HostProfile> profiles;
            HostsDocument doc;
            HostProfile selected;
            string initialName,initialText;
            public bool Dirty {get{return Editor!=null && (Editor.Text!=initialText || Name.Text!=initialName);}}
            bool Current(HostProfile p){return p!=null && p.Id==doc.ActiveId;}
            public HostsPanel(Shell owner){
                shell=owner;
                path=shell.testing?Path.Combine(Storage.Root,"hosts.test"):HostsFile.SystemPath;
                var body=shell.body;
                shell.Foot("");
                Add(shell.footer,keys,455,13);
                var head=(Canvas)shell.frame.Children[0];
                Add(head,active,233,28).Width=188;
                Add(head,Btn("还原备份",()=>Run(Restore),96),438,19).ToolTip="还原闪启上次写入前的系统 Hosts 文件";
                Add(head,Icon("refresh","重新读取 Hosts",()=>{if(CanLeave())Run(()=>Load(null));}),546,21);
                Add(body,new Border{Width=1,Height=360,Background=B(Line)},218,0);
                Add(body,Text("环境",15,Ink,true),23,23);
                var create=Add(body,Btn("＋ 新建",()=>{if(doc!=null && CanLeave())Select(new HostProfile());},82),119,16);
                create.Height=32;
                Add(body,new ScrollViewer{Content=list,Width=204,Height=284,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto},12,60);
                Add(body,detail,239,0);
                Add(detail,status,0,321);status.Width=485;
                search.ToolTip="查找 IP 或域名，按 Enter 查找下一个";
                Add(finder,Field(search,196,36));
                search.Margin=new Thickness(0,0,28,0);
                Add(finder,findHint,13);findHint.IsHitTestVisible=false;
                search.TextChanged+=delegate{
                    findHint.Visibility=search.Text==""?Visibility.Visible:Visibility.Hidden;
                    if(showRows)FilterRows();
                };
                var next=Add(finder,Icon("search","查找下一个",Find,30));next.HorizontalAlignment=HorizontalAlignment.Right;
                next.Margin=new Thickness(0,0,4,0);
                search.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){Find();e.Handled=true;}};
                Run(()=>Load(null));
            }
            void Info(string text,bool error=false){
                status.Text=text;status.ToolTip=text;status.Foreground=B(error?"#B83542":Muted);
            }
            void Run(Action action){
                try{action();}
                catch(System.ComponentModel.Win32Exception ex){Info(ex.NativeErrorCode==1223?"已取消授权，系统 Hosts 未更改":ex.Message,true);}
                catch(Exception ex){Info(ex.Message,true);}
            }
            bool Confirm(string prompt){
                return MessageBox.Show(shell,prompt,"Hosts 管理",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
            }
            public bool CanLeave(){return !Dirty || Confirm("当前编辑尚未保存。要放弃修改吗？");}
            void Load(string id){
                var next=new HostsDocument(HostsFile.Read(path));
                var items=Storage.Load<List<HostProfile>>("hosts.json");
                if(items==null || items.Any(x=>x==null || string.IsNullOrEmpty(x.Id) || x.Text==null || x.Name==null))
                    throw new FormatException("环境配置无法读取，请检查 hosts.json");
                doc=next;profiles=items;
                var current=profiles.FirstOrDefault(Current);
                if(doc.ActiveId!=null){
                    if(current==null){
                        current=new HostProfile{Id=doc.ActiveId,Name="已启用环境"};
                        profiles.Add(current);
                    }
                    // Another editor may have changed the managed lines. Keep the live
                    // copy when switching away rather than restoring a stale draft.
                    current.Text=doc.ActiveText;
                }
                active.Text=current==null?"仅系统 Hosts 生效":"生效中  ·  "+current.Name;
                active.ToolTip=active.Text;
                Select(id==null?current:profiles.FirstOrDefault(x=>x.Id==id));
            }
            void DrawList(){
                list.Children.Clear();
                Row(null);
                foreach(var item in profiles)Row(item);
                if(profiles.Count==0){
                    var tip=Add(list,Text("新建环境后，在这里\n切换域名映射。",13,Muted),11,18);
                    tip.LineHeight=22;
                }
            }
            void Row(HostProfile item){
                bool chosen=item==selected,on=Current(item);
                var row=Add(list,new Canvas{Height=44,Width=182});
                string title=item==null?"系统 Hosts":item.Name;
                var name=Text(title,14,chosen?Blue:Ink,chosen);name.Width=item==null?154:101;
                var button=Click(name,()=>{if((item!=selected || !showRows) && CanLeave())Select(item);},
                    chosen?Mist:"Transparent",chosen?"#DFE8FF":Snow,title);
                button.Width=item==null?182:124;button.Height=39;
                Add(row,button);
                if(item==null)return;
                var toggle=Click(Text(on?"停用":"启用",13,on?"#00765C":Blue,true),
                    ()=>Run(()=>Switch(item)),on?"#DCF6EC":Snow,on?"#C5F1DF":Mist,on?"停用当前环境":"启用 "+title);
                toggle.Width=50;toggle.Height=31;
                Add(row,toggle,130,4);
                if(chosen)row.Loaded+=delegate{row.BringIntoView();};
            }
            void Select(HostProfile item,bool raw=false){
                showRows=false;
                if((item==null?"":item.Id)!=(selected==null?"":selected.Id))search.Clear();
                selected=item;
                DrawList();
                detail.Children.Clear();Add(detail,status,0,321);
                bool system=item==null,on=Current(item);
                Name=Input(15);Name.MaxLength=40;Name.Text=system?"系统 Hosts":item.Name;
                Editor=Input(15);
                Editor.Text=system?doc.SystemText:item.Text;
                initialText=Editor.Text;initialName=Name.Text;
                bool listing=!raw && (system || profiles.Contains(item));
                keys.Children.Clear();
                Add(keys,Keycap(listing?"Ctrl + E":"Ctrl + S"));Add(keys,Text(listing?"原文":"保存",13,Muted),6);
                Add(keys,Keycap("Ctrl + F"),18);Add(keys,Text("查找",13,Muted),6);
                if(listing){ShowRows();return;}
                status.FontSize=13;status.Width=485;
                if(system)Add(detail,Text("系统 Hosts",17,Ink,true),0,23);
                else{
                    var field=Add(detail,Field(Name,208,36),0,15);
                    field.ToolTip="环境名称";
                    var prompt=Add(detail,Text("环境名称，如开发环境",14,Muted),13,23);
                    prompt.IsHitTestVisible=false;
                    Name.TextChanged+=delegate{prompt.Visibility=Name.Text==""?Visibility.Visible:Visibility.Hidden;};
                    prompt.Visibility=Name.Text==""?Visibility.Visible:Visibility.Hidden;
                }
                Add(detail,finder,291,15);
                Editor.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
                Editor.VerticalContentAlignment=VerticalAlignment.Top;
                Editor.AcceptsReturn=true;Editor.AcceptsTab=false;Editor.TextWrapping=TextWrapping.NoWrap;
                Editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;Editor.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
                Add(detail,Field(Editor,487,202),0,63).Padding=new Thickness(12,10,6,8);
                var example=Add(detail,Text("127.0.0.1    api.example.test\n::1          web.example.test",14,"#8491A6"),15,76);
                example.FontFamily=Editor.FontFamily;example.IsHitTestVisible=false;
                example.Visibility=Editor.Text==""?Visibility.Visible:Visibility.Hidden;
                Editor.TextChanged+=delegate{example.Visibility=Editor.Text==""?Visibility.Visible:Visibility.Hidden;Info("有未保存的修改    ·    Ctrl + S 保存");};
                Name.TextChanged+=delegate{Info("有未保存的修改    ·    Ctrl + S 保存");};
                Add(detail,Btn("返回列表",()=>{if(CanLeave())Select(profiles.Contains(item)?item:null);},92),0,276);
                if(!system && profiles.Contains(item) && !on)Add(detail,Icon("trash","删除环境",()=>Run(Delete)),100,278);
                if(!system && !on)Add(detail,Btn("仅保存",()=>Run(()=>Save(false)),90),260,276);
                Add(detail,Btn(system?"保存系统 Hosts":on?"保存并应用":"保存并启用",()=>Run(()=>Save(true)),system?150:126,true),system?337:361,276);
                Info(system?"系统映射在各环境下都生效，编辑后需保存。":on?"当前环境已启用，保存将同步更新系统 Hosts。":"每行填写 IP 和域名，使用 # 注释。仅保存不会切换环境。");
                if(!system && !profiles.Contains(item))Name.Focus();else Editor.Focus();
            }
            void Find(){
                if(showRows){search.Focus();return;}
                if(search.Text.Length==0){search.Focus();return;}
                int at=Editor.Text.IndexOf(search.Text,Editor.SelectionStart+Editor.SelectionLength,StringComparison.OrdinalIgnoreCase);
                if(at<0)at=Editor.Text.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase);
                if(at<0){Info("未找到匹配的内容");return;}
                Editor.Select(at,search.Text.Length);Editor.Focus();
                Editor.ScrollToLine(Editor.GetLineIndexFromCharacterIndex(at));
            }
            public bool KeyPress(Key key,ModifierKeys mods){
                if(key==Key.Escape && !showRows && Editor!=null){
                    if(CanLeave())Select(profiles.Contains(selected)?selected:null);
                    return true;
                }
                if(mods!=ModifierKeys.Control || Editor==null)return false;
                if(key==Key.F){search.Focus();search.SelectAll();return true;}
                if(showRows && key==Key.E){Select(selected,true);return true;}
                if(showRows)return false;
                if(key!=Key.S && key!=Key.Enter)return false;
                Run(()=>Save(key==Key.Enter || selected==null || Current(selected)));return true;
            }
            void Write(byte[] data){
                HostsFile.Apply(path,doc.Original,data);
            }
            void Save(bool enable){
                if(selected==null){
                    Write(doc.Render(profiles.FirstOrDefault(Current),Editor.Text));
                    Load("");Info("系统 Hosts 已保存");return;
                }
                var edited=new HostProfile{Id=selected.Id,Name=Name.Text.Trim(),Text=Editor.Text.TrimEnd('\r','\n')};
                if(edited.Name=="" || edited.Name=="系统 Hosts" || profiles.Any(x=>x!=selected && x.Name.Equals(edited.Name,StringComparison.OrdinalIgnoreCase)))
                    throw new FormatException("请输入不重复的环境名称");
                HostsDocument.Validate(edited.Text);
                var changed=new List<HostProfile>(profiles);
                if(changed.Contains(selected))changed[changed.IndexOf(selected)]=edited;else changed.Add(edited);
                byte[] data=enable?doc.Render(edited):null;
                Commit(changed,data);
                Load(edited.Id);Info(enable?"已启用「"+edited.Name+"」":"已保存「"+edited.Name+"」，当前环境未切换");
            }
            void Commit(List<HostProfile> changed,byte[] data){
                Storage.Save("hosts.json",changed);
                if(data==null)return;
                try{Write(data);}
                catch{Storage.Save("hosts.json",profiles);throw;}
            }
            void Switch(HostProfile item){
                if(Dirty){Info("请先保存编辑内容，再切换环境",true);return;}
                bool off=Current(item);
                var data=doc.Render(off?null:item);
                Storage.Save("hosts.json",profiles);
                Write(data);Load(item.Id);
                Info(off?"已停用环境，仅保留系统 Hosts":"已切换到「"+item.Name+"」");
            }
            void Delete(){
                if(!Confirm("删除环境「"+selected.Name+"」及其映射？"))return;
                Storage.Save("hosts.json",profiles.Where(x=>x!=selected).ToList());Load(null);
            }
            void Restore(){
                if(doc==null || !CanLeave())return;
                if(!File.Exists(HostsFile.Backup)){Info("还没有可还原的备份");return;}
                if(!shell.testing && !Confirm("将整个系统 Hosts 还原为上次写入前的内容？当前文件将成为新备份。"))return;
                var backup=new HostsDocument(HostsFile.Read(HostsFile.Backup));
                Write(backup.Original);Load(null);Info("已还原上次写入前的系统 Hosts");
            }
        }
    }
}
