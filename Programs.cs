using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace FlashKit {
    class ProgramItem {
        public string Name,Path,Keys;
        public ProgramItem(string name,string path,string extra="") {
            Name=name;Path=path;
            string initials=Regex.Replace(name,@"(?<=[a-z])(?=[A-Z])"," ");
            initials=Regex.Replace(initials,@"([a-zA-Z])[a-zA-Z0-9]*","$1");
            Keys=(name+" "+Initials(initials)+" "+extra).ToLowerInvariant().Replace(" ","");
        }
        static string Initials(string name) {
            int[] boundaries={-20319,-20284,-19776,-19219,-18711,-18527,-18240,-17923,-17418,-16475,-16213,-15641,-15166,-14923,-14915,-14631,-14150,-14091,-13319,-12839,-12557,-11848,-11056,-10247};
            string result="";
            foreach(char c in name) {
                if(c<128){result+=c;continue;}
                byte[] b=Encoding.GetEncoding(936).GetBytes(c.ToString());
                if(b.Length!=2)continue;
                int n=b[0]*256+b[1]-65536;
                for(int i=0;i<boundaries.Length-1;i++) if(n>=boundaries[i] && n<boundaries[i+1]) {result+="abcdefghjklmnopqrstwxyz"[i];break;}
            }
            return result;
        }
    }
    partial class Shell {
        List<ProgramItem> apps=new List<ProgramItem>();
        Dictionary<string,ImageSource> iconCache=new Dictionary<string,ImageSource>();
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct FileInfoIcon {
            public IntPtr Icon;public int Index;public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Display;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string Type;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SHGetFileInfo(string file,uint attr,out FileInfoIcon info,uint size,uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        FrameworkElement AppImage(ProgramItem app,double size) {
            ImageSource image;
            if(!iconCache.TryGetValue(app.Path,out image)) {
                FileInfoIcon f=new FileInfoIcon();
                try {
                    if(!app.Path.StartsWith("shell:") && SHGetFileInfo(app.Path,0,out f,(uint)Marshal.SizeOf(f),0x100)!=IntPtr.Zero && f.Icon!=IntPtr.Zero) {
                        image=Imaging.CreateBitmapSourceFromHIcon(f.Icon,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                        image.Freeze();
                    }
                }catch{}finally{if(f.Icon!=IntPtr.Zero) DestroyIcon(f.Icon);}
                iconCache[app.Path]=image;
            }
            return image==null?(FrameworkElement)Tile(2,size):new Image{Source=image,Width=size,Height=size};
        }
        static IEnumerable<string> Links(string dir,int depth) {
            var found=new List<string>();
            try {
                if(string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return found;
                found.AddRange(Directory.GetFiles(dir,"*.lnk"));
                if(depth>0) foreach(string sub in Directory.GetDirectories(dir))
                    if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)found.AddRange(Links(sub,depth-1));
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return found;
        }
        static List<ProgramItem> Discover(List<string> user) {
            var list=new List<ProgramItem>();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string path in user) if(File.Exists(path) && Regex.IsMatch(path,@"\.(exe|lnk)$",RegexOptions.IgnoreCase)) {
                string name=Path.GetFileNameWithoutExtension(path);seen.Add(name);list.Add(new ProgramItem(name,path));
            }
            var folders=new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory};
            foreach(var folder in folders) foreach(string file in Links(Environment.GetFolderPath(folder),folder==folders[0] || folder==folders[1]?5:0)) {
                string name=Path.GetFileNameWithoutExtension(file);
                if(Regex.IsMatch(name,@"卸载|unins|remove |readme|帮助|license|documentation",RegexOptions.IgnoreCase) || !seen.Add(name)) continue;
                string extra=name=="微信"?"weixin wechat":name=="飞书"?"feishu lark":name=="Google Chrome"?"谷歌浏览器 guge":name=="Microsoft Edge"?"浏览器":name=="企业微信"?"qiyeweixin wecom":"";
                list.Add(new ProgramItem(name,file,extra));
            }
            string sys=Environment.SystemDirectory;
            list.Add(new ProgramItem("文件资源管理器",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"explorer 文档 资源管理器 zyglq"));
            list.Add(new ProgramItem("记事本",Path.Combine(sys,"notepad.exe"),"notepad jishiben"));
            list.Add(new ProgramItem("画图",Path.Combine(sys,"mspaint.exe"),"paint huatu"));
            list.Add(new ProgramItem("任务管理器",Path.Combine(sys,"taskmgr.exe"),"taskmgr task manager"));
            list.Add(new ProgramItem("命令提示符",Path.Combine(sys,"cmd.exe"),"cmd"));
            list.Add(new ProgramItem("系统计算器",Path.Combine(sys,"calc.exe"),"calc"));
            try {
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder=shell.NameSpace("shell:AppsFolder");
                foreach(dynamic item in folder.Items()) {
                    string id=item.Path,name=item.Name;
                    if(id!=null && name!=null && Regex.IsMatch(id,@"^[A-Za-z0-9_.-]+![A-Za-z0-9_.-]+$") && seen.Add(name))
                        list.Add(new ProgramItem(name,@"shell:AppsFolder\"+id));
                }
            }catch{} // Start menu shortcuts remain available without AppsFolder.
            return list;
        }
        int refreshId;
        async void RefreshApps() {
            int id=++refreshId;var paths=pref.Paths.ToList();
            try {
                var result=await Task.Run(()=>Discover(paths));
                if(id!=refreshId)return;
                apps=result;iconCache.Clear();
                if((page==2 && back==null) || (page==-1 && (choice==2 || query.Text!="")))Redraw();
            } catch{Toast("应用列表读取失败，请重新刷新");}
        }
        IEnumerable<ProgramItem> OrderedApps(string text) {
            string key=text.ToLowerInvariant().Replace(" ","");
            var common=new[]{"文件资源管理器","Google Chrome","微信","飞书","Microsoft Edge","记事本","企业微信","Visual Studio Code","WPS Office","画图","任务管理器"};
            return apps.Where(a=>a.Keys.Contains(key)).OrderBy(a=>{
                int last=pref.Recent.IndexOf(a.Path),rank=Array.IndexOf(common,a.Name);
                if(key!="" && a.Name.Equals(text,StringComparison.OrdinalIgnoreCase))return -200;
                if(last>=0)return last-100;
                if(pref.Paths.Contains(a.Path))return -60;
                return (a.Keys.StartsWith(key)?0:100)+(rank>=0?rank:20);
            }).ThenBy(a=>a.Name);
        }
        void Launch(ProgramItem a) {
            try {
                if(a.Path.StartsWith("shell:"))Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),a.Path);
                else {
                    if(!File.Exists(a.Path))throw new FileNotFoundException();
                    Process.Start(new ProcessStartInfo(a.Path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(a.Path)});
                }
                pref.Recent.Remove(a.Path);pref.Recent.Insert(0,a.Path);pref.Recent=pref.Recent.Take(24).ToList();SavePref();
                Conceal();
            } catch{Toast("启动失败，请检查应用路径或刷新列表");}
        }
        void Apps() {
            var matches=OrderedApps(query.Text.Trim()).ToList();
            Add(body,Text(query.Text==""?"本机应用  ·  "+matches.Count:"匹配应用  ·  "+matches.Count,14,Muted,true),28,21);
            Add(body,Icon("refresh","重新扫描",()=>{RefreshApps();Toast("正在刷新应用列表");}),440,13);
            Add(body,Btn("管理添加项",()=>{
                if(pref.Paths.Count==0){Toast("还没有手动添加的应用");return;}
                ManagePaths();
            },108),484,11);
            Add(body,Btn("添加应用",()=>{
                var dlg=new OpenFileDialog {Filter="Windows 应用|*.exe;*.lnk",DereferenceLinks=false};
                if(dlg.ShowDialog(this)!=true)return;
                if(!pref.Paths.Contains(dlg.FileName))pref.Paths.Add(dlg.FileName);
                SavePref();query.Clear();RefreshApps();Toast("已添加应用");
            },112,true),605,11);
            ListMatches(matches.Select(a=>new MatchItem{Program=a,Name=a.Name,Info=pref.Paths.Contains(a.Path)?"手动添加":"打开",Run=()=>Launch(a)}).ToList(),64,280);
        }
        void ManagePaths() {
            body.Children.Clear();enter=null;move=null;back=()=>Navigate(2);
            query.Parent.SetValue(VisibilityProperty,Visibility.Hidden);clear.Visibility=Visibility.Hidden;
            Add(body,Text("回车移除手动添加项，不会删除本地文件。",14,Muted),28,22);
            ListMatches(pref.Paths.Select(path=>new MatchItem{Tool=2,Name=path,Info="移除",Run=()=>{
                pref.Paths.Remove(path);SavePref();Navigate(2);RefreshApps();
            }}).ToList(),60,280);
        }
    }
}
