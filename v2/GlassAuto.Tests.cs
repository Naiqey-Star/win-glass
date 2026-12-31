// WinGlass Auto 10 regression harness: actual distinct lower-scene colors must pass through; no global hooks/startup/scan.
// csc /main:GlassAutoTests /target:exe GlassAuto10.cs GlassAuto10.Tests.cs ...
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class GlassAutoTests {
    const int Layer=0x80000;
    [StructLayout(LayoutKind.Sequential)] struct R { public int l,t,r,b; public Rectangle Bounds{get{return Rectangle.FromLTRB(l,t,r,b);}} }
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr p);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int i);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int i,int st);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,int key,byte a,int flags);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h,out int key,out byte a,out int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint f);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out R r);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flag);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out R r,int n);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    static readonly IntPtr Z=IntPtr.Zero;
    static int pass,fail;static bool pixelsVerified;
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point p);
    static void Assert(bool valid,string name){
        Console.WriteLine((valid?"PASS ":"FAIL ")+name);
        if(valid)pass++;else fail++;
    }
    static void Pump(int ms){var sw=Stopwatch.StartNew();do{Application.DoEvents();Thread.Sleep(15);}while(sw.ElapsedMilliseconds<ms);DwmFlush();}
    // Pump alone dispatches messages, but doesn't drive the Host's timer in
    // this isolated harness. Keep both glass workers running between changes.
    static void RunStack(Glass lower,Glass upper,int ms){
        var sw=Stopwatch.StartNew();
        do{
            if(!lower.Tick()||!upper.Tick())throw new Exception("stack stopped while animating");
            Pump(24);
        }while(sw.ElapsedMilliseconds<ms);
    }
    static int Alpha(IntPtr h){int k,f;byte a;return GetLayeredWindowAttributes(h,out k,out a,out f)&&f==2?a:-1;}
    static Color Pixel(Point p){using(var b=new Bitmap(1,1)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(p,Point.Empty,b.Size);return b.GetPixel(0,0);}}
    static int Dist(Color a,Color b){return Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);}
    static int InvokeAlpha(int percent){return (int)typeof(Glass).GetMethod("NativeAlpha",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{percent});}
    static void Pure(){
        const int popup=unchecked((int)0x80000000);
        Assert(!Glass.FullscreenStyle(popup|0xCF0000,true,false),"maximized popup with caption");
        Assert(!Glass.FullscreenStyle(0x40000,true,false),"maximized custom frame");
        Assert(!Glass.FullscreenStyle(popup,true,true),"maximized resize margins");
        Assert(Glass.FullscreenStyle(popup,true,false),"borderless fullscreen retaining maximized bit");
        Assert(Glass.FullscreenStyle(0,false,false),"F11 without caption");
        var gate=new WindowGate();var h=(IntPtr)37;
        Assert(!gate.Observe(h,1,2,10)&&!gate.Observe(h,1,2,109)&&gate.Observe(h,1,2,110),"100 ms continuous visibility including repeated notifications");
        gate.Forget(h);
        Assert(!gate.Observe(h,1,2,111)&&!gate.Observe(h,1,2,210)&&gate.Observe(h,1,2,211),"hidden and reshown window waits again");
        Assert(!gate.Observe(h,1,3,212)&&!gate.Observe(h,2,3,312),"handle reuse restarts wait");
        gate.Prune(new HashSet<IntPtr>());
        Assert(!gate.Observe(h,2,3,800),"polling forgets missing windows");
        Assert(Glass.IsHelperClass("CatCursorSpriteWnd",0x80800A8)&&Glass.IsHelperClass("Chrome_WidgetWin_1",0x2800A8),"click-through cursor and floating tools excluded");
        Assert(Glass.Corner(2,0,false,96)==8&&Glass.Corner(3,0,false,144)==6,"round and small DPI-scaled corners");
        Assert(Glass.Corner(2,0,true,96)==0&&Glass.Corner(1,0xCF0000,false,96)==0&&Glass.Corner(0,0,false,96)==0,"maximized, opt-out and borderless corners");
        Assert(Glass.IsHelperClass("IME",0)&&Glass.IsHelperClass("MSCTFIME UI",0)&&Glass.IsHelperClass("CandidateWindow",0),"input helpers excluded");
        Assert(Glass.IsHelperClass("SysDragImage",0)&&Glass.IsHelperClass("DragImage",0)&&Glass.IsHelperClass("custom",0x8000080),"drag helpers excluded");
        Assert(!Glass.IsHelperClass("Chrome_WidgetWin_1",0x280100)&&!Glass.IsHelperClass("Windows.UI.Core.CoreWindow",0x200000),"ordinary apps retained");
        foreach(int percent in new[]{0,35,45,100}){
            int prev=255;bool smooth=true;
            for(int ms=0;ms<=300;ms++){
                int next=Glass.RevealOpacity(percent,ms);
                if(next>prev||prev-next>2)smooth=false;
                prev=next;
            }
            Assert(smooth&&Glass.RevealOpacity(percent,0)==255&&prev==InvokeAlpha(percent)&&
                Glass.RevealOpacity(percent,500)==prev,"300ms entrance "+percent+"%");
        }
        Assert(Glass.ExitHoldMs==60&&Glass.ExitMs<=300,"exit hold 60ms and total <= 300ms");
        foreach(var pair in new[]{new[]{77,255},new[]{204,177},new[]{255,177}}){
            int start=pair[0],end=pair[1],dir=Math.Sign(end-start),prev=start;
            bool held=true,smooth=true;
            for(int ms=0;ms<=Glass.ExitMs;ms++){
                int next=Glass.ExitOpacity(start,end,ms);
                if(ms<=Glass.ExitHoldMs&&next!=start)held=false;
                if(dir>0&&(next<prev||next-prev>3))smooth=false;
                if(dir<0&&(next>prev||prev-next>3))smooth=false;
                prev=next;
            }
            Assert(held&&smooth&&prev==end&&Glass.ExitOpacity(start,end,500)==end,
                "exit curve "+start+"->"+end);
        }
        {
            int resumeFrom=190,dest=InvokeAlpha(70),prev=resumeFrom;bool smooth=true;
            for(int ms=0;ms<=300;ms++){
                int next=Glass.RevealOpacity(resumeFrom,70,ms);
                if(next>prev||prev-next>2)smooth=false;
                prev=next;
            }
            Assert(smooth&&Glass.RevealOpacity(resumeFrom,70,0)==resumeFrom&&prev==dest,"mid-fade resume curve");
        }
        var defaults=new Settings();
        Assert(!defaults.Protect&&defaults.Blur&&defaults.BlurPercent==30&&defaults.Alpha==25&&defaults.Mode==0,"compact appearance defaults");
        Assert(Settings.HostBackdropExtraSigma(30)==0f,"30% uses zero extra blur");
        Assert(Settings.HostBackdropExtraSigma(100)==250f,"100% uses maximum extra blur 250");
        bool monotonic=true;
        float prevSigma=Settings.HostBackdropExtraSigma(30);
        for(int p=31;p<=100;p++){
            float nextSigma=Settings.HostBackdropExtraSigma(p);
            if(!(nextSigma>prevSigma))monotonic=false;
            prevSigma=nextSigma;
        }
        Assert(monotonic,"HostBackdropExtraSigma strictly monotonic across 30%-100%");
        Assert(Settings.DCompSigma(false,80)==0f&&Settings.DCompSigma(true,30)==30f&&Settings.DCompSigma(true,100)==250f,"DComp blur mapping matches toggle and endpoints");
        foreach(var assembly in typeof(Glass).Assembly.GetReferencedAssemblies())
            Assert(!assembly.Name.StartsWith("UIAutomation"),"independent of UI Automation: "+assembly.Name);
        Assert(Glass.TestThumbSize==45,"DWM_THUMBNAIL_PROPERTIES packed size 45 bytes");
        Assert(IntPtr.Size==8,"64-bit Windows 11 process");
        Assert(InvokeAlpha(0)==255,"native alpha at 0%");Assert(InvokeAlpha(45)==141,"native alpha at 45%");
        Assert(InvokeAlpha(100)==2&&InvokeAlpha(110)==2&&InvokeAlpha(-10)==255,"minimum visible hit-test alpha at 100%");
    }
    sealed class FixturePanel:TrayForm {
        protected override bool ShowWithoutActivation{get{return true;}}
    }
    sealed class FixtureWindow:Form {
        readonly bool marked;
        bool lowerMark;
        int pattern;
        int motion;
        static Rectangle Dot(int i,int frame){
            int size=5+(frame*3+i*7)%14;
            return new Rectangle(168+i*44+(frame*(i+2))%14,54+(frame*(i+3))%30,size,size);
        }
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
        public FixtureWindow(string title,Rectangle rect,Color fill,bool mark){
            Text=title;StartPosition=FormStartPosition.Manual;Bounds=rect;BackColor=fill;ShowInTaskbar=true;marked=mark;
            if(mark){
                Controls.Add(new Label{Text="WIN GLASS SYNTHETIC TEST",AutoSize=true,Location=new Point(18,18),ForeColor=Color.DarkBlue,Font=new Font("Segoe UI",13)});
                Controls.Add(new Button{Text="UI",Location=new Point(18,55),Size=new Size(80,29)});
            }
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x8000000;return p;}}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(pattern==1){
                e.Graphics.Clear(Color.White);
                for(int x=0;x<Width;x+=4)e.Graphics.FillRectangle(Brushes.Black,x,0,2,Height);
                e.Graphics.FillRectangle(Brushes.White,300,215,230,55);
                e.Graphics.DrawString("WinGlass 文字清晰度测试",Font,Brushes.Black,318,230);
            }else if(pattern==2){
                e.Graphics.FillRectangle(Brushes.Black,0,0,Width/2,Height);
                e.Graphics.FillRectangle(Brushes.White,Width/2,0,Width-Width/2,Height);
            }
            if(motion>0)for(int i=0;i<4;i++)e.Graphics.FillEllipse(Brushes.Black,Dot(i,motion));
            if(lowerMark)e.Graphics.FillRectangle(Brushes.Black,300,185,50,50);
            if(marked){e.Graphics.FillRectangle(Brushes.Black,95,125,14,55);e.Graphics.FillRectangle(Brushes.DarkRed,120,125,32,32);}
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x8013){
                int next=m.WParam.ToInt32();
                for(int i=0;i<4;i++)Invalidate(Rectangle.Union(Dot(i,motion),Dot(i,next)));
                motion=next;Update();return;
            }
            if(m.Msg==0x8010){pattern=unchecked((int)m.WParam.ToInt64());Invalidate();Update();return;}
            if(m.Msg==0x8011){int pref=m.WParam.ToInt32();DwmSetWindowAttribute(Handle,33,ref pref,4);return;}
            if(m.Msg==0x8012){Invalidate(new Rectangle(m.WParam.ToInt32(),75,32,32));Update();return;}
            if(m.Msg==0x800E&&marked){Controls[0].Text="输入测试 "+m.WParam.ToInt32();Update();return;}
            if(m.Msg==0x800D){lowerMark=m.WParam!=Z;Invalidate();Update();return;}
            if(m.Msg==0x800F){Hide();return;}
            if(m.Msg==0x800C){Show();KeepAtFront(Handle);Update();return;}
            if(m.Msg==0x800B){BackColor=m.WParam.ToInt32()==1?Color.FromArgb(225,25,35):Color.FromArgb(25,205,40);Invalidate();Update();return;}
            base.WndProc(ref m);
        }
    }
    static Form Fixture(string title,Rectangle rect,Color fill,bool mark=false){return new FixtureWindow(title,rect,fill,mark);}
    static Point ClientPoint(IntPtr h,int x,int y){var p=new Point(x,y);if(!ClientToScreen(h,ref p))throw new Exception("fixture client point unavailable");return p;}
    static bool IsFixtureAt(Point p,params IntPtr[] fixtures){
        IntPtr w=GetAncestor(WindowFromPoint(p),2);
        foreach(var h in fixtures)if(w==h)return true;
        return false;
    }
    static void KeepAtFront(IntPtr h){
        // Only the disposable fixture is moved; no real user window is altered.
        // A temporary topmost promotion followed immediately by demotion keeps
        // the fixture on the top of the ordinary Z-order without lasting topmost.
        SetWindowPos(h,new IntPtr(-1),0,0,0,0,0x13);
        SetWindowPos(h,new IntPtr(-2),0,0,0,0,0x13);
    }
    static int MaxStep(Point p,int span){int max=0;Color previous=Pixel(new Point(p.X-span,p.Y));for(int i=-span+1;i<=span;i++){Color current=Pixel(new Point(p.X+i,p.Y));max=Math.Max(max,Dist(previous,current));previous=current;}return max;}
    static void CheckShellStyle(Form form,string name,bool overlay){
        int ex=Style(form.Handle,-20);
        Console.WriteLine(name+" extended style 0x"+ex.ToString("X"));
        Assert((ex&0x40000)==0&&(ex&0x80)!=0&&!form.ShowInTaskbar,name+" excluded from taskbar and switching");
        if(overlay)Assert((ex&0x08000020)==0x08000020,name+" non-activating and click-through");
    }
    static void CheckStroke(IntPtr hi,IntPtr overlay,string phase){
        Point mark=ClientPoint(hi,101,145),edge=ClientPoint(hi,115,145);
        int peak=0,contrast=765;
        for(int i=0;i<8;i++){
            Pump(24);
            if(!IsFixtureAt(mark,hi,overlay)||!IsFixtureAt(edge,hi,overlay))
                throw new Exception("occluded during "+phase);
            Color sample=Pixel(mark);
            peak=Math.Max(peak,Math.Max(sample.R,Math.Max(sample.G,sample.B)));
            contrast=Math.Min(contrast,Dist(sample,Pixel(edge)));
        }
        Assert(peak<65&&contrast>90,phase+" over eight frames: peak="+peak+", min contrast="+contrast);
    }
    static void VisualAcceptance(Glass upper,Settings cfg,IntPtr hi,IntPtr lo,IntPtr ground){
        Point left=ClientPoint(hi,200,150),right=ClientPoint(hi,345,150),mark=ClientPoint(hi,101,145),edge=ClientPoint(hi,115,145);
        KeepAtFront(ground);KeepAtFront(lo);KeepAtFront(hi);upper.Tick();Pump(80);cfg.Alpha=100;cfg.Blur=false;upper.SetBackdrop(100);upper.Tick();Pump(220);
        if(!IsFixtureAt(left,hi,lo,ground,upper.Handle)||!IsFixtureAt(right,hi,lo,ground,upper.Handle))throw new Exception("visual acceptance: controlled fixture occluded by another application");
        Color green=Pixel(left),blue=Pixel(right),black=Pixel(mark),nearEdge=Pixel(edge);
        Console.WriteLine("ACTUAL PIXELS lower-green = "+green+" / lower-blue = "+blue+" / target black mark = "+black+" / beside mark = "+nearEdge);
        Assert(green.G>green.R+45&&green.G>green.B+35,"target blank area reveals green lower window");
        Assert(blue.B>blue.R+35&&blue.B>blue.G+25,"different target blank area reveals blue lower scene");
        Assert(black.R<65&&black.G<65&&black.B<65&&Dist(black,nearEdge)>90,"foreground black mark stays sharp against revealed background");
        PostMessage(lo,0x800B,(IntPtr)1,Z);Pump(280);upper.Tick();Pump(260);
        if(!IsFixtureAt(left,hi,lo,ground,upper.Handle))throw new Exception("visual acceptance: lower recolor became occluded");
        Color red=Pixel(left),blueStable=Pixel(right),blackStable=Pixel(mark);
        Console.WriteLine("ACTUAL PIXELS after live recolor: red = "+red+" / blue = "+blueStable+" / foreground mark = "+blackStable);
        Assert(red.R>red.G+45&&red.R>red.B+35&&Dist(green,red)>130,"live change in lower window red replaces green via glass");
        Assert(Dist(blue,blueStable)<65,"independent lower blue area stays blue");
        Assert(Dist(black,blackStable)<65,"foreground color stays stable across lower scene change");
        R lowerBounds;if(DwmGetWindowAttribute(lo,9,out lowerBounds,16)!=0)GetWindowRect(lo,out lowerBounds);
        Point seam=new Point(lowerBounds.r,left.Y);
        int sharpStep=MaxStep(seam,24);
        cfg.Blur=true;cfg.BlurPercent=30;upper.Tick();Pump(300);Color blurred=Pixel(left),blurMark=Pixel(mark),blurEdge=Pixel(edge);
        int blurredStep=MaxStep(seam,24); Console.WriteLine("Blurred foreground: mark="+blurMark+", beside="+blurEdge+", sharpest foreground-edge step="+MaxStep(ClientPoint(hi,95,145),8));
        Console.WriteLine("Actual lower boundary strongest one-pixel step: radius0="+sharpStep+", radius14="+blurredStep);
        Assert(blurred.R>blurred.G+30&&blurred.R>blurred.B+20,"Gaussian blur still reveals actual lower red, not self-haze");
        Assert(sharpStep>40&&blurredStep<sharpStep*.8,"Gaussian radius smooths actual lower-window boundary");
        Assert(Dist(blurMark,blackStable)<65&&Dist(blurMark,blurEdge)>90,"foreground stays sharp while actual backdrop is blurred");
        CheckStroke(hi,upper.Handle,"blurred stroke");
        cfg.Alpha=45;upper.SetBackdrop(45);Pump(180);Color defaultRed=Pixel(left),defaultBlue=Pixel(right),defaultMark=Pixel(mark);
        Console.WriteLine("Actual pixels at default 45% reveal: red="+defaultRed+", blue="+defaultBlue+", mark="+defaultMark);
        Assert(defaultRed.R>defaultRed.G+25&&defaultBlue.B>defaultBlue.R+25&&Dist(defaultRed,defaultBlue)>70,"default 45% reveal shows distinct lower-window colors");
        Assert(defaultMark.R<65&&defaultMark.G<65&&defaultMark.B<65,"default reveal preserves foreground mark");
        CheckStroke(hi,upper.Handle,"45% stroke");
        cfg.Protect=false;upper.RefreshProtection();Pump(180);
        Assert(!upper.TestHasCopy,"disabled protection unregisters all foreground thumbnails");
        Assert(Pixel(mark).R>75,"disabling protection removes the sharp layer");
        cfg.Protect=true;upper.RefreshProtection();Pump(180);
        CheckStroke(hi,upper.Handle,"re-enabled stroke");
        cfg.Mode=0;cfg.Blur=true;cfg.BlurPercent=30;cfg.Alpha=35;cfg.Tolerance=32;cfg.Feather=100;
        upper.ReloadMode();upper.Tick();Pump(200);
        CheckStroke(hi,upper.Handle,"auto 30% / 35%");
        cfg.Mode=1;cfg.Tolerance=4;cfg.Feather=93;upper.ReloadMode();
        PostMessage(lo,0x800B,Z,Z);Pump(150);cfg.Alpha=70;cfg.Blur=true;cfg.BlurPercent=30;upper.SetBackdrop(70);upper.Tick();Pump(150);
        pixelsVerified=true;
    }
    // Publish a complete record, even if the parent polls during startup.
    static void PublishHandles(string path,string handles){
        File.WriteAllText(path+".tmp",handles);
        File.Move(path+".tmp",path);
    }
    static void FixtureMain(string ready){
        var work=Screen.PrimaryScreen.WorkingArea;
        int w=Math.Min(420,work.Width-100),ht=Math.Min(330,work.Height-100);
        int x=Environment.GetEnvironmentVariable("WINGLASS_TEST_LEFT")=="1"?0:Math.Max(0,work.Width-w-240);
        work.Offset(x,Math.Min(60,Math.Max(0,work.Height-ht-135)));
        var ground=Fixture("WinGlass 09 Test Backdrop",new Rectangle(work.Left+12,work.Top+12,w+170,ht+90),Color.FromArgb(25,55,225));
        var a=Fixture("WinGlass 09 Test Lower",new Rectangle(work.Left+35,work.Top+35,w,ht),Color.FromArgb(25,205,40));
        var b=Fixture("WinGlass Auto Test Upper",new Rectangle(work.Left+180,work.Top+105,w,ht),Color.White,true);
        ground.Show();a.Show();b.Show();KeepAtFront(ground.Handle);KeepAtFront(a.Handle);KeepAtFront(b.Handle);b.Activate();Application.DoEvents();DwmFlush();
        PublishHandles(ready,a.Handle.ToInt64()+"|"+b.Handle.ToInt64()+"|"+ground.Handle.ToInt64());
        var ctx=new ApplicationContext();
        int closed=0;EventHandler finish=(s,e)=>{if(++closed>=3)ctx.ExitThread();};ground.FormClosed+=(s,e)=>finish(s,e);a.FormClosed+=(s,e)=>finish(s,e);b.FormClosed+=(s,e)=>finish(s,e);
        var timeout=new System.Windows.Forms.Timer{Interval=65000};timeout.Tick+=(s,e)=>{timeout.Stop();a.Close();b.Close();ground.Close();ctx.ExitThread();};timeout.Start();
        Application.Run(ctx);
    }
    static void LatencyFixture(string ready){
        var work=Screen.PrimaryScreen.WorkingArea;
        var pointer=Cursor.Position;
        if(pointer.X<work.Left+work.Width/2)work.X=work.Right-480;
        if(pointer.Y<work.Top+work.Height/2)work.Y=work.Height>=920?work.Bottom-530:work.Bottom-380;
        var ground=Fixture("WinGlass timing backdrop",new Rectangle(work.X+20,work.Y+20,440,340),Color.FromArgb(25,55,225));
        var target=Fixture("WinGlass timing target",new Rectangle(work.X+80,work.Y+60,310,250),Color.White,true);
        ground.Show();KeepAtFront(ground.Handle);IntPtr targetHandle=target.Handle; // created but NOT shown
        PostMessage(ground.Handle,0x8010,(IntPtr)1,Z);
        PublishHandles(ready,ground.Handle.ToInt64()+"|"+targetHandle.ToInt64());
        var ctx=new ApplicationContext();
        var timeout=new System.Windows.Forms.Timer{Interval=15000};
        timeout.Tick+=(s,e)=>{timeout.Stop();target.Close();ground.Close();ctx.ExitThread();};
        target.FormClosed+=(s,e)=>{ground.Close();ctx.ExitThread();};timeout.Start();Application.Run(ctx);
    }
    static long MeasureArrival(bool useEvents){
        string ready=Path.Combine(Path.GetTempPath(),"WinGlass-timing-"+Guid.NewGuid().ToString("N")+".txt");
        Process child=null;Host host=null;IntPtr h=Z,ground=Z;Stopwatch sw=null;long elapsed=-1;
        try{
            child=Process.Start(new ProcessStartInfo{FileName=Application.ExecutablePath,Arguments="--latency-fixture \""+ready+"\"",UseShellExecute=false,CreateNoWindow=true});
            var wait=Stopwatch.StartNew();while(!File.Exists(ready)&&wait.ElapsedMilliseconds<4000)Pump(30);
            if(!File.Exists(ready))throw new Exception("timing fixture failed");
            var parts=File.ReadAllText(ready).Split('|');ground=(IntPtr)long.Parse(parts[0]);h=(IntPtr)long.Parse(parts[1]);
            host=new Host();host.FixtureStart((uint)child.Id,new HashSet<IntPtr>{h},hw=>{if(hw==h&&sw!=null)elapsed=sw.ElapsedMilliseconds;},useEvents,useEvents?Host.FallbackInterval:350);
            Assert(!useEvents||host.FixtureHooksActive,"event hooks registered for isolated fixture");
            Pump(15);sw=Stopwatch.StartNew();
            if(useEvents){
                PostMessage(h,0x800C,Z,Z);
                while(!IsWindowVisible(h)&&sw.ElapsedMilliseconds<1000)Application.DoEvents();
                bool shown=IsWindowVisible(h);
                Pump(20);PostMessage(h,0x800F,Z,Z);Pump(145);
                Assert(shown&&elapsed<0&&!IsWindowVisible(h)&&(Style(h,-20)&Layer)==0,"short popup never made transparent");
                sw.Restart();
            }
            PostMessage(h,0x800C,Z,Z);
            while(elapsed<0&&sw.ElapsedMilliseconds<2500)Pump(10);
            Assert(elapsed>=WindowGate.DelayMs&&(Style(h,-20)&Layer)!=0&&Alpha(h)>=0,"persistent window attaches after stability delay");
            Console.WriteLine((useEvents?"EVENT+100ms":"SIMULATED 350ms polling baseline")+" show request to live attach: "+elapsed+" ms");
            if(useEvents&&elapsed>=0){
                Pump(420);
                Assert(host.FixtureSynced&&host.FixtureFrames>=5,"compositor drives reveal, ticks="+host.FixtureFrames);
                R before,after,overlay;GetWindowRect(h,out before);
                for(int j=1;j<=12;j++)SetWindowPos(h,Z,before.Bounds.X+j,before.Bounds.Y+j,320+j,258+j,0x14);
                Pump(120);
                var worker=host.FixtureWorker;
                Assert(worker!=null&&DwmGetWindowAttribute(h,9,out after,16)==0&&GetWindowRect(worker.Handle,out overlay)&&
                    overlay.Bounds==after.Bounds,"coalesced move and resize follow final bounds");
                if(worker!=null)CheckLayeredSprite(worker,h,true);
                host.FixtureSuspendClock();Pump(210);
                Assert(!host.FixtureSynced&&host.FixtureWorker!=null,"timer recovers after compositor signals stop");
            }
            return elapsed;
        }finally{if(host!=null)host.FixtureStop();if(h!=Z&&IsWindow(h))PostMessage(h,0x10,Z,Z);if(ground!=Z&&IsWindow(ground))PostMessage(ground,0x10,Z,Z);
            if(child!=null){try{if(!child.WaitForExit(2000))child.Kill();}catch{}child.Dispose();}
            try{if(File.Exists(ready))File.Delete(ready);}catch{}}
    }
    static void Latency(){
        Assert(Host.FallbackInterval<=100,"bounded fallback at most 100ms");
        Assert(Host.RetryDelay(1)==60&&Host.RetryDelay(2)==120&&Host.RetryDelay(6)<=1500,"readiness retry is fast and bounded");
        var baseline=new List<long>();var fast=new List<long>();
        for(int i=0;i<3;i++){baseline.Add(MeasureArrival(false));fast.Add(MeasureArrival(true));}
        baseline.Sort();fast.Sort();Console.WriteLine("Median polling="+baseline[1]+" ms, event-driven="+fast[1]+" ms");
        Assert(baseline[0]>=0&&fast[0]>=0&&fast[1]<baseline[1],"event-driven median improves on simulated old polling cadence");
    }
    static void Runtime(bool known,bool requirePixels){
        if(known)Console.WriteLine("FIXTURE MODE: uses known synthetic colors; automatic screen sampling is not being tested.");
        string ready=Path.Combine(Path.GetTempPath(),"WinGlass10-test-"+Guid.NewGuid().ToString("N")+".txt");
        Process child=null;IntPtr lo=Z,hi=Z,ground=Z;Glass lower=null,upper=null;var cfg=new Settings{Mode=1,Protect=true,Alpha=70,Blur=true,BlurPercent=30};
        try{
            child=Process.Start(new ProcessStartInfo{FileName=Application.ExecutablePath,Arguments="--fixture \""+ready+"\"",UseShellExecute=false,CreateNoWindow=true});
            Stopwatch sw=Stopwatch.StartNew();while(!File.Exists(ready)&&sw.ElapsedMilliseconds<6000)Pump(40);
            if(!File.Exists(ready))throw new Exception("fixture did not start");
            var parts=File.ReadAllText(ready).Split('|');lo=(IntPtr)long.Parse(parts[0]);hi=(IntPtr)long.Parse(parts[1]);ground=(IntPtr)long.Parse(parts[2]);
            Pump(300);
            KeepAtFront(ground);KeepAtFront(lo);KeepAtFront(hi);Pump(130);
            Glass.testEligibleFixtures=new HashSet<IntPtr>{lo,hi,ground};
            Assert(Glass.IsEligible(lo)&&Glass.IsEligible(hi),"two isolated disposable windows eligible (test whitelist)");
            var rhi=new R();GetWindowRect(hi,out rhi);
            var gate=new WindowGate();
            Glass.FindWindows(gate);Pump(130);
            gate.Forget(lo);
            upper=new Glass(cfg,gate);
            Assert(known?upper.StartFixture(hi,Color.White):upper.Start(hi,77),"live glass starts on previously non-layered target");
            Assert(Alpha(hi)==255,"starts with no background transmission");
            Assert(!upper.TestContains(lo),"unconfirmed lower window excluded from first scene");
            Pump(100);upper.Tick();int mid=Alpha(hi);
            Assert(mid<255&&mid>InvokeAlpha(70),"intermediate opacity on the real window: "+mid);
            Pump(215);upper.Tick();
            Assert(upper.TestContains(lo),"stable lower window included after rescan");
            CheckShellStyle(upper,"glass",true);
            Assert(Alpha(hi)==InvokeAlpha(70),"actual target alpha tracks reveal slider, not forced near-transparent constant");
            Pump(250);upper.Tick();Pump(120);
            try{VisualAcceptance(upper,cfg,hi,lo,ground);}
            catch(Exception e){Console.WriteLine("UNVERIFIED pixel acceptance: "+e.Message);if(requirePixels)fail++;cfg.Alpha=70;cfg.Blur=true;cfg.BlurPercent=30;upper.SetBackdrop(70);upper.Tick();}
            KeepAtFront(ground);KeepAtFront(lo);KeepAtFront(hi);
            PostMessage(lo,0x800B,Z,Z);Pump(180);upper.Tick();Pump(180);
            // A disposable no-activate tool window moves between the target and
            // glass like a candidate strip or a drag helper. Do not reorder it.
            int before=Style(lo,-20);
            SetStyle(lo,-20,before|0x08000080);
            try{
                R box;GetWindowRect(lo,out box);
                bool stable=true;
                for(int step=0;step<4;step++){
                    stable&=SetWindowPos(lo,hi,box.Bounds.X+step*5,box.Bounds.Y,0,0,0x11);
                    Pump(145);
                    stable&=upper.TestInPlace()&&upper.Tick()&&!upper.TestContains(lo)&&!Glass.IsEligible(lo);
                }
                Assert(stable,"moving candidate/drag popup is never mirrored or targeted");
                SetWindowPos(lo,hi,box.Bounds.X,box.Bounds.Y,0,0,0x11);
            }finally{SetStyle(lo,-20,before);}
            Pump(150);upper.Tick();Pump(150);
            Assert(upper.TestContains(lo),"normal lower window returns after transient style clears");
            // Give lower fixture a pre-existing layered state and preserve alpha=177.
            SetStyle(lo,-20,Style(lo,-20)|Layer);
            Assert(SetLayeredWindowAttributes(lo,0,177,2)&&Alpha(lo)==177,"fixture original layered alpha 177");
            DwmFlush();Pump(180);
            lower=new Glass(cfg);
            Assert(known?lower.StartFixture(lo,Color.FromArgb(25,205,40)):lower.Start(lo,77),"live glass starts on previously layered target");
            Assert(Alpha(lo)==255,"layered target starts with no transmission");
            Assert(lower.SetBackdrop(35)&&Alpha(lo)==InvokeAlpha(35),"slider interrupts entrance immediately");
            Pump(315);lower.Tick();
            Assert(Alpha(lo)==InvokeAlpha(35),"entrance cannot override slider");
            lower.SetBackdrop(70);
            Assert(Alpha(lo)==InvokeAlpha(70),"lower glass active at slider alpha");
            // Compare two points on the same flat lower surface, one under the
            // transparent test window and one directly visible to its left.
            cfg.Blur=false;upper.SetBackdrop(100);
            Point inside=ClientPoint(hi,180,145),outside=ClientPoint(lo,70,215);
            foreach(int amount in new[]{70,35}){
                lower.SetBackdrop(amount);Pump(160);lower.Tick();upper.Tick();Pump(200);
                Color direct=Pixel(outside),through=Pixel(inside);
                Console.WriteLine("STACK "+amount+" direct="+direct+" through="+through);
                Assert(Dist(direct,through)<25&&direct.B>60&&direct.G>50,"live lower opacity "+amount);
            }
            using(var panel=new FixturePanel()){
                panel.StartPosition=FormStartPosition.Manual;panel.FormBorderStyle=FormBorderStyle.None;
                panel.Bounds=new Rectangle(inside.X-60,inside.Y-50,120,100);
                panel.BackColor=Color.Magenta;
                panel.Show();
                Assert(SetWindowPos(panel.Handle,upper.Handle,0,0,0,0,0x13),"place settings below upper window");
                Pump(200);upper.Tick();Pump(180);
                Color panelColor=Pixel(inside);
                Console.WriteLine("STACK panel="+panelColor);
                Assert(Dist(panelColor,Color.Magenta)<25,"panel visible through upper glass");
                panel.Hide();Pump(180);lower.Tick();upper.Tick();Pump(180);
                Assert(IsFixtureAt(inside,hi,upper.Handle)&&IsFixtureAt(outside,lo,lower.Handle),"unobstructed after panel hide");
                Console.WriteLine("STACK after hide "+Pixel(inside)+" expected "+Pixel(outside));
                Assert(Dist(Pixel(inside),Pixel(outside))<25,"hidden panel leaves no ghost");
            }
            lower.SetBackdrop(70);Pump(150);lower.Tick();upper.Tick();Pump(220);
            PostMessage(lo,0x800D,(IntPtr)1,Z);Pump(300);
            Console.WriteLine("STACK stroke "+Pixel(inside));
            Assert(Dist(Pixel(inside),Color.Black)<45,"lower protected stroke visible through glass");
            PostMessage(lo,0x800D,Z,Z);Pump(300);
            Assert(Dist(Pixel(inside),Pixel(outside))<25,"lower stroke disappears live");
            cfg.Feather=100;cfg.Tolerance=32;cfg.Shade=65;upper.RefreshColor();lower.RefreshColor();
            cfg.Blur=true;cfg.BlurPercent=30;cfg.Alpha=69;lower.SetBackdrop(69);upper.SetBackdrop(69);
            RunStack(lower,upper,400);
            Color below=Pixel(outside),observed=Pixel(inside);
            int alpha=InvokeAlpha(69);
            Color expected=Color.FromArgb(alpha+below.R*(255-alpha)/255,alpha+below.G*(255-alpha)/255,alpha+below.B*(255-alpha)/255);
            Console.WriteLine("STACK 4px/69% expected="+expected+" observed="+observed);
            Assert(Dist(expected,observed)<25,"4px blur over a 69% transparent lower window");
            foreach(int pct in new[]{30,45,60,80,100}){
                cfg.Tolerance=4;cfg.Feather=93;cfg.Shade=18;cfg.Blur=true;cfg.BlurPercent=pct;
                upper.RefreshColor();lower.RefreshColor();RunStack(lower,upper,200);
                Color sample=Pixel(inside);
                Console.WriteLine("STACK default edge settings "+pct+"% "+sample);
                Assert(Dist(expected,sample)<30,"stack with default edges "+pct+"%");
            }
            cfg.Blur=false;cfg.Alpha=70;upper.SetBackdrop(100);lower.SetBackdrop(70);
            Pump(180);lower.Tick();upper.Tick();Pump(200);
            // Reversing two managed windows must not create a thumbnail cycle.
            KeepAtFront(lo);
            for(int i=0;i<3;i++){Pump(160);lower.Tick();upper.Tick();}
            Pump(180);
            Console.WriteLine("STACK reversed "+Pixel(inside)+" outside="+Pixel(outside));
            Assert(IsFixtureAt(inside,lo,lower.Handle)&&Dist(Pixel(inside),Pixel(outside))<25,"reversed stack is live");
            KeepAtFront(hi);
            for(int i=0;i<3;i++){Pump(160);upper.Tick();lower.Tick();}
            Pump(180);
            Assert(IsFixtureAt(inside,hi,upper.Handle)&&Dist(Pixel(inside),Pixel(outside))<25,"original stack restored");
            Console.WriteLine("STACK end "+Pixel(inside)+" outside="+Pixel(outside)+" native="+Alpha(hi)+" "+Alpha(lo));
            // Independent blur and reveal updates on actual composition.
            cfg.Blur=true;cfg.BlurPercent=45;Assert(upper.Tick(),"blur percentage update on live scene");
            Assert(upper.SetBackdrop(100),"background reveal 100% on independent matte scene");
            cfg.Protect=false;cfg.Alpha=100;upper.RefreshProtection();
            Assert(Alpha(hi)==2&&upper.SetBackdrop(100),"100% reveal remains nonzero in unprotected mode");
            cfg.Protect=true;cfg.Alpha=70;upper.RefreshProtection();
            GetWindowRect(hi,out rhi);var old=rhi.Bounds;
            Assert(SetWindowPos(hi,Z,old.X+15,old.Y+10,old.Width+23,old.Height+17,0x14),"fixture moved and resized");
            Pump(80);Assert(upper.Tick(),"worker follows movement/resize");
            Pump(160);R actual,overlay;
            bool aligned=DwmGetWindowAttribute(hi,9,out actual,16)==0&&GetWindowRect(upper.Handle,out overlay)&&actual.Bounds==overlay.Bounds;
            CheckShellStyle(upper,"resized glass",true);
            Assert(aligned,"overlay follows exact extended frame bounds after resize");
            // No manual Tick during the burst. Both moving layers must track
            // native location events even when the foreground stays still.
            R loStart,hiStart;GetWindowRect(lo,out loStart);GetWindowRect(hi,out hiStart);
            long peakDelay=0,total=0;int matched=0;
            for(int n=0;n<24;n++){
                bool front=n>=12;
                var start=front?hiStart.Bounds:loStart.Bounds;
                IntPtr moving=front?hi:lo;
                int step=n%12;
                var sampleClock=Stopwatch.StartNew();
                if(!SetWindowPos(moving,Z,start.X+step*4+3,start.Y+step*2,
                    start.Width+(step>=6?step:0),start.Height+(step>=6?step:0),0x14))break;
                R expectedBox;GetWindowRect(lo,out expectedBox);
                do{
                    Application.DoEvents();
                    if(DwmGetWindowAttribute(hi,9,out actual,16)==0&&GetWindowRect(upper.Handle,out overlay)&&
                       actual.Bounds==overlay.Bounds&&upper.TestBounds(lo)==expectedBox.Bounds){
                        matched++;break;
                    }
                    Thread.Sleep(1);
                }while(sampleClock.ElapsedMilliseconds<120);
                peakDelay=Math.Max(peakDelay,sampleClock.ElapsedMilliseconds);total+=sampleClock.ElapsedMilliseconds;
            }
            Console.WriteLine("drag burst matches="+matched+"/24, mean="+(total/24.0).ToString("F1")+" ms, peakDelay="+peakDelay+" ms");
            Assert(matched==24&&upper.Tracking,"motion tracks upper and lower geometry without polling");
            SetWindowPos(lo,Z,loStart.l,loStart.t,loStart.Bounds.Width,loStart.Bounds.Height,0x14);
            SetWindowPos(hi,Z,hiStart.l,hiStart.t,hiStart.Bounds.Width,hiStart.Bounds.Height,0x14);
            Pump(80);lower.Tick();upper.Tick();Pump(260);lower.Tick();upper.Tick();
            Assert(!upper.Tracking&&!lower.Tracking,"motion returns to idle");
            cfg.Protect=false;cfg.Blur=true;cfg.BlurPercent=30;cfg.Alpha=20;
            lower.RefreshProtection();upper.RefreshProtection();
            RunStack(lower,upper,400);
            below=Pixel(outside);alpha=InvokeAlpha(cfg.Alpha);
            expected=Color.FromArgb(alpha+below.R*(255-alpha)/255,alpha+below.G*(255-alpha)/255,alpha+below.B*(255-alpha)/255);
            int stackError=0;
            for(int frameIndex=0;frameIndex<16;frameIndex++){
                lower.Tick();upper.Tick();Pump(24);
                stackError=Math.Max(stackError,Dist(expected,Pixel(inside)));
            }
            Assert(stackError<25,"unprotected stack at 10px / 20% stays intact, peak error "+stackError);
            upper.FailNextRestoreForTest();
            int lastAlpha=Alpha(hi);Assert(!upper.Stop()&&upper.Stopping&&!upper.Tick()&&Alpha(hi)==lastAlpha,"failed restoration stays pending and does not resume glass");
            Assert(upper.Stop()&&(Style(hi,-20)&Layer)==0,"retry restores originally non-layered window");
            PostMessage(upper.Handle,0x8031,Z,Z);Pump(80);
            Assert(upper.Stop()&&!upper.Tick()&&!IsWindowVisible(upper.Handle),"repeated stop / queued move cannot revive glass");
            Assert(lower.Stop()&&(Style(lo,-20)&Layer)!=0&&Alpha(lo)==177,"stop restores pre-existing layered alpha exactly");
            Assert(lower.Stop()&&Alpha(lo)==177,"repeated restore preserves native alpha");
            Assert(Glass.TestWatchers==0,"geometry listener detached after stop");
            KeepAtFront(hi);Pump(100);
            var plainSettings=new Settings{Alpha=15};
            using(var plain=new Glass(plainSettings)){
                Assert(plain.Start(hi,255),"plain glass starts with protection off");
                Pump(340);plain.Tick();Pump(120);
                int ex=Style(lo,-20);R box;GetWindowRect(lo,out box);
                bool stable=true;
                try{
                    SetStyle(lo,-20,ex|0x08000080);
                    int peak=0;
                    var start=ClientPoint(hi,175,64);
                    using(var patch=new Bitmap(168,128))
                    using(var g=Graphics.FromImage(patch))
                    for(int i=0;i<16;i++){
                        stable&=PostMessage(hi,0x800E,(IntPtr)i,Z);
                        stable&=SetWindowPos(lo,hi,rhi.l+20+i*6,rhi.t+65,80,32,0x10);
                        Pump(35);
                        g.CopyFromScreen(start,Point.Empty,patch.Size);
                        // The white fixture at 15% transmission over solid blue.
                        for(int x=0;x<patch.Width;x+=12)for(int y=0;y<patch.Height;y+=12)
                            peak=Math.Max(peak,Dist(patch.GetPixel(x,y),Color.FromArgb(221,225,251)));
                        stable&=plain.Tick()&&!plain.TestHasCopy&&Alpha(hi)==InvokeAlpha(15)&&plain.TestInPlace();
                    }
                    Assert(peak<20,"no background patches across 2464 samples, peak RGB distance "+peak);
                    Assert(!plain.TestCalibrated,"plain mode never samples application pixels");
                    Assert(stable&&!plain.TestContains(lo),"continuous text refresh and moving popup keep plain glass stable");
                    foreach(int pref in new[]{1,2,3}){
                        PostMessage(hi,0x8011,(IntPtr)pref,Z);Pump(380);plain.Tick();
                        Assert(pref==1?plain.TestCorner==0:plain.TestCorner>0,"live corner preference "+pref+" radius "+plain.TestCorner);
                    }
                    PostMessage(hi,0x8011,Z,Z);
                    KeepAtFront(ground);KeepAtFront(hi);Pump(150);plain.Tick();
                    PostMessage(ground,0x8010,(IntPtr)1,Z);
                    plainSettings.Blur=false;plainSettings.Alpha=70;plain.SetBackdrop(70);plain.Tick();Pump(180);
                    var sample=ClientPoint(hi,185,88);
                    int sharp=MaxStep(sample,24),worst=0;
                    plainSettings.Blur=true;plainSettings.BlurPercent=30;plain.Tick();Pump(150);
                    using(var patch=new Bitmap(100,100))
                    using(var g=Graphics.FromImage(patch)){
                        for(int i=0;i<32;i++){
                            int x=165+Math.Abs(90-(i*31)%180);
                            PostMessage(hi,0x8012,(IntPtr)x,Z);
                            plain.TestPointer=ClientPoint(hi,x,88);
                            plain.Tick();Pump(16);
                            g.CopyFromScreen(ClientPoint(hi,165,75),Point.Empty,patch.Size);
                            for(int y=0;y<100;y+=3)for(int x1=1;x1<100;x1++)
                                worst=Math.Max(worst,Dist(patch.GetPixel(x1-1,y),patch.GetPixel(x1,y)));
                        }
                    }
                    Assert(sharp>350&&worst<sharp/3,"rapid pointer over stripe/text pattern: sharp step "+sharp+" peak blurred "+worst);
                    plain.Tick();Assert(!plain.PointerMoving,"stationary pointer leaves fast mode");
                    CheckSprite(plain,hi);
                    KeepAtFront(ground);KeepAtFront(hi);Pump(160);plain.Tick();DwmFlush();
                    CheckLayeredSprite(plain,hi);
                    int beforeAlpha=Alpha(hi);
                    IntPtr scene=plain.Handle;
                    SetStyle(hi,-20,Style(hi,-20)&~0x80000);
                    Assert(plain.Tick()&&plain.Handle==scene&&(Style(hi,-20)&0x80000)==0,"single missing style sample keeps scene without writing");
                    SetStyle(hi,-20,Style(hi,-20)|0x80000);
                    SetLayeredWindowAttributes(hi,0,(byte)beforeAlpha,2);
                    Assert(plain.Tick()&&Alpha(hi)==beforeAlpha&&!plain.Revealing,"transient reset does not restart reveal");
                    SetStyle(hi,-20,Style(hi,-20)&~0x80000);
                    plain.Tick();Pump(125);
                    Assert(plain.Tick()&&plain.Handle==scene&&Alpha(hi)==beforeAlpha,"persistent style loss repaired in place");
                    Assert(plain.Tick(false)&&plain.Exiting&&plain.Handle==scene&&Alpha(hi)==beforeAlpha,"exit hold keeps scene and alpha unchanged");
                    Pump(30);
                    Assert(plain.Tick(false)&&Alpha(hi)==beforeAlpha,"exit hold keeps alpha unchanged within 60ms");
                    Assert(plain.Tick(true)&&!plain.Exiting&&!plain.Revealing&&plain.Handle==scene&&Alpha(hi)==beforeAlpha,"recovery within 60ms cancels exit without reveal");
                    Assert(plain.Tick(false)&&plain.Exiting,"begin soft exit for mid-fade recovery");
                    Pump(165);
                    Assert(plain.Tick(false)&&plain.Handle==scene&&Alpha(hi)>beforeAlpha&&Alpha(hi)<255,"soft exit fades alpha nonlinearly after 60ms");
                    Assert(plain.Tick(true)&&!plain.Exiting&&plain.Revealing&&plain.Handle==scene,"mid-fade recovery keeps scene and eases back");
                    Pump(320);plain.Tick(true);
                    Assert(!plain.Revealing&&Alpha(hi)==beforeAlpha,"mid-fade recovery returns to target alpha");
                    Pump(120);
                    // Four independently sized moving circles over a fine stripe pattern.
                    // Scan the flat pixels inside and around the animated dirty rectangles.
                    int maxError=0,frames=0,dotAlpha=InvokeAlpha(70);
                    using(var reference=new Bitmap(176,52))
                    using(var patch=new Bitmap(176,52))
                    using(var g=Graphics.FromImage(patch)){
                        using(var initial=Graphics.FromImage(reference))
                            initial.CopyFromScreen(ClientPoint(hi,165,53),Point.Empty,reference.Size);
                        for(int n=1;n<=64;n++){
                            PostMessage(hi,0x8013,(IntPtr)n,Z);
                            Pump(25);plain.Tick();DwmFlush();
                            g.CopyFromScreen(ClientPoint(hi,165,53),Point.Empty,patch.Size);
                            int dark=0;
                            for(int y=0;y<52;y+=2)for(int x=0;x<176;x+=2){
                                var pixel=patch.GetPixel(x,y);
                                var baseline=reference.GetPixel(x,y);
                                // At 70% transmission a black dot replaces only the 77-level
                                // foreground contribution, regardless of the underlying color.
                                int delta=baseline.R-pixel.R;
                                if(Math.Abs(delta-dotAlpha)<=2)dark++;
                                else maxError=Math.Max(maxError,Dist(pixel,baseline));
                            }
                            if(dark>10)frames++;
                        }
                    }
                    Assert(frames>55&&maxError<20,"stationary pointer animation frames "+frames+" peak error "+maxError);
                    PostMessage(hi,0x8013,Z,Z);
                    // Re-establish both halves of the controlled stripe scene after
                    // dismissing the topmost sprite, before testing the corner.
                    KeepAtFront(ground);KeepAtFront(hi);Pump(180);plain.Tick();
                    plain.SetBackdrop(100);
                    R frame;GetWindowRect(plain.Handle,out frame);
                    Point tip=new Point(frame.l+1,frame.t+1);
                    Console.WriteLine("Corner probe "+tip+" frame "+frame.Bounds+" ground "+plain.TestBounds(ground));
                    PostMessage(hi,0x8011,(IntPtr)1,Z);Pump(400);plain.Tick();Pump(120);
                    Color square=Pixel(tip);
                    PostMessage(hi,0x8011,(IntPtr)2,Z);Pump(400);plain.Tick();Pump(120);
                    Color rounded=Pixel(tip);
                    Assert(Dist(square,rounded)>100,"corner pixel changes with clipping: "+square+" to "+rounded);
                    PostMessage(hi,0x8011,Z,Z);
                    PostMessage(ground,0x8010,Z,Z);plain.TestPointer=null;
                    plainSettings.Alpha=15;plain.SetBackdrop(15);Pump(120);
                    plainSettings.Protect=true;plain.RefreshProtection();Pump(100);
                    Assert(plain.TestHasCopy&&plain.TestCalibrated,"first opt-in builds foreground on demand");
                    plainSettings.Protect=false;plain.RefreshProtection();Pump(100);
                    Assert(!plain.TestHasCopy&&plain.Tick(),"opt-out releases full effect tree");
                    Assert(plain.Tick(false)&&plain.Exiting,"begin full soft exit");
                    Pump(300);
                    Assert(!plain.Tick(false)&&plain.Stop()&&(Style(hi,-20)&0x80000)==0,"full soft exit completes and restores window");
                }finally{
                    plain.Stop();
                    SetStyle(lo,-20,ex);
                    SetWindowPos(lo,hi,box.Bounds.X,box.Bounds.Y,box.Bounds.Width,box.Bounds.Height,0x10);
                }
            }
            var work=Screen.FromHandle(hi).Bounds;
            // Only change the disposable fixture to a borderless monitor-sized window, then restore.
            int origStyle=Style(hi,-16);GetWindowRect(hi,out rhi);
            try{
                SetStyle(hi,-16,(origStyle & ~0x00C00000) | 0x01040000);
                SetWindowPos(hi,Z,work.X,work.Y,work.Width,work.Height,0x34);Pump(80);
                Assert(!Glass.IsFullscreen(hi)&&Glass.IsEligible(hi),"monitor-sized maximized custom frame eligible");
                SetStyle(hi,-16,(origStyle & ~0x00C40000) | unchecked((int)0x80000000));
                SetWindowPos(hi,Z,work.X,work.Y,work.Width,work.Height,0x34);Pump(80);
                R full;GetWindowRect(hi,out full);Console.WriteLine("Fullscreen fixture: raw="+full.Bounds+", monitor="+work+", style=0x"+Style(hi,-16).ToString("X8"));
                Assert(Glass.IsFullscreen(hi)&&!Glass.IsEligible(hi),"fullscreen fixture excluded");
            }finally{
                SetStyle(hi,-16,origStyle);var saved=rhi.Bounds;
                SetWindowPos(hi,Z,saved.X,saved.Y,saved.Width,saved.Height,0x34);Pump(60);
            }
        }catch(Exception e){Console.WriteLine("Runtime error: "+e);fail++;}
        finally{
            if(upper!=null){try{upper.Stop();upper.Dispose();}catch{}}
            if(lower!=null){try{lower.Stop();lower.Dispose();}catch{}}
            if(lo!=Z&&IsWindow(lo))PostMessage(lo,0x10,Z,Z);if(hi!=Z&&IsWindow(hi))PostMessage(hi,0x10,Z,Z);if(ground!=Z&&IsWindow(ground))PostMessage(ground,0x10,Z,Z);
            if(child!=null){try{if(!child.WaitForExit(3000))child.Kill();}catch{}child.Dispose();}
            try{if(File.Exists(ready))File.Delete(ready);}catch{}
        }
    }
    [DllImport("user32")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point p,ref Size size,IntPtr dc,ref Point src,int key,ref int blend,int mode);
    [DllImport("gdi32")]static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32")]static extern IntPtr SelectObject(IntPtr h,IntPtr obj);
    [DllImport("gdi32")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32")]static extern bool DeleteDC(IntPtr dc);
    // Unlike a color key, ULW_ALPHA submits the entire per-pixel sprite each frame.
    static void CheckLayeredSprite(Glass glass,IntPtr hi,bool hostDriven=false,Action stackTick=null){
        Point origin=ClientPoint(hi,165,75),zero=Point.Empty;
        using(var sprite=new FixturePanel())
        using(var pixels=new Bitmap(240,240))
        using(var reference=new Bitmap(100,80))
        using(var frame=new Bitmap(100,80))
        using(var g=Graphics.FromImage(frame)){
            using(var paint=Graphics.FromImage(pixels))paint.FillEllipse(Brushes.Orange,2,2,12,12);
            using(var capture=Graphics.FromImage(reference))capture.CopyFromScreen(origin,zero,reference.Size);
            if(hostDriven){
                // A stable but missing glass layer must not pass the flicker test.
                int opacity=Alpha(hi),expected=opacity+(255-opacity)/2;
                Color sample=reference.GetPixel(50,40);
                Assert(opacity>0&&opacity<255&&Math.Abs(sample.R-expected)<8&&Math.Abs(sample.G-expected)<8&&
                    Math.Abs(sample.B-expected)<8,"blurred stripe baseline "+sample+" expected "+expected);
            }
            sprite.FormBorderStyle=FormBorderStyle.None;sprite.StartPosition=FormStartPosition.Manual;
            sprite.Bounds=new Rectangle(origin.X-40,origin.Y-50,240,240);
            IntPtr h=sprite.Handle;
            SetStyle(h,-20,Style(h,-20)|0x080800A8);
            IntPtr dc=CreateCompatibleDC(Z),bmp=pixels.GetHbitmap(Color.FromArgb(0)),old=SelectObject(dc,bmp);
            int peak=0,contrast=0,valid=0;Size size=pixels.Size;
            try{
                sprite.Show();
                int count=stackTick==null?144:72;
                for(int i=0;i<count;i++){
                    var pos=new Point(origin.X-24-(i*7)%80,origin.Y-50);
                    int blend=0x01ff0000;
                    if(!UpdateLayeredWindow(h,Z,ref pos,ref size,dc,ref zero,0,ref blend,2))throw new Exception("ULW_ALPHA");
                    Application.DoEvents();
                    if(i<72)glass.TestPointer=pos;
                    if(stackTick!=null){
                        if(i%24==12)Thread.Sleep(48);
                        else stackTick();
                    }else if(!hostDriven&&!glass.Tick())throw new Exception("lost scene under ULW_ALPHA");
                    DwmFlush();
                    if(!IsFixtureAt(origin,hi,glass.Handle,h))continue;
                    valid++;
                    g.CopyFromScreen(origin,zero,frame.Size);
                    for(int y=0;y<80;y+=4)for(int x=1;x<100;x++){
                        peak=Math.Max(peak,Dist(frame.GetPixel(x,y),reference.GetPixel(x,y)));
                        contrast=Math.Max(contrast,Dist(frame.GetPixel(x-1,y),frame.GetPixel(x,y)));
                    }
                }
            }finally{SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);}
            Assert(valid==(stackTick==null?144:72)&&peak<20&&contrast<70,"ULW_ALPHA valid="+valid+" peak="+peak+" contrast="+contrast);
        }
    }
    // A 240px click-through sprite with a small opaque mark. Sample the
    // transparent part over fine stripes both before and after it moves.
    static void CheckSprite(Glass glass,IntPtr hi){
        Point origin=ClientPoint(hi,165,75);
        int peak=0,deviation=0,visible=0,hidden=0;
        using(var sprite=new FixturePanel())
        using(var reference=new Bitmap(100,80))
        using(var image=new Bitmap(100,80))
        using(var g=Graphics.FromImage(image)){
            using(var initial=Graphics.FromImage(reference))
                initial.CopyFromScreen(origin,Point.Empty,reference.Size);
            sprite.FormBorderStyle=FormBorderStyle.None;
            sprite.StartPosition=FormStartPosition.Manual;
            sprite.Bounds=new Rectangle(origin.X-50,origin.Y-60,240,240);
            sprite.BackColor=sprite.TransparencyKey=Color.Fuchsia;
            sprite.Paint+=(s,e)=>e.Graphics.FillEllipse(Brushes.Orange,2,2,12,12);
            sprite.TopMost=true;
            IntPtr h=sprite.Handle;
            SetStyle(h,-20,Style(h,-20)|0x08080020);
            // WinForms Hide can activate another app and cover the fixture.
            // Use non-activating native visibility changes for both directions.
            sprite.Show();
            for(int i=0;i<72;i++){
                if(i%6<3){
                    SetWindowPos(h,new IntPtr(-1),origin.X-24-i%60,origin.Y-40,0,0,0x51);
                }else SetWindowPos(h,Z,0,0,0,0,0x97);
                Application.DoEvents();
                if(IsWindowVisible(h))visible++;else hidden++;
                if(!glass.Tick())throw new Exception("lost glass under sprite");
                DwmFlush();
                if(!IsFixtureAt(origin,hi,glass.Handle,h))throw new Exception("Color-key sprite fixture occluded");
                g.CopyFromScreen(origin,Point.Empty,image.Size);
                int oldDeviation=deviation;
                for(int y=0;y<80;y+=4)for(int x=1;x<100;x++){
                    peak=Math.Max(peak,Dist(image.GetPixel(x-1,y),image.GetPixel(x,y)));
                    deviation=Math.Max(deviation,Dist(image.GetPixel(x,y),reference.GetPixel(x,y)));
                }
                if(deviation>=20&&deviation>oldDeviation)
                    Console.WriteLine("Sprite frame "+i+" error="+deviation+" pointer="+Cursor.Position+" sample="+origin+" alpha="+Alpha(hi)+" fixture="+IsFixtureAt(origin,hi,glass.Handle));
            }
            Assert(deviation<20,"no unexpected transparency under sprite, peak RGB distance "+deviation);
            Assert(visible==36&&hidden==36&&peak<70,"72 moving sprite samples across show/hide, peak stripe contrast "+peak);
        }
    }
    static void StackFixture(string ready){
        var work=Screen.PrimaryScreen.WorkingArea;
        var rect=new Rectangle(Cursor.Position.X<work.Left+work.Width/2?work.Right-360:work.Left+12,
            Cursor.Position.Y<work.Top+work.Height/2?(work.Height>=760?work.Bottom-410:work.Bottom-260):work.Top+12,340,240);
        var bg=Fixture("Pattern",rect,Color.FromArgb(25,55,225));
        var a=Fixture("A",rect,Color.FromArgb(25,205,40));
        var b=Fixture("B",rect,Color.FromArgb(225,25,35));
        var c=Fixture("C",rect,Color.White);
        foreach(var f in new[]{bg,a,b}){f.Show();KeepAtFront(f.Handle);}
        PublishHandles(ready,bg.Handle.ToInt64()+"|"+a.Handle.ToInt64()+"|"+b.Handle.ToInt64()+"|"+c.Handle.ToInt64());
        var timeout=new System.Windows.Forms.Timer{Interval=20000};
        timeout.Tick+=(s,e)=>bg.Close();timeout.Start();Application.Run(bg);
    }
    static Color Mix(Color front,Color back,int alpha){
        int inv=255-alpha;
        return Color.FromArgb((front.R*alpha+back.R*inv)/255,(front.G*alpha+back.G*inv)/255,(front.B*alpha+back.B*inv)/255);
    }
    static void StackFlicker(){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".stack");
        var scene=new List<Glass>();IntPtr bg=Z;
        var cfg=new Settings{Alpha=65,Blur=true,BlurPercent=30,Protect=false};
        using(var child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--stack-fixture \""+path+"\""){UseShellExecute=false,CreateNoWindow=true})){
            try{
                var wait=Stopwatch.StartNew();while(!File.Exists(path)&&wait.ElapsedMilliseconds<3500)Pump(15);
                var handles=Array.ConvertAll(File.ReadAllText(path).Split('|'),x=>(IntPtr)long.Parse(x));
                bg=handles[0];Pump(140);
                long slowest=0;
                Action advance=()=>{var watch=Stopwatch.StartNew();foreach(var worker in scene)if(!worker.Tick())throw new Exception("Lost stack");slowest=Math.Max(slowest,watch.ElapsedMilliseconds);};
                Color expected=Color.FromArgb(25,55,225);
                for(int i=1;i<=3;i++){
                    var h=handles[i];if(i==3){
                        // Dismissing a topmost sprite can promote the background.
                        KeepAtFront(bg);KeepAtFront(handles[1]);KeepAtFront(handles[2]);
                        advance();PostMessage(h,0x800C,Z,Z);Pump(180);
                    }
                    var top=new Glass(cfg);scene.Add(top);
                    if(!top.Start(h,255)||!top.SetBackdrop(65))throw new Exception("Stack attachment");
                    expected=Mix(i==1?Color.FromArgb(25,205,40):i==2?Color.FromArgb(225,25,35):Color.White,expected,Alpha(h));
                    if(i==1)continue;
                    advance();Pump(175);advance();Pump(85);
                    var point=ClientPoint(h,205,105);
                    Color actual=Pixel(point);
                    Assert(top.TestHostBackdrop&&top.TestIndependent(handles,i)&&IsFixtureAt(point,h,top.Handle)&&Dist(actual,expected)<24,
                        i+" layers, HostBackdrop order and color expected="+expected+" actual="+actual);
                    PostMessage(bg,0x8010,(IntPtr)1,Z);Pump(110);advance();Pump(80);
                    Assert(Dist(Pixel(point),actual)>28,"live bottom pattern reaches layer "+i);
                    CheckLayeredSprite(top,h,false,advance);
                    Console.WriteLine("Longest stack tick ("+i+" layers): "+slowest+" ms");slowest=0;
                    if(i==2){
                        var stripePt=ClientPoint(h,205,105);
                        int prevAlpha=cfg.Alpha;
                        cfg.Alpha=100;cfg.Blur=false;top.SetBackdrop(100);advance();Pump(100);
                        int sharp=MaxStep(stripePt,20);
                        cfg.Blur=true;cfg.BlurPercent=30;top.RefreshBlur();advance();Pump(100);
                        int blurred=MaxStep(stripePt,20);
                        Assert(sharp>200&&blurred<sharp/2,"HostBackdrop blur off vs 30%: sharp="+sharp+" blurred="+blurred);
                        PostMessage(bg,0x8010,(IntPtr)2,Z);Pump(120);
                        var edgePt=ClientPoint(h,122,105);
                        cfg.Blur=false;top.RefreshBlur();advance();Pump(120);
                        Color edgeOff=Pixel(edgePt);
                        cfg.Blur=true;cfg.BlurPercent=30;top.RefreshBlur();advance();Pump(120);
                        Color edge30=Pixel(edgePt);
                        cfg.BlurPercent=100;top.RefreshBlur();advance();Pump(150);
                        Color edge100=Pixel(edgePt);
                        cfg.BlurPercent=30;top.RefreshBlur();advance();Pump(150);
                        Color edgeBack30=Pixel(edgePt);
                        Console.WriteLine("HostBackdrop blur ramp off="+edgeOff.R+" 30%="+edge30.R+" 100%="+edge100.R+" back30%="+edgeBack30.R);
                        Assert(edgeOff.R<25&&edge30.R>edgeOff.R+10,"HostBackdrop 30% applies native DWM blur");
                        Assert(edge100.R>edge30.R+40,"HostBackdrop 100% adds extra blur over 30%");
                        Assert(Math.Abs(edgeBack30.R-edge30.R)<15,"HostBackdrop 100% -> 30% updates live without freezing");
                        PostMessage(bg,0x8010,(IntPtr)1,Z);Pump(120);
                        R frame;GetWindowRect(top.Handle,out frame);
                        Point tip=new Point(frame.l+1,frame.t+1);
                        PostMessage(h,0x8011,(IntPtr)1,Z);Pump(380);advance();Pump(100);
                        Color sqTip=Pixel(tip);
                        PostMessage(h,0x8011,(IntPtr)2,Z);Pump(380);advance();Pump(100);
                        Color rdTip=Pixel(tip);
                        Assert(Dist(sqTip,rdTip)>40,"HostBackdrop corner clip changes: "+sqTip+" to "+rdTip);
                        PostMessage(h,0x8011,Z,Z);Pump(100);
                        cfg.Alpha=prevAlpha;top.SetBackdrop(prevAlpha);
                        IntPtr sameHwnd=top.Handle;
                        cfg.Protect=true;top.RefreshProtection();Pump(100);
                        Color protectPx=Pixel(point);
                        bool enteredProtect=top.Handle==sameHwnd&&!top.TestHostBackdrop&&top.TestHasCopy&&Dist(protectPx,Color.Black)>20;
                        cfg.Protect=false;top.RefreshProtection();Pump(100);
                        bool backToHb=top.Handle==sameHwnd&&top.TestHostBackdrop&&!top.TestHasCopy;
                        Assert(enteredProtect&&backToHb,"HostBackdrop <-> DComp toggle on same HWND");
                        advance();Pump(100);
                    }
                    PostMessage(bg,0x8010,Z,Z);Pump(95);
                }
            }finally{
                scene.Reverse();foreach(var w in scene){w.Stop();w.Dispose();}
                if(bg!=Z&&IsWindow(bg))PostMessage(bg,0x10,Z,Z);
                if(File.Exists(path))File.Delete(path);
            }
        }
    }
    static void PanelAndPersistence(){
        using(var host=new HostForm())CheckShellStyle(host,"tray host",false);
        string path=@"Software\WinGlassTest-"+Guid.NewGuid().ToString("N");
        try{
            Assert(PauseKey.Read(path)==PauseKey.Default&&PauseKey.Name(PauseKey.Default)=="F1","default shortcut");
            Assert(!PauseKey.Valid(16)&&!PauseKey.Valid(91)&&!PauseKey.Valid(-1)&&PauseKey.Valid(0xf47),"shortcut validation");
            int first=0x700|(int)Keys.F23,second=0x700|(int)Keys.F24;
            using(var receiver=new HostForm())
            using(var blocker=new HostForm()){
                using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path))key.SetValue("PauseShortcutV1",0);
                using(var binding=new PauseKey(receiver.Handle,path)){
                    receiver.Shortcut=binding;
                    int toggles=0;receiver.SetHandler(cmd=>toggles++);
                    Assert(binding.Change(first)==null&&binding.ActiveId!=0,"global shortcut registration");
                    int old=binding.ActiveId;
                    bool reserved=Glass.RegisterHotKey(blocker.Handle,40,0x4007,(int)Keys.F24);
                    try{
                        Assert(reserved&&binding.Change(second)!=null&&binding.Value==first&&PauseKey.Read(path)==first,"hotkey conflict retains binding");
                    }finally{if(reserved)Glass.UnregisterHotKey(blocker.Handle,40);}
                    Assert(binding.Change(second)==null&&old!=binding.ActiveId,"live shortcut change");
                    PostMessage(receiver.Handle,0x312,(IntPtr)old,Z);PostMessage(receiver.Handle,0x312,(IntPtr)binding.ActiveId,Z);Pump(40);
                    Assert(toggles==1,"ignore stale hotkey messages");
                    using(var dialog=new ShortcutDialog(binding)){
                        dialog.Show();
                        var buttons=new Dictionary<string,Button>();
                        foreach(Control control in dialog.Controls)if(control is Button)buttons[control.Text]=(Button)control;
                        var record=buttons["录制组合键"];
                        record.Focus();record.PerformClick();
                        PostMessage(record.Handle,0x100,(IntPtr)Keys.F20,Z);Pump(80);
                        Assert((dialog.Selection&255)==(int)Keys.F20,"shortcut editor captures F20");
                        buttons["清除"].PerformClick();
                        Assert(dialog.Selection==0,"shortcut editor clears");
                        buttons["恢复 F1"].PerformClick();
                        Assert(dialog.Selection==PauseKey.Default,"shortcut editor restores default");
                        dialog.Selection=first;
                        buttons["保存"].PerformClick();
                        Assert(binding.Value==first&&dialog.DialogResult==DialogResult.OK,"shortcut editor applies and saves");
                        binding.Change(second);
                        dialog.Selection=0xf47;
                        Assert(dialog.Selection==0xf47&&PauseKey.Name(dialog.Selection)=="Ctrl + Alt + Shift + Win + G","shortcut editor round trip");
                    }
                }
                using(var restored=new PauseKey(receiver.Handle,path)){
                    Assert(restored.Value==second&&restored.ActiveId!=0,"saved shortcut restored");
                    Assert(restored.Change(0)==null&&restored.ActiveId==0&&PauseKey.Read(path)==0,"shortcut disabled and persisted");
                }
            }
            var app=new Host(path);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(Host).GetMethod("CreatePanel",flags).Invoke(app,null);
            using(var panel=(Form)typeof(Host).GetField("panel",flags).GetValue(app)){
                Assert(!panel.Visible,"settings start hidden");
                panel.Show();CheckShellStyle(panel,"settings",false);
                var sliders=new List<TrackBar>();CheckBox blurToggle=null,protectToggle=null;ComboBox mode=null;
                foreach(Control c in panel.Controls){
                    if(c is TrackBar)sliders.Add((TrackBar)c);
                    if(c is CheckBox){
                        var cb=(CheckBox)c;
                        if(cb.Text.Contains("模糊"))blurToggle=cb;
                        else if(cb.Text.Contains("实验性"))protectToggle=cb;
                    }
                    if(c is ComboBox)mode=(ComboBox)c;
                }
                int height=panel.Height;
                Assert(blurToggle!=null&&protectToggle!=null,"panel exposes blur and protection toggles");
                Assert(blurToggle.Checked&&sliders[0].Minimum==30&&sliders[0].Maximum==100&&sliders[0].Value==30&&sliders[0].Enabled,"blur slider defaults to enabled 30%-100%");
                blurToggle.Checked=false;
                Assert(!sliders[0].Enabled&&!Settings.Load(path).Blur&&Settings.Load(path).BlurPercent==30,"unchecking blur disables slider and persists off state");
                blurToggle.Checked=true;
                Assert(sliders[0].Enabled&&Settings.Load(path).Blur,"rechecking blur enables slider and persists on state");
                Assert(!protectToggle.Checked&&sliders.FindAll(x=>x.Visible).Count==2,"compact panel");
                protectToggle.Checked=true;
                Assert(panel.Height>height&&sliders.TrueForAll(x=>x.Visible)&&sliders[4].Bottom<panel.ClientSize.Height,"expand protection controls");
                mode.SelectedIndex=3;
                int[] values={65,28,32,60,40};
                for(int i=0;i<5;i++)sliders[i].Value=values[i];
                protectToggle.Checked=false;
                Assert(panel.Height==height&&sliders.FindAll(x=>x.Visible).Count==2&&Settings.Load(path).Shade==40,"collapse retains values");
                protectToggle.Checked=true;
                panel.Close();Assert(!panel.Visible&&!panel.IsDisposed,"settings close to tray");
                panel.Show();CheckShellStyle(panel,"reopened settings",false);
            }
            var reopened=new Host(path);
            typeof(Host).GetMethod("CreatePanel",flags).Invoke(reopened,null);
            using(var panel=(Form)typeof(Host).GetField("panel",flags).GetValue(reopened)){
                panel.Show();
                var actual=new List<int>();
                foreach(Control c in panel.Controls){
                    if(c is TrackBar&&c.Visible)actual.Add(((TrackBar)c).Value);
                    if(c is ComboBox)Assert(((ComboBox)c).SelectedIndex==3,"saved mode");
                    if(c is CheckBox&&c.Text.Contains("模糊"))Assert(((CheckBox)c).Checked,"saved blur toggle");
                    if(c is CheckBox&&c.Text.Contains("实验性"))Assert(((CheckBox)c).Checked,"saved protection");
                }
                Assert(string.Join(",",actual)=="65,28,32,60,40","restore all sliders in new host");
            }
            using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path)){
                key.DeleteValue("AppearanceV2",false);
                key.SetValue("AppearanceV1",new byte[]{0,20,4,93,18,0,0});
                var m0=Settings.Load(path);
                Assert(!m0.Blur&&m0.BlurPercent==30&&m0.Alpha==20,"legacy AppearanceV1 radius 0 migrates to blur off");
                key.SetValue("AppearanceV1",new byte[]{5,25,4,93,18,0,0});
                var m5=Settings.Load(path);
                Assert(m5.Blur&&m5.BlurPercent==30&&m5.Alpha==25,"legacy AppearanceV1 radius 5 migrates to 30%");
                key.SetValue("AppearanceV1",new byte[]{48,30,4,93,18,0,0});
                var m48=Settings.Load(path);
                Assert(m48.Blur&&m48.BlurPercent==50&&m48.Alpha==30,"legacy AppearanceV1 radius 48 migrates to 50%");
                key.SetValue("AppearanceV2",new byte[]{2,10,0,0,0,0,0,0});
                var fallback=Settings.Load(path);
                Assert(fallback.Blur&&fallback.BlurPercent==30,"invalid AppearanceV2 falls back to defaults");
            }
        }finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(path,false);}
    }
    [STAThread] static int Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==2&&args[0]=="--stack-fixture"){StackFixture(args[1]);return 0;}
        if(args.Length==1&&args[0]=="--stack-flicker"){
            StackFlicker();Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");return fail==0?0:1;
        }
        if(args.Length==2&&args[0]=="--fixture"){FixtureMain(args[1]);return 0;}
        if(args.Length==2&&args[0]=="--latency-fixture"){LatencyFixture(args[1]);return 0;}
        if(args.Length>0&&args[0]=="--latency"){Latency();Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");return fail==0?0:1;}
        if(args.Length>0&&args[0]=="--flicker"){
            MeasureArrival(true);
            Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");
            return fail==0?0:1;
        }
        if(args.Length>0&&args[0]=="--panel"){
            PanelAndPersistence();
            Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");
            return fail==0?0:1;
        }
        Pure();
        if(args.Length==0||args[0]!="--pure")PanelAndPersistence();
        if(args.Length==0||args[0]!="--pure")Runtime(args.Length>0&&args[0]=="--fixture-compositor",args.Length==0||Array.IndexOf(args,"--require-pixels")>=0);
        if(args.Length==0||args[0]!="--pure")Console.WriteLine("PIXEL ACCEPTANCE: "+(pixelsVerified?"EXECUTED - see assertions":"NOT VERIFIED"));
        Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");
        return fail==0?0:1;
    }
}
