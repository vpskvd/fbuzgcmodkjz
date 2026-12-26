using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
namespace Retracement;
internal sealed partial class Shell{
    protected override bool ShowWithoutActivation=>Environment.GetCommandLineArgs().Contains("--away");
    internal static bool Comparing=>Environment.GetCommandLineArgs().Contains("--compare");
    internal async Task LayoutPreview(){
        tray.Visible=false;
        for(int i=0;i<60&&!ready;i++)await Task.Delay(100);
        if(!ready||core==null)return;
        await Task.Delay(650);
        await core.ExecuteScriptAsync("change('captureTarget','SpecificWindows');document.title='Layout preview';$('#arm').disabled=true;");
        Text="Retracement · Layout preview";
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="ShowWindow")]
    static extern bool RestoreWithoutActivation(IntPtr hwnd,int command);

    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int NativeWindowStyle(IntPtr hwnd,int index);
    async Task TestTransitions(){
        async Task Settled(){
            for(int i=0;animating&&i<120;i++)await Task.Delay(16);
            if(animating)throw new Exception("Stuck transition");
        }
        await Settled();
        if(Opacity!=1||offset!=0)throw new Exception("Startup surface");
        if((NativeWindowStyle(Handle,-16)&0xA0000)!=0xA0000)throw new Exception("Missing taskbar styles");
        var monitor=new Rectangle(0,0,1920,1080);
        foreach(var area in new[]{new Rectangle(0,0,1920,1032),new Rectangle(0,48,1920,1032),new Rectangle(48,0,1872,1080),new Rectangle(0,0,1872,1080)}){
            var cursor=new Point(area.Left>0?22:1902,area.Top>0?25:1052);
            var menuSize=new Size(190,243);
            var point=TrayPopup.Placement(monitor,area,cursor,menuSize,8);
            if(!area.Contains(new Rectangle(point,menuSize)))throw new Exception("Tray over taskbar");
        }
        var iconPoint=new Point(1390,1055);
        var popup=TrayPopup.Placement(monitor,new Rectangle(0,0,1920,1032),iconPoint,new Size(170,208),8);
        if(popup.X+85!=iconPoint.X||popup.Y+208!=1024)throw new Exception("Popup not above tray icon");
        using var shape=Region!.Clone();
        using var graphics=CreateGraphics();
        var enter=Message.Create(Handle,0x231,IntPtr.Zero,IntPtr.Zero);
        WndProc(ref enter);
        if(edge?.Visible!=true)throw new Exception("Missing drag shadow");
        if(!shape.Equals(Region!,graphics))throw new Exception("Window region changed on drag entry");
        var shadowOrigin=edge.Location;var dragStartAt=Location;Location=dragStartAt+new Size(10,10);
        if(edge.Location!=shadowOrigin+new Size(10,10))throw new Exception("Drag shadow not tracking");
        var rectPtr=System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
        try{
            for(int i=1;i<=16;i++){
                var p=dragStartAt+new Size(i*3,i);
                System.Runtime.InteropServices.Marshal.StructureToPtr(new Rectangle(p.X,p.Y,p.X+Width,p.Y+Height),rectPtr,false);
                var moving=Message.Create(Handle,0x216,IntPtr.Zero,rectPtr);
                WndProc(ref moving);
                if(moving.Result==IntPtr.Zero||Location!=p||edge.Location!=shadowOrigin+new Size(i*3,i))throw new Exception("Unpaired drag");
            }
        }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(rectPtr);}
        Location=dragStartAt;
        var leave=Message.Create(Handle,0x232,IntPtr.Zero,IntPtr.Zero);
        WndProc(ref leave);
        if(edge?.Visible!=true)throw new Exception("Missing edge");
        if(!shape.Equals(Region!,graphics))throw new Exception("Window region changed on drag exit");
        Checks.Log("PASS shell capabilities, four work area edges and native drag lifecycle");
        var origin=Location;
        Checks.Log($"Startup frames {motionFrames}, OS animation preference {SystemInformation.IsMinimizeRestoreAnimationEnabled}");
        motionFrames=0;
        var minimize=Message.Create(Handle,0x112,new IntPtr(0xF020),IntPtr.Zero);
        WndProc(ref minimize);
        await Settled();
        if(WindowState!=FormWindowState.Minimized||edge?.Visible==true)throw new Exception("Minimize did not complete");
        int down=motionFrames;motionFrames=0;
        RestoreWithoutActivation(Handle,4);
        await Task.Delay(50);await Settled();
        if(WindowState!=FormWindowState.Normal||Opacity!=1||offset!=0||Location!=origin||edge?.Visible!=true)throw new Exception($"Restore {WindowState} alpha {Opacity}, offset {offset}, {origin} to {Location}");
        Checks.Log($"PASS taskbar and restore, {down} / {motionFrames} submitted frames, origin retained");
        if(!SystemInformation.HighContrast){
            if(down<2||motionFrames<2)throw new Exception("Missing taskbar transition");
            Transition(Destination.Taskbar);
            await Task.Delay(46);
            Transition(Destination.Studio);
            await Settled();
            if(WindowState!=FormWindowState.Normal||Opacity!=1||Location!=origin)throw new Exception("Reversed transition");
            Checks.Log("PASS interrupted minimize returned to original position");
        }
        ToTray();await Settled();
        if(Visible||edge?.Visible==true)throw new Exception("Tray surface visible");
        Show();Transition(Destination.Studio);await Settled();
        if(!Visible||Opacity!=1||Location!=origin||edge?.Visible!=true)throw new Exception("Tray restore");
        Checks.Log("PASS tray hide and restore");
    }
    // Compare fine stripes with a broad black/white divide on our own test
    // surface. A simple translucent overlay would preserve both contrasts.
    sealed class NoticePattern:Form{
        protected override bool ShowWithoutActivation=>true;
        public NoticePattern(){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;TopMost=true;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Color.Black);
            g.FillRectangle(Brushes.White,Width/2,0,Width/2,Height);
            for(int i=Width/3;i<Width*2/3;i+=4){
                g.FillRectangle(Brushes.White,i,0,2,Height);
                g.FillRectangle(Brushes.Black,i+2,0,2,Height);
            }
        }
        public (int fine,int broad) Contrast(int row){
            using var line=new Bitmap(Width,1);
            using(var g=Graphics.FromImage(line))g.CopyFromScreen(Left,Top+row,0,0,line.Size);
            int[] middle=Enumerable.Range(Width/2-28,56).Select(i=>(int)line.GetPixel(i,0).R).ToArray();
            return (middle.Max()-middle.Min(),line.GetPixel(Width*5/6,0).R-line.GetPixel(Width/6,0).R);
        }
    }
    async Task TestGlass(){
        double scale=double.Parse(await core!.ExecuteScriptAsync("devicePixelRatio"),System.Globalization.CultureInfo.InvariantCulture);
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        using var pattern=new NoticePattern();
        pattern.Bounds=new Rectangle(work.Right-(int)(360*scale),work.Top,(int)(360*scale),(int)(125*scale));
        pattern.Show();await Task.Delay(240);
        int row=(int)(22*scale);
        var before=pattern.Contrast(row);
        if(before.fine<220||before.broad<220)throw new Exception("Test surface obscured");
        await core.ExecuteScriptAsync("desktopNotice({text:'Capture is on. Use the tray menu to stop.'})");
        await Task.Delay(650);
        var after=pattern.Contrast(row);
        Checks.Log($"Glass fine/broad contrast {before} -> {after}");
        if(desktopCard?.Visible!=true||after.fine>10||after.broad<8)throw new Exception("Expected live backdrop blur");
        desktopCard.Dismiss(true);
        Checks.Log("PASS desktop glass");
    }
    internal async Task Snapshots(bool small){
        var watchTime=Stopwatch.StartNew();
        try{
            async Task<string> Js(string expression)=>await core!.ExecuteScriptAsync(expression);
            async Task Wait(string expression){
                for(int i=0;i<100;i++){if(core!=null && await Js(expression)=="true")return;await Task.Delay(70);}
                throw new Exception("Timeout "+expression+" "+(core==null?"null":await Js("document.body.innerText.slice(0,350)")));
            }
            await Wait("!!document.querySelector('#clock')");
            Checks.Log("First home "+Program.SinceStart.ElapsedMilliseconds+" ms; hotkey registered "+registered);
            if(ShowWithoutActivation)await TestTransitions();
            if(small)Size=new(776,540);
            await Js("window.errors=[];addEventListener('error',e=>errors.push(e.message));");
            async Task Snap(string id,string code=""){
                if(code!="")await Js(code);
                await Task.Delay(360);
                await Js("document.getAnimations().forEach(x=>x.finish())");
                string name=(small?"s-":"")+id;
                using var f=File.Create(Path.Combine(Checks.Root,name+".png"));
                await core!.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
                Checks.Log(name+" "+await Js("JSON.stringify([innerWidth,innerHeight,document.querySelector('main').scrollWidth,document.querySelector('main').scrollHeight,$$('.control>span:first-child,.navgroup button,.setting button,.toolbar button,.control button,.segments button,.field>.trim,.strip button').filter(n=>n.scrollWidth>n.clientWidth+1).map(n=>n.textContent),errors])"));
            }
            await Js("document.getAnimations().forEach(x=>x.finish())");
            if(Environment.GetCommandLineArgs().Contains("--glass")){await TestGlass();Checks.Log("UI DONE");return;}
            if(Environment.GetCommandLineArgs().Contains("--voice")){
                if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA)throw new Exception("Expected STA");
                var names=ReplayEngine.EnumerateMicrophones();
                var worker=await Task.Run(ReplayEngine.EnumerateMicrophones);
                if(!names.SequenceEqual(worker))throw new Exception("STA/MTA device mismatch");
                foreach(var name in names){
                    var check=new Settings{RecordMicrophone=true,Microphone=name,CaptureTarget="SpecificWindows"};
                    check.CheckHardware();
                }
                Checks.Log("PASS STA/MTA enumeration and named device validation, count "+names.Count);
                await Js("go('settings','audio')");
                await Wait("hw.mics.length==="+names.Count);
                await Js("if(!draft.recordMicrophone)$('[data-key=recordMicrophone]').click()");
                await Wait("!!$('[data-key=microphone]').closest('.setting').nextElementSibling.querySelector('[data-slide=micSuppression]')&&draft.micSuppression===0");
                await Js("window.level=$('[data-slide=micSuppression]');level.value=75;level.dispatchEvent(new Event('input',{bubbles:true}))");
                await Wait("dirty&&draft.micSuppression===75&&$('[data-key=micSuppression]').value==='75'");
                await Js("$('[data-key=recordMicrophone]').click()");
                await Wait("!$('[data-slide=micSuppression]')&&!$('[data-key=microphone]')&&!!$('[data-do=hardware]')");
                await Js("$('[data-key=recordMicrophone]').click()");
                await Wait("$('[data-slide=micSuppression]').value==='75'&&$$('[data-key=micSuppression]').length===1");
                await Js("window.num=$('[data-key=micSuppression]');num.value=110;finishNumber(num)");
                await Wait("num.value==='75'&&draft.micSuppression===75");
                await Js("num.value=80;finishNumber(num);if(hw.mics.length)change('microphone',hw.mics[0]);$('.commitKey').click()");
                await Wait("!dirty&&!applying&&cfg.micSuppression===80&&cfg.recordMicrophone");
                if(Store.Read<Settings>("settings").MicSuppression!=80)throw new Exception("Saved suppression");
                await Js("$('#toast').replaceChildren();go('settings','audio')");
                await Wait("$('[data-slide=micSuppression]').value==='80'&&!!$('.setting .slide .unit')&&!errors.length");
                await Wait("getComputedStyle($('[data-slide=micSuppression]')).backgroundImage.includes('linear-gradient')");
                await Snap("voice");
                Checks.Log("PASS noise slider, numeric bounds, mic toggle, save and reload");
                Checks.Log("UI DONE");return;
            }
            if(Environment.GetCommandLineArgs().Contains("--motion")){
                await Wait("clips.length>=2");
                await Js("window.events=[];document.addEventListener('animationstart',e=>events.push(e.animationName));window.escKey=()=>document.body.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));");
                foreach(var fav in new[]{false,true}){
                    await Js("onlyStar="+(fav?"true":"false")+";stars=[clips[0].id];go('library');window.keep=[$('.heading'),$('.strip'),$('.foot'),$('#results'),$('.poster')];$('.poster').click()");
                    await Wait("video?.readyState>=2&&!!$('.preview:not([hidden])')");
                    if(!fav){
                        await Js("video.pause();window.imageNode=$('.preview');$('[data-do=beginEdit]').click()");
                        await Wait("editing&&nativeShown&&$$('.edge-grip').length===4&&imageNode===$('.preview')");
                        await Snap("handles");
                        foreach(var side in new[]{"w","e","n","s"}){
                            await Js("resetEdit()");
                            var pt=JsonSerializer.Deserialize<double[]>(await Js("(()=>{const b=$('[data-side="+side+"]').getBoundingClientRect();return [b.x+b.width/2,b.y+b.height/2]})()"))!;
                            foreach(string type in new[]{"mousePressed","mouseMoved","mouseReleased"}){
                                int delta=type=="mousePressed"?0:36;
                                double x=pt[0]+(side=="w"?delta:side=="e"?-delta:0),y=pt[1]+(side=="n"?delta:side=="s"?-delta:0);
                                await core!.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x,y,button="left",buttons=type=="mouseReleased"?0:1,clickCount=1}));
                            }
                            await Wait(side is "w" or "e"?"crop.width<video.videoWidth&&crop.height===video.videoHeight":"crop.height<video.videoHeight&&crop.width===video.videoWidth");
                        }
                        Checks.Log("PASS pointer dragging on all four crop midpoints");
                        await Js("resetEdit()");
                        await Js("for(const s of 'nwes')adjust(crop,s,s==='w'?100:-100,s==='n'?100:-100)");
                        await Wait("crop.x===100&&crop.y===100&&crop.width===video.videoWidth-200&&crop.height===video.videoHeight-200");
                        await Js("setAspect(16/9);adjust(crop,'w',200,0)");
                        await Wait("crop.x===200&&Math.abs(crop.width/crop.height-16/9)<.001&&Math.abs(crop.y*2+crop.height-video.videoHeight)<.001");
                        await Js("$('[data-do=return]').click()");
                        await Wait("$('dialog').open&&events.includes('modal-in')");
                        await Js("$('dialog').dispatchEvent(new Event('cancel',{cancelable:true}))");
                        await Wait("!$('dialog').open&&editing&&events.includes('modal-out')");
                        await Js("escKey()");
                        await Wait("!editing&&!!video&&imageNode===$('.preview')&&!!$('.deck').swapMotion");
                        await Js("editMode(true);$('[data-do=endEdit]').click()");
                        await Wait("!editing&&!!video");
                        Checks.Log("PASS crop edges, locked aspect, stable preview, modal, editor Esc and Cancel");
                    }
                    await Task.Delay(350);
                    await Js("events.length=0;"+(fav?"escKey()":"$('[data-do=return]').click()"));
                    await Wait("page==='library'&&!leavingPlayer&&keep.every(n=>n.isConnected)");
                    Checks.Log("Exit animations "+await Js("JSON.stringify(events)"));
                    await Wait("events.includes('movie-out')&&!events.includes('arrive')&&!events.includes('depart')&&!errors.length");
                    Checks.Log("PASS static library and player exit "+(fav?"Favorites via Esc":"All Clips via Library"));
                }
                await Js("$('.poster').click()");
                await Wait("video?.readyState>=2");
                await Js("editMode(true);$('[data-do=return]').click()");
                await Wait("$('dialog').open");
                await Js("events.length=0;$('[data-do=accept]').click()");
                await Wait("page==='library'&&!leavingPlayer&&onlyStar&&events.includes('movie-out')&&events.includes('modal-out')");
                Checks.Log("PASS close-editor confirmation returns to Favorites");
                await Js("$('.poster').click()");
                await Wait("video?.readyState>=2");
                await Js("editMode(true);setAspect(1);trim(true,.3);trim(false,1.4);send('full')");
                await Wait("full&&nativeShown");
                await Js("$('[data-do=export]').click()");
                await Wait("page==='library'&&!full&&!onlyStar&&!leavingPlayer&&!exporting&&!errors.length");
                if(lastFile==null||!File.Exists(lastFile))throw new Exception("Missing fullscreen export");
                Checks.Log("PASS fullscreen Save, MP4 and return to window");
                Checks.Log("UI DONE");return;
            }
            if(Environment.GetCommandLineArgs().Contains("--cadence")){
                await Wait("clips.length>=2");
                for(int index=0;index<2;index++){
                    await Js($"player(clips[{index}],false);video.muted=true");
                    await Wait("video.readyState>=2&&!video.paused");
                    foreach(var layout in new[]{"window","full","edit"}){
                        if(layout=="full"){await Js("send('full')");await Wait("full");}
                        if(layout=="edit"){await Js("send('exitFull')");await Wait("!full");await Js("editMode(true)");await Wait("stripReady");}
                        await Js("video.pause();video.currentTime=0");
                        await Wait("!video.seeking&&video.readyState>=2");
                        await Task.Delay(350);
                        if(layout=="window")await Snap("native-"+index);
                        await Js("window.baseQuality=video.getVideoPlaybackQuality();video.play()");
                        await Task.Delay(1450);
                        Checks.Log(layout+" [width, seconds, total, dropped] "+await Js("(()=>{const q=video.getVideoPlaybackQuality();return [video.videoWidth,video.currentTime,q.totalVideoFrames-baseQuality.totalVideoFrames,q.droppedVideoFrames-baseQuality.droppedVideoFrames]})()"));
                    }
                    await Js("go('library',null,true)");
                }
                Checks.Log("UI DONE");return;
            }
            if(Environment.GetCommandLineArgs().Contains("--grips")){
                await Wait("clips.length>0");
                if(small)await Js("change('theme','light')");
                await Js("player(clips[0],true);video.muted=true");
                await Wait("editing&&video.duration>0&&nativeShown");
                for(int n=0;n<150&&!trimStrip.Visible;n++)await Task.Delay(50);
                if(!trimStrip.Visible)throw new Exception("Native timeline unavailable");
                await Wait("getComputedStyle($('.frames')).borderRadius==='4px'&&getComputedStyle($('#a')).borderTopLeftRadius==='3px'&&getComputedStyle($('#b')).borderTopRightRadius==='3px'");
                Checks.Log("PASS matching 4 px film and grip radii "+trimStrip.BackColor);
                trimStrip.ProbeDrag(true);await Wait("lo>0&&!scrub");
                trimStrip.ProbeDrag(false);await Wait("hi<video.duration&&!scrub");
                trimStrip.ProbeHead();
                await Wait("!scrub&&video.paused&&!video.seeking&&Math.abs((video.currentTime/video.duration-.5)*stripWidth-60)<1.1");
                Checks.Log("PASS native grips "+await Js("JSON.stringify([lo,hi,stripSerial,errors])"));
                await Js("send('full')");
                await Wait("full&&nativeShown&&stripWidth>700");
                for(int n=0;n<150&&(!trimStrip.Visible||trimStrip.Width<700);n++)await Task.Delay(50);
                if(!trimStrip.Visible||trimStrip.Width<700)throw new Exception("Fullscreen native timeline unavailable");
                await Js("resetEdit();window.inFullSurface=video.getBoundingClientRect().toJSON()");
                await Task.Delay(60);
                trimStrip.ProbeDrag(true);await Wait("!scrub&&Math.abs(lo*stripWidth/video.duration-100)<1.1");
                trimStrip.ProbeDrag(false);await Wait("!scrub&&Math.abs((1-hi/video.duration)*stripWidth-100)<1.1");
                trimStrip.ProbeHead();await Wait("!scrub&&Math.abs((video.currentTime/video.duration-.5)*stripWidth-60)<1.1");
                await Wait("JSON.stringify(inFullSurface)===JSON.stringify(video.getBoundingClientRect().toJSON())");
                Checks.Log("PASS native fullscreen "+trimStrip.Width);
                await Js("send('exitFull')");await Wait("!full");
                Checks.Log("UI DONE");return;
            }
            await Snap("home");
            if(!small){
                await Wait("innerWidth===800&&innerHeight===638&&$('main').scrollHeight===$('main').clientHeight&&$('.sourceGroup').offsetWidth===124");
                await Js("window.backupStats=stats;stats={active:true,method:1,encoder:4,frames:373,dropped:0,ms:6220,bytes:13824000};running=true;state='recording';update()");
                await Wait("$('#sessionState').closest('.control').dataset.help.includes('373 frames')&&$('#alert').offsetHeight===0");
                await Snap("statusHelp","describe($('#sessionState').closest('.control'))");
                await Js("hideTip();window.rowPositions=()=>$$('.workspace .control').map(x=>x.getBoundingClientRect().top).join();window.wasAt=rowPositions();stats.audioHr=1;state='waiting for game';update()");
                await Wait("$('#alert').offsetHeight===0&&!$('#alert').textContent&&$('#clock').textContent==='00:00'&&$('[data-do=save]').disabled&&wasAt===rowPositions()&&$('#sessionState').textContent==='Waiting For Game'");
                Checks.Log("PASS waiting for game leaves all replay rows in place");
                await Js("state='recording';stats.audioHr=0;stats.micHr=1;update()");
                await Wait("$('#alert').offsetHeight>0&&$('#alert').textContent.includes('Microphone')&&$('main').scrollHeight===$('main').clientHeight");
                await Snap("audioFault");
                await Js("stats=backupStats;state='stopped';running=false;update()");
                Checks.Log("PASS 800x638, compact selector, status details and visible audio warning without overflow");
            }
            await Snap("indicator","$('#live').hidden=false;$('#live').innerHTML='<span>Recording</span>'");
            await Js("statusLabel()");
            await Wait("[400,500,600].every(w=>document.fonts.check(w+' 13px Retracement'))&&getComputedStyle(document.body).fontFamily.startsWith('Retracement')&&getComputedStyle(document.body).textRendering.toLowerCase()==='geometricprecision'");
            Checks.Log("PASS static Noto Sans Regular, Medium and SemiBold with geometric precision");


            void MenuImage(string name){
                BuildMenu();
                if(menu.Renderer is not TrayRenderer renderer||!renderer.Ready(menu.DeviceDpi))throw new Exception("Tray text bitmap unavailable");
                menu.Size=menu.GetPreferredSize(Size.Empty);menu.PerformLayout();
                using var image=new Bitmap(menu.Width,menu.Height);
                menu.Items[menu.Items.Count-1].Select();
                menu.DrawToBitmap(image,new Rectangle(Point.Empty,menu.Size));
                image.Save(Path.Combine(Checks.Root,name+".png"));
            }
            MenuImage("tray");
            if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
                if(borderResult!=0)throw new Exception("DWM border was not disabled");
                Checks.Log("PASS DWMWA_COLOR_NONE");
            }
            Checks.Log("Motion baseline "+await Js("JSON.stringify([matchMedia('(prefers-reduced-motion: reduce)').matches,getComputedStyle($('#arm'),'::after').transitionDuration,document.visibilityState])"));
            await Js("window.keyTest=(key,extras)=>!document.dispatchEvent(new KeyboardEvent('keydown',{key,...extras,bubbles:true,cancelable:true}))");
            await Wait("keyTest('Tab')&&keyTest('Tab',{shiftKey:true})&&keyTest('Alt',{altKey:true})&&!keyTest('s',{altKey:true})&&!keyTest('x',{})");
            if(RegisterHotKey(Handle,72,1|0x4000,121)){
                UnregisterHotKey(Handle,72);
                Checks.Log("PASS Windows registered and released Alt+F10");
            }else Checks.Log("Alt+F10 unavailable on host, Win32 "+System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            Checks.Log("PASS Tab / Shift+Tab / bare Alt navigation blocked and Alt combinations allowed");
            if(await Js("errors.length")!="0")throw new Exception("Key test raised "+await Js("errors.join()"));
            Checks.Log("fonts "+await Js("JSON.stringify([...document.fonts].map(f=>[f.family,f.weight,f.status]))"));
            await Js("window.field=k=>document.querySelector('[data-key='+k+']').nextElementSibling; window.pick=i=>choices.children[i].click();");
            // Sample live frames before any screenshot helper can finish transitions.
            await Js("""
                window.framesFor=(name,read,duration=530)=>{
                  const start=performance.now(), values=[];window[name]=null;
                  const frame=()=>{
                    values.push(read());
                    if(performance.now()-start<duration)requestAnimationFrame(frame);
                    else window[name]=[values.length,new Set(values).size,Math.min(...values),Math.max(...values)]
                  };
                  frame()
                };
                window.motionOn=motionTime('--page')>0;
                window.oldRail=$('nav [data-do=library]');
                window.cursorToggle=$('[data-key=captureCursor]');
                cursorToggle.focus();
                framesFor('knob',()=>Number(new DOMMatrixReadOnly(getComputedStyle(cursorToggle,'::after').transform).m41.toFixed(2)));
                cursorToggle.click()
                """);
            await Wait("!!window.knob");
            Checks.Log("Switch frames, distinct, min, max "+await Js("knob"));
            await Wait("(!motionOn||knob[1]>2)&&getComputedStyle(cursorToggle).outlineStyle==='none'&&getComputedStyle(cursorToggle).boxShadow==='none'");
            await Js("cursorToggle.click();field('frameRate').click();framesFor('listFade',()=>+getComputedStyle(choices).opacity);");
            await Wait("!!window.listFade");
            Checks.Log("List frames, distinct, min, max "+await Js("listFade"));
            await Wait("(!motionOn||listFade[1]>2)&&getComputedStyle(field('frameRate')).outlineStyle==='none'&&choices.offsetHeight===105");
            await Js("keyTest('End');keyTest('Enter')");
            await Wait("!activeChoice&&draft.frameRate===120&&field('frameRate').innerText==='120 FPS'");
            await Js("field('frameRate').click();pick(1);field('encoderChoice').click();pick(2)");
            await Wait("draft.frameRate===60&&draft.encoderChoice==='Software'");
            await Js("field('encoderChoice').click();pick(0);field('captureMethod').click();pick(1);");
            await Wait("draft.captureMethod==='Wgc'");
            await Js("field('captureMethod').click();pick(0);field('captureMonitorIndex').click();keyTest('Escape')");
            await Wait("!activeChoice && !dirty");
            Checks.Log("PASS selectors, arrows, Escape and neutral focus");
            await Js("""
                framesFor('branch',()=>$('#collections').getBoundingClientRect().height,750);
                oldRail.click();
                window.routeFrames=[];
                window.viewportBefore=$('main').getBoundingClientRect().height;
                window.viewportDuring=[];
                if (transition)transition.ready.then(()=>{window.viewportDuring=[$('main').getBoundingClientRect().height,getComputedStyle($('main')).viewTransitionName,parseFloat(getComputedStyle(document.documentElement,'::view-transition-group(studio)').height)]})
                document.addEventListener('animationstart',e=>{if(e.pseudoElement?.includes('view-transition'))routeFrames.push(e.animationName)})
                """);
            await Wait("!!window.branch&&page==='library'&&!transition");
            Checks.Log("Branch frames, distinct, min, max, transition events "+await Js("[branch,routeFrames]"));
            await Wait("(!motionOn||branch[1]>2)&&oldRail.isConnected&&!$('#collections').inert&&$('nav [aria-current]').dataset.do==='allClips'&&!$('#filter')");
            await Js("oldRail.click()");
            await Wait("!$('#collections').inert&&$('#collections').offsetHeight>60&&$('nav [aria-current]').dataset.do==='allClips'");
            Checks.Log("PASS active Library remains expanded on a second click");
            await Js("$('nav [data-do=home]').click()");
            await Wait("!!$('#clock')&&!transition&&$('#collections').offsetHeight===0&&oldRail.isConnected");
            Checks.Log("PASS rail persistence and collapse");
            Checks.Log("Transition height "+await Js("[viewportBefore,viewportDuring]"));
            await Wait("!motionOn || !document.startViewTransition || (viewportDuring[0]===viewportBefore&&viewportDuring[1]==='studio'&&Math.abs(viewportDuring[2]-viewportBefore)<1)");
            await Snap("insideHint","describe($('#arm').closest('.control'))");
            await Wait("$('#tip canvas')?.width===Math.round(270*devicePixelRatio)");
            await Wait("Math.abs($('#tip').getBoundingClientRect().left+10-$('#arm').closest('.surface').getBoundingClientRect().right-15)<1");
            await Js("hideTip()");
            await Snap("quality","field('qualityPreset').dispatchEvent(new MouseEvent('click',{bubbles:true,detail:1}))");
            await Wait("Math.abs(choices.getBoundingClientRect().top+choices.offsetHeight/2-field('qualityPreset').getBoundingClientRect().top-field('qualityPreset').offsetHeight/2)<1");
            await Wait("$$('select').every(el=>el.hidden&&el.nextElementSibling.matches('.field'))&&choices.querySelectorAll('[aria-selected=true]').length===1&&!choices.querySelector('svg')");
            await Wait("getComputedStyle(choices.querySelector('[aria-selected=true]')).textShadow!=='none'&&getComputedStyle(choices.querySelector('[aria-selected=true]')).backgroundColor==='rgba(0, 0, 0, 0)'");
            var hoverLast=JsonSerializer.Deserialize<double[]>(await Js("(()=>{const r=choices.querySelector('[aria-selected=false]').getBoundingClientRect();return [r.x+12,r.y+12]})()"))!;
            await core!.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseMoved",x=hoverLast[0],y=hoverLast[1]}));
            await Wait("Array.from(choices.children).filter(row=>getComputedStyle(row).backgroundColor!=='rgba(0, 0, 0, 0)').length===1&&!!choices.querySelector('[aria-selected=false]:hover')");
            await Snap("choiceHover");
            var selectedRow=JsonSerializer.Deserialize<double[]>(await Js("(()=>{const r=choices.querySelector('[aria-selected=true]').getBoundingClientRect();return [r.x+12,r.y+12]})()"))!;
            await core!.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseMoved",x=selectedRow[0],y=selectedRow[1]}));
            await Wait("!!choices.querySelector('[aria-selected=true]:hover')&&getComputedStyle(choices.querySelector('[aria-selected=true]')).backgroundColor!=='rgba(0, 0, 0, 0)'");
            await Js("window.dispatchEvent(new Event('blur'));document.dispatchEvent(new KeyboardEvent('keydown',{key:'Meta',metaKey:true,bubbles:true}));document.dispatchEvent(new KeyboardEvent('keydown',{key:'S',metaKey:true,shiftKey:true,bubbles:true}));");
            await Wait("!!activeChoice&&!choices.hidden&&!choices.inert");
            Checks.Log("PASS listbox retains state on simulated snipping shortcut and loss of focus");
            Checks.Log("PASS centered custom listbox and hidden native surfaces");
            await Js("pick(2)");
            await Wait("draft.qualityPreset==='High'&&field('qualityPreset').innerText==='High'");
            await Snap("help","describe(field('qualityPreset').closest('.control'))");
            if(!File.Exists(Path.Combine(Checks.Root,"quality-hint.png"))||hint?.Visible!=true)throw new Exception("Native tooltip not rendered");
            var workspace=new Rectangle(0,0,1920,1080);
            var card=new Size(266,90);
            var placed=RowHint.PlaceCard(workspace,1360,322,card,10,5,21);
            var edge=RowHint.PlaceCard(workspace,1918,1030,card,10,5,21);
            if(placed.X+10!=1365||placed.Y+55!=322||edge.X+276>1920||edge.Y+100>1009)throw new Exception("Hint bounds");
            Checks.Log("PASS right-edge hint and constrained fallback");
            await Js("hideTip()");
            await Snap("source","field('captureTarget').click()");
            if(hint?.Visible==true)throw new Exception("Native tooltip did not close");
            Checks.Log("PASS owned tooltip window shown and dismissed");
            await Js("closeChoices()");
            await Wait("$('.mark').complete&&$('.mark').naturalWidth===144&&!!$('.commitKey')&&!$('.user')&&!$('#apply')&&cfg.captureTarget==='Display'");
            if(Region==null||Region.IsVisible(1,1)||Region.IsVisible(3,3)||!Region.IsVisible(8,8)||this.edge?.Visible!=true)throw new Exception("Window shape");
            using(var sample=WindowEdge.PaintEdge(Size,16,24,frameLeft,frameRight)){
                var pixel=sample.GetPixel(28,28);
                if(pixel.A==0||pixel.A==255||sample.GetPixel(60,60).A!=0)throw new Exception("Window edge coverage");
            }
            await Wait("$('[data-key=reserveGb]').closest('.control').textContent.trim()==='Reserve'");
            Checks.Log("PASS antialiased corners and Reserve label, Khanda emblem and default Display");
            await Js("window.queryTerm=q=>{finder();$('#find').value=q;$('#find').dispatchEvent(new InputEvent('input'))}");
            await Snap("searchBar","finder()");
            await Js("""
                window.searchAligned=()=>{
                  const btn=$('[data-do=closeFind]'), r=btn.getBoundingClientRect(), box=$('#find').getBoundingClientRect(), svg=btn.querySelector('svg').getBoundingClientRect();
                  return r.width===r.height&&Math.abs(r.top-box.top-5)<.51&&Math.abs(box.bottom-r.bottom-5)<.51&&Math.abs(box.right-r.right-5)<.51&&
                    Math.abs(svg.top+svg.height/2-r.top-r.height/2)<.51&&Math.abs(svg.left+svg.width/2-r.left-r.width/2)<.51
                }
                """);
            Checks.Log("Search geometry "+await Js("[$('#find'),$('[data-do=closeFind]'),$('[data-do=closeFind] svg')].map(e=>{const b=e.getBoundingClientRect();return [b.x,b.y,b.width,b.height]})"));
            await Wait("searchAligned()");
            Checks.Log("PASS centered search close target and icon with 5 px insets");
            await Wait("$('#find').placeholder==='Search'&&$('#find').offsetHeight===36&&$('#find').offsetWidth===innerWidth-$('#rail').offsetWidth-28");
            await Js("dismiss()");
            await Snap("find","queryTerm('fps')");
            await Wait("searchAligned()");
            await Wait("found[0].name==='Frame Rate'&&ranked('qualty')[0].name==='Quality'&&ranked('microphne')[0].name==='Microphone'&&ranked('check update')[0].name==='Check Update'");
            await Js("queryTerm('theme');$('#matches button').click()");
            await Wait("tab==='app'&&page==='settings'&&!$('#preferences').inert&&!transition");
            await Js("$('nav [data-do=settings]').click()");
            await Wait("tab==='app'&&!$('#preferences').inert&&$('#preferences').offsetHeight>85");
            await Js("$('nav [data-do=library]').click()");
            await Wait("!$('#collections').inert&&$('#preferences').inert&&!transition");
            await Js("$('nav [data-do=settings]').click()");
            await Wait("tab==='games'&&!$('#preferences').inert&&$('#collections').inert&&!transition");
            Checks.Log("PASS ranked settings, alias, typo, jump and persistent settings branch");
            await Snap("games","dismiss();go('settings','games')");
            await Snap("gameFields","change('captureTarget','SpecificWindows');go('home')");
            await Wait("$$('.workspace .surface').every(el=>el.offsetWidth===$('.workspace .surface').offsetWidth)&&$$('.field span').every(el=>el.scrollWidth<=el.clientWidth+1)");
            await Wait("$$('.control').every(el=>{const [a,b]=Array.from(el.children,x=>x.getBoundingClientRect());return Math.abs(a.top+a.height/2-b.top-b.height/2-(el.lastElementChild.dataset.do==='save'?1:0))<.55})");
            Checks.Log("PASS symmetric columns and aligned control centers");
            await Task.Delay(750);
            await Wait("dirty&&cfg.captureTarget==='Display'&&draft.captureTarget==='SpecificWindows'&&$('.commitKey.pending')===null&&getComputedStyle($('.commitKey')).color===getComputedStyle(document.body).color");
            await Js("$('.commitKey').click()");
            await Wait("!dirty&&!busy&&cfg.captureTarget==='SpecificWindows'");
            if(Store.Read<Settings>("settings").CaptureTarget!="SpecificWindows")throw new Exception("Target not persisted");
            Checks.Log("PASS manual target commit after draft delay");
            await Js("""
                window.stable=[$('.workspace'),$('nav'),$('.toolbar'),field('qualityPreset'),$('#arm')];
                window.saveY=$('main').scrollTop;window.savedTop=field('qualityPreset').getBoundingClientRect().top;
                $('#toast').replaceChildren();window.pageChanges=0;
                $('.commitKey').click();
                window.monitorSave=new MutationObserver(()=>pageChanges++);
                monitorSave.observe($('#view'),{childList:true});
                framesFor('saveOpacity',()=>+getComputedStyle($('#view')).opacity,620)
                """);
            await core!.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","""{"type":"keyDown","key":"s","code":"KeyS","modifiers":2,"windowsVirtualKeyCode":83}""");
            await core!.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","""{"type":"keyUp","key":"s","code":"KeyS","modifiers":2,"windowsVirtualKeyCode":83}""");
            await Wait("!busy&&!dirty&&!!window.saveOpacity&&!applying&&!$('#toast').textContent");
            await Wait("!pageChanges&&stable.every(el=>el.isConnected)&&!transition&&saveOpacity[2]===1&&saveY===$('main').scrollTop&&field('qualityPreset').getBoundingClientRect().top===savedTop");
            Checks.Log("PASS clean Save and Ctrl+S silent, stable DOM, scroll and field Y, opacity samples "+await Js("saveOpacity"));
            await Js("monitorSave.disconnect()");
            await Snap("applied");
            await Js("$('#toast').replaceChildren();go('home',null,true);field('captureTarget').click();pick(0)");
            await Wait("draft.captureTarget==='Display'&&!!field('captureMethod')");
            await Js("field('captureTarget').click();pick(1)");
            await Wait("draft.captureTarget==='SpecificWindows'&&!dirty");
            await Snap("audio","go('settings','audio',true)");
            if(await Js("hw.perApp&&!!$('.segments')")=="true"){
                await Js("""
                  window.sourceTabs=$('.segments');
                  framesFor('thumbMotion',()=>new DOMMatrix(getComputedStyle(sourceTabs,'::before').transform).m41);
                  sourceTabs.lastElementChild.click()
                """);
                await Wait("!!window.thumbMotion&&sourceTabs.isConnected&&draft.systemAudioMode==='SelectedApps'&&!!$('#audioExe')&&(!motionOn||thumbMotion[1]>2)");
                Checks.Log("PASS audio selection motion "+await Js("thumbMotion"));
                await Js("""
                   window.micBefore=$('[data-key=recordMicrophone]');
                   window.audioField=$('#audioExe');audioField.value='keep.exe';
                   $('[data-do=hardware]').click()
                """);
                await Wait("!micBefore.isConnected&&audioField.isConnected&&audioField.value==='keep.exe'");
                Checks.Log("PASS refresh microphone list with Select Apps open retains unfinished text");
                await Js("sourceTabs.firstElementChild.click()");
                await Wait("draft.systemAudioMode==='All'&&!$('#audioExe')&&!dirty");
            }
            await Snap("microphone","if(!draft.recordMicrophone)$('[data-key=recordMicrophone]').click()");
            await Snap("device","field('microphone').click()");
            await Js("pick(choices.children.length-1)");
            await Wait("draft.microphone===$('[data-key=microphone]').value");
            await Js("field('microphone').click();pick(0)");
            await Js("closeChoices();$('[data-key=recordMicrophone]').click()");
            await Snap("storage" ,"go('settings','storage')");
            await Snap("app","go('settings','app')");
            await Js("$('[data-do=pick]').click();keyTest('Control',{ctrlKey:true})");
            await Wait("picking&&$('[data-do=pick]').textContent==='Ctrl +'");
            await Js("keyTest('Shift',{ctrlKey:true,shiftKey:true})");
            await Wait("$('[data-do=pick]').textContent==='Ctrl + Shift +'");
            await Js("document.dispatchEvent(new KeyboardEvent('keyup',{key:'Shift',ctrlKey:true,bubbles:true}))");
            await Wait("$('[data-do=pick]').textContent==='Ctrl +'");
            await Js("keyTest('Escape')");
            await Wait("!picking&&!dirty");
            await Js("$('[data-do=pick]').click();keyTest('Alt',{altKey:true})");
            await Wait("picking&&$('[data-do=pick]').textContent==='Alt +'");
            await Js("keyTest('F10',{keyCode:121,altKey:true})");
            await Wait("!picking&&draft.hotkeyVk===121&&draft.hotkeyModifiers===1&&keyNames(draft).join(' + ')==='Alt + F10'");
            await Js("beginPrefs(tab);paintPrefs();enableApply()");
            Checks.Log("PASS Alt + F10 in picker, held shortcut modifiers, key release and cancel");
            await Js("""
                window.beforeRelease=release;window.beforeStat=stats;window.beforeRun=running;
                window.updateRequests=[];window.realPost=chrome.webview.postMessage;
                chrome.webview.postMessage=function(msg){if(msg.op==='update')updateRequests.push(msg);else realPost.call(this,msg)};
                release={available:true,version:'1.4.7',message:'v1.4.7'};running=true;stats={ms:5000};
                paintUpdate();enableApply();$('[data-do=update]').click();
                running=false;$('[data-do=update]').click();
                chrome.webview.postMessage=realPost;running=beforeRun;stats=beforeStat
                """);
            await Wait("!$('dialog').open&&updateRequests.length===2&&updateRequests[0].capture==='save'&&updateRequests[1].capture==='off'&&updateRequests.every(x=>x.version==='1.4.7')");
            await Js("showUpdateProgress({label:'Downloading',percent:53,cancelable:true})");
            await Wait("$('dialog progress').value===53&&!$('[data-do=cancelUpdate]').disabled");
            await Snap("updateProgress");
            await Js("showUpdateProgress({label:'Installing Update',percent:-1,cancelable:false})");
            await Wait("$('dialog progress').hidden&&$('[data-do=cancelUpdate]').disabled");
            await Js("showUpdateProgress(null);release=beforeRelease;paintUpdate();update()");
            await Wait("!$('dialog').open&&!$('dialog').hasAttribute('data-update')");
            Checks.Log("PASS one-click update with and without capture, progress, cancel state and dismissal");
            if(Environment.GetCommandLineArgs().Contains("--check-release")){
                await Js("$('[data-do=checkUpdate]').click()");
                await Wait("!!release.message&&!release.pending");
                Checks.Log("Manual release response "+await Js("release.message"));
                await Snap("release");
            }
            if(!small)await Wait("document.querySelector('main').scrollHeight===document.querySelector('main').clientHeight");
            await Wait("!$('[data-key=still]')&&!$('[data-key=dense]')&&!$('[data-do=\"section:kit\"]')&&$('[data-do=checkUpdate]')!==null");
            await Js("window.themeAnchor=$('[data-key=notify]');$('[data-do=\"set:theme:light\"]').click();window.themeAnims=document.getAnimations().filter(x=>x.transitionProperty==='border-bottom-color').length");
            await Wait("!themeAnims&&themeAnchor.isConnected&&draft.theme==='light'&&!dirty");
            await Snap("lightApp");MenuImage("lightTray");
            await Snap("light","go('home')");
            await Snap("lightOptions","field('frameRate').click()");
            await Js("closeChoices();change('theme','dark');change('captureTarget','Display');$('.commitKey').click()");
            await Wait("cfg.captureTarget==='Display'&&cfg.theme==='dark'&&!dirty");
            Checks.Log("PASS in-place theme swap, no transitional borders, restored Display");
            await Js("""
              window.typeNumber=(el,v,finish='blur')=>{
               el.focus();el.value=v;el.dispatchEvent(new Event('input',{bubbles:true}));
               if(finish==='blur')el.blur();else el.dispatchEvent(new KeyboardEvent('keydown',{key:finish,bubbles:true}))
              };
              window.durationBox=$('[data-key=replayDurationSeconds]');
              typeNumber(durationBox,'127','Enter');typeNumber(durationBox,'');
              typeNumber(durationBox,'13','Escape');typeNumber(durationBox,'9999')
            """);
            await Wait("draft.replayDurationSeconds===127&&durationBox.value==='127'&&$('[data-slide=replayDurationSeconds]').value==='127'");
            await Js("typeNumber(durationBox,cfg.replayDurationSeconds);go('settings','storage');window.reserveBox=$('[data-key=reserveGb]');typeNumber(reserveBox,'0');typeNumber(reserveBox,'')");
            await Wait("draft.reserveGb===0&&reserveBox.value==='0'");
            await Js("typeNumber(reserveBox,cfg.reserveGb);go('home')");
            await Wait("!dirty");
            Checks.Log("PASS cleared duration, zero reserve, undo, Enter and slider synchronization");
            await Js("change('replayDurationSeconds',3)");
            await Task.Delay(650);
            await Wait("dirty&&!!invalidDraft()&&!$('[data-do=revert]').hidden");
            await Js("$('[data-do=revert]').click()");
            await Wait("!dirty&&draft.replayDurationSeconds===cfg.replayDurationSeconds");
            Checks.Log("PASS invalid input and revert");
            if(index.Count>0){
                await Js("$('[data-do=library]').click()");
                await Wait("!!document.querySelector('.poster img')");
                await Js("$('#toast').replaceChildren()");
                await Snap("library");
                await Js("pending.add('no-longer-indexed');send('meta',{id:'no-longer-indexed'})");
                await Wait("!pending.has('no-longer-indexed')&&!details.has('no-longer-indexed')");
                await Js("window.retryId=clips[0].id;details.set(retryId,{id:retryId,error:true});drawClips();send('scan')");
                await Wait("!!details.get(retryId)?.poster&&!!$('.poster img')");
                await Js("$('#toast').replaceChildren()");
                Checks.Log("PASS metadata queue releases stale requests, refresh retries failed thumbnails");
                await Wait("getComputedStyle($('.poster img')).objectFit==='cover'&&getComputedStyle($('.poster')).borderTopWidth==='0px'&&getComputedStyle($('#results')).scrollbarWidth==='none'");
                await Wait("gameName('counter-strike global offensive')==='CS:GO'&&gameName('counter-strike 2')==='CS2'&&gameName('Grand Theft Auto V Enhanced')==='GTA V'&&gameName('grand theft auto vi')==='GTA VI'&&gameName('wuthering waves')==='WUWA'&&gameName('zenless zone zero')==='ZZZ'&&gameTerms('counter-strike 2').includes('Counter-Strike 2')");
                Checks.Log("PASS edge-to-edge thumbnails, no border, scroll without visible scrollbar, six game aliases");
                await Wait("Math.abs($('.foot').getBoundingClientRect().bottom-innerHeight)<.1");
                await Js("$('#results .tiles').innerHTML=$('#results .tiles').innerHTML.repeat(15);$('#results').scrollTop=560");
                await Wait("$('#results').scrollTop>0 && Math.abs($('.foot').getBoundingClientRect().bottom-innerHeight)<.1");
                await Js("$('#results').scrollTop=0;drawClips()");
                Checks.Log("PASS library footer stays pinned on overflow");
                await Js("$('#games').nextElementSibling.click();pick(1)");
                await Wait("game!=='' && game===$('#games').value");
                await Js("$('#games').nextElementSibling.click();pick(0)");
                await Wait("game===''");
                await Snap("sort","$('#sort').nextElementSibling.click()");
                await Js("pick(1)");
                await Wait("sort==='old'&&$('#sort').value==='old'");
                await Js("$('#sort').nextElementSibling.click();pick(0)");
                await Wait("sort==='new'");
                await Wait("$$('.clip-meta').every(el=>el.scrollWidth<=el.clientWidth+1)");
                Checks.Log("PASS category, sort and clip metadata bounds");
                await Js("$('.poster').closest('article').querySelector('[data-do^=\"options:\"]').click();$('#pop [data-do^=\"star:\"]').click()");
                await Wait("stars.includes(clips[0].id)");
                await Js("window.retained=[$('.heading'),$('#search'),$('#results'),$('.foot')];window.firstTile=$('.poster');$('nav [data-do=allClips]').click()");
                await Wait("firstTile.isConnected&&!transition");
                await Js("$('nav [data-do=favorites]').click();window.libraryAnimated=!!transition&&getComputedStyle($('#results')).viewTransitionName==='studio'&&getComputedStyle($('main')).viewTransitionName==='none'");
                await Wait("!document.startViewTransition||!motionTime('--page')||libraryAnimated");
                await Wait("retained.every(node=>node.isConnected)&&!transition&&$('.heading h1').textContent==='Favorites'");
                await Wait("document.querySelectorAll('.poster').length===1");
                await Snap("favorites");
                await Js("oldRail.click()");
                await Wait("onlyStar&&!$('#collections').inert&&$('nav [aria-current]').dataset.do==='favorites'");
                await Js("$('nav [data-do=allClips]').click()");
                await Wait("!onlyStar && !!$('.poster')");
                await Js("send('star',{id:clips[0].id})");
                await Wait("!stars.includes(clips[0].id)");
                await Wait("retained.every(node=>node.isConnected)&&!transition&&$('.heading h1').textContent==='All Clips'");
                Checks.Log("PASS library transitions preserve the filter, toolbar and rail");
                await Snap("context","$('[data-do^=\"options:\"]').click()");
                await Js("dismiss();$('.poster').click()");
                await Task.Delay(1000);
                Checks.Log("load "+await Js("JSON.stringify([errors,video?.readyState,video?.error?.message,video?.networkState,video?.src,video?.currentTime,video?.paused])"));
                await Wait("!!video && video.readyState>=2");
                Checks.Log("video "+await Js("JSON.stringify([video.duration,video.videoWidth,video.videoHeight,video.currentTime])"));
                Checks.Log("Windowed playback counters "+await Js("(()=>{const q=video.getVideoPlaybackQuality();return JSON.stringify([q.totalVideoFrames,q.droppedVideoFrames])})()"));
                await Snap("player","video.pause();video.currentTime=.5;showControls()");
                await Wait("!$('#rail').offsetWidth&&$('#work').clientWidth===innerWidth&&$('.viewport').clientWidth>=innerWidth-16&&(!video.classList.contains('sampled')||!!$('.preview:not([hidden])'))&&getComputedStyle(video).filter==='none'&&video.clientWidth===$('.stage').clientWidth");
                Checks.Log("PASS full window width without rail, stable video surface");
                await Task.Delay(2100);
                await Wait("!document.body.classList.contains('idle')&&+getComputedStyle($('.deck')).opacity===1");
                await Wait("getComputedStyle($('.stage')).borderRadius==='11px'");
                Checks.Log("PASS windowed playback controls persist and clip radius is 11 px");
                if(await Js("video.videoWidth>video.clientWidth*devicePixelRatio")=="true"){
                    var center=JsonSerializer.Deserialize<double[]>(await Js("(()=>{const b=$('.stage').getBoundingClientRect();return [b.x+b.width/2,b.y+b.height/2]})()"))!;
                    foreach(string action in new[]{"mousePressed","mouseReleased"}){
                        await core!.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type=action,x=center[0],y=center[1],button="right",buttons=action=="mouseReleased"?0:2,clickCount=1}));
                        await Wait(action=="mousePressed"?"!!$('.stage.inspect')":"!$('.stage.inspect')");
                        if(action=="mousePressed")await Snap("detail");
                    }
                    Checks.Log("PASS original pixel inspection on hold and release");
                }
                await Wait("Math.abs(video.clientWidth/video.clientHeight-video.videoWidth/video.videoHeight)<.01");
                Checks.Log("PASS fitted native video aspect without player padding");
                await Js("window.jump=t=>{const s=$('#seek');s.value=t;s.dispatchEvent(new Event('input'))};jump(.2);jump(.6);jump(.4)");
                await Wait("!video.seeking&&Math.abs(video.currentTime-.4)<.005");
                await Js("$('#seek').dispatchEvent(new Event('change'));document.body.dispatchEvent(new KeyboardEvent('keydown',{code:'ArrowRight',shiftKey:true,bubbles:true}))");
                await Wait("seekTarget===null&&!video.seeking&&Math.abs(video.currentTime-.5)<.005");
                Checks.Log("PASS latest windowed seek and paused keyboard step");
                var slider=JsonSerializer.Deserialize<double[]>(await Js("(()=>{const b=$('#seek').getBoundingClientRect();return [b.x,b.y+b.height/2,b.width]})()"))!;
                async Task SeekMouse(string type,double fraction){
                    await core!.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=slider[0]+slider[2]*fraction,y=slider[1],button="left",buttons=type=="mouseReleased"?0:1,clickCount=1}));
                }
                await Js("window.audioState=[video.muted,video.volume];play()");
                await Wait("!video.paused");
                await SeekMouse("mousePressed",.2);
                await SeekMouse("mouseMoved",.6);
                await SeekMouse("mouseMoved",.3);
                await Wait("video.paused&&seekTarget!==null&&!video.seeking&&Math.abs(video.currentTime/video.duration-.3)<.03");
                await SeekMouse("mouseReleased",.3);
                await Wait("!video.paused&&seekTarget===null");
                Checks.Log("PASS real pointer drag pauses and resumes playback");
                await Wait("!video.paused");
                await Js("jump(.2);jump(.6);jump(.4)");
                await Wait("video.paused&&!video.seeking&&Math.abs(video.currentTime-.4)<.005");
                await Js("$('#seek').dispatchEvent(new Event('change'))");
                await Wait("!video.paused&&video.currentTime>.4&&video.muted===audioState[0]&&video.volume===audioState[1]");
                await Js("jump(.7);suspendPlayer();$('#seek').dispatchEvent(new Event('change'))");
                await Wait("video.paused&&seekTarget===null&&!video.seeking");
                Checks.Log("PASS silent seeks, resume, unchanged volume and suspend during seek");
                await Wait("!!$('#rate').nextElementSibling.offsetWidth");
                await Js("window.gain=$('#volume');gain.value=.42;gain.dispatchEvent(new Event('input'))");
                await Wait("video.volume===.42&&!video.muted");
                await Js("gain.value=0;gain.dispatchEvent(new Event('input'));$('[data-do=mute]').click()");
                await Wait("video.volume===.42&&!video.muted&&+gain.value===.42");
                await Js("document.body.dispatchEvent(new KeyboardEvent('keydown',{bubbles:true,code:'KeyM',ctrlKey:true}))");
                await Wait("!video.muted");
                await Js("gain.value=1;gain.dispatchEvent(new Event('input'))");
                await Wait("$$('.playerbar svg.transport').length===3&&$$('.playerbar svg.transport').every(s=>s.clientWidth===16&&s.clientHeight===16)");
                Checks.Log("PASS 16px playback icons, restore volume after zero, ignore modified M");
                await Snap("speed","$('#rate').nextElementSibling.click()");
                await Wait("choices.children.length===8&&choices.scrollHeight===choices.clientHeight&&choices.getBoundingClientRect().bottom<=$('#rate').nextElementSibling.getBoundingClientRect().top");
                Checks.Log("PASS all eight speeds fit above the button");
                await Js("pick(4)");
                await Wait("video.playbackRate===1.25");
                await Js("$('#rate').nextElementSibling.click();pick(3)");
                var normal=Bounds;{
                await Js("send('full')");
                await Wait("full && video.currentTime>=.45 && $('#rail').offsetWidth===0 && $('.viewport').offsetHeight===innerHeight && Math.abs(video.clientWidth/ video.clientHeight-video.videoWidth/video.videoHeight)<.01");
                await Snap("fullPlayer");
                await Wait("document.body.classList.contains('idle')&&+getComputedStyle($('.deck')).opacity===0");
                await Js("document.dispatchEvent(new PointerEvent('pointermove',{bubbles:true}))");
                await Wait("!document.body.classList.contains('idle')&&+getComputedStyle($('.deck')).opacity===1");
                Checks.Log("PASS full player idle fade and pointer wake");
                var escape=Message.Create(Handle,0x100,new IntPtr(27),IntPtr.Zero);
                if(!ProcessCmdKey(ref escape,Keys.Escape))throw new Exception("Native Escape");
                await Wait("!full && video.currentTime>=.45");
                if(Bounds!=normal||Region==null||this.edge?.Visible!=true)throw new Exception("Window not restored");
                Checks.Log("PASS full + return");}
                await Js("$('[data-do=beginEdit]').click();$('#ratio').nextElementSibling.click();$('#choices [data-index=\"4\"]').click();trim(true,.3)");
                await Wait("$('#band').offsetHeight===6&&!$('.frames canvas')&&$('#seek').hidden&&$('#edit').offsetHeight>0");
                await Wait("!!$('#ratio').nextElementSibling.offsetWidth&&aspect===1&&$('#ratio').nextElementSibling.innerText==='1:1'");
                await Js("window.originalRange=[lo,hi];typeNumber($('#from'),'');typeNumber($('#to'),'')");
                await Wait("$('#from').value===lo.toFixed(2)&&$('#to').value===hi.toFixed(2)&&originalRange[0]===lo&&originalRange[1]===hi");
                Checks.Log("PASS empty trim fields restore both boundaries");
                await Snap("editor");
                await Js("window.beforeNative=lo;resetEdit()");
                await Wait("['x','y','width','height'].every(k=>Math.abs($('#crop').getBoundingClientRect()[k]-video.getBoundingClientRect()[k])<.02)");
                await Snap("uncropped");
                await Js("setAspect(1)");
                for(int n=0;n<100&&!trimStrip.Visible;n++)await Task.Delay(50);
                if(!trimStrip.Visible||Controls.GetChildIndex(trimStrip)!=0)throw new Exception("Missing native strip "+await Js("JSON.stringify([nativeShown,stripKey,stripReady,errors])"));
                trimStrip.ProbeDrag(true);
                await Wait("!scrub&&lo>0&&stripSerial===1&&Math.abs(lo*stripWidth/video.duration-100)<1.1");
                trimStrip.ProbeDrag(false);
                await Wait("!scrub&&stripSerial===2&&Math.abs((1-hi/video.duration)*stripWidth-100)<1.1");
                trimStrip.ProbeHead();
                await Wait("!scrub&&video.paused&&!video.seeking&&Math.abs((video.currentTime/video.duration-.5)*stripWidth-60)<1.1");
                await Js("resetEdit();setAspect(1);trim(true,beforeNative)");
                Checks.Log("PASS native grip capture, 100 single-pixel steps per side and end times");
                await Js("window.nativeProbe=(phase,at)=>nativeDrag({phase,at,id:'seek',epoch:stripEpoch,serial:stripSerial});play()");
                await Wait("!video.paused");
                await Js("nativeProbe('begin',.5);nativeProbe('move',.4)");
                await Wait("video.paused&&scrub?.native&&scrub.resume&&!video.seeking&&Math.abs(video.currentTime/video.duration-.4)<.005");
                await Js("nativeProbe('end',.45)");
                await Wait("!video.paused&&!scrub&&video.currentTime/video.duration>=.45");
                await Js("video.pause();resetEdit();setAspect(1);trim(true,beforeNative)");
                Checks.Log("PASS native timeline silent preview and resume");
                await Wait("$$('#crop i svg path').length===4&&$$('#crop i svg').every(n=>n.clientWidth===22)");
                await Wait("$('#head').hidden&&$('#a').offsetWidth===8&&$('[data-do=export]').innerText==='Save'");
                Checks.Log("PASS no marker on editor entry or trim");
                await Wait("$('.deck').getBoundingClientRect().bottom<=innerHeight&&$('.rangeTime').scrollWidth<=$('.rangeTime').clientWidth+1");
                await Js("window.origCrop=JSON.stringify(crop);window.origVideo=video;$('#crop').classList.add('moving');$('[data-do=full]').click()");
                await Wait("full&&!$(\u0027#rail\u0027).offsetWidth&&innerWidth>800&&$('#crop').offsetWidth>0&&editing&&$('.movie-head').getBoundingClientRect().bottom<=$('.stage').getBoundingClientRect().top&&$('.stage').getBoundingClientRect().bottom<=$('.deck').getBoundingClientRect().top");
                if(Region!=null)throw new Exception("Fullscreen region");
                await Wait("stripReady&&$('#a').offsetHeight===18");
                await Wait("$('.film-title h2').clientWidth>0&&$('.film-title small').getBoundingClientRect().right<=$('.film-title').getBoundingClientRect().right");
                await Task.Delay(2100);
                await Wait("!document.body.classList.contains('idle')&&getComputedStyle($('#crop')).borderRadius.includes('11px')&&getComputedStyle($('.stage')).borderRadius==='11px'");
                await Snap("fullEdit");
                Checks.Log("Full screen source and displayed pixels "+await Js("JSON.stringify([video.videoWidth,video.videoHeight,video.clientWidth*devicePixelRatio,video.clientHeight*devicePixelRatio])"));
                await Wait("$('.track').offsetHeight<=50");
                await Wait("getComputedStyle($('#crop'),'::before').content==='none'&&$('.deck').getBoundingClientRect().bottom<=innerHeight");
                await Js("$('#crop').classList.remove('moving');$('#from').focus();$('#from').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))");
                await Wait("!full&&innerWidth<=800&&editing&&origVideo===video&&JSON.stringify(crop)===origCrop&&lo===.3&&aspect===1");
                if(Bounds!=normal)throw new Exception("Editor restore");
                Checks.Log("PASS editor full, no grid, ESC, position and trim retained");
                Checks.Log("PASS adaptive filmstrip, single timeline, crop, deck bounds and preview decoder release");
                var track=JsonSerializer.Deserialize<double[]>(await Js("(()=>{const b=$('.track').getBoundingClientRect();return [b.x,b.y+b.height/2,b.width]})()"))!;
                async Task Mouse(string type,double fraction){
                    await core!.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=track[0]+track[2]*fraction,y=track[1],button="left",buttons=type=="mouseReleased"?0:1,clickCount=1}));
                }
                if(await Js("video.duration>50")=="true"){
                    await Js("trim(true,7.53);trim(false,58.73);window.seen=[];window.reportFrame=(_,f)=>{seen.push(f.mediaTime);if(seen.length<100)video.requestVideoFrameCallback(reportFrame)};video.requestVideoFrameCallback(reportFrame)");
                    await Mouse("mousePressed",.5);await Mouse("mouseReleased",.5);
                    await Wait("!video.seeking&&Math.abs(video.currentTime-video.duration*.5)<.2");
                    await Js("$('[data-do=play]').click()");
                    await Task.Delay(500);
                    Checks.Log("Long clip probe "+await Js("JSON.stringify([lo,hi,video.currentTime,video.paused,$('#head').hidden,seen.slice(-4)])"));
                    await Wait("!video.paused&&seen.some(t=>t>30&&t<33)&&video.currentTime>30&&video.currentTime<34");
                    await Js("video.pause();resetEdit();setAspect(1);trim(true,.3)");
                    Checks.Log("PASS long clip seek and presented frame after Play");
                }
                await Mouse("mousePressed",.5);await Mouse("mouseReleased",.5);
                await Wait("video.paused&&Math.abs(video.currentTime/video.duration-.5)<.01&&!$('#head').hidden");
                await Wait("$('#a').offsetHeight===$('#head').offsetHeight-4&&$('#b').offsetHeight===$('#head').offsetHeight-4&&$('#head').offsetWidth===2&&getComputedStyle($('#head')).backgroundColor===getComputedStyle($('#a')).backgroundColor");
                await Snap("frameSelected");
                await Js("play()");
                await Wait("!video.paused&&!$('#head').hidden&&video.currentTime>=video.duration*.49&&video.currentTime<video.duration*.7");
                await Mouse("mousePressed",.3);await Mouse("mouseMoved",.4);
                await Wait("video.paused&&scrub?.resume===true&&Math.abs(scrub.x-$('.track').getBoundingClientRect().left-$('.track').clientWidth*.4)<1.5");
                await Mouse("mouseReleased",.4);
                await Wait("!video.paused&&video.currentTime>=video.duration*.4&&video.currentTime<video.duration*.62");
                await Js("video.pause()");
                await Js("window.surfaceState=()=>JSON.stringify([video.getBoundingClientRect().toJSON(),getComputedStyle(video).filter,getComputedStyle(video).transform,$('.stage canvas')===null]);window.beforeDrag=surfaceState()");
                await Mouse("mousePressed",.4);
                await Wait("!!scrub&&surfaceState()===beforeDrag");
                await Mouse("mouseReleased",.4);
                await Wait("!scrub&&surfaceState()===beforeDrag");
                Checks.Log("PASS identical video surface and geometry before, during and after scrubbing");
                await Wait("video.paused&&!$('#head').hidden&&Math.abs(selectedAt/video.duration-.4)<.005");
                Checks.Log("PASS playback from marker, resume on drag and pause retained");
                double initialLeft=double.Parse(await Js("lo/video.duration"),System.Globalization.CultureInfo.InvariantCulture);
                await Mouse("mousePressed",initialLeft);
                for(int point=1;point<=30;point++){
                    await Mouse("mouseMoved",initialLeft+point*.12/30);
                    await Task.Delay(6);
                }
                await Wait("scrub?.id==='a'&&Math.abs($('#a').getBoundingClientRect().right-scrub.x)<1.5&&Math.abs(video.currentTime-lo)<.02");
                await Mouse("mouseMoved",initialLeft);await Mouse("mouseReleased",initialLeft);
                await Wait("!scrub&&video.paused&&Math.abs(video.currentTime/video.duration-.4)<.005");
                Checks.Log("PASS left grip tracks pointer and previews the boundary without losing the paused frame");
                await Mouse("mousePressed",1);
                await Js("window.motionTrace=[];window.dragStart=performance.now();window.measureTrim=()=>{if(scrub){motionTrace.push(hi);requestAnimationFrame(measureTrim)}};measureTrim()");
                for(int point=1;point<=30;point++){
                    await Mouse("mouseMoved",1-point*.28/30);
                    await Task.Delay(6);
                }
                Checks.Log("Trim samples "+await Js("JSON.stringify({frames:motionTrace.length,positions:new Set(motionTrace).size,ms:performance.now()-dragStart})"));
                await Wait("new Set(motionTrace).size>3");
                await Wait("Math.abs($('#b').getBoundingClientRect().left-scrub.x)<1.5");
                await Wait("$('.track').dataset.drag==='b'&&$('.trim-stamp').textContent===time(hi,true)");
                await Snap("trimming");
                await Mouse("mouseReleased",.72);
                await Wait("!$('.track').hasAttribute('data-drag')&&Math.abs($('#a').getBoundingClientRect().right-$('#band').getBoundingClientRect().left)<.1&&Math.abs($('#b').getBoundingClientRect().left-$('#band').getBoundingClientRect().right)<.1");
                await Snap("trimmed");
                await Wait("Math.abs(video.currentTime/video.duration-.4)<.005&&!$('#head').hidden");
                Checks.Log("PASS trim release keeps selected frame inside new range");
                await Js("window.savedTrim=[lo,hi];trim(true,hi-.15)");
                await Wait("$('#b').getBoundingClientRect().left>$('#a').getBoundingClientRect().right");
                await Js("trim(true,savedTrim[0]);trim(false,savedTrim[1])");
                Checks.Log("PASS seamless handles, drag timestamp and release");
                await Wait("Math.abs(hi/video.duration-.72)<.01");
                await Wait("!$('#head').hidden");
                await Mouse("mousePressed",.5);await Mouse("mouseReleased",.5);
                await Wait("!$('#head').hidden");
                await Js("$('[data-do=resetEdit]').click()");
                await Wait("$('#head').hidden&&lo===0&&hi===video.duration&&aspect===0&&$('#ratio').nextElementSibling.innerText==='Free'");
                // Slow, whole-pixel pointer movement should produce exact
                // visual positions without shifting the actual edit point.
                foreach(var left in new[]{true,false}){
                    var sign=left?1:-1;var edgeAt=left?0d:1d;
                    await Mouse("mousePressed",edgeAt);
                    await Js("window.slow=[];window.readGrip=()=>{if(!scrub)return;const r=$('#'+scrub.id).getBoundingClientRect();const px=scrub.id==='a'?r.right:r.left;slow.push([px,Math.abs(px-scrub.x)]);requestAnimationFrame(readGrip)};readGrip()");
                    for(int i=1;i<=12;i++){
                        await Mouse("mouseMoved",edgeAt+sign*i/track[2]);
                        await Task.Delay(35);
                    }
                    await Task.Delay(60);
                    var samples=await Js("(()=>{const a=slow[0][0];return [slow.length,new Set(slow.map(([p])=>Math.round((p-a)*100))).size,Math.max(...slow.map(s=>s[1])),slow.at(-1)[1]]})()");
                    Checks.Log("Slow grip "+(left?"left ":"right ")+samples);
                    await Wait("new Set(slow.map(([x])=>Math.round(x*100))).size>=10&&Math.max(...slow.map(s=>s[1]))<.1&&slow.at(-1)[1]<.1");
                    await Mouse("mouseReleased",edgeAt+sign*12/track[2]);
                    await Wait("!scrub&&Math.abs((hi-lo)/video.duration*stripWidth-(stripWidth-12))<.1");
                    await Js("resetEdit()");
                }
                Checks.Log("PASS direct movement, cursor gap and exact release at both edges");
                await Js("trim(true,.3);trim(false,.85);video.currentTime=.3;play()");
                await Wait("!video.paused");
                await Wait("video.paused&&Math.abs(video.currentTime-hi)<.03");
                await Js("resetEdit();trim(true,.2);trim(false,video.duration*.65)");
                await Mouse("mousePressed",.5);await Mouse("mouseReleased",.5);
                await Js("selectedAt=null;video.currentTime=hi;play()");
                await Wait("!video.paused&&!$('#head').hidden&&video.currentTime>video.duration*.48&&video.currentTime<video.duration*.63");
                await Js("video.pause()");
                Checks.Log("PASS replay at range end starts at the explicit marker");
                await Js("window.modalEvents=0;window.modalObserver=new MutationObserver(list=>modalEvents+=list.length);modalObserver.observe($('dialog'),{attributes:true,attributeFilter:['open']});$('[data-do=return]').click()");
                await Wait("$('dialog').open&&modalEvents===1&&!transition");
                await Task.Delay(350);
                await Wait("modalEvents===1&&editing&&page==='watch'");
                await Js("modalObserver.disconnect();$('[data-do=dismiss]').click()");
                Checks.Log("PASS single editor prompt without page transition and no end rewind");
                Checks.Log("PASS timeline seek, edge drag, reset, range playback and pause");
                await Wait("!$('dialog').open");
                await Snap("confirm","$('[data-do=endEdit]').click();$('[data-do^=\"delete:\"]').click()");
                await Js("$('[data-do=dismiss]').click()");
                await Wait("!$('dialog').open");
                await Js("$('[data-do=beginEdit]').click();setAspect(1);trim(true,.3);trim(false,1.4);$('[data-do=export]').click()");
                await Wait("page==='library' && !exporting && !leavingPlayer && $('#rail').offsetWidth>0");
                if(lastFile==null||!File.Exists(lastFile))throw new Exception("Missing export");
                var output=await Windows.Storage.StorageFile.GetFileFromPathAsync(lastFile);
                var media=await output.Properties.GetVideoPropertiesAsync();
                if(media.Width!=media.Height||media.Width==0||Math.Abs(media.Duration.TotalSeconds-1.1)>.25)throw new Exception("Bad output dimensions or duration");
                Checks.Log($"PASS editor UI export {media.Width}x{media.Height} {media.Duration.TotalSeconds:F3} s");
                await Js("go('home')");
            }else{
                await Snap("noClips","go('library')");
                await Wait("Math.abs($('.foot').getBoundingClientRect().bottom-innerHeight)<.1");
                await Wait("Math.abs($('.empty').getBoundingClientRect().x + $('.empty').clientWidth/2 - $('.empty .main').getBoundingClientRect().x - $('.empty .main').offsetWidth/2)<1");
                await Js("go('home')");
            }
            await Snap("toast","$('#toast').replaceChildren();notifyUser('First message',{lifetime:30000});notifyUser('Second message',{lifetime:30000})");
            await Wait("document.querySelectorAll('.toast-item').length===2 && document.querySelector('.toast-item').offsetWidth===310");
            await Js("document.querySelector('.toast-close').click()");
            await Wait("document.querySelectorAll('.toast-item').length===1");
            Checks.Log("PASS notification stacking and dismissal");
            await Js("""
              $('#toast').replaceChildren();window.startNotice=performance.now();
              notifyUser('Settings saved. Replay buffer restarted.');
              const n=$('.toast-item');window.times=[];
              const watch=new MutationObserver(()=>{
                if(!n.isConnected){times.push(performance.now()-startNotice);watch.disconnect()}
              });
              watch.observe($('#toast'),{childList:true});
              framesFor('noteFrames',()=>+getComputedStyle(n).opacity,300)
            """);
            await Wait("window.times?.length===1&&!!window.noteFrames");
            await Wait("times[0]>=1950&&times[0]<2800&&(!motionOn||noteFrames[1]>2)");
            Checks.Log("PASS toast removal ms, motion samples "+await Js("JSON.stringify([times[0],noteFrames])"));
            await Js("""
              notifyUser('Hover test',{lifetime:650});window.hoverNote=$('.toast-item');
              setTimeout(()=>hoverNote.dispatchEvent(new Event('pointerenter')),380)
            """);
            await Task.Delay(900);
            await Wait("hoverNote.isConnected");
            await Js("window.leaveTime=performance.now();hoverNote.dispatchEvent(new Event('pointerleave'))");
            await Wait("!hoverNote.isConnected&&performance.now()-leaveTime<630");
            Checks.Log("PASS toast hover pauses and resumes remaining time");
            await Js("go('settings','app');window.wasNotify=cfg.notify;$('[data-key=notify]').click()");
            await Wait("!busy&&!dirty&&cfg.notify!==wasNotify");
            if(Store.Read<Settings>("settings").Notify!=config.Notify)throw new Exception("Autosave failed");
            Checks.Log("PASS notification preference autosaved");
            await Js("go('home')");
            using var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;
            var ids=core!.Environment.GetProcessInfos().Select(t=>(int)t.ProcessId).Distinct().ToList();
            long memory=0;double childCpu=0;
            Dictionary<int,TimeSpan> usage=new();
            foreach(int i in ids)try{using var p=Process.GetProcessById(i);usage[i]=p.TotalProcessorTime;}catch{}
            watchTime.Restart();await Task.Delay(3000);proc.Refresh();
            foreach(var pair in usage)try{using var p=Process.GetProcessById(pair.Key);memory+=p.WorkingSet64;childCpu+=(p.TotalProcessorTime-pair.Value).TotalMilliseconds;}catch{}
            Checks.Log($"Idle {watchTime.ElapsedMilliseconds}ms ws host {proc.WorkingSet64/1048576} MiB + WebView {memory/1048576} MiB summed WS, CPU {((proc.TotalProcessorTime-cpu).TotalMilliseconds+childCpu)/watchTime.ElapsedMilliseconds/Environment.ProcessorCount*100:F2}% total");
            await Js("go('settings','video');change('replayDurationSeconds',3);saveSettings(false)");
            await Task.Delay(150);
            if(Store.Read<Settings>("settings").ReplayDurationSeconds==3)throw new Exception("Invalid duration persisted");
            Checks.Log("PASS invalid duration not stored");
            await Js("go('home',null,true)");
            if(await Js("errors.length")!="0")throw new Exception(await Js("errors.join()"));
            Checks.Log("UI DONE");
        }catch(Exception e){Checks.Log("UI FAIL "+e);Environment.ExitCode=1;}
        finally{await Quit();}
    }
}
