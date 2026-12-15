using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Threading.Tasks;

// Manual, interactive Windows regression check. Run against a hidden FlashKit window.
class FocusProbe : Form {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    readonly IntPtr target;
    static void Tap(byte key) {
        keybd_event(key,0,0,UIntPtr.Zero);
        keybd_event(key,0,2,UIntPtr.Zero);
    }
    static async Task PressAlt(){
        keybd_event(0xA4,0x38,0,UIntPtr.Zero);
        try{await Task.Delay(45);}
        finally{keybd_event(0xA4,0x38,2,UIntPtr.Zero);}
    }
    FocusProbe(IntPtr target,bool menu) {
        this.target=target;
        Text="FlashKit focus test";
        if(menu)Menu=new MainMenu(new[]{new MenuItem("&File",new[]{new MenuItem("Sample")})});
        Controls.Add(new TextBox());
        Shown+=async delegate{
            try{await Run();}catch(Exception e){Console.WriteLine(e.GetType().Name);}
            finally{Close();}
        };
    }
    async Task Run(){
        var window=AutomationElement.FromHandle(target);
        if(window.Current.Name!="闪启" || IsWindowVisible(target))return;
        Activate();SetForegroundWindow(Handle);
        await Task.Delay(250);
        if(GetForegroundWindow()!=Handle || IsWindowVisible(target)){Console.WriteLine("No test foreground");return;}
        await PressAlt();
        await Task.Delay(85);
        if(GetForegroundWindow()!=Handle)return;
        await PressAlt();
        await Task.Delay(45);
        bool active=GetForegroundWindow()==target;
        Console.WriteLine("Visible={0}, foreground={1}",IsWindowVisible(target),active);
        if(!active){
            await Task.Delay(500);
            Console.WriteLine("After retry: foreground={0}, menu host={1}",GetForegroundWindow()==target,GetForegroundWindow()==Handle);
            return;
        }
        var input=window.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
        if(input==null)return;
        var value=(ValuePattern)input.GetCurrentPattern(ValuePattern.Pattern);
        Console.WriteLine("Search focused={0}",input.Current.HasKeyboardFocus);
        if(GetForegroundWindow()!=target || value.Current.Value!="")return;
        Tap(0x37);
        await Task.Delay(180);
        bool received=value.Current.Value=="7";
        Console.WriteLine("Received first key={0}",received);
        if(GetForegroundWindow()==target && received)Tap(27);
        await Task.Delay(100);
        if(GetForegroundWindow()==target && value.Current.Value=="")Tap(27);
        await Task.Delay(100);
        if(received && !IsWindowVisible(target))Environment.ExitCode=0;
    }
    [STAThread] static void Main(string[] args){
        Environment.ExitCode=1;
        Application.Run(new FocusProbe(new IntPtr(long.Parse(args[0])),args.Length>1));
    }
}
