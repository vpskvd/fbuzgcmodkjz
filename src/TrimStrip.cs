using System.Drawing.Drawing2D;
using System.Text.Json;
using Windows.Media.Editing;
using Windows.Storage;

namespace Retracement;

// The child HWND owns pointer capture and paints from two cached surfaces.
// The web player consumes timestamps and reuses the same sheet behind popups.
internal sealed class TrimStrip : Control
{
    internal Action<object>? Notify;
    Bitmap? film,dimmed;
    string? encoded;
    string? cachedClip;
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
        Visible=false;film?.Dispose();film=null;dimmed?.Dispose();dimmed=null;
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
        grip=8*scale;radius=4*scale;
        minimum=m.GetProperty("minimum").GetDouble();
        if(minimum is <=0 or >1||bounds.Width<=2*grip)return;
        epoch=Read("epoch");serial=0;Sync(m);
        BackColor=Tone("surface");accent=Tone("accent");hot=Tone("hot");ink=Tone("ink");
        int token=generation;
        string identity=clip.Id+"-"+clip.Stamp;
        string key=identity+"-"+bounds.Size;
        Bounds=bounds;
        // The input surface exists immediately, including during a fullscreen
        // resize. Loading a new sheet only swaps its background.
        if(key!=cacheKey||cached==null){
            using(var interim=new Bitmap(Width,Height)){
                using(var g=Graphics.FromImage(interim)){
                    g.Clear(Color.FromArgb(43,43,56));
                    if(cachedClip==identity&&cached!=null)g.DrawImage(cached,ClientRectangle);
                }
                SetBackground(interim);
            }
            BringToFront();Show();
            var size=bounds.Size;
            Bitmap? next;
            string? pngData;
            try{
                (next,pngData)=await Task.Run(async ()=>{
                    var sheet=await BuildSheet(clip.Path,size,token);
                    if(sheet==null)return ((Bitmap?)null,(string?)null);
                    try{
                        using var png=new MemoryStream();
                        sheet.Save(png,System.Drawing.Imaging.ImageFormat.Png);
                        return (sheet,Convert.ToBase64String(png.GetBuffer(),0,(int)png.Length));
                    }catch{sheet.Dispose();throw;}
                });
            }
            catch(Exception ex){
                if(generation==token&&!IsDisposed){
                    Logger.Warn("Trim thumbnails: "+ex.Message);
                    Notify?.Invoke(new{epoch,phase="fallback"});
                }
                return;
            }
            if(next==null||generation!=token||IsDisposed){next?.Dispose();return;}
            cached?.Dispose();cached=next;cacheKey=key;cachedClip=identity;encoded=pngData;
        }
        SetBackground(cached);
        BringToFront();Show();
        Invalidate();
        Notify?.Invoke(new{epoch,phase="sheet",image=encoded,frames=FrameCount(bounds.Size)});
    }
    void SetBackground(Bitmap sheet){
        var bright=RoundedSheet(sheet,false);
        var dark=RoundedSheet(sheet,true);
        film?.Dispose();dimmed?.Dispose();
        film=bright;dimmed=dark;
    }
    static int FrameCount(Size size)=>Math.Clamp((int)Math.Round(size.Width/(size.Height*1.5),MidpointRounding.AwayFromZero),7,15);
    Bitmap RoundedSheet(Bitmap source,bool dark){
        var bmp=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(bmp);
        g.Clear(BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using var path=new GraphicsPath();
        // Explicit arcs match the grip radii at all four corners.
        float d=2*radius;
        path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d,0,d,d,270,90);
        path.AddArc(Width-d,Height-d,d,d,0,90);path.AddArc(0,Height-d,d,d,90,90);
        path.CloseFigure();
        using var texture=new TextureBrush(source,WrapMode.Clamp);
        g.FillPath(texture,path);
        if(dark){
            using var tint=new SolidBrush(Color.FromArgb(173,5,5,15));
            g.FillPath(tint,path);
        }
        return bmp;
    }
    async Task<Bitmap?> BuildSheet(string path,Size size,int token){
        var comp=new MediaComposition();
        comp.Clips.Add(await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(path)));
        var count=FrameCount(size);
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
        var before=(start,end,head);
        start=m.GetProperty("lo").GetDouble();end=m.GetProperty("hi").GetDouble();head=m.GetProperty("head").GetDouble();
        if(film!=null)Damage(before);
    }
    // A moving playhead touches just two narrow columns. A boundary also
    // changes the mask between its previous and current coordinates.
    void Damage((double start,double end,double head) old){
        void RegionAt(double from,double to,float pad){
            int x=(int)Math.Floor(X(Math.Min(from,to))-pad);
            int right=(int)Math.Ceiling(X(Math.Max(from,to))+pad);
            Invalidate(Rectangle.Intersect(ClientRectangle,new Rectangle(x,0,right-x,Height)));
        }
        if(old.start!=start)RegionAt(old.start,start,grip+2);
        if(old.end!=end)RegionAt(old.end,end,grip+2);
        if(old.head!=head){
            if(old.head>=0)RegionAt(old.head,old.head,2*scale+1);
            if(head>=0)RegionAt(head,head,2*scale+1);
        }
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
        if(!MoveTo(e.X))return;
        if(preview.ElapsedMilliseconds>=40)Publish("move");
        else if(!timer.Enabled)timer.Start();
    }
    bool MoveTo(int x){
        var before=(start,end,head);
        double t=(x-grab-grip)/Span;
        if(drag=="a"){start=Math.Clamp(t,0,Math.Max(0,end-minimum));head=-1;}
        else if(drag=="b"){end=Math.Clamp(t,Math.Min(1,start+minimum),1);head=-1;}
        else head=Math.Clamp(t,start,end);
        if(before==(start,end,head))return false;
        Damage(before);
        Update();
        return true;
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
        var g=e.Graphics;
        if(film==null||dimmed==null){g.Clear(BackColor);return;}
        float a=X(start),b=X(end),h=Height;
        var dirty=Rectangle.Intersect(e.ClipRectangle,ClientRectangle);
        if(dirty.Width<=0||dirty.Height<=0)return;
        int l=(int)Math.Floor(a),r=(int)Math.Ceiling(b);
        void Slice(Bitmap source,int left,int right){
            var region=Rectangle.Intersect(dirty,Rectangle.FromLTRB(left,0,right,Height));
            if(region.Width>0)g.DrawImage(source,region,region,GraphicsUnit.Pixel);
        }
        Slice(dimmed,0,l);Slice(film,l,r);Slice(dimmed,r,Width);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;
        using var paint=new SolidBrush(accent);
        float x0=Math.Max(dirty.Left,a),x1=Math.Min(dirty.Right,b);
        if(x1>x0){
            g.FillRectangle(paint,x0,0,x1-x0,scale);
            g.FillRectangle(paint,x0,h-scale,x1-x0,scale);
        }
        if(head>=start&&head<=end){
            float px=X(head);
            using var shade=new SolidBrush(Color.FromArgb(65,0,0,0));
            g.FillRectangle(shade,px-2*scale,scale,4*scale,h-2*scale);
            g.FillRectangle(paint,px-scale,scale,2*scale,h-2*scale);
        }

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
        if(dirty.Left<=a+1&&dirty.Right>=a-grip-1)Grip(a,true);
        if(dirty.Right>=b-1&&dirty.Left<=b+grip+1)Grip(b,false);
    }
