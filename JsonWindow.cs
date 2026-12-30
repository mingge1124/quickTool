using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Forms;
using System.Windows.Interop;

namespace FlashKit {
    partial class Shell {
        JsonPanel jsonView;
        Rect launcherBounds,editorBounds;
        Border editorSurface;
        Rect ScreenArea(bool fullscreen) {
            var screen=Screen.FromHandle(handle);
            var bounds=fullscreen?screen.Bounds:screen.WorkingArea;
            var transform=HwndSource.FromHwnd(handle).CompositionTarget.TransformFromDevice;
            return Rect.Transform(new Rect(bounds.X,bounds.Y,bounds.Width,bounds.Height),transform);
        }
        void SetBounds(Rect b) {
            Left=b.Left;Top=b.Top;Width=b.Width;Height=b.Height;
        }
        void OpenEditor(Grid root,double width,double height) {
            launcherBounds=new Rect(Left,Top,Width,Height);
            var area=ScreenArea(false);
            double w=Math.Min(width,area.Width), h=Math.Min(height,area.Height);
            editorBounds=new Rect(testing?Left:area.Left+(area.Width-w)/2,testing?Top:area.Top+(area.Height-h)/2,w,h);
            editorSurface=Box(16,"White",root);
            editorSurface.Effect=surface.Effect;
            editorSurface.Margin=new Thickness(20);
            Content=editorSurface;
            SetBounds(editorBounds);
        }
        void OpenJson(string seed) {
            jsonView=new JsonPanel(this);
            OpenEditor(jsonView.Root,1156,804);
            jsonView.Load(seed);
            if(seed=="" && !testing)jsonView.LoadLatest(JsonClipboard.Latest);
        }
        void ToggleEditorSize(bool full) {
            if(!full){
                editorBounds=new Rect(Left,Top,Width,Height);
                var bounds=ScreenArea(true);
                if(testing)bounds.Location=editorBounds.Location;
                SetBounds(bounds);
                editorSurface.Margin=new Thickness(0);editorSurface.CornerRadius=new CornerRadius(0);
                editorSurface.Effect=null;
            }else{
                SetBounds(editorBounds);
                editorSurface.Margin=new Thickness(20);editorSurface.CornerRadius=new CornerRadius(16);
                editorSurface.Effect=surface.Effect;
            }
        }
        void ToggleJsonSize() {
            ToggleEditorSize(jsonView.Full);
            jsonView.Full=!jsonView.Full;jsonView.SizeLabel();
        }
        void LeaveEditor() {
            if(jsonView!=null){jsonView.Dispose();jsonView=null;}
            else if(page==HttpPage)http.Hide();
            else markdown.Hide();
            editorSurface.Child=null;editorSurface=null;
            Content=surface;SetBounds(launcherBounds);
        }
    }
}
