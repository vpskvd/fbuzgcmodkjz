using System.Drawing.Drawing2D;
using System.Text.Json;

namespace Retracement;

internal sealed class TrimStrip : Control
{
    internal Action<object>? Notify;
    Color track;
    double start,end,head=-1,minimum,grab;
    int epoch,serial;
    float grip,scale;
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
        EndDrag();Visible=false;hover=null;
    }
    public void LayoutStrip(JsonElement m,Control web){
        Clear();
        int Read(string k)=>m.GetProperty(k).GetInt32();
        Color Tone(string k)=>ColorTranslator.FromHtml(m.GetProperty(k).GetString()!);
        var bounds=new Rectangle(Read("x"),Read("y"),Read("width"),Read("height"));
        if(!web.ClientRectangle.Contains(bounds)||bounds.Width is <60 or >6500||bounds.Height is <12 or >300)return;
        scale=m.GetProperty("scale").GetSingle();
        if(!float.IsFinite(scale)||scale is <.25f or >6)return;
        grip=8*scale;
        minimum=m.GetProperty("minimum").GetDouble();
        if(minimum is <=0 or >1||bounds.Width<=2*grip)return;
        epoch=Read("epoch");serial=0;Sync(m);
        BackColor=Tone("surface");accent=Tone("accent");hot=Tone("hot");ink=Tone("ink");
        track=Tone("track");
        Bounds=bounds;BringToFront();Show();Invalidate();
    }
    public void Sync(JsonElement m){
        if(drag!=null||m.GetProperty("epoch").GetInt32()!=epoch||m.GetProperty("serial").GetInt32()!=serial)return;
        var before=(start,end,head);
        start=m.GetProperty("lo").GetDouble();end=m.GetProperty("hi").GetDouble();head=m.GetProperty("head").GetDouble();
        if(Visible)Damage(before);
    }
    // A moving playhead touches just two narrow columns. A boundary also
    // changes the fill between its previous and current coordinates.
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
        if(e.Button!=MouseButtons.Left||drag!=null)return;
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
        using var bg=new SolidBrush(BackColor);
        g.FillRectangle(bg,e.ClipRectangle);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        void Pill(Color color,float x,float width,float height,float radius){
            float y=(Height-height)/2,d=Math.Min(width,2*radius);
            if(d<=0)return;
            using var p=new GraphicsPath();
            p.AddArc(x,y,d,d,180,90);
            p.AddArc(x+width-d,y,d,d,270,90);
            p.AddArc(x+width-d,y+height-d,d,d,0,90);
            p.AddArc(x,y+height-d,d,d,90,90);
            p.CloseFigure();
            using var brush=new SolidBrush(color);
            g.FillPath(brush,p);
        }
        float a=X(start),b=X(end);
        Pill(track,grip,(float)Span,6*scale,3*scale);
        using var fill=new SolidBrush(accent);
        g.FillRectangle(fill,a,Height/2f-3*scale,b-a,6*scale);
        void Handle(float x,string side){
            bool active=(drag??hover)==side;
            Pill(active?hot:accent,x,grip,18*scale,3*scale);
            Pill(ink,x+3*scale,2*scale,(active?10:7)*scale,scale);
        }
        Handle(a-grip,"a");Handle(b,"b");
        if(head>start&&head<end){
            Pill(BackColor,X(head)-2*scale,4*scale,24*scale,2*scale);
            Pill(accent,X(head)-scale,2*scale,22*scale,scale);
        }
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
        if(disposing)timer.Dispose();
        base.Dispose(disposing);
    }
}
