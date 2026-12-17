using System.Drawing.Drawing2D;
using System.Text.Json;
using Windows.Media.Editing;
using Windows.Storage;

namespace Retracement;

// A real child HWND owns capture. WebView supplies one thumbnail sheet per
// layout and consumes preview requests, never the active grip's coordinates.
internal sealed class TrimStrip : Control
{
    internal Action<object>? Notify;
    Bitmap? film;
    int generation;
    string? cacheKey;
    Bitmap? cached;
    double start,end,head=-1,minimum,grab;
    int epoch,serial;
    float grip,radius,scale;
    string? drag,hover;
    Color accent,hot,ink;
    readonly System.Diagnostics.Stopwatch preview=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=36};
    double Span=>Math.Max(1,Width-2*grip);
    float X(double t)=>(float)(grip+t*Span);
    public TrimStrip(){
        Visible=TabStop=false;
        SetStyle(ControlStyles.Selectable,false);
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque,true);
        timer.Tick+=(_,_)=>{timer.Stop();if(drag!=null)Publish("move");};
    }
    public void Clear(){
        ++generation;EndDrag();
        Visible=false;film?.Dispose();film=null;
        hover=null;
    }
    public async Task LayoutStrip(JsonElement m,Control web,Clip clip){
        Clear();
        int Read(string k)=>m.GetProperty(k).GetInt32();
        Color Tone(string k)=>ColorTranslator.FromHtml(m.GetProperty(k).GetString()!);
        var bounds=new Rectangle(Read("x"),Read("y"),Read("width"),Read("height"));
        if(!web.ClientRectangle.Contains(bounds)||bounds.Width is <60 or >6500||bounds.Height is <12 or >300)return;
        scale=m.GetProperty("scale").GetSingle();
        if(!float.IsFinite(scale)||scale is <.25f or >6)return;
        grip=8*scale;radius=7*scale;
        minimum=m.GetProperty("minimum").GetDouble();
        if(minimum is <=0 or >1||bounds.Width<=2*grip)return;
        epoch=Read("epoch");serial=0;Sync(m);
        BackColor=Tone("surface");accent=Tone("accent");hot=Tone("hot");ink=Tone("ink");
        int token=generation;
        string key=clip.Id+"-"+clip.Stamp+"-"+bounds.Size;
        if(key!=cacheKey||cached==null){
            var size=bounds.Size;
            Bitmap? next;
            try{next=await Task.Run(()=>BuildSheet(clip.Path,size,token));}
            catch(Exception ex){Logger.Warn("Trim thumbnails: "+ex.Message);return;}
            if(next==null||generation!=token||IsDisposed){next?.Dispose();return;}
            cached?.Dispose();cached=next;cacheKey=key;
        }
        film=(Bitmap)cached.Clone();
        Bounds=bounds;
        BringToFront();Show();
    }
    async Task<Bitmap?> BuildSheet(string path,Size size,int token){
        var comp=new MediaComposition();
        comp.Clips.Add(await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(path)));
        var count=Math.Clamp((int)Math.Round(size.Width/(size.Height*1.5)),7,15);
        Bitmap? sheet=new Bitmap(size.Width,size.Height);
        try{
            using var g=Graphics.FromImage(sheet);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            for(int i=0;i<count;i++){
                if(Volatile.Read(ref generation)!=token)return null;
                var at=TimeSpan.FromSeconds(comp.Duration.TotalSeconds*(i+.5)/count);
                using var thumb=await comp.GetThumbnailAsync(at,0,size.Height*2,VideoFramePrecision.NearestFrame);
                using var input=thumb.AsStreamForRead();
                using var img=Image.FromStream(input);
                int x=size.Width*i/count,w=size.Width*(i+1)/count-x;
                float zoom=Math.Max((float)w/img.Width,(float)size.Height/img.Height);
                var rect=new Rectangle(x,0,w,size.Height);
                g.DrawImage(img,rect,(img.Width-w/zoom)/2,(img.Height-size.Height/zoom)/2,w/zoom,size.Height/zoom,GraphicsUnit.Pixel);
            }
            var result=sheet;sheet=null;return result;
        }finally{sheet?.Dispose();}
    }
    public void Sync(JsonElement m){
        if(drag!=null||m.GetProperty("epoch").GetInt32()!=epoch||m.GetProperty("serial").GetInt32()!=serial)return;
        start=m.GetProperty("lo").GetDouble();end=m.GetProperty("hi").GetDouble();head=m.GetProperty("head").GetDouble();
        if(film!=null)Invalidate();
    }
    string Target(double x){
        double a=Math.Abs(x-X(start)+grip/2),b=Math.Abs(x-X(end)-grip/2);
        return Math.Min(a,b)>grip?"seek":a<=b?"a":"b";
    }
    double Current=>drag=="a"?start:drag=="b"?end:head;
    void Publish(string phase){
        timer.Stop();preview.Restart();
        Notify?.Invoke(new{epoch,serial,phase,id=drag,at=Current});
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left||drag!=null||film==null)return;
        drag=Target(e.X);hover=drag;serial++;
        grab=drag=="seek"?0:e.X-X(Current);
        Capture=true;
        MoveTo(e.X);
        Publish("begin");
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(drag==null){
            string next=Target(e.X);
            if(next!=hover){hover=next;Cursor=hover=="seek"?Cursors.Hand:Cursors.SizeWE;Invalidate();}
            return;
        }
        if((e.Button&MouseButtons.Left)==0){EndDrag();return;}
        MoveTo(e.X);
        if(preview.ElapsedMilliseconds>=40)Publish("move");
        else if(!timer.Enabled)timer.Start();
    }
    void MoveTo(int x){
        double t=(x-grab-grip)/Span;
        if(drag=="a"){start=Math.Clamp(t,0,Math.Max(0,end-minimum));head=-1;}
        else if(drag=="b"){end=Math.Clamp(t,Math.Min(1,start+minimum),1);head=-1;}
        else head=Math.Clamp(t,start,end);
        // Present the selected range before notifying the player, with no tween.
        Invalidate();Update();
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);if(drag==null){hover=null;Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(drag!=null&&e.Button==MouseButtons.Left){MoveTo(e.X);EndDrag();}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);if(!Capture)EndDrag();
    }
    void EndDrag(){
        if(drag==null)return;
        Publish("end");drag=null;hover=null;Capture=false;Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(BackColor);
        if(film==null)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;
        float a=X(start),b=X(end),h=Height;
        using var frame=new GraphicsPath();
        frame.AddRoundedRectangle(new RectangleF(0,0,Width,h),new SizeF(radius,radius));
        using var image=new TextureBrush(film,WrapMode.Clamp);
        g.FillPath(image,frame);
        using var dim=new SolidBrush(Color.FromArgb(173,5,5,15));
        g.SetClip(frame);
        g.FillRectangle(dim,0,0,a,h);g.FillRectangle(dim,b,0,Width-b,h);
        using var paint=new SolidBrush(accent);
        g.FillRectangle(paint,a,0,b-a,scale);
        g.FillRectangle(paint,a,h-scale,b-a,scale);
        if(head>=start&&head<=end){
            float px=X(head);
            using var shade=new SolidBrush(Color.FromArgb(65,0,0,0));
            g.FillRectangle(shade,px-2*scale,scale,4*scale,h-2*scale);
            g.FillRectangle(paint,px-scale,scale,2*scale,h-2*scale);
        }
        g.ResetClip();
        void Grip(float x,bool left){
            bool selected=hover==(left?"a":"b");
            using var bg=new SolidBrush(selected?hot:accent);
            using var mark=new SolidBrush(Color.FromArgb(selected?242:166,ink));
            using var path=new GraphicsPath();
            var state=g.Save();
            g.TranslateTransform(x,0);
            if(!left)g.ScaleTransform(-1,1);
            path.AddArc(-grip,0,radius*2,radius*2,180,90);
            path.AddLine(0,0,0,h);
            path.AddArc(-grip,h-radius*2,radius*2,radius*2,90,90);
            path.CloseFigure();g.FillPath(bg,path);
            float len=scale*(selected?18:12);
            g.FillRectangle(mark,-grip/2-scale,(h-len)/2,2*scale,len);
            g.Restore(state);
        }
        Grip(a,true);Grip(b,false);
    }
#if QA
    internal void ProbeDrag(bool left){
        int x=left?4:Width-4,sign=left?1:-1;
        var button=MouseButtons.Left;
        OnMouseDown(new(button,1,x,Height/2,0));
        if(drag!=(left?"a":"b"))throw new Exception("Wrong native grip");
        double initial=X(Current);
        for(int i=1;i<=100;i++){
            OnMouseMove(new(button,0,x+sign*i,Height/2,0));
            if(Math.Abs(X(Current)-initial-sign*i)>.01)throw new Exception("Native grip lag");
        }
        using var img=new Bitmap(Width,Height);
        DrawToBitmap(img,ClientRectangle);
        img.Save(Path.Combine(Checks.Root,left?"grip-left.png":"grip-right.png"));
        OnMouseUp(new(button,1,x+sign*100,Height/2,0));
    }
#endif
    protected override void Dispose(bool disposing){
        if(disposing){++generation;timer.Dispose();film?.Dispose();film=null;cached?.Dispose();cached=null;}
        base.Dispose(disposing);
    }
}
