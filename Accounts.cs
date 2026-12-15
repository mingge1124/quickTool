using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FlashKit {
    partial class Shell {
        const string Vault="accounts.dat";
        List<Token> tokens=new List<Token>();
        bool locked;
        void LoadTokens() {
            try {
                var loaded=Storage.Load<List<Token>>(Vault,true);
                foreach(var t in loaded)t.Code(0);
                tokens=loaded;
            }catch{locked=true;}
        }
        bool StoreTokens(List<Token> data) {
            if(locked)return false;
            try { Storage.Save(Vault,data,true);tokens=data;return true; }
            catch {Toast("账户未保存，请检查本机文件权限");return false;}
        }
        void Accounts() {
            Foot("添加账户");
            if(locked) {
                Add(body,Text("无法解密账户文件，请使用保存密钥时的 Windows 账户。",16,Ink,true),30,130);
                Add(body,Text("已停止写入，以保护原文件。",14,Muted),30,177);Foot("");return;
            }
            if(tokens.Count==0){AddAccount();return;}
            Add(body,Text("动态验证码",16,Ink,true),28,19);
            Add(body,Btn("添加账户",AddAccount,114,true),606,12);
            var stack=Stack();
            var scroll=Add(body,new ScrollViewer{Content=stack,Width=704,Height=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},24,63);
            var actions=new List<Action>();var updates=new List<Action<long>>();var rows=new List<Border>();
            int selected=0;
            foreach(var t in tokens.Where(t=>t.Name.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0)) {
                int index=rows.Count;
                var line=new Canvas{Width=680,Height=63};
                var row=Add(stack,Box(10,index==0?Mist:Snow,line));row.Margin=new Thickness(0,0,0,7);rows.Add(row);
                row.HorizontalAlignment=HorizontalAlignment.Left;
                Add(line,Tile(1,32),14,15);
                Add(line,Text(t.Name,16,Ink,true),60,18).Width=262;
                var code=Add(line,Text("",25,Blue,true),339,11);
                var remain=Add(line,Text("",14,Muted),515,21);
                var progress=Add(line,new Border{Height=3,Background=B(Blue),CornerRadius=new CornerRadius(2)},507,46);
                long prev=-1;
                updates.Add(sec=>{
                    long step=sec/t.Period;
                    if(step!=prev){prev=step;code.Text=t.Code(sec).Insert(t.Digits/2," ");}
                    long left=t.Period-sec%t.Period;remain.Text=left+" s";progress.Width=60.0*left/t.Period;
                    progress.Background=left<=5?Brushes.OrangeRed:B(Blue);
                });
                Action copy=()=>Copy(t.Code(TimeTool.Seconds(DateTimeOffset.UtcNow)),true);
                actions.Add(copy);
                Add(line,Icon("copy","复制验证码",copy),586,14);
                Add(line,Icon("trash","移除账户",()=>{
                    if(MessageBox.Show(this,"移除「"+t.Name+"」后将无法在此生成验证码。请确认你有其他登录方式。","移除账户",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                    var next=tokens.ToList();next.Remove(t);if(StoreTokens(next))Navigate(1);
                }),633,14);
                code.Cursor=Cursors.Hand;code.MouseLeftButtonUp+=delegate{copy();};
            }
            if(rows.Count==0){
                Add(body,Text("找不到此账户，请检查名称或添加账户。",15,Muted),28,130);enter=AddAccount;return;
            }
            Foot("复制验证码",true);
            tick=()=>{long s=TimeTool.Seconds(DateTimeOffset.UtcNow);foreach(var update in updates)update(s);};tick();
            move=d=>{
                rows[selected].Background=B(Snow);selected=(selected+d+rows.Count)%rows.Count;
                rows[selected].Background=B(Mist);rows[selected].BringIntoView();query.Focus();
            };
            enter=()=>actions[selected]();
        }
        void AddAccount(){AddAccount("");}
        void AddAccount(string uri) {
            body.Children.Clear();tick=null;move=null;Foot("保存账户");
            query.Parent.SetValue(VisibilityProperty,Visibility.Hidden);clear.Visibility=Visibility.Hidden;
            if(tokens.Count>0)back=()=>Navigate(1);
            Add(body,Text("添加动态验证码",18,Ink,true),32,21);
            Add(body,Text("输入网站提供的设置密钥或 otpauth://totp/ 链接。",14,Muted),32,59);
            Add(body,Text("账户名称",15,Ink,true),33,112);
            var name=Input();name.MaxLength=128;
            Add(body,Field(name,531,46),181,99);
            var pw=new PasswordBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,VerticalContentAlignment=VerticalAlignment.Center,FontSize=17,MaxLength=4096};
            Add(body,Text("密钥或链接",15,Ink,true),33,177);
            Add(body,Field(pw,531,46),181,165);
            Add(body,Text("使用链接时可省略名称。手动密钥默认生成 6 位验证码，每 30 秒更新。",13,Muted),181,225);
            enter=()=>{
                try {
                    var t=Token.Parse(name.Text,pw.Password);
                    if(tokens.Any(old=>old.Secret==t.Secret && old.Algorithm==t.Algorithm && old.Period==t.Period && old.Digits==t.Digits)){Toast("此密钥已添加");return;}
                    var next=tokens.ToList();next.Add(t);
                    if(StoreTokens(next)){pw.Clear();Navigate(1);Toast("已保存账户");}
                }catch(FormatException ex){Toast(ex.Message);}
                catch{Toast("请检查密钥或链接格式");}
            };
            Add(body,Btn("保存账户",enter,130,true),582,287);
            Add(body,Text("仅保存在当前 Windows 账户中",13,Muted),32,298);
            if(tokens.Count>0) Add(body,Btn("取消",back,80),490,287);
            pw.Password=uri;name.Focus();
        }
    }
}