#if QA
    internal void ProbeHead(){
        int center=Width/2;
        var button=MouseButtons.Left;
        OnMouseDown(new(button,1,center-60,Height/2,0));
        if(drag!="seek")throw new Exception("Wrong playhead target");
        var watch=System.Diagnostics.Stopwatch.StartNew();
        using var img=new Bitmap(Width,Height);
        for(int i=-59;i<=60;i++){
            int px=center+i;
            OnMouseMove(new(button,0,px,Height/2,0));
            DrawToBitmap(img,ClientRectangle);
            if(Math.Abs(X(head)-px)>.01||img.GetPixel(px,Height/2).ToArgb()!=accent.ToArgb())
                throw new Exception("Playhead pixel mismatch at "+px);
        }
        Checks.Log($"PASS 120 native playhead positions and repaints in {watch.Elapsed.TotalMilliseconds:F1} ms");
        img.Save(Path.Combine(Checks.Root,"grip-head.png"));
        OnMouseUp(new(button,1,center+60,Height/2,0));
    }
    internal void ProbeDrag(bool left){
        using var img=new Bitmap(Width,Height);
        DrawToBitmap(img,ClientRectangle);
        foreach(int col in new[]{0,Width-1})
            foreach(int row in new[]{0,Height-1})
                if(img.GetPixel(col,row).ToArgb()!=BackColor.ToArgb())throw new Exception("Film corner bleed");
        if(left)img.Save(Path.Combine(Checks.Root,"grip-all.png"));
        int x=left?4:Width-4,sign=left?1:-1;
        var button=MouseButtons.Left;
        OnMouseDown(new(button,1,x,Height/2,0));
        if(drag!=(left?"a":"b"))throw new Exception("Wrong native grip");
        double initial=X(Current);
        for(int i=1;i<=100;i++){
            OnMouseMove(new(button,0,x+sign*i,Height/2,0));
            if(Math.Abs(X(Current)-initial-sign*i)>.01)throw new Exception("Native grip lag");
        }
        DrawToBitmap(img,ClientRectangle);
        img.Save(Path.Combine(Checks.Root,left?"grip-left.png":"grip-right.png"));
        OnMouseUp(new(button,1,x+sign*100,Height/2,0));
    }
#endif
    protected override void Dispose(bool disposing){
        if(disposing){++generation;timer.Dispose();film?.Dispose();film=null;dimmed?.Dispose();dimmed=null;cached?.Dispose();cached=null;}
        base.Dispose(disposing);
    }
}
