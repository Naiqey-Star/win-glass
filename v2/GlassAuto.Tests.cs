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
    static int Alpha(IntPtr h){int k,f;byte a;return GetLayeredWindowAttributes(h,out k,out a,out f)&&f==2?a:-1;}
    static Color Pixel(Point p){using(var b=new Bitmap(1,1)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(p,Point.Empty,b.Size);return b.GetPixel(0,0);}}
    static int Dist(Color a,Color b){return Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);}
    static int InvokeAlpha(int percent){return (int)typeof(Glass).GetMethod("NativeAlpha",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{percent});}
    static void Pure(){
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
        Assert(new Settings().Protect,"text and icon protection defaults to on");
        foreach(var assembly in typeof(Glass).Assembly.GetReferencedAssemblies())
            Assert(!assembly.Name.StartsWith("UIAutomation"),"independent of UI Automation: "+assembly.Name);
        Assert(InvokeAlpha(0)==255,"native alpha at 0%");Assert(InvokeAlpha(45)==141,"native alpha at 45%");
        Assert(InvokeAlpha(100)==2&&InvokeAlpha(110)==2&&InvokeAlpha(-10)==255,"minimum visible hit-test alpha at 100%");
    }
    sealed class FixtureWindow:Form {
        readonly bool marked;
        public FixtureWindow(string title,Rectangle rect,Color fill,bool mark){
            Text=title;StartPosition=FormStartPosition.Manual;Bounds=rect;BackColor=fill;ShowInTaskbar=true;marked=mark;
            if(mark){
                Controls.Add(new Label{Text="WIN GLASS SYNTHETIC TEST",AutoSize=true,Location=new Point(18,18),ForeColor=Color.DarkBlue,Font=new Font("Segoe UI",13)});
                Controls.Add(new Button{Text="UI",Location=new Point(18,55),Size=new Size(80,29)});
            }
        }
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x8000000;return p;}}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(marked){e.Graphics.FillRectangle(Brushes.Black,95,125,14,55);e.Graphics.FillRectangle(Brushes.DarkRed,120,125,32,32);}
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x800C){Show();KeepAtFront(Handle);Activate();Update();return;}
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
        KeepAtFront(ground);KeepAtFront(lo);KeepAtFront(hi);upper.Tick();Pump(80);cfg.Alpha=100;cfg.Radius=0;upper.SetBackdrop(100);upper.Tick();Pump(220);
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
        cfg.Radius=14;upper.Tick();Pump(300);Color blurred=Pixel(left),blurMark=Pixel(mark),blurEdge=Pixel(edge);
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
        Assert(Pixel(mark).R>75,"disabling protection removes the sharp layer");
        cfg.Protect=true;upper.RefreshProtection();Pump(180);
        CheckStroke(hi,upper.Handle,"re-enabled stroke");
        cfg.Mode=0;cfg.Radius=10;cfg.Alpha=35;cfg.Tolerance=32;cfg.Feather=100;
        upper.ReloadMode();upper.Tick();Pump(200);
        CheckStroke(hi,upper.Handle,"auto 10px / 35%");
        cfg.Mode=1;cfg.Tolerance=4;cfg.Feather=93;upper.ReloadMode();
        PostMessage(lo,0x800B,Z,Z);Pump(150);cfg.Alpha=70;cfg.Radius=7;upper.SetBackdrop(70);upper.Tick();Pump(150);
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
        work.Offset(Math.Max(0,work.Width-w-205),Math.Max(0,work.Height-ht-155));
        var ground=Fixture("WinGlass 09 Test Backdrop",new Rectangle(work.Left+12,work.Top+12,w+170,ht+90),Color.FromArgb(25,55,225));
        var a=Fixture("WinGlass 09 Test Lower",new Rectangle(work.Left+35,work.Top+35,w,ht),Color.FromArgb(25,205,40));
        var b=Fixture("WinGlass Auto Test Upper",new Rectangle(work.Left+180,work.Top+105,w,ht),Color.White,true);
        ground.Show();a.Show();b.Show();KeepAtFront(ground.Handle);KeepAtFront(a.Handle);KeepAtFront(b.Handle);b.Activate();Application.DoEvents();DwmFlush();
        PublishHandles(ready,a.Handle.ToInt64()+"|"+b.Handle.ToInt64()+"|"+ground.Handle.ToInt64());
        var ctx=new ApplicationContext();
        int closed=0;EventHandler finish=(s,e)=>{if(++closed>=3)ctx.ExitThread();};ground.FormClosed+=(s,e)=>finish(s,e);a.FormClosed+=(s,e)=>finish(s,e);b.FormClosed+=(s,e)=>finish(s,e);
        var timeout=new System.Windows.Forms.Timer{Interval=40000};timeout.Tick+=(s,e)=>{timeout.Stop();a.Close();b.Close();ground.Close();ctx.ExitThread();};timeout.Start();
        Application.Run(ctx);
    }
    static void LatencyFixture(string ready){
        var work=Screen.PrimaryScreen.WorkingArea;
        var ground=Fixture("WinGlass timing backdrop",new Rectangle(work.X+20,work.Y+20,440,340),Color.FromArgb(25,55,225));
        var target=Fixture("WinGlass timing target",new Rectangle(work.X+80,work.Y+60,310,250),Color.White,true);
        ground.Show();KeepAtFront(ground.Handle);IntPtr targetHandle=target.Handle; // created but NOT shown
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
            Pump(15);sw=Stopwatch.StartNew();PostMessage(h,0x800C,Z,Z);
            while(elapsed<0&&sw.ElapsedMilliseconds<2500)Pump(10);
            Assert(elapsed>=0&&(Style(h,-20)&Layer)!=0&&Alpha(h)>=0,"newly shown window actually attaches and receives target opacity");
            Console.WriteLine((useEvents?"EVENT+100ms":"SIMULATED 350ms polling baseline")+" show request to live attach: "+elapsed+" ms");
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
        baseline.Sort();fast.Sort();Console.WriteLine("Median baseline="+baseline[1]+" ms, event-driven="+fast[1]+" ms");
        Assert(baseline[0]>=0&&fast[0]>=0&&fast[1]<baseline[1],"event-driven median improves on simulated old polling cadence");
    }
    static void Runtime(bool known,bool requirePixels){
        if(known)Console.WriteLine("FIXTURE MODE: uses known synthetic colors; automatic screen sampling is not being tested.");
        string ready=Path.Combine(Path.GetTempPath(),"WinGlass10-test-"+Guid.NewGuid().ToString("N")+".txt");
        Process child=null;IntPtr lo=Z,hi=Z,ground=Z;Glass lower=null,upper=null;var cfg=new Settings{Mode=1,Protect=true,Alpha=70,Radius=7};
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
            upper=new Glass(cfg);
            Assert(known?upper.StartFixture(hi,Color.White):upper.Start(hi,77),"live glass starts on previously non-layered target");
            Assert(Alpha(hi)==255,"starts with no background transmission");
            Pump(100);upper.Tick();int mid=Alpha(hi);
            Assert(mid<255&&mid>InvokeAlpha(70),"intermediate opacity on the real window: "+mid);
            Pump(215);upper.Tick();
            CheckShellStyle(upper,"glass",true);
            Assert(Alpha(hi)==InvokeAlpha(70),"actual target alpha tracks reveal slider, not forced near-transparent constant");
            Pump(250);upper.Tick();Pump(120);
            try{VisualAcceptance(upper,cfg,hi,lo,ground);}
            catch(Exception e){Console.WriteLine("UNVERIFIED pixel acceptance: "+e.Message);if(requirePixels)fail++;cfg.Alpha=70;cfg.Radius=7;upper.SetBackdrop(70);upper.Tick();}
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
            uint pid=(uint)child.Id;
            object[] managed={lo,pid,(byte)0};
            bool found=(bool)typeof(Glass).GetMethod("OriginalBackdropAlpha",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,managed);
            Assert(found&&(byte)managed[2]==177,"lower backdrop uses recorded original alpha 177");
            Pump(220);lower.Tick();upper.Tick();Pump(220);
            // Independent radius and reveal updates on actual composition.
            cfg.Radius=14;Assert(upper.Tick(),"Gaussian radius update on live scene");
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
            upper.FailNextRestoreForTest();
            int lastAlpha=Alpha(hi);Assert(!upper.Stop()&&upper.Stopping&&!upper.Tick()&&Alpha(hi)==lastAlpha,"failed restoration stays pending and does not resume glass");
            Assert(upper.Stop()&&(Style(hi,-20)&Layer)==0,"retry restores originally non-layered window");
            PostMessage(upper.Handle,0x8031,Z,Z);Pump(80);
            Assert(upper.Stop()&&!upper.Tick()&&!IsWindowVisible(upper.Handle),"repeated stop / queued move cannot revive glass");
            Assert(lower.Stop()&&(Style(lo,-20)&Layer)!=0&&Alpha(lo)==177,"stop restores pre-existing layered alpha exactly");
            Assert(lower.Stop()&&Alpha(lo)==177,"repeated restore preserves native alpha");
            var work=Screen.FromHandle(hi).Bounds;
            // Only change the disposable fixture to a borderless monitor-sized window, then restore.
            int origStyle=Style(hi,-16);GetWindowRect(hi,out rhi);
            try{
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
    [STAThread] static int Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==2&&args[0]=="--fixture"){FixtureMain(args[1]);return 0;}
        if(args.Length==2&&args[0]=="--latency-fixture"){LatencyFixture(args[1]);return 0;}
        if(args.Length>0&&args[0]=="--latency"){Latency();Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");return fail==0?0:1;}
        Pure();
        if(args.Length==0||args[0]!="--pure"){
            using(var host=new HostForm())CheckShellStyle(host,"tray host",false);
            var app=new Host();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(Host).GetMethod("CreatePanel",flags).Invoke(app,null);
            using(var panel=(Form)typeof(Host).GetField("panel",flags).GetValue(app)){
                Assert(!panel.Visible,"settings start hidden");
                panel.Show();CheckShellStyle(panel,"settings",false);
                panel.Close();Assert(!panel.Visible&&!panel.IsDisposed,"settings close to tray");
                panel.Show();CheckShellStyle(panel,"reopened settings",false);
            }
        }
        if(args.Length==0||args[0]!="--pure")Runtime(args.Length>0&&args[0]=="--fixture-compositor",args.Length==0||Array.IndexOf(args,"--require-pixels")>=0);
        if(args.Length==0||args[0]!="--pure")Console.WriteLine("PIXEL ACCEPTANCE: "+(pixelsVerified?"EXECUTED - see assertions":"NOT VERIFIED"));
        Console.WriteLine("RESULT "+pass+" passed, "+fail+" failed");
        return fail==0?0:1;
    }
}