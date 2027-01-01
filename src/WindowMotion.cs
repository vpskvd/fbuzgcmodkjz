using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Retracement;

internal sealed partial class Shell
{
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    enum Destination { Studio, Taskbar, Tray }
    int motionId,offset;
    bool wasMinimized,animating,trayReminderShown;
    Destination destination;
#if QA
    int motionFrames;
#endif
    // Animate a single native surface. Keep WebView layout, DPI and video size fixed.
    void SetLevel(double value,bool move){
        int next=move?(int)Math.Round((1-value)*14*DeviceDpi/96d):0;
        if(next!=offset){
            var diff=next-offset;
            offset=next;
            Top+=diff;
        }
        Opacity=value;
        edge?.BlendWith(this);
    }

    async Task EnsureStartupVisible(){
        // Never leave an invisible taskbar window if a renderer cannot post ready.
        await Task.Delay(3500);
        if(!IsDisposed&&!quitting&&!ready&&Visible&&!animating&&Opacity==0)
            Transition(Destination.Studio);
    }

    void OnWindowSize(){
        bool minimized=WindowState==FormWindowState.Minimized;
        bool restored=wasMinimized&&!minimized;
        wasMinimized=minimized;
        if(minimized){
            ++motionId;animating=false;offset=0;
            hint?.Dismiss(true);
            Send("suspend");
        }
        RefreshEdge();MemoryTarget();
        if(restored&&ready&&Visible&&!quitting){
            _=Safe(Scan);_=Safe(Poll);
            SetLevel(0,false);
            Transition(Destination.Studio);
        }
    }

    void Transition(Destination to){
        if(quitting||IsDisposed||!Visible||WindowState==FormWindowState.Minimized)return;
        if(animating&&destination==to)return;
        destination=to;
        int id=++motionId;
        animating=true;
        if(to!=Destination.Studio)hint?.Dismiss(true);
        _=RunTransition(id,to);
    }

    async Task RunTransition(int id,Destination to){
        double start=Opacity,end=to==Destination.Studio?1:0;
        bool move=!expanded&&WindowState==FormWindowState.Normal;
        try{
            if(start!=end&&!SystemInformation.HighContrast){
                var clock=Stopwatch.StartNew();
                double duration=(end==1?215:165)*Math.Max(.45,Math.Abs(end-start));
                while(clock.Elapsed.TotalMilliseconds<duration){
                    double x=Math.Min(1,clock.Elapsed.TotalMilliseconds/duration);
                    double k=end==1?1-Math.Pow(1-x,3):x*x*(3-2*x);
                    SetLevel(start+(end-start)*k,move);
#if QA
                    motionFrames++;
#endif
                    var stamp=Stopwatch.GetTimestamp();
                    if(await Task.Run(DwmFlush)!=0||Stopwatch.GetElapsedTime(stamp).TotalMilliseconds<1)await Task.Delay(8);
                    if(id!=motionId||quitting||IsDisposed)return;
                }
            }
        }catch(Exception e){Logger.Error("window transition",e);}
        if(id!=motionId||quitting||IsDisposed)return;
        animating=false;
        SetLevel(end,false);
        if(to==Destination.Taskbar)WindowState=FormWindowState.Minimized;
        else if(to==Destination.Tray){
            Send("suspend");Hide();
            if(recorder!=null && config.Notify && !trayReminderShown){
                trayReminderShown=true;
                Notice("Capture is on. Use the tray menu to stop.");
            }
        }
    }
}
