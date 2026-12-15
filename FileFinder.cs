using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace FlashKit {
    class FileHit {
        public string FullName;
        public bool Folder;
        public string Name {get{return Path.GetFileName(FullName);}}
    }
    static class FileFinder {
        public const int Limit=300;
        public const string All="*";
        static IEnumerable<string> Roots(string scope) {
            if(scope==All) return DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed && d.IsReady).Select(d=>d.RootDirectory.FullName);
            if(scope!="")return new[]{scope};
            return new[]{
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
            }.Where(p=>!string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase);
        }
        // Windows Search supplies indexed files beyond the common folders. Always
        // scan the selected folders too so recently created files are discoverable.
        static void Indexed(string term,Func<string,bool> accept,CancellationToken ct) {
            string part=term.Split('%','_','[',']','\0').OrderByDescending(s=>s.Length).First();
            if(part.Length==0)return;
            try {
                using(var conn=new OleDbConnection("Provider=Search.CollatorDSO.1;Extended Properties='Application=Windows';"))
                using(var command=conn.CreateCommand()){
                    conn.Open();
                    command.CommandText="SELECT TOP 300 System.ItemPathDisplay FROM SYSTEMINDEX WHERE System.FileName LIKE '%"+
                        part.Replace("'","''")+"%'";
                    using(var reader=command.ExecuteReader()) {
                        while(reader.Read()){
                            ct.ThrowIfCancellationRequested();
                            string path=reader[0] as string;
                            if(!string.IsNullOrEmpty(path) && path.Length>3 && char.IsLetter(path[0]) && path[1]==':' && path[2]=='\\' && !accept(path))break;
                        }
                    }
                }
            }catch(OleDbException){}catch(InvalidOperationException){}catch(NotSupportedException){}catch(System.Runtime.InteropServices.COMException){}
        }
        public static int Find(string term,string scope,Action<FileHit[]> publish,CancellationToken ct) {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var batch=new List<FileHit>();
            var elapsed=Stopwatch.StartNew();
            Action flush=()=>{
                ct.ThrowIfCancellationRequested();
                if(batch.Count>0){publish(batch.ToArray());batch.Clear();elapsed.Restart();}
            };
            Func<string,bool> accept=path=>{
                ct.ThrowIfCancellationRequested();
                if(batch.Count>0 && elapsed.ElapsedMilliseconds>180)flush();
                if(seen.Count>=Limit)return false;
                if(Path.GetFileName(path).IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 || seen.Contains(path))return true;
                bool folder=Directory.Exists(path);
                if(!folder && !File.Exists(path))return true;
                seen.Add(path);
                batch.Add(new FileHit{FullName=path,Folder=folder});
                if(seen.Count==1 || batch.Count>=36)flush();
                return seen.Count<Limit;
            };
            if(scope=="" || scope==All){Indexed(term,accept,ct);flush();}
            var dirs=new Queue<string>(Roots(scope));
            int skipped=0;
            while(dirs.Count>0 && seen.Count<Limit) {
                ct.ThrowIfCancellationRequested();
                string dir=dirs.Dequeue();
                try {
                    foreach(var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()) {
                        if(!accept(item.FullName))break;
                        if(item is DirectoryInfo && (item.Attributes&FileAttributes.ReparsePoint)==0 &&
                           item.Name!="$Recycle.Bin" && item.Name!="System Volume Information")dirs.Enqueue(item.FullName);
                    }
                }catch(UnauthorizedAccessException){skipped++;}catch(IOException){skipped++;}
                catch(System.Security.SecurityException){skipped++;}
            }
            flush();return skipped;
        }
    }
    partial class Shell {
        sealed class FolderOwner:Forms.IWin32Window {
            public IntPtr Handle{get;private set;}
            public FolderOwner(IntPtr window){Handle=window;}
        }
        string fileScope="";
        bool choosingFolder;
        CancellationTokenSource fileSearch;
        void CancelFiles() {
            var old=fileSearch;fileSearch=null;
            if(old!=null)old.Cancel();
        }
        void OpenHit(FileHit item,bool locate) {
            try {
                if(!File.Exists(item.FullName) && !Directory.Exists(item.FullName)){Toast("该项目已移动或删除，请刷新");return;}
                if(locate)Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    "/select,\""+item.FullName+"\"");
                else Process.Start(new ProcessStartInfo(item.FullName){UseShellExecute=true});
                Conceal();
            }catch{Toast("无法打开此项目，请检查文件关联和权限");}
        }
        async void FileSearch(string term) {
            Foot("打开",true);
            Action<string> scope=s=>{fileScope=s;Redraw();query.Focus();};
            bool custom=fileScope!="" && fileScope!=FileFinder.All;
            Add(body,Btn("常用 + 索引",()=>scope(""),112,fileScope==""),22,12);
            Add(body,Btn("本机全盘",()=>scope(FileFinder.All),100,fileScope==FileFinder.All),142,12);
            var choose=Add(body,Btn("指定目录",()=>{
                using(var dialog=new Forms.FolderBrowserDialog{Description="选择文件搜索范围",ShowNewFolderButton=false}){
                    if(custom)dialog.SelectedPath=fileScope;
                    choosingFolder=true;
                    try {
                        if(dialog.ShowDialog(new FolderOwner(handle))==Forms.DialogResult.OK)scope(dialog.SelectedPath);
                    }finally{choosingFolder=false;query.Focus();}
                }
            },100,custom),250,12);
            if(custom)choose.ToolTip=fileScope;
            var status=Add(body,Text("",13,Muted),363,21);status.Width=317;status.TextAlignment=TextAlignment.Right;
            Add(body,Icon("refresh","重新搜索",()=>scope(fileScope)),691,14);
            var list=Add(body,new Canvas{Width=706,Height=286,Background=Brushes.Transparent},21,61);
            if(term.StartsWith("*."))term=term.Substring(1);
            if(term==""){
                Foot("");
                Add(list,Tile(5,56),325,50);
                var prompt=Add(list,Text("按名称搜索文件和文件夹",19,Ink,true),0,125);
                prompt.Width=706;prompt.TextAlignment=TextAlignment.Center;
                string desc=custom?fileScope:fileScope==FileFinder.All?"查找本机固定磁盘上的项目，输入更完整的名称可减少匹配。":
                    "默认搜索 Windows 索引、桌面、下载、文档和媒体文件夹。";
                var help=Add(list,Text(desc,14,Muted),0,165);help.Width=706;help.TextAlignment=TextAlignment.Center;
                var example=Add(list,Text("试试输入  合同  或  .xlsx",14,Blue),0,202);example.Width=706;example.TextAlignment=TextAlignment.Center;
                return;
            }
            var results=new List<FileHit>();
            int index=0,start=0;
            bool busy=true;
            var request=fileSearch=new CancellationTokenSource();
            int skipped=0;
            Action draw=()=>{
                list.Children.Clear();
                status.Text=(busy?"正在搜索  ·  ":"")+results.Count+" 项"+(results.Count>=FileFinder.Limit?"  ·  请缩小范围":skipped>0?"  ·  已跳过不可访问目录":"");
                if(results.Count==0) {
                    var t=Add(list,Text(busy?"正在查找…":"未找到匹配项，请更换关键词或搜索范围。",15,Muted),0,118);
                    t.Width=706;t.TextAlignment=TextAlignment.Center;
                    return;
                }
                start=Math.Max(0,Math.Min(Math.Max(start,index-4),index));
                start=Math.Min(start,Math.Max(0,results.Count-5));
                for(int i=start;i<Math.Min(start+5,results.Count);i++){
                    FileHit item=results[i];
                    var row=new Canvas{Width=698,Height=54};
                    Add(list,Box(9,i==index?Mist:"Transparent",row),0,(i-start)*57);
                    var line=new Canvas{Width=600,Height=50};
                    Add(line,Glyph(item.Folder?"folder":"file",item.Folder?"#D68B13":Blue,24),12,13);
                    Add(line,Text(item.Name,15,Ink,true),49,3).Width=544;
                    Add(line,Text(Path.GetDirectoryName(item.FullName),12,Muted),49,27).Width=544;
                    Add(row,Click(line,()=>OpenHit(item,false),"Transparent","#226995FF",item.FullName),0,1);
                    Add(row,Icon("folder","在资源管理器中定位",()=>OpenHit(item,true)),611,10);
                    Add(row,Icon("copy","复制完整路径",()=>Copy(item.FullName)),654,10);
                }
                if(results.Count>5) {
                    double h=Math.Max(12,286*5.0/results.Count);
                    Add(list,new Border{Width=3,Height=h,Background=B("#B8C8E5")},702,(286-h)*start/(results.Count-5));
                }
            };
            move=d=>{if(results.Count==0)return;index=(index+d+results.Count)%results.Count;draw();query.Focus();};
            list.MouseWheel+=(o,e)=>{if(results.Count==0)return;index=Math.Max(0,Math.Min(results.Count-1,index+(e.Delta<0?1:-1)));draw();};
            enter=()=>{if(results.Count>0)OpenHit(results[index],false);};
            status.Text="等待搜索…";
            string selectedScope=fileScope;
            try {
                await Task.Delay(280,request.Token);
                draw();
                skipped=await Task.Run(()=>FileFinder.Find(term,selectedScope,items=>{
                    Dispatcher.Invoke(new Action(()=>{
                        if(request!=fileSearch)return;
                        results.AddRange(items);draw();
                    }));
                },request.Token),request.Token);
                if(request==fileSearch){busy=false;draw();}
            }catch(OperationCanceledException){}
            catch(Exception ex){
                if(testing)Console.Error.WriteLine(ex);
                if(request==fileSearch)status.Text="搜索未完成，请更换目录重试";
            }
            finally{
                if(request==fileSearch)fileSearch=null;
                request.Dispose();
            }
        }
    }
}
