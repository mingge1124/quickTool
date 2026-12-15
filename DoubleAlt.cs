using System;
using System.Runtime.InteropServices;

namespace FlashKit {
    // Keep just the timing of consecutive, isolated Alt taps.
    sealed class AltTaps {
        const uint TapLimit=350, GapLimit=400;
        bool down, first;
        uint pressed, released;
        public void Reset() {down=first=false;}
        public bool Accept(bool isAlt,bool isUp,bool otherModifier,uint time) {
            if(!isAlt || otherModifier){Reset();return false;}
            if(!isUp) {
                if(!down) {
                    if(first && unchecked(time-released)>GapLimit)first=false;
                    down=true;pressed=time;
                }
                return false;
            }
            if(!down || unchecked(time-pressed)>TapLimit){Reset();return false;}
            down=false;
            if(first){first=false;return true;}
            first=true;released=time;
            return false;
        }
    }

    // RegisterHotKey cannot represent two successive modifier-only taps.
    // Never consume a keystroke. Any non-Alt event just cancels the gesture.
    sealed class DoubleAlt : IDisposable {
        delegate IntPtr Callback(int code,IntPtr message,IntPtr data);
        [DllImport("user32.dll",SetLastError=true)]
        static extern IntPtr SetWindowsHookExW(int type,Callback proc,IntPtr module,uint thread);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        readonly AltTaps taps=new AltTaps();
        readonly Callback callback;
        readonly Action trigger;
        IntPtr handle;
        public bool Enabled {get{return handle!=IntPtr.Zero;}}
        public DoubleAlt(Action trigger) {this.trigger=trigger;callback=OnKey;}
        public bool Start() {
            if(!Enabled)handle=SetWindowsHookExW(13,callback,GetModuleHandle(null),0);
            return Enabled;
        }
        public void Dispose() {
            if(Enabled)UnhookWindowsHookEx(handle);
            handle=IntPtr.Zero;taps.Reset();
        }
        IntPtr OnKey(int code,IntPtr message,IntPtr data) {
            if(code==0 && Enabled) {
                int vk=Marshal.ReadInt32(data);
                if(vk!=0xA4 && vk!=0xA5 && vk!=0x12)taps.Accept(false,false,false,0);
                else {
                    const int Shift=16,Ctrl=17,LeftWin=91,RightWin=92;
                    bool chord=GetAsyncKeyState(Shift)<0 || GetAsyncKeyState(Ctrl)<0 ||
                        GetAsyncKeyState(LeftWin)<0 || GetAsyncKeyState(RightWin)<0 ||
                        GetAsyncKeyState(vk==0xA4?0xA5:0xA4)<0;
                    bool up=(Marshal.ReadInt32(data,8)&0x80)!=0;
                    uint time=unchecked((uint)Marshal.ReadInt32(data,12));
                    if(taps.Accept(true,up,chord,time))trigger();
                }
            }
            return CallNextHookEx(handle,code,message,data);
        }
    }
}
