using System.Numerics;
using System.Runtime.InteropServices;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace Retracement;

// The notification's original layered HWND owns the artwork. This transparent
// sibling supplies only the live OS backdrop. No desktop pixels are copied.
internal sealed class NoticeGlass : Form
{
    // Windows SDK 10.0.26100.0, DispatcherQueue.h, dwmapi.h,
    // windows.ui.composition.interop.h and WinUser.h.
    [StructLayout(LayoutKind.Sequential)]
    struct QueueOptions { public int Size, ThreadType, Apartment; }
    [DllImport("CoreMessaging.dll")]
    static extern int CreateDispatcherQueueController(QueueOptions options,out IntPtr raw);
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int bytes);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICompositorDesktopInterop {
        void CreateDesktopWindowTarget(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)] bool topmost,out IntPtr result);
    }
    DispatcherQueueController? queue;
    Compositor? compositor;
    DesktopWindowTarget? target;
    SpriteVisual? visual;
    CompositionRoundedRectangleGeometry? shape;
    CompositionGeometricClip? clip;
    CompositionBackdropBrush? brush;
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{
        get{
            var p=base.CreateParams;
            // WS_EX_NOREDIRECTIONBITMAP | NOACTIVATE | TRANSPARENT | TOOLWINDOW
            p.ExStyle|=0x00200000|0x08000000|0x20|0x80;
            return p;
        }
    }
    internal NoticeGlass(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
        TopMost=true;
    }
    internal void Prepare(Size size,int radius){
        if(compositor==null){
            if(DispatcherQueue.GetForCurrentThread()==null){
                var options=new QueueOptions{Size=Marshal.SizeOf<QueueOptions>(),ThreadType=2,Apartment=0};
                Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options,out var controller));
                try{queue=MarshalInterface<DispatcherQueueController>.FromAbi(controller);}
                finally{Marshal.Release(controller);}
            }
            int enabled=1;
            Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(Handle,17,ref enabled,4)); // DWMWA_USE_HOSTBACKDROPBRUSH
            compositor=new Compositor();
            compositor.As<ICompositorDesktopInterop>().CreateDesktopWindowTarget(Handle,true,out var raw);
            try{target=MarshalInterface<DesktopWindowTarget>.FromAbi(raw);}
            finally{Marshal.Release(raw);}
            shape=compositor.CreateRoundedRectangleGeometry();
            clip=compositor.CreateGeometricClip(shape);
            brush=compositor.CreateHostBackdropBrush();
            visual=compositor.CreateSpriteVisual();
            visual.Brush=brush;visual.Clip=clip;visual.Opacity=0;
            target.Root=visual;
        }
        shape!.CornerRadius=new Vector2(radius);
        visual!.Size=shape.Size=new Vector2(size.Width,size.Height);
    }
    internal void Place(IntPtr foreground,Rectangle rect,double level){
        if(!Visible){
            Bounds=rect;
            Show();
        }
        visual!.Opacity=(float)level;
        if(!SetWindowPos(Handle,foreground,rect.X,rect.Y,rect.Width,rect.Height,0x10|0x40|0x200))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} // HTTRANSPARENT
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){
            if(target!=null)target.Root=null;
            visual?.Dispose();brush?.Dispose();clip?.Dispose();shape?.Dispose();
            target?.Dispose();compositor?.Dispose();
            if(queue!=null)_=queue.ShutdownQueueAsync();
        }
        base.Dispose(disposing);
    }
}
