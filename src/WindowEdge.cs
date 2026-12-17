using System.Runtime.InteropServices;
using System.Drawing.Imaging;

namespace Retracement;

// The host region omits partial pixels. Only the fringe and shadow are
// composited, leaving the entire WebView (including video) at native resolution.
internal sealed class WindowEdge : AlphaWindow
{
    (Size,int,Color,Color,bool) key;
    int pad;

    // The host and the opening in the shadow must share the exact same pixels.
    static int Inset(int y,int radius,bool moving){
        if(y<0)return radius;
        if(y>=radius)return 0;
        double row=moving?y+.5:y;
        double border=radius-Math.Sqrt(row*(2*radius-row));
        return (int)(moving?Math.Round(border):Math.Ceiling(border));
    }
    internal static Region Shape(Size size,int radius,bool moving=false){
        var result=new Region(new Rectangle(Point.Empty,size));
        for(int y=0;y<radius;y++){
            int inset=Inset(y,radius,moving);
            foreach(int top in new[]{y,size.Height-1-y}){
                result.Exclude(new Rectangle(0,top,inset,1));
                result.Exclude(new Rectangle(size.Width-inset,top,inset,1));
            }
        }
        return result;
    }

    internal static unsafe Bitmap PaintEdge(Size size,int radius,int pad,Color left,Color right,bool moving=false){
        var b=new Bitmap(size.Width+2*pad,size.Height+2*pad,PixelFormat.Format32bppPArgb);
        var data=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.WriteOnly,b.PixelFormat);
        try{
            int w=size.Width,h=size.Height;

            for(int y=-pad;y<h+pad;y++){
                var row=(int*)((byte*)data.Scan0+(y+pad)*data.Stride);
                new Span<int>(row,w+2*pad).Clear();
                int dy=Math.Max(0,radius-Math.Min(y,h-1-y));
                int inset=Inset(Math.Min(y,h-1-y),radius,moving);
                for(int x=-pad;x<w+pad;x++){
                    if(y>=0&&y<h&&x>=inset&&x<w-inset){x=w-inset-1;continue;}
                    double dx=Math.Max(0,radius-.5-Math.Min(x,w-1-x)),v=Math.Max(0,dy-.5);
                    double d=Math.Sqrt(dx*dx+v*v)-radius;
                    // During a shell drag DWM can present the two HWNDs a frame apart.
                    // Keep the hard edge entirely on the host. Only a feathered
                    // black shadow may travel independently of it.
                    double fill=moving?0:Math.Clamp(.5-d,0,1);
                    double shade=.28*Math.Exp(-8*Math.Pow(Math.Max(0,d)/pad,2));
                    var c=x<w/2?left:right;
                    int a=(int)Math.Round(255*(fill+(1-fill)*shade));
                    row[x+pad]=(a<<24)|((int)Math.Round(fill*c.R)<<16)|((int)Math.Round(fill*c.G)<<8)|(int)Math.Round(fill*c.B);
                }
            }
        }finally{b.UnlockBits(data);}
        return b;
    }

    [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int count);
    [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr batch,IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr batch);
    bool movingPair;
    internal bool MovePair(Form owner,Point origin){
        if(movingPair||key==default||!Visible)return false;
        // Move the existing alpha fringe and the host in one window-manager batch.
        const uint flags=0x0001|0x0004|0x0010|0x0200; // NOSIZE, NOZORDER, NOACTIVATE, NOOWNERZORDER
        var batch=BeginDeferWindowPos(2);
        if(batch==IntPtr.Zero)return false;
        batch=DeferWindowPos(batch,Handle,IntPtr.Zero,origin.X-pad,origin.Y-pad,0,0,flags);
        if(batch==IntPtr.Zero)return false;
        batch=DeferWindowPos(batch,owner.Handle,IntPtr.Zero,origin.X,origin.Y,0,0,flags);
        if(batch==IntPtr.Zero)return false;
        movingPair=true;
        try{return EndDeferWindowPos(batch);}
        finally{movingPair=false;}
    }
    internal bool Fit(Form owner,int radius,Color left,Color right,bool moving=false){
        var next=(owner.Size,radius,left,right,moving);
        if(key!=next){
            pad=radius+radius/2;
            using var surface=PaintEdge(owner.Size,radius,pad,left,right,moving);
            if(!Upload(surface)){key=default;return false;}
            key=next;
            owner.Region=Shape(owner.Size,radius,moving);
            if(!DrawAt(new(owner.Left-pad,owner.Top-pad),surface.Size,(byte)Math.Round(255*owner.Opacity))){key=default;return false;}
        }
        MoveWith(owner);
        if(!Visible)Show(owner);
        return true;
    }
    internal void MoveWith(Form owner){
        if(!owner.Visible||owner.WindowState==FormWindowState.Minimized){Hide();return;}
        if(movingPair)return;
        Location=new(owner.Left-pad,owner.Top-pad);
    }
    internal void BlendWith(Form owner){
        if(!Visible||key==default)return;
        DrawAt(new Point(owner.Left-pad,owner.Top-pad),new Size(key.Item1.Width+2*pad,key.Item1.Height+2*pad),(byte)Math.Round(255*owner.Opacity));
    }
    internal void ResetEdge(){Hide();key=default;ReleaseImage();}
}
