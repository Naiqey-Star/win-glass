// WinGlass Auto 11 | Windows 11 x64 | .NET Framework 4.8
// Event-driven window discovery with bounded polling and short readiness retry.
// Restore Flow's independent live backdrop + foreground matte composition.
// Owns and restores only targeted opacity; keeps failed restorations pending.
// Lower managed applications use their original alpha in the live backdrop.
// csc /platform:x64 /target:winexe /optimize+ /codepage:65001 GlassAuto.cs
// The live lower scene and foreground are independent visual groups.
// A local foreground matte preserves contrast and image copies use 1px-inset clips.
// The DWM shared-thumbnail entry point (#147) is undocumented. Keep this experimental build separate.
using System;
using UI=System.Windows.Automation;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32;
using System.Threading;

sealed class Settings {
    public int Radius=8, Alpha=45, Tolerance=4, Feather=93, Shade=18, Mode=0;
    public bool Protect=true, Recognize=true;
}

class Glass : Form {

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int l,t,r,b; }

    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int idx);
    [DllImport("user32",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int idx,int style);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h,int key,byte alpha,int flags);
    [DllImport("user32")] static extern bool GetLayeredWindowAttributes(IntPtr h,out int key,out byte alpha,out int flags);
    [DllImport("user32")] internal static extern bool RegisterHotKey(IntPtr h,int id,int mods,int key);
    [DllImport("user32")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string name);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Rect rect,int size);
    [DllImport("user32")] static extern IntPtr GetShellWindow();
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x82000A0;return p;}}
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void OnPaintBackground(PaintEventArgs e){}
    readonly Settings cfg;
    public Glass(Settings settings){cfg=settings;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;}

    // Win11 compositor interop, x64 only. Select the fill once, then DWM does the per-frame work.
    // The live stack has two parts: the blurred lower windows, then an aligned copy
    // of the selected window masked by color and neighborhood density. Where the copy
    // is opaque, blending the actual window over it reproduces the same foreground.
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice3(IntPtr rendering, ref Guid iid,out IntPtr device);
    [DllImport("dwmapi.dll",EntryPoint="#147")] static extern int MakeWindow(IntPtr dest,IntPtr src,int flags,ref Thumb props,IntPtr device,out IntPtr visual,out IntPtr thumbnail);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr h);
    [DllImport("user32")] static extern IntPtr GetTopWindow(IntPtr h);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int size);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string cls,string name);
    [StructLayout(LayoutKind.Sequential)] struct Thumb{public int flags;public Rect dest,src;public byte alpha;public int visible,client;}
    static string ClassOf(IntPtr w){var sb=new System.Text.StringBuilder(256);GetClassName(w,sb,256);return sb.ToString();}
    static void Check(int hr,string action){if(hr<0)throw new Exception(action+" "+hr.ToString("X8"));}
    delegate int Method(IntPtr self);
    delegate int WithPtr(IntPtr self,IntPtr p);
    delegate int WithFloat(IntPtr self,float v);
    delegate int WithInt(IntPtr self,int v);
    delegate int Create(IntPtr self,out IntPtr ptr);
    delegate int NewTarget(IntPtr self,IntPtr hwnd,int top,out IntPtr ptr);
    delegate int Add(IntPtr self,IntPtr child,int above,IntPtr reference);
    static T Call<T>(IntPtr obj,int slot) where T:class{
        return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),typeof(T));
    }
    static void Drop(ref IntPtr p){var q=p;p=IntPtr.Zero;if(q!=IntPtr.Zero)try{Marshal.Release(q);}catch{}}
    static void Unreg(ref IntPtr p){var q=p;p=IntPtr.Zero;if(q!=IntPtr.Zero)try{DwmUnregisterThumbnail(q);}catch{}}
    static void Place(IntPtr v,int x,int y){
        Check(Call<WithFloat>(v,4)(v,x),"OffsetX");
        Check(Call<WithFloat>(v,6)(v,y),"OffsetY");
    }
    static readonly IntPtr Z=IntPtr.Zero;
    static readonly uint selfPid=(uint)Process.GetCurrentProcess().Id;
    IntPtr device,d3,output,root,blur;
    Rectangle last;
    int lastRadius=-1;
    void Commit(){Check(Call<Method>(device,3)(device),"Commit");}
    void Shutdown(){
        if(hook!=Z){UnhookWinEvent(hook);hook=Z;}
        foreach(var layer in layers)layer.Free();
        layers.Clear();hasWE=false;
        RemoveCopies();InvalidateControls();
        FreeForeground();Drop(ref root);Drop(ref blur);
        Drop(ref output);Drop(ref d3);Drop(ref device);
        last=Rectangle.Empty;lastRadius=-1;
    }
    void BeginScene(){
        Guid desktop=new Guid("5f4633fe-1e08-4cb8-8c75-ce24333f5602"),effects=new Guid("0987cb06-f916-48bf-8d35-ce7641781bd9");
        Check(DCompositionCreateDevice3(Z,ref desktop,out device),"DComp");
        Check(Marshal.QueryInterface(device,ref effects,out d3),"Device3");
        Check(Call<NewTarget>(device,24)(device,Handle,1,out output),"Target");
        Check(Call<Create>(device,6)(device,out root),"Visual");
        Check(Call<Create>(d3,24)(d3,out blur),"Gaussian");
        Check(Call<WithInt>(blur,6)(blur,1),"Border");
        Check(Call<WithPtr>(root,10)(root,blur),"Effect");
        BuildForeground();
    }

    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Attr(IntPtr h,int attr,out int value,int size);
    [DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint value);
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr mod,EventProc cb,uint pid,uint thread,uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    delegate void EventProc(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time);
    EventProc proc; IntPtr hook; bool queued,syncing;
    const int Reposition=0x8031;
    void Watch(){
        proc=(h,ev,win,obj,child,thread,time)=>{
            if(stopping || win!=target || obj!=0 || target==Z || queued)return;
            queued=PostMessage(Handle,Reposition,Z,Z);
        };
        hook=SetWinEventHook(0x800b,0x800b,Z,proc,owner,0,0);
    }
    static bool Cloaked(IntPtr w){int v;return Attr(w,14,out v,4)==0&&v!=0;}
    static bool ProtectedWindow(IntPtr w){uint value;return GetWindowDisplayAffinity(w,out value)&&value!=0;}
    sealed class Surface{
        public IntPtr hwnd,visual,token,clip;
        public Rectangle bounds;
        public byte opacity;
        public bool wallpaper;
        public uint pid;
        public void Free(){Unreg(ref token);Drop(ref clip);Drop(ref visual);}
    }
    readonly List<Surface> layers=new List<Surface>();
    long nextScan;
    readonly Stopwatch clock=Stopwatch.StartNew();
    bool hasWE;
    static bool HasWallpaperEngine(IntPtr parent){
        int limit=96;
        for(IntPtr child=GetTopWindow(parent);child!=Z&&--limit>0;child=GetWindow(child,2)){
            if(IsWindowVisible(child)&&ClassOf(child).StartsWith("WPEDesktop",StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }
    bool SyncLayers(){
        // Traverse from the selected window down, stopping at the live desktop.
        // DWM updates each visual on its own. The scan only manages geometry and Z-order.
        var next=new List<Surface>();
        bool changed=false,foundWE=false;
        IntPtr w=GetWindow(target,2);
        int limit=2048;
        while(w!=Z && --limit>0){
            IntPtr below=GetWindow(w,2);
            Rect wr;
            uint id=0;GetWindowThreadProcessId(w,out id);
            // Other windows used as glass backdrops by this process must never become layers.
            if(w!=Handle && w!=target && id!=selfPid && IsWindowVisible(w)&&!IsIconic(w)&&
               GetWindowRect(w,out wr)&&wr.r>wr.l&&wr.b>wr.t&&!Cloaked(w)&&!ProtectedWindow(w)){
                string cls=ClassOf(w);
                bool worker=cls=="WorkerW",shell=cls=="Progman";
                bool wallpaper=(worker||shell)&&HasWallpaperEngine(w);
                bool icons=worker&&!wallpaper&&FindWindowEx(w,Z,"SHELLDLL_DefView",null)!=Z;
                if(!icons && cls!="SysShadow" && cls!="tooltips_class32" && cls!="#32768"){
                    Rectangle rect=Rectangle.FromLTRB(wr.l,wr.t,wr.r,wr.b);
                    byte opacity=255;int key,flags;byte a;
                    if(!OriginalBackdropAlpha(w,id,out opacity)){
                        if((Style(w,-20)&Layer)!=0 && GetLayeredWindowAttributes(w,out key,out a,out flags)&&(flags&2)!=0)opacity=a;
                        else opacity=255;
                    }
                    Surface surface=null;
                    foreach(var entry in layers)if(entry.hwnd==w&&entry.pid==id&&entry.bounds.Size==rect.Size&&entry.opacity==opacity&&entry.wallpaper==wallpaper){surface=entry;break;}
                    if(surface==null && opacity>0){
                        var box=new Rect{r=rect.Width,b=rect.Height};
                        var p=new Thumb{flags=31|0x4000000,dest=box,src=box,alpha=opacity,visible=1};
                        IntPtr visual,token;
                        int hr=MakeWindow(Handle,w,wallpaper||shell?2:0,ref p,device,out visual,out token);
                        if(hr>=0 && visual!=Z){
                            surface=new Surface{hwnd=w,visual=visual,token=token,opacity=opacity,pid=id,wallpaper=wallpaper};
                            layers.Add(surface);changed=true;
                        }
                    }
                    if(surface!=null && !next.Contains(surface)){
                        if(surface.bounds!=rect){Place(surface.visual,rect.X,rect.Y);surface.bounds=rect;changed=true;}
                        next.Add(surface);
                        if(wallpaper){foundWE=true;break;}
                        if(shell)break;
                    }
                }
            }
            w=below;
        }
        if(next.Count==0)throw new Exception("没有可用的下层画面");
        if(next.Count!=layers.Count)changed=true;
        if(!changed)for(int i=0;i<layers.Count;i++)if(next[i]!=layers[i]){changed=true;break;}
        if(changed){
            Check(Call<Method>(root,18)(root),"RemoveAll");
            foreach(var old in layers)if(!next.Contains(old))old.Free();
            layers.Clear();layers.AddRange(next);
            // An explicit reference avoids ambiguous ordering when inserting at the root.
            IntPtr prev=Z;
            for(int i=layers.Count-1;i>=0;i--){
                IntPtr v=layers[i].visual;
                Check(Call<Add>(root,16)(root,v,1,prev),"Stack");
                prev=v;
            }
            hasWE=foundWE;
        }
        return changed;
    }
    bool Follow(){
        if(stopping)return false;
        if(syncing)return true;
        syncing=true;
        try{
            Rect r;
            if(!Same()||!IsWindowVisible(target)||IsIconic(target)||Cloaked(target)||ProtectedWindow(target)||
                DwmGetWindowAttribute(target,9,out r,16)!=0||r.r<=r.l||r.b<=r.t)return false;
            var b=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
            bool order=GetWindow(target,2)!=Handle;
            bool shown=IsWindowVisible(Handle);
            bool move=last!=b||order||!shown;
            int options=0x210 | (shown?0:0x40) | (order?0:4) | (last.Size==b.Size?1:0);
            // Establish destination HWND geometry and Z-order before registering
            // its DWM surfaces on first attach (the known working Flow path).
            if(!shown&&move&&!SetWindowPos(Handle,target,b.X,b.Y,b.Width,b.Height,options))return false;
            if(device==Z)BeginScene();
            int radius=cfg.Radius;
            bool dirty=move||radius!=lastRadius;
            if(move){Place(root,-b.X,-b.Y);UpdateImage(b);}
            if(radius!=lastRadius)Check(Call<WithFloat>(blur,5)(blur,radius),"Sigma");
            if(order||clock.ElapsedMilliseconds>=nextScan||layers.Count==0){
                dirty|=SyncLayers();
                nextScan=clock.ElapsedMilliseconds+125;
            }
            if(move&&last.Size!=b.Size){InvalidateControls();copyDirty=true;}
            ScheduleControls(b);dirty|=SyncCopies(b);
            if(move&&shown&&!SetWindowPos(Handle,target,b.X,b.Y,b.Width,b.Height,options))return false;
            if(dirty)Commit();
            last=b;lastRadius=radius;
            return true;
        }finally{syncing=false;}
    }

    IntPtr stack,face,faceId,container,curve,mask,source,composite;
    delegate int SetMatrix(IntPtr self,[In]float[] m);
    delegate int SetTable(IntPtr self,[In]float[] values,int count);
    delegate int Input(IntPtr self,int index,IntPtr other,int flags);
    IntPtr rim,solid,details,density,filled,joined,edgeCurve,edgeMask,matte,clean,soft,shadow;
    IntPtr localBound,localBase,difference,localMatte;
    bool textured=false;int treatment=0;
    Color mainColor;
    bool attachedCopy;
    IntPtr Effect(int slot){
        IntPtr fx;
        Check(Call<Create>(d3,slot)(d3,out fx),"Create effect "+slot);
        return fx;
    }
    void In(IntPtr fx,int slot,IntPtr node){
        Check(Call<Input>(fx,3)(fx,slot,node,0),"Effect input");
    }
    void Matrix(IntPtr node,params float[] values){
        Check(Call<SetMatrix>(node,4)(node,values),"Matrix");
        Check(Call<WithInt>(node,8)(node,1),"Clamp");
    }
    void BuildForeground(){
        Check(Call<Create>(device,6)(device,out stack),"Stack");
        Check(Call<WithPtr>(output,3)(output,stack),"Root");
        Check(Call<Add>(stack,16)(stack,root,1,Z),"Background");
        Check(Call<Create>(device,6)(device,out container),"Text group");
        Check(Call<Add>(stack,16)(stack,container,1,root),"Text");
        attachedCopy=true;
        // Coverage from color contrast. Smooth only the estimate of interior density.
        source=Effect(26);
        curve=Effect(32);mask=Effect(26);In(mask,0,curve);
        Matrix(mask,0,0,0,1, 0,0,0,1, 0,0,0,1, 0,0,0,0, 0,0,0,0);
        density=Effect(24);
        Check(Call<WithFloat>(density,5)(density,4f),"Neighborhood");
        Check(Call<WithInt>(density,6)(density,1),"Border");
        In(density,0,mask);
        filled=Effect(26);In(filled,0,density);
        Matrix(filled,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,6, 0,0,0,-4.2f);
        edgeCurve=Effect(32);edgeMask=Effect(26);In(edgeMask,0,edgeCurve);
        Matrix(edgeMask,0,0,0,1, 0,0,0,1, 0,0,0,1, 0,0,0,0, 0,0,0,0);
        // Preserve opaque artwork up to its edge. Restrict support to foreground pixels
        // so blurred mask values cannot paint the old background into counters.
        rim=Effect(26);In(rim,0,density);
        Matrix(rim,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,4.8f, 0,0,0,-1.53f);
        solid=Effect(33);In(solid,0,rim);In(solid,1,mask);
        Check(Call<WithInt>(solid,4)(solid,2),"Interior clip");
        details=Effect(33);In(details,0,solid);In(details,1,edgeMask);
        joined=Effect(33);In(joined,0,filled);In(joined,1,details);
        // C = a F + (1-a) B. Remove the old matte in premultiplied RGBA.
        matte=Effect(26);In(matte,0,joined);
        clean=Effect(35);In(clean,0,source);In(clean,1,matte);
        Check(Call<SetMatrix>(clean,4)(clean,new float[]{0,1,-1,0}),"Remove matte");
        Check(Call<WithInt>(clean,5)(clean,1),"Clamp RGB");
        // Textured backgrounds: recover detail relative to the local mean.
        localBase=Effect(24);
        Check(Call<WithFloat>(localBase,5)(localBase,4.0f),"Local estimate");
        Check(Call<WithInt>(localBase,6)(localBase,1),"Local border");
        localBound=Effect(34);
        In(localBound,0,source);In(localBound,1,localBase);
        difference=Effect(34);
        Check(Call<WithInt>(difference,4)(difference,18),"Difference");
        In(difference,0,source);In(difference,1,localBound);
        localMatte=Effect(33);
        Check(Call<WithInt>(localMatte,4)(localMatte,5),"Exclude content");
        In(localMatte,0,localBound);In(localMatte,1,joined);
        soft=Effect(24);In(soft,0,joined);
        Check(Call<WithFloat>(soft,5)(soft,1.65f),"Soft shadow");
        Check(Call<WithInt>(soft,6)(soft,1),"Border");
        shadow=Effect(26);In(shadow,0,soft);
        composite=Effect(33);In(composite,0,shadow);In(composite,1,clean);
    }
    void Key(Color bg){
        mainColor=bg;
        Check(Call<WithInt>(localBound,4)(localBound,treatment==3?3:2),"Local polarity");
        In(curve,0,textured?difference:source);
        In(edgeCurve,0,textured?difference:source);
        In(clean,1,textured?localMatte:matte);
        int[] rgb=textured?new int[]{0,0,0}:new int[]{bg.R,bg.G,bg.B};
        for(int k=0;k<3;k++){
            float[] values=new float[256],edge=new float[256];
            for(int j=0;j<values.Length;j++){
                float delta=Math.Abs(j-rgb[k]);
                float d=Math.Max(0,delta-cfg.Tolerance)/(textured?36f:cfg.Tolerance==0?1f:6f);
                values[j]=Math.Min(1,d*d);
                float span=textured?138:(j>=rgb[k]?255-rgb[k]:rgb[k]);
                float peak=Math.Max(2,span*cfg.Feather/100f);
                edge[j]=cfg.Feather==0?values[j]:Math.Min(1,delta/(peak*3))*values[j];
            }
            Check(Call<SetTable>(curve,4+k)(curve,values,256),"Table");
            Check(Call<SetTable>(edgeCurve,4+k)(edgeCurve,edge,256),"Soft coverage");
        }
        Matrix(matte,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,-1, bg.R/255f,bg.G/255f,bg.B/255f,1);
        Matrix(shadow,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,cfg.Shade/100f, 0,0,0,0);
    }

    // UIA is a hint. Some applications expose an entire page as one document.
    // Never wait on a provider on the window thread. Only request geometry and type.
    struct Pic{public Rectangle R;public float TL,TR,BL,BR;}
    readonly List<Pic> detected=new List<Pic>();
    readonly List<Surface> copies=new List<Surface>();
    readonly List<Pic> drawn=new List<Pic>();
    bool pending;
    int generation;
    long nextInspect,started;
    Size copySize;
    Point copyOffset;
    bool copyDirty=true;
    static bool NearPixel(int a,int b,int tol){
        return Math.Abs((a>>16&255)-(b>>16&255))<=tol&&Math.Abs((a>>8&255)-(b>>8&255))<=tol&&Math.Abs((a&255)-(b&255))<=tol;
    }
    static float CornerRadius(int[] pixels,int stride,int ox,int oy,int w,int ht,int corner,int bg){
        int s=Math.Min(w,ht)/2;
        if(s<8)return 0;
        int x0=(corner==1||corner==3)?w-s:0;
        int y0=(corner==2||corner==3)?ht-s:0;
        int sx=(corner==1||corner==3)?x0+s-1:x0;
        int sy=(corner==2||corner==3)?y0+s-1:y0;
        int start=pixels[(oy+sy)*stride+ox+sx];
        if(!NearPixel(start,bg,24))return 0;
        // A true rounded boundary moves inward similarly along both adjacent edges.
        // A coincidentally background-colored patch in artwork is not sufficient.
        int rx=0,ry=0,dirX=(corner==1||corner==3)?-1:1,dirY=(corner==2||corner==3)?-1:1;
        while(rx<s&&NearPixel(pixels[(oy+sy)*stride+ox+sx+rx*dirX],bg,24))rx++;
        while(ry<s&&NearPixel(pixels[(oy+sy+ry*dirY)*stride+ox+sx],bg,24))ry++;
        if(Math.Min(rx,ry)<3||Math.Max(rx,ry)>Math.Min(rx,ry)*1.65+3)return 0;
        bool[] seen=new bool[s*s];
        int[] q=new int[s*s];
        int head=0,tail=0,count=0;
        seen[(sy-y0)*s+(sx-x0)]=true;
        q[tail++]=(sy-y0)*s+(sx-x0);
        while(head<tail){
            int cur=q[head++];int lx=cur%s,ly=cur/s;
            int px=x0+lx,py=y0+ly;
            if(!NearPixel(pixels[(oy+py)*stride+ox+px],bg,24))continue;
            count++;
            if(lx>0){int ni=cur-1;if(!seen[ni]){seen[ni]=true;q[tail++]=ni;}}
            if(lx<s-1){int ni=cur+1;if(!seen[ni]){seen[ni]=true;q[tail++]=ni;}}
            if(ly>0){int ni=cur-s;if(!seen[ni]){seen[ni]=true;q[tail++]=ni;}}
            if(ly<s-1){int ni=cur+s;if(!seen[ni]){seen[ni]=true;q[tail++]=ni;}}
        }
        if(count<4)return 0;
        float r=(float)Math.Sqrt(count/0.214602);
        // Compare the filled wedge against the radius implied by edge runs. A
        // large patch of identical artwork/background fails this geometric test.
        float edge=(rx+ry)/2f;
        if(r>edge*1.7f+3||r<edge*.48f-2)return 0;
        return Math.Min(Math.Max(r,edge),s);
    }
    static float[] DetectRadii(IntPtr h,Rectangle frameBounds,Rectangle rel){
        var res=new float[4];
        int w=rel.Width,ht=rel.Height;
        if(w<12||ht<12)return null;
        var screen=new Rectangle(frameBounds.X+rel.X,frameBounds.Y+rel.Y,w,ht);
        var vs=SystemInformation.VirtualScreen;
        if(screen.Width<=0||screen.Height<=0||screen.Left<vs.Left||screen.Top<vs.Top||screen.Right>vs.Right||screen.Bottom>vs.Bottom)return null;
        for(int iy=0;iy<2;iy++)for(int ix=0;ix<2;ix++){
            var p=new Point(ix==0?screen.Left+4:screen.Right-4,iy==0?screen.Top+4:screen.Bottom-4);
            if(GetAncestor(WindowFromPoint(p),2)!=h)return null;
        }
        if(GetAncestor(WindowFromPoint(new Point(screen.X+w/2,screen.Y+ht/2)),2)!=h)return null;
        int m=4;
        var area=new Rectangle(screen.Left-m,screen.Top-m,w+2*m,ht+2*m);
        if(area.Left<vs.Left||area.Top<vs.Top||area.Right>vs.Right||area.Bottom>vs.Bottom)return null;
        try{
            using(var bmp=new Bitmap(area.Width,area.Height)){
                using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                var pixels=Pixels(bmp);
                Point[] rp={new Point(m-3,m-3),new Point(m+w+2,m-3),new Point(m-3,m+ht+2),new Point(m+w+2,m+ht+2)};
                for(int k=0;k<4;k++){
                    var sp=new Point(area.X+rp[k].X,area.Y+rp[k].Y);
                    if(GetAncestor(WindowFromPoint(sp),2)!=h)return null;
                    int bg=pixels[rp[k].Y*area.Width+rp[k].X];
                    res[k]=CornerRadius(pixels,area.Width,m,m,w,ht,k,bg);
                }
            }
        }catch{return null;}
        return res;
    }
    static Pic? MakePic(IntPtr h,Rectangle frameBounds,Rectangle rel,Pic[] prior){
        // Re-evaluate real geometry on the current page; identical sizes may be
        // different shapes. If pixels are occluded, reuse only an exact prior.
        float[] rad=DetectRadii(h,frameBounds,rel);
        if(rad!=null)return new Pic{R=rel,TL=rad[0],TR=rad[1],BL=rad[2],BR=rad[3]};
        if(prior!=null)foreach(var p in prior)if(p.R==rel)return p;
        return null;
    }
    static List<Pic> MakePics(IntPtr h,Rectangle frameBounds,List<Rectangle> raw,Pic[] prior){
        var list=new List<Pic>();
        if(raw!=null)foreach(var r in raw){var p=MakePic(h,frameBounds,r,prior);if(p.HasValue)list.Add(p.Value);}
        return list;
    }
    static List<Pic> ReadControls(IntPtr h,Rectangle frameBounds,Pic[] prior){
        // Only protect real picture/cover controls. Buttons, panels and other
        // interactive UI are already handled by the foreground mask; copying
        // their whole bounding box preserves the old background as dark bars.
        // Small UIA "Image" icons are UI glyphs too, not artwork.
        // Do not infer artwork from square Pane geometry: it often describes an
        // unrelated application background and produces dark rectangular bars.
        var result=new List<Pic>();
        var rootEl=UI.AutomationElement.FromHandle(h);
        if(rootEl==null)return result;
        UI.Condition filter=new UI.PropertyCondition(UI.AutomationElement.ControlTypeProperty,UI.ControlType.Image);
        var req=new UI.CacheRequest();
        req.Add(UI.AutomationElement.BoundingRectangleProperty);
        req.Add(UI.AutomationElement.ControlTypeProperty);
        req.Add(UI.AutomationElement.IsOffscreenProperty);
        req.AutomationElementMode=UI.AutomationElementMode.None;
        using(req.Activate()){
            var all=rootEl.FindAll(UI.TreeScope.Descendants,filter);
            for(int i=0;i<all.Count&&result.Count<24;i++){
                var c=all[i].Cached;
                if(c.IsOffscreen)continue;
                var r=c.BoundingRectangle;
                if(r.IsEmpty||r.Width<24||r.Height<22)continue;
                if(c.ControlType!=UI.ControlType.Image||r.Width<40||r.Height<40)continue;
                var a=Rectangle.Intersect(frameBounds,Rectangle.FromLTRB((int)Math.Round(r.Left),(int)Math.Round(r.Top),(int)Math.Round(r.Right),(int)Math.Round(r.Bottom)));
                if(a.Width<20||a.Height<18||(double)a.Width*a.Height>frameBounds.Width*frameBounds.Height*.68)continue;
                a.Offset(-frameBounds.Left,-frameBounds.Top);
                bool dup=false;
                for(int j=0;j<result.Count;j++)if(result[j].R==a){dup=true;break;}
                if(!dup){var pic=MakePic(h,frameBounds,a,prior);if(pic.HasValue)result.Add(pic.Value);}
            }
        }
        return result;
    }

    bool playerActive,occluded;
    // Estimate a list lattice from paired vertical edges and repeating top/bottom lines.
    // Sample visible pixels in memory. Never read through a window covering the player.
    static int Contrast(int p,int q){
        return Math.Min(210,Math.Abs((p&255)-(q&255))+Math.Abs((p>>8&255)-(q>>8&255))+Math.Abs((p>>16&255)-(q>>16&255)));
    }
    static int[] Pixels(Bitmap bmp){
        var d=bmp.LockBits(new Rectangle(Point.Empty,bmp.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try{int[] v=new int[bmp.Width*bmp.Height];Marshal.Copy(d.Scan0,v,0,v.Length);return v;}
        finally{bmp.UnlockBits(d);}
    }
    static List<Rectangle> Covers(Bitmap bmp,Point offset){
        var output=new List<Rectangle>();
        int w=bmp.Width,h=bmp.Height;
        if(w<160||h<180)return output;
        int[] data=Pixels(bmp),vertical=new int[w],active=new int[h];
        for(int y=1;y<h;y+=3){
            int row=y*w;
            for(int x=2;x<w-2;x++)vertical[x]+=Math.Min(95,Contrast(data[row+x-1],data[row+x]));
        }
        int best=0,left=0,side=0;
        for(int x=3;x<w-105;x++){
            for(int s=27;s<=Math.Min(78,w-x-62);s++){
                int score=Math.Min(vertical[x],vertical[x+s])*2+Math.Max(vertical[x],vertical[x+s])/3;
                if(score>best){best=score;left=x;side=s;}
            }
        }
        if(best<h*5||side==0)return output;
        int[] across=new int[h];
        for(int y=1;y<h;y++){
            int start=y*w+left;
            for(int x=4;x<side-4;x++)across[y]+=Contrast(data[start+x],data[start+x-w]);
            across[y]/=side-8;
            for(int x=side+5;x<Math.Min(side+96,w-left);x++)active[y]+=Math.Min(95,Contrast(data[start+x-1],data[start+x]));
        }
        int phase=0,pitch=0,quality=0;
        for(int step=side+Math.Max(8,side/3);step<=side*2;step++){
            for(int off=0;off<step;off++){
                int sum=0,n=0;
                for(int y=off;y+side<h;y+=step){
                    sum+=Math.Min(140,across[y])+Math.Min(140,across[y+side]);n++;
                }
                if(n<3)continue;
                int score=sum*100/(n+2);
                if(score>quality){phase=off;pitch=step;quality=score;}
            }
        }
        if(quality<2500||pitch==0)return output;
        // Old protected rectangles can be strong edges. Validate against an independent
        // signal: the repeated blank gaps between lines in the adjacent title column.
        int reference=phase;double highest=-1;
        var energy=new int[pitch];
        for(int y=0;y<h;y++)energy[y%pitch]+=Math.Min(2600,active[y]);
        for(int off=0;off<pitch;off++){
            int support=0,penalty=0;
            for(int i=0;i<pitch;i++){
                int v=energy[(off+i)%pitch];
                if(i>=side || i==0)penalty+=v;
                else if(i<side*0.44||i>side*.55)support+=v;
            }
            double merit=support-penalty*3;
            if(merit>highest){highest=merit;reference=off;}
        }
        if(highest<=0)return output;
        int top=-1;
        for(int u=-3;u<=3;u++){
            int at=(reference+pitch+u)%pitch,v=0;
            for(int j=at;j+side<h;j+=pitch)v+=across[j]+across[j+side];
            if(v>top){top=v;phase=at;}
        }
        int first=-1,last=-1,valid=0;
        for(int y=phase;y+side<h;y+=pitch){
            int edges=0,text=0;
            for(int j=y+3;j<y+side-3;j++){
                int p=j*w+left;
                edges+=Math.Min(110,Contrast(data[p],data[p-1]))+Math.Min(110,Contrast(data[p+side-1],data[p+side]));
                text+=active[j];
            }
            if(edges>side*26 && text>side*330 &&
               (across[y]+across[y+side]>36||edges>side*90)){
                if(first<0)first=y;
                last=y;valid++;
            }
        }
        // Only extend a detected list into a partial row if the paired sides are visible.
        int header=Math.Max(0,5*side-offset.Y+1),footer=h+offset.Y-(int)Math.Round(2.34*side);
        footer=Math.Min(h,footer);
        if(valid>=3)for(int y=first-pitch;y<=last+pitch&&output.Count<32;y+=pitch){
            int y0=Math.Max(y,header),y1=Math.Min(y+side,footer);
            if(y1-y0<5)continue;
            if(y<first||y>last||y0!=y||y1!=y+side){
                int good=0;
                for(int j=y0;j<y1;j++){
                    int p=j*w+left;
                    if(Contrast(data[p-1],data[p])>19&&Contrast(data[p+side-1],data[p+side])>19)good++;
                }
                if(good*3<y1-y0)continue;
            }
            output.Add(new Rectangle(left+offset.X,y0+offset.Y,side,y1-y0));
        }
        return output;
    }

    // A grid has multiple square cells that share top and bottom edges.
    // Check all four sides, then require a matching neighbor to avoid capturing
    // arbitrary marks in artwork or the controls around the player.
    static List<Rectangle> Grid(Bitmap img,Point offset){
        int w=img.Width,h=img.Height;
        int[] data=Pixels(img),columns=new int[w],rows=new int[h];
        var hits=new List<Rectangle>();var result=new List<Rectangle>();
        for(int y=2;y<h-1;y+=2){
            for(int x=2;x<w-1;x++){
                int p=y*w+x;
                if(Contrast(data[p],data[p-1])>42)columns[x]++;
            }
        }
        for(int y=2;y<h-1;y++)for(int x=2;x<w-1;x+=3){
            int p=y*w+x;if(Contrast(data[p],data[p-w])>42)rows[y]++;
        }
        var xs=new List<int>();var ys=new List<int>();
        for(int x=3;x<w-2;x++)if(columns[x]>=17&&columns[x]>columns[x-1]&&columns[x]>=columns[x+1])xs.Add(x);
        for(int y=3;y<h-2;y++)if(rows[y]>=30&&rows[y]>rows[y-1]&&rows[y]>=rows[y+1])ys.Add(y);
        xs.Sort((a,b)=>columns[b].CompareTo(columns[a]));ys.Sort((a,b)=>rows[b].CompareTo(rows[a]));
        if(xs.Count>64)xs.RemoveRange(64,xs.Count-64);
        if(ys.Count>46)ys.RemoveRange(46,ys.Count-46);
        foreach(int top in ys)foreach(int bottom in ys){
            int size=bottom-top;
            if(size<64||size>350)continue;
            foreach(int x in xs){
                if(x+size>=w-2)continue;
                int right=x+size;
                if(columns[right]<size/6)continue;
                int l=0,r=0,t=0,b=0,n=0;
                for(int i=7;i<size-7;i+=4){
                    int a=(top+i)*w+x,c=top*w+x+i,d=bottom*w+x+i;
                    if(Contrast(data[a],data[a-1])>32)l++;
                    if(Contrast(data[a+size],data[a+size-1])>32)r++;
                    if(Contrast(data[c],data[c-w])>32)t++;
                    if(Contrast(data[d],data[d-w])>32)b++;
                    n++;
                }
                if(Math.Min(Math.Min(l,r),Math.Min(t,b))*2<n||(l+r+t+b)<n*2.85)continue;
                hits.Add(new Rectangle(x+offset.X,top+offset.Y,size,size));
                if(hits.Count>=128)goto FilterHits;
            }
        }
        FilterHits:
        hits.Sort((a,b)=>b.Width.CompareTo(a.Width));
        foreach(var a in hits){
            if(!hits.Exists(b=>b.Top==a.Top&&b.Width==a.Width&&Math.Abs(a.Left-b.Left)>=a.Width))continue;
            if(result.Exists(b=>b.IntersectsWith(a)))continue;
            result.Add(a);if(result.Count>=20)break;
        }
        return result;
    }
    static List<Rectangle> PlayerRegions(IntPtr h,Rectangle bounds){
        if(ProtectedWindow(h)||!IsWindowVisible(h)||IsIconic(h)||ClassOf(h)!="OrpheusBrowserHost")return null;
        var scan=Rectangle.Intersect(SystemInformation.VirtualScreen,new Rectangle(bounds.Left+Math.Min(135,bounds.Width/8),bounds.Top+70,Math.Min(590,bounds.Width*2/3),Math.Max(0,bounds.Height-140)));
        if(scan.Width<160||scan.Height<180)return null;
        int missed=0;
        for(int y=scan.Top+15;y<scan.Bottom;y+=80)for(int x=scan.Left+16;x<scan.Right;x+=90)
            if(GetAncestor(WindowFromPoint(new Point(x,y)),2)!=h)missed++;
        if(missed>0)return null;
        using(var img=new Bitmap(scan.Width,scan.Height)){
            using(var g=Graphics.FromImage(img))g.CopyFromScreen(scan.Location,Point.Empty,scan.Size);
            var list=Covers(img,new Point(scan.X-bounds.X,scan.Y-bounds.Y));
            if(list.Count>=3)return list;
        }
        scan=Rectangle.Intersect(SystemInformation.VirtualScreen,new Rectangle(bounds.X+120,bounds.Y+64,Math.Max(0,bounds.Width-132),Math.Max(0,bounds.Height-142)));
        if(scan.Width<200||scan.Height<100||GetForegroundWindow()!=h)return new List<Rectangle>();
        for(int y=scan.Top+15;y<scan.Bottom;y+=80)for(int x=scan.Left+16;x<scan.Right;x+=90)
            if(GetAncestor(WindowFromPoint(new Point(x,y)),2)!=h)return null;
        using(var img=new Bitmap(scan.Width,scan.Height)){
            using(var g=Graphics.FromImage(img))g.CopyFromScreen(scan.Location,Point.Empty,scan.Size);
            return Grid(img,new Point(scan.X-bounds.X,scan.Y-bounds.Y));
        }
    }

    void ScheduleControls(Rectangle bounds){
        if(stopping||!cfg.Recognize||!cfg.Protect)return;
        bool player=playerActive;
        long now=clock.ElapsedMilliseconds;
        // Keep the last valid clips while a slow provider finishes, with at most one
        // outstanding request per worker. Do not permanently disable recognition.
        if(pending)return;
        if(now<nextInspect)return;
        IntPtr h=target;int seq=generation;
        Pic[] prior=detected.ToArray();
        pending=true;started=now;
        System.Threading.ThreadPool.QueueUserWorkItem(_=>{
            List<Pic> matches=null;
            try{
                if(player){
                    var raw=PlayerRegions(h,bounds);
                    if(raw!=null)matches=MakePics(h,bounds,raw,prior);
                }else matches=ReadControls(h,bounds,prior);
            }catch(Exception){}
            try{
                BeginInvoke((Action)(()=>{
                    pending=false;
                    if(stopping||generation!=seq||h!=target||!Same())return;
                    if(player)occluded=matches==null;
                    if(matches==null||clock.ElapsedMilliseconds-started>2100){
                        nextInspect=clock.ElapsedMilliseconds+(player?250:1800);return;
                    }
                    if(last!=bounds){nextInspect=0;return;}
                    nextInspect=clock.ElapsedMilliseconds+(player?(matches.Count==0?190:64):matches.Count==0?2500:650);
                    detected.Clear();detected.AddRange(matches);copyDirty=true;
                }));
            }catch(InvalidOperationException){}
        });
    }
    void InvalidateControls(){
        generation++;nextInspect=0;detected.Clear();copyDirty=true;
    }
    void RemoveCopies(){
        foreach(var c in copies){
            if(stack!=Z)try{Call<WithPtr>(stack,17)(stack,c.visual);}catch{}
            c.Free();
        }
        copies.Clear();drawn.Clear();
    }
    static void SetClipRect(IntPtr clip,float l,float t,float r,float b){
        Check(Call<WithFloat>(clip,4)(clip,l),"Clip left");
        Check(Call<WithFloat>(clip,6)(clip,t),"Clip top");
        Check(Call<WithFloat>(clip,8)(clip,r),"Clip right");
        Check(Call<WithFloat>(clip,10)(clip,b),"Clip bottom");
    }
    static void SetClipRadii(IntPtr clip,float tl,float tr,float bl,float br){
        Check(Call<WithFloat>(clip,12)(clip,tl),"Clip TLX");
        Check(Call<WithFloat>(clip,14)(clip,tl),"Clip TLY");
        Check(Call<WithFloat>(clip,16)(clip,tr),"Clip TRX");
        Check(Call<WithFloat>(clip,18)(clip,tr),"Clip TRY");
        Check(Call<WithFloat>(clip,20)(clip,bl),"Clip BLX");
        Check(Call<WithFloat>(clip,22)(clip,bl),"Clip BLY");
        Check(Call<WithFloat>(clip,24)(clip,br),"Clip BRX");
        Check(Call<WithFloat>(clip,26)(clip,br),"Clip BRY");
    }
    void ApplyPicClip(Surface item,Pic pic,Rectangle b,int dx,int dy){
        var r=Rectangle.Intersect(new Rectangle(Point.Empty,b.Size),pic.R);
        float inset=(r.Width>2&&r.Height>2)?1f:0f;
        // Corners cut by the frame are straight crop boundaries, not original rounded corners.
        bool l=r.Left==pic.R.Left,t=r.Top==pic.R.Top,rr=r.Right==pic.R.Right,bb=r.Bottom==pic.R.Bottom;
        SetClipRect(item.clip,r.Left+(l?inset:0)-dx,r.Top+(t?inset:0)-dy,r.Right-(rr?inset:0)-dx,r.Bottom-(bb?inset:0)-dy);
        SetClipRadii(item.clip,l&&t?Math.Max(0f,pic.TL-inset):0f,rr&&t?Math.Max(0f,pic.TR-inset):0f,
            l&&bb?Math.Max(0f,pic.BL-inset):0f,rr&&bb?Math.Max(0f,pic.BR-inset):0f);
        Check(Call<WithPtr>(item.visual,13)(item.visual,item.clip),"图片边界");
    }
    bool SyncCopies(Rectangle b){
        Rect wr;if(!GetWindowRect(target,out wr))return false;
        var offset=new Point(wr.l-b.X,wr.t-b.Y);
        if(!copyDirty&&copySize==frame&&copyOffset==offset)return false;
        var regions=new List<Pic>();
        if(cfg.Protect&&cfg.Recognize){
            foreach(var p in detected){
                var rr=Rectangle.Intersect(new Rectangle(Point.Empty,b.Size),p.R);
                if(rr.Width>=1&&rr.Height>=1)regions.Add(p);
            }
        }
        bool same=copySize==frame&&copyOffset==offset&&regions.Count==drawn.Count;
        for(int i=0;same&&i<regions.Count;i++)
            if(regions[i].R!=drawn[i].R||regions[i].TL!=drawn[i].TL||regions[i].TR!=drawn[i].TR||regions[i].BL!=drawn[i].BL||regions[i].BR!=drawn[i].BR)same=false;
        copyDirty=false;
        if(same)return false;
        int x=offset.X,y=offset.Y;
        copyOffset=offset;
        if(copySize==frame&&copies.Count==regions.Count){
            for(int i=0;i<regions.Count;i++){Place(copies[i].visual,x,y);ApplyPicClip(copies[i],regions[i],b,x,y);}
            drawn.Clear();drawn.AddRange(regions);return true;
        }
        RemoveCopies();copySize=frame;
        foreach(var pic in regions){
            var full=new Rect{r=frame.Width,b=frame.Height};
            var props=new Thumb{flags=31|0x4000000,dest=full,src=full,alpha=255,visible=1};
            var item=new Surface();
            Check(MakeWindow(Handle,target,0,ref props,device,out item.visual,out item.token),"图片保护");
            copies.Add(item);
            Place(item.visual,x,y);
            Check(Call<Create>(device,22)(device,out item.clip),"圆角裁剪");
            ApplyPicClip(item,pic,b,x,y);
            Check(Call<Add>(stack,16)(stack,item.visual,1,container),"图片层");
        }
        drawn.Clear();drawn.AddRange(regions);return true;
    }
    sealed class Picker:Form{
        Point anchor;bool drag;
        internal Rectangle Selection;
        internal Picker(Rectangle bounds){
            FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
            Bounds=bounds;TopMost=true;ShowInTaskbar=false;
            Cursor=Cursors.Cross;BackColor=Color.Black;Opacity=.38;
            DoubleBuffered=true;KeyPreview=true;
        }
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)DialogResult=DialogResult.Cancel;}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left){DialogResult=DialogResult.Cancel;return;}
            anchor=e.Location;drag=true;Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!drag)return;
            Selection=Rectangle.Intersect(ClientRectangle,Rectangle.FromLTRB(Math.Min(anchor.X,e.X),Math.Min(anchor.Y,e.Y),Math.Max(anchor.X,e.X),Math.Max(anchor.Y,e.Y)));
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(!drag)return;
            OnMouseMove(e);drag=false;Capture=false;
            DialogResult=Selection.Width>3&&Selection.Height>3?DialogResult.OK:DialogResult.Cancel;
        }
        protected override void OnPaint(PaintEventArgs e){
            if(drag){
                e.Graphics.FillRectangle(Brushes.Teal,Selection);
                using(var pen=new Pen(Color.White,2))e.Graphics.DrawRectangle(pen,Selection);
            }else TextRenderer.DrawText(e.Graphics,"拖框保留原图    ·    Esc 取消",SystemFonts.MessageBoxFont,new Point(14,14),Color.White,Color.Black);
        }
    }

    Size frame;
    void UpdateImage(Rectangle b){
        Rect wr;
        if(!GetWindowRect(target,out wr)||wr.r<=wr.l||wr.b<=wr.t)throw new Exception("window");
        var size=new Size(wr.r-wr.l,wr.b-wr.t);
        if(frame!=size||face==Z){
            Check(Call<Method>(container,18)(container),"Clear");
            Unreg(ref faceId);Drop(ref face);
            var full=new Rect{r=size.Width,b=size.Height};
            var p=new Thumb{flags=31|0x4000000,dest=full,src=full,alpha=255,visible=1};
            Check(MakeWindow(Handle,target,0,ref p,device,out face,out faceId),"Foreground");
            Check(Call<Add>(container,16)(container,face,1,Z),"Foreground add");
            frame=size;
        }
        Place(container,wr.l-b.Left,wr.t-b.Top);
    }
    void FreeForeground(){
        attachedCopy=false;
        Drop(ref localMatte);Drop(ref difference);Drop(ref localBase);Drop(ref localBound);
        Drop(ref rim);Drop(ref solid);Drop(ref details);
        Drop(ref shadow);Drop(ref soft);Drop(ref clean);Drop(ref matte);
        Drop(ref edgeCurve);Drop(ref edgeMask);
        Drop(ref density);Drop(ref filled);Drop(ref joined);
        Unreg(ref faceId);Drop(ref face);Drop(ref source);Drop(ref mask);Drop(ref curve);
        Drop(ref composite);Drop(ref container);Drop(ref stack);
    }

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,int type);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    // Inspect flat colors once on selection, without retaining or saving a frame.
    double flatShare,meanLuma;
    struct SampleStats {public int Top,Result,Seen,Total;public long Lum;public Color Fallback;}
    SampleStats EstimateFill(int[] sampled,Rectangle bounds,int dx,int dy){
        var freq=new Dictionary<int,int>();var stats=new SampleStats();int stride=bounds.Width;
        for(int y=dy/2;y<bounds.Height-2;y+=dy)for(int x=dx/2;x<bounds.Width-2;x+=dx){
            stats.Total++;
            if(GetAncestor(WindowFromPoint(new Point(bounds.X+x,bounds.Y+y)),2)!=target)continue;
            int c=sampled[y*stride+x];Color px=Color.FromArgb(c);
            if(stats.Fallback.IsEmpty)stats.Fallback=px;
            stats.Seen++;stats.Lum+=(px.R*3+px.G*6+px.B)/10;
            if(sampled[(y+1)*stride+x+2]!=c||sampled[(y+2)*stride+x-1]!=c)continue;
            int n;freq.TryGetValue(c,out n);freq[c]=++n;
            if(n>stats.Top){stats.Top=n;stats.Result=c;}
        }
        return stats;
    }

    Color SampleBackground(Point? picked){
        Rect client;
        Point origin=Point.Empty;
        if(!GetClientRect(target,out client)||!ClientToScreen(target,ref origin))throw new Exception("无法定位应用内容");
        var bounds=Rectangle.Intersect(new Rectangle(origin.X,origin.Y,client.r,client.b),SystemInformation.VirtualScreen);
        if(picked.HasValue){
            Point point=picked.Value;
            if(!bounds.Contains(point)||GetAncestor(WindowFromPoint(point),2)!=target)
                throw new Exception("请把鼠标放在目标窗口内的空白处。");
            bounds=new Rectangle(point.X,point.Y,1,1);
        }
        if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0||ProtectedWindow(target))throw new Exception("无法选取窗口底色");
        // Only the most frequent flat fill is retained. Ignore other windows covering the client.
        using(var pixels=new Bitmap(bounds.Width,bounds.Height)){
            using(var dc=Graphics.FromImage(pixels))dc.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
            if(picked.HasValue)return pixels.GetPixel(0,0);
            // The usual newly opened flat app can be classified with far fewer hit tests.
            // Only accept a coarse sample when visible coverage and dominant flat color
            // are both overwhelming; other apps retain the original detailed scan.
            int[] sampled=Pixels(pixels);
            var stats=EstimateFill(sampled,bounds,Math.Max(4,bounds.Width/24),Math.Max(4,bounds.Height/18));
            if(textured||stats.Seen<80||stats.Seen<stats.Total*.65||stats.Top<stats.Seen*.72)
                stats=EstimateFill(sampled,bounds,Math.Max(4,bounds.Width/62),Math.Max(4,bounds.Height/42));
            if(stats.Seen<24)throw new Exception("窗口被遮挡，等待重新显示。");
            flatShare=stats.Top/(double)Math.Max(1,stats.Seen);meanLuma=stats.Lum/(double)Math.Max(1,stats.Seen);
            if(stats.Top<3&&(textured||treatment==0))return stats.Fallback;
            if(stats.Top<3)throw new Exception("未识别到底色，请切换为纹理背景模式。");
            return Color.FromArgb(stats.Result);
        }
    }
    void SetProtection(){
        if(attachedCopy!=cfg.Protect){
            if(cfg.Protect)Check(Call<Add>(stack,16)(stack,container,1,root),"Protect");
            else Check(Call<WithPtr>(stack,17)(stack,container),"Unprotect");
            attachedCopy=cfg.Protect;
        }
        copyDirty=true;SyncCopies(last);Commit();
    }
    void Calibrate(){
        // Sample while the target still shows its real pixels, before changing native opacity.
        DwmFlush();
        treatment=cfg.Mode;
        if(treatment==0&&ClassOf(target)=="OrpheusBrowserHost")treatment=2;
        textured=treatment>=2;
#if WIN_GLASS_TEST
        if(testColor.HasValue){
            mainColor=testColor.Value;flatShare=1;meanLuma=(mainColor.R*3+mainColor.G*6+mainColor.B)/10.0;
        }else
#endif
        mainColor=SampleBackground(null);
        ConfigureMode(true);
    }
    void ConfigureMode(bool initial){
        treatment=cfg.Mode;
        if(treatment==0&&ClassOf(target)=="OrpheusBrowserHost")treatment=2;
        textured=treatment>=2;
        if(treatment==0&&flatShare<.09){
            treatment=meanLuma>145?3:2;
            textured=true;
        }
        // Keep source-over composition on independent sibling visual groups.
        // The lower world's blur effect has an implicit input from root's children;
        // binding that same node into container evaluates it on the wrong content.
        // Use Flow's local matte on the foreground only, with actual target alpha.
        Key(mainColor);
        Check(Call<WithPtr>(container,10)(container,composite),"保护前景");
        SetProtection();
        if(!initial)ApplyModeAlpha();
    }
    void ApplyModeAlpha(){
        if(stopping||!Same())return;
        if(!Apply(NativeAlpha(cfg.Alpha)))throw new Exception("无法设置窗口透明度");
    }

    const int Layer=0x80000;
    // Alpha zero makes a layered window click-through. Keep the native hit target alive.
    static int NativeAlpha(int percent){return Math.Max(2,255-Math.Max(0,Math.Min(100,percent))*255/100);}
    sealed class ManagedAlpha{public uint Pid,Thread;public byte Alpha;}
    static readonly Dictionary<IntPtr,ManagedAlpha> managedAlpha=new Dictionary<IntPtr,ManagedAlpha>();
    static bool OriginalBackdropAlpha(IntPtr h,uint pid,out byte alpha){
        alpha=255;ManagedAlpha value;
        if(!managedAlpha.TryGetValue(h,out value))return false;
        uint actual;uint thread=GetWindowThreadProcessId(h,out actual);
        if(thread==0||pid!=actual||value.Pid!=actual||value.Thread!=thread){managedAlpha.Remove(h);return false;}
        alpha=value.Alpha;return true;
    }
    IntPtr target; uint owner,ownerThread; bool hadLayer,owned,mutationAttempted,stopping;
    byte origAlpha=255; int origKey,origFlags;
    bool Same(){uint p;return target!=Z&&GetWindowThreadProcessId(target,out p)==ownerThread&&ownerThread!=0&&p==owner;}
    void RememberAlpha(){managedAlpha[target]=new ManagedAlpha{Pid=owner,Thread=ownerThread,Alpha=hadLayer?origAlpha:(byte)255};}
    void ForgetAlpha(){
        ManagedAlpha record;
        if(managedAlpha.TryGetValue(target,out record)&&record.Pid==owner&&record.Thread==ownerThread)managedAlpha.Remove(target);
    }
    bool RestoreTarget(){
        if(!mutationAttempted||!Same())return true;
#if WIN_GLASS_TEST
        if(testRestoreFailures>0){testRestoreFailures--;return false;}
#endif
        if(hadLayer){
            if((Style(target,-20)&Layer)==0)SetStyle(target,-20,Style(target,-20)|Layer);
            if((Style(target,-20)&Layer)==0)return false;
            SetLayeredWindowAttributes(target,origKey,origAlpha,origFlags);
            int k,f;byte a;
            return GetLayeredWindowAttributes(target,out k,out a,out f)&&a==origAlpha&&f==origFlags&&((f&1)==0||k==origKey);
        }
        if((Style(target,-20)&Layer)!=0){
            SetLayeredWindowAttributes(target,0,255,2);
            SetStyle(target,-20,Style(target,-20)&~Layer);
            SetWindowPos(target,Z,0,0,0,0,0x37);
        }
        return (Style(target,-20)&Layer)==0;
    }
    bool ReleaseTarget(){
        // Never tear down the visual first: if restore fails, keep the live scene
        // available and retry. A queued move event must never revive a stopped worker.
        stopping=true;
        bool restored=false;
        try{restored=RestoreTarget();}catch{}
        if(!restored)return false;
        ForgetAlpha();
        if(IsHandleCreated)ShowWindow(Handle,0);
        try{Shutdown();}catch{}
        hadLayer=false;owned=false;mutationAttempted=false;target=Z;owner=ownerThread=0;queued=false;
        return true;
    }
    bool Attach(IntPtr h,int opacity){
        if(!ReleaseTarget()||h==IntPtr.Zero||h==GetShellWindow()||ClassOf(h)=="WorkerW"||ClassOf(h)=="Progman"||ProtectedWindow(h)||(Style(h,-20)&(8|0x80))!=0)return false;
        int ex=Style(h,-20);
        hadLayer=(ex&Layer)!=0;
        int k=0,f=0;byte a=255;
        if(hadLayer&&(!GetLayeredWindowAttributes(h,out k,out a,out f)||f!=2))return false;
        origKey=k;origAlpha=a;origFlags=f;
        ownerThread=GetWindowThreadProcessId(h,out owner);if(ownerThread==0)return false;
        target=h;stopping=false;
        playerActive=ClassOf(h)=="OrpheusBrowserHost";occluded=false;
        Watch();
#if WIN_GLASS_TEST
        var timing=Stopwatch.StartNew();
#endif
        if(!Follow()){ReleaseTarget();return false;}
#if WIN_GLASS_TEST
        TestSceneMs=timing.ElapsedMilliseconds;timing.Restart();
#endif
        Calibrate();
#if WIN_GLASS_TEST
        TestCalibrationMs=timing.ElapsedMilliseconds;timing.Restart();
#endif
        if(!Same()){ReleaseTarget();return false;}
        mutationAttempted=true;RememberAlpha();
        if(!hadLayer){
            // Preserve any style bits that changed since the calibration sample.
            SetStyle(h,-20,Style(h,-20)|Layer);
        }
        owned=(Style(h,-20)&Layer)!=0;
        int want=NativeAlpha(cfg.Alpha);
        if(!owned||!Apply(want)){ReleaseTarget();return false;}
#if WIN_GLASS_TEST
        TestOpacityMs=timing.ElapsedMilliseconds;
#endif
        return true;
    }
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h,int cmd);
    bool Apply(int opacity){
        int k,f;byte a;
        if(!Same()||!SetLayeredWindowAttributes(target,0,(byte)opacity,2))return false;
        return GetLayeredWindowAttributes(target,out k,out a,out f)&&a==opacity;
    }
    // ---- Auto mode: per-window worker API ----
    internal IntPtr TargetHandle{get{return target;}}
    internal bool Stopping{get{return stopping;}}
    internal bool Start(IntPtr h,int opacity){return Attach(h,opacity);}
#if WIN_GLASS_TEST
    internal static HashSet<IntPtr> testEligibleFixtures;
    internal long TestSceneMs,TestCalibrationMs,TestOpacityMs;
    Color? testColor;
    int testRestoreFailures;
    internal void FailNextRestoreForTest(){testRestoreFailures++;}
    // Only available in the separately compiled fixture harness. The production
    // binary always runs actual automatic sampling/calibration.
    internal bool StartFixture(IntPtr h,Color color){testColor=color;try{return Attach(h,255);}finally{testColor=null;}}
#endif
    internal bool Tick(){return Follow();}
    internal bool Stop(){return ReleaseTarget();}
    internal bool SetBackdrop(int percent){
        if(stopping||!Same())return false;
        try{return Apply(NativeAlpha(percent));}catch{return false;}
    }
    internal void RefreshColor(){
        if(stopping||!Same())return;
        Key(mainColor);Commit();
    }
    internal void RefreshProtection(){
        if(stopping||!Same())return;
        ConfigureMode(false);
    }
    internal void RefreshRecognition(){if(!stopping)InvalidateControls();}
    internal void ReloadMode(){
        if(stopping||!Same())return;
        InvalidateControls();
        ConfigureMode(false);
    }

    // ---- Window eligibility, fullscreen detection ----
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder name,int size);
    delegate bool EnumProc(IntPtr h,IntPtr l);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc cb,IntPtr l);
    [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo{public int cbSize;public Rect rcMonitor;public Rect rcWork;public uint dwFlags;}
    [DllImport("user32")] static extern bool GetMonitorInfo(IntPtr mon,ref MonitorInfo info);
    internal static bool IsFullscreen(IntPtr h){
        Rect raw,vis;
        if(!GetWindowRect(h,out raw))return false;
        if(DwmGetWindowAttribute(h,9,out vis,16)!=0)vis=raw;
        IntPtr mon=MonitorFromWindow(h,2);
        if(mon==Z)return false;
        var mi=new MonitorInfo();mi.cbSize=Marshal.SizeOf(typeof(MonitorInfo));
        if(!GetMonitorInfo(mon,ref mi))return false;
        const int tol=2;
        Func<Rect,bool> covers=r=>r.l<=mi.rcMonitor.l+tol&&r.t<=mi.rcMonitor.t+tol&&
                                  r.r>=mi.rcMonitor.r-tol&&r.b>=mi.rcMonitor.b-tol;
        // DWM extended bounds sometimes omit an invisible resize border; also
        // recognize the native monitor-sized borderless/popup window rectangle.
        if(!covers(vis)&&!covers(raw))return false;
        // A maximized window keeps its caption; F11 / fullscreen games drop it or use WS_POPUP.
        int st=Style(h,-16);
        bool caption=(st&0x00C00000)==0x00C00000;
        bool popup=(st&0x80000000)!=0;
        return !caption||popup;
    }
    internal static bool IsEligible(IntPtr h){
        if(h==Z||h==GetShellWindow())return false;
        uint id;if(GetWindowThreadProcessId(h,out id)==0||id==selfPid)return false;
        if(!IsWindowVisible(h)||IsIconic(h)||Cloaked(h)||ProtectedWindow(h))return false;
        string cls=ClassOf(h);
        if(cls=="WorkerW"||cls=="Progman"||cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd"||
           cls=="SysShadow"||cls=="tooltips_class32"||cls=="#32768")return false;
        int ex=Style(h,-20);
        // Skip topmost, tool, click-through and no-activate overlay windows.
#if WIN_GLASS_TEST
        if(testEligibleFixtures!=null&&testEligibleFixtures.Contains(h))ex&=~0x8000000;
#endif
        if((ex&(8|0x80|0x20|0x8000000))!=0)return false;
        var sb=new System.Text.StringBuilder(256);GetWindowText(h,sb,256);
        if(sb.Length==0)return false;
        Rect r;if(!GetWindowRect(h,out r)||r.r-r.l<120||r.b-r.t<80)return false;
        if(IsFullscreen(h))return false;
        return true;
    }
    internal static List<IntPtr> FindWindows(){
        var list=new List<IntPtr>();
        EnumWindows((h,l)=>{if(IsEligible(h))list.Add(h);return true;},Z);
        return list;
    }
    internal static bool HasVisiblePoint(IntPtr h){
        Rect r;if(!GetWindowRect(h,out r))return false;
        int w=r.r-r.l,ht=r.b-r.t;
        for(int iy=1;iy<=4;iy++)for(int ix=1;ix<=4;ix++){
            var pt=new Point(r.l+w*ix/5,r.t+ht*iy/5);
            if(GetAncestor(WindowFromPoint(pt),2)==h)return true;
        }
        return false;
    }
    internal static IntPtr FindHostWindow(){
        IntPtr found=Z;
        EnumWindows((h,l)=>{
            var sb=new System.Text.StringBuilder(256);GetWindowText(h,sb,256);
            if(sb.ToString()=="WinGlassAutoHost"){found=h;return false;}
            return true;
        },Z);
        return found;
    }

    protected override void WndProc(ref Message m){
        if(m.Msg==Reposition){
            queued=false;
            if(!stopping&&target!=Z){try{Follow();}catch{}}
            return;
        }
        if(m.Msg==0x84){m.Result=(IntPtr)(-1);return;}
        base.WndProc(ref m);
    }

    [STAThread] static void Main(){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool createdNew;
        using(var mutex=new Mutex(true,"Local\\WinGlassAutoTray",out createdNew)){
            if(!createdNew){
                IntPtr h=Z;
                for(int i=0;i<40&&h==Z;i++){
                    h=FindHostWindow();
                    if(h==Z)Thread.Sleep(50);
                }
                if(h!=Z)PostMessage(h,HostForm.MsgShow,IntPtr.Zero,IntPtr.Zero);
                return;
            }
            EnsureAutostart();
            var host=new Host();
            host.Run();
        }
    }
    static void EnsureAutostart(){
        try{
            string exe="\""+Application.ExecutablePath+"\"";
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
                if(key!=null)key.SetValue("WinGlassAuto",exe,RegistryValueKind.String);
            }
        }catch{}
    }
}

// Native event notification is advisory: apps may create HWNDs before they are
// visible, titled or renderable, so a short polling fallback is still required.
sealed class WindowArrival : IDisposable {
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr mod,Callback cb,uint pid,uint thread,uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
    delegate void Callback(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time);
    readonly List<IntPtr> pending=new List<IntPtr>();
    readonly Callback proc;
    readonly IntPtr receiver;
    IntPtr objects,foreground;
    bool posted,disposed;
    internal bool Active{get{return objects!=IntPtr.Zero&&foreground!=IntPtr.Zero;}}
    internal WindowArrival(IntPtr receiver,uint pid=0){
        this.receiver=receiver;proc=OnEvent;
        // WINEVENT_OUTOFCONTEXT | SKIPOWNPROCESS, on the UI message-pump thread.
        objects=SetWinEventHook(0x8000,0x8002,IntPtr.Zero,proc,pid,0,2);
        foreground=SetWinEventHook(3,3,IntPtr.Zero,proc,pid,0,2);
    }
    void OnEvent(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time){
        if(disposed||hwnd==IntPtr.Zero||obj!=0||child!=0||ev==0x8001||GetAncestor(hwnd,2)!=hwnd)return;
        // Prefer the latest foreground/visible hint. Never render in native callbacks.
        pending.Remove(hwnd);pending.Insert(0,hwnd);
        if(pending.Count>64)pending.RemoveAt(pending.Count-1);
        if(!posted)posted=PostMessage(receiver,HostForm.MsgArrival,IntPtr.Zero,IntPtr.Zero);
    }
    internal List<IntPtr> Drain(){posted=false;var result=new List<IntPtr>(pending);pending.Clear();return result;}
    public void Dispose(){disposed=true;pending.Clear();posted=false;
        if(objects!=IntPtr.Zero){UnhookWinEvent(objects);objects=IntPtr.Zero;}
        if(foreground!=IntPtr.Zero){UnhookWinEvent(foreground);foreground=IntPtr.Zero;}}
}

sealed class HostForm : Form {
    internal const int MsgToggle=0x8001,MsgShow=0x8002,MsgExit=0x8003,MsgArrival=0x8004;
    Action<int> handler;
    internal HostForm(){
        ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        Location=new Point(-32000,-32000);Size=new Size(32,32);Text="WinGlassAutoHost";
    }
    internal void SetHandler(Action<int> value){handler=value;}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){
            if(m.WParam.ToInt32()==1&&handler!=null)handler(1);
            return;
        }
        if(m.Msg==MsgToggle){if(handler!=null)handler(1);return;}
        if(m.Msg==MsgShow){if(handler!=null)handler(2);return;}
        if(m.Msg==MsgExit){if(handler!=null)handler(3);return;}
        if(m.Msg==MsgArrival){if(handler!=null)handler(4);return;}
        base.WndProc(ref m);
    }
}

sealed class Host {
    readonly Settings cfg=new Settings();
    readonly List<Glass> workers=new List<Glass>();
    readonly Dictionary<IntPtr,long> retry=new Dictionary<IntPtr,long>();
    readonly Dictionary<IntPtr,int> failures=new Dictionary<IntPtr,int>();
    WindowArrival arrival;
    bool scanning;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly ApplicationContext context=new ApplicationContext();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=24};
    HostForm window;
    NotifyIcon tray;
    ToolStripMenuItem pauseItem;
    Form panel;
    Action updatePanel;
    bool paused,exiting,hotkeyAvailable;
    long nextScan,nextPanelUpdate;

    internal void Run(){
        window=new HostForm();
        window.SetHandler(OnCommand);
        var hwnd=window.Handle;
        hotkeyAvailable=Glass.RegisterHotKey(hwnd,1,0x4000,0x70); // F1, global, no repeat
        CreateTray();
        CreatePanel();
        arrival=new WindowArrival(hwnd);
        timer.Tick+=(s,e)=>Tick();
        timer.Start();
        nextScan=0;
        try{Application.Run(context);}finally{if(arrival!=null){arrival.Dispose();arrival=null;}}
        if(hotkeyAvailable)try{Glass.UnregisterHotKey(hwnd,1);}catch{}
    }

    void OnCommand(int cmd){
        if(cmd==1)TogglePause();
        else if(cmd==2)ShowPanel();
        else if(cmd==3)Exit();
        else if(cmd==4)ProcessArrivals();
    }

    void CreateTray(){
        Icon icon=null;
        try{icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        tray=new NotifyIcon{Icon=icon??SystemIcons.Application,Text="WinGlass Auto",Visible=true};
        var menu=new ContextMenuStrip();
        pauseItem=new ToolStripMenuItem("暂停");
        var open=new ToolStripMenuItem("打开主面板");
        var quit=new ToolStripMenuItem("完全退出");
        pauseItem.Click+=(s,e)=>TogglePause();
        open.Click+=(s,e)=>ShowPanel();
        quit.Click+=(s,e)=>Exit();
        menu.Items.Add(pauseItem);
        menu.Items.Add(open);
        menu.Items.Add(quit);
        tray.ContextMenuStrip=menu;
        // Left click opens the same three-option menu; right click is handled by NotifyIcon.
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)menu.Show(Cursor.Position);};
    }

    static Label Caption(Control p,string text,int x,int y,int w,int h,Color ink){
        var l=new Label{Text=text,Left=x,Top=y,Width=w,Height=h,ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft};
        p.Controls.Add(l);return l;
    }
    static TrackBar Slider(Control p,int y,int min,int max,int value){
        var slider=new TrackBar{Left=15,Top=y,Width=422,Minimum=min,Maximum=max,Value=value,TickStyle=TickStyle.None,AutoSize=false,Height=34,LargeChange=4,BackColor=p.BackColor};
        p.Controls.Add(slider);return slider;
    }

    void CreatePanel(){
        var ink=Color.FromArgb(34,45,61);
        var muted=Color.FromArgb(76,93,111);
        var teal=Color.FromArgb(0,100,97);
        panel=new Form{Text="WinGlass   /   Auto",ClientSize=new Size(452,548),StartPosition=FormStartPosition.CenterScreen,
            Font=new Font("Microsoft YaHei UI",10),BackColor=Color.FromArgb(247,249,252),FormBorderStyle=FormBorderStyle.FixedSingle,MaximizeBox=false};
        panel.SuspendLayout();
        panel.AutoScaleDimensions=new SizeF(96,96);panel.AutoScaleMode=AutoScaleMode.Dpi;
        var header=Caption(panel,"实时高斯模糊 · 自动",22,10,230,36,ink);
        header.Font=new Font(panel.Font.FontFamily,15,FontStyle.Bold);
        var status=Caption(panel,"",208,10,219,36,teal);status.TextAlign=ContentAlignment.MiddleRight;
        var keys=Caption(panel,hotkeyAvailable?"F1 暂停 / 恢复 · 自动应用于普通窗口（全屏除外）":"F1 已被其他程序占用 · 请使用托盘菜单暂停 / 恢复",22,50,419,22,muted);
        keys.Font=new Font(panel.Font.FontFamily,9);
        Caption(panel,"背景类型",22,85,88,29,ink);
        var mode=new ComboBox{Left=113,Top=86,Width=194,DropDownStyle=ComboBoxStyle.DropDownList};
        mode.Items.AddRange(new object[]{"自动判断","纯色底","纹理背景 · 浅色字","纹理背景 · 深色字"});
        mode.SelectedIndex=cfg.Mode;panel.Controls.Add(mode);
        var controls=new TrackBar[5];var vals=new Label[5];var tags=new Label[5];
        string[] names={"高斯模糊","背景透出比例","底色容差","边缘羽化","柔影强度"};
        int[] min={0,0,0,0,0},max={48,100,32,100,65},defaults={cfg.Radius,cfg.Alpha,cfg.Tolerance,cfg.Feather,cfg.Shade};
        for(int i=0;i<5;i++){
            int y=128+58*i;
            tags[i]=Caption(panel,names[i],22,y,204,23,ink);
            vals[i]=Caption(panel,"",220,y,207,23,teal);vals[i].TextAlign=ContentAlignment.MiddleRight;
            controls[i]=Slider(panel,y+23,min[i],max[i],defaults[i]);
            controls[i].AccessibleName=names[i];
        }
        var sigma=controls[0];var alpha=controls[1];var threshold=controls[2];
        var check=new CheckBox{Checked=cfg.Protect,Text="保护文字和图标",ForeColor=ink,Left=24,Top=420,Width=196,Height=30,Cursor=Cursors.Hand};
        var pictures=new CheckBox{Checked=cfg.Recognize,Text="自动识别图片和封面",ForeColor=ink,Left=230,Top=420,Width=181,Height=30,Cursor=Cursors.Hand};
        panel.Controls.Add(check);panel.Controls.Add(pictures);
        var note=Caption(panel,"实时下层场景与前景保护独立合成；纹理界面采用智能容差。\n点击或右键托盘图标：暂停 / 打开主面板 / 完全退出。\n全屏窗口（如浏览器 F11、全屏游戏）不会应用。",22,458,409,80,muted);
        note.Font=new Font(panel.Font.FontFamily,9);
        panel.ResumeLayout(true);

        Action labels=()=>{
            vals[0].Text=sigma.Value+" px";
            vals[1].Text=alpha.Value+"%";
            vals[2].Text=threshold.Value==0?"精确匹配":threshold.Value.ToString();
            vals[3].Text=controls[3].Value+"%";
            vals[4].Text=controls[4].Value+"%";
            for(int i=2;i<5;i++)controls[i].Enabled=cfg.Protect;
            pictures.Enabled=cfg.Protect;
        };
        labels();
        updatePanel=()=>{
            int restoring=workers.FindAll(w=>w.Stopping).Count;
            string text=restoring>0?(restoring+" 个窗口待恢复"):(paused?"已暂停":(workers.Count>0?workers.Count+" 个窗口":"等待窗口"));
            if(status.Text!=text)status.Text=text;
        };
        sigma.ValueChanged+=(s,e)=>{
            cfg.Radius=sigma.Value;labels();
        };
        alpha.ValueChanged+=(s,e)=>{
            cfg.Alpha=alpha.Value;labels();
            for(int i=workers.Count-1;i>=0;i--){
                if(workers[i].Stopping)continue;
                try{if(!workers[i].SetBackdrop(cfg.Alpha))DropAt(i);}catch{DropAt(i);}
            }
        };
        EventHandler edges=(s,e)=>{
            cfg.Tolerance=threshold.Value;cfg.Feather=controls[3].Value;cfg.Shade=controls[4].Value;
            labels();
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].RefreshColor();}catch{DropAt(i);}
            }
        };
        for(int i=2;i<5;i++)controls[i].ValueChanged+=edges;
        mode.SelectedIndexChanged+=(s,e)=>{
            cfg.Mode=mode.SelectedIndex;
            labels();
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].ReloadMode();}catch{DropAt(i);}
            }
        };
        check.CheckedChanged+=(s,e)=>{
            cfg.Protect=check.Checked;labels();
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].RefreshProtection();}catch{DropAt(i);}
            }
        };
        pictures.CheckedChanged+=(s,e)=>{
            cfg.Recognize=pictures.Checked;
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].RefreshRecognition();}catch{DropAt(i);}
            }
        };
        panel.FormClosing+=(s,e)=>{if(!exiting){e.Cancel=true;panel.Hide();}};
        updatePanel();
    }

    void ShowPanel(){
        if(panel==null||exiting)return;
        if(!panel.Visible)panel.Show();
        if(panel.WindowState==FormWindowState.Minimized)panel.WindowState=FormWindowState.Normal;
        panel.Activate();
        panel.BringToFront();
        if(updatePanel!=null)updatePanel();
    }

    void TogglePause(){
        if(exiting)return;
        SetPaused(!paused);
    }
    void SetPaused(bool value){
        if(exiting||paused==value)return;
        paused=value;
        if(pauseItem!=null)pauseItem.Text=paused?"恢复":"暂停";
        if(paused){
            if(arrival!=null)arrival.Drain();
            RetryStops();
        }else{
            nextScan=0;retry.Clear();failures.Clear();
        }
        if(updatePanel!=null&&panel!=null&&panel.Visible)updatePanel();
    }

    void RetryStops(){
        for(int i=workers.Count-1;i>=0;i--)DropAt(i);
    }
    void DropAt(int i){
        Glass w=workers[i];
        bool removed=false;
        try{removed=w.Stop();}catch{}
        if(removed){
            workers.RemoveAt(i);
            try{w.Dispose();}catch{}
        }
    }

    internal const int FallbackInterval=100,MaxStartsPerPass=2;
    internal static int RetryDelay(int attempt){return Math.Min(1500,60*(1<<Math.Min(5,Math.Max(0,attempt-1))));}
    void RetrySoon(IntPtr h,long now){
        int n;failures.TryGetValue(h,out n);n=Math.Min(6,n+1);failures[h]=n;
        retry[h]=now+RetryDelay(n);
    }
    void ProcessArrivals(){
        if(arrival==null||scanning)return;
        var found=arrival.Drain();
        if(paused||exiting||found.Count==0)return;
        Scan(clock.ElapsedMilliseconds,found);
    }
    void Scan(long now,List<IntPtr> found=null){
        if(scanning||paused||exiting)return;
        scanning=true;
        try{
            if(found==null)found=Glass.FindWindows();
            var current=new HashSet<IntPtr>();
            foreach(var w in workers)current.Add(w.TargetHandle);
            int attempted=0;
            foreach(var h in found){
#if WIN_GLASS_TEST
                if(testAllowed!=null&&!testAllowed.Contains(h))continue;
#endif
                if(current.Contains(h)||!Glass.IsEligible(h))continue;
                long at;
                if(retry.TryGetValue(h,out at)&&now<at)continue;
                if(attempted>=MaxStartsPerPass)break;
                // Do not classify a not-yet-paintable or covered window.
                if(!Glass.HasVisiblePoint(h))continue;
                attempted++;
                Glass w=null;
                try{
                    w=new Glass(cfg);
                    if(!w.Start(h,Math.Max(2,255-cfg.Alpha*255/100))){
                        RetrySoon(h,clock.ElapsedMilliseconds);
                        RetainOrDispose(w);
                        continue;
                    }
                    workers.Add(w);current.Add(h);retry.Remove(h);failures.Remove(h);
#if WIN_GLASS_TEST
                    if(testAttached!=null){Console.WriteLine("  attach phases: DComp scene "+w.TestSceneMs+" ms; sample/calibrate "+w.TestCalibrationMs+" ms; native alpha "+w.TestOpacityMs+" ms");testAttached(h);}
#endif
                }catch{
                    RetrySoon(h,clock.ElapsedMilliseconds);
                    if(w!=null)RetainOrDispose(w);
                }
            }
            if(retry.Count>200){retry.Clear();failures.Clear();}
            if(updatePanel!=null&&panel!=null&&panel.Visible)updatePanel();
        }finally{scanning=false;}
    }
#if WIN_GLASS_TEST
    HashSet<IntPtr> testAllowed;
    Action<IntPtr> testAttached;
    int testPollInterval=FallbackInterval;
    internal void FixtureStart(uint pid,HashSet<IntPtr> allowed,Action<IntPtr> attached,bool useEvents=true,int interval=FallbackInterval){
        testAllowed=allowed;Glass.testEligibleFixtures=allowed;testAttached=attached;window=new HostForm();window.SetHandler(OnCommand);
        if(useEvents)arrival=new WindowArrival(window.Handle,pid);cfg.Recognize=false;testPollInterval=interval;nextScan=clock.ElapsedMilliseconds+interval;
        timer.Tick+=(s,e)=>Tick();timer.Start();
    }
    internal void FixtureStop(){timer.Stop();if(arrival!=null){arrival.Dispose();arrival=null;}RetryStops();if(window!=null)window.Dispose();}
    internal bool FixtureHooksActive{get{return arrival!=null&&arrival.Active;}}
#endif

    void RetainOrDispose(Glass w){
        bool restored=false;
        try{restored=w.Stop();}catch{}
        if(restored){try{w.Dispose();}catch{}}
        else if(!workers.Contains(w))workers.Add(w);
    }
    void Tick(){
        long now=clock.ElapsedMilliseconds;
        if(exiting){RetryStops();if(workers.Count==0)FinishExit();else if(updatePanel!=null)updatePanel();return;}
        if(paused){
            RetryStops();
        }else{
            ProcessArrivals();
            if(now>=nextScan){
#if WIN_GLASS_TEST
                nextScan=now+testPollInterval;
#else
                nextScan=now+FallbackInterval;
#endif
                Scan(now);}
            for(int i=workers.Count-1;i>=0;i--){
                Glass w=workers[i];
                if(w.Stopping){DropAt(i);continue;}
                bool keep=false;
                try{keep=Glass.IsEligible(w.TargetHandle)&&w.Tick();}catch{keep=false;}
                if(!keep)DropAt(i);
            }
        }
        if(now>=nextPanelUpdate){
            nextPanelUpdate=now+250;
            if(updatePanel!=null&&panel!=null&&panel.Visible)updatePanel();
        }
    }

    void Exit(){
        if(exiting)return;
        exiting=true;paused=true;
        if(arrival!=null){arrival.Dispose();arrival=null;}
        if(pauseItem!=null){pauseItem.Text="正在恢复窗口";pauseItem.Enabled=false;}
        RetryStops();
        if(workers.Count==0){FinishExit();return;}
        // No blind Dispose: keep retrying original opacity until native readback
        // succeeds or the target disappears. Timer stays live and no new glass is made.
        if(tray!=null)try{tray.ShowBalloonTip(3000,"WinGlass","正在恢复尚未还原的窗口，完成后自动退出。",ToolTipIcon.Info);}catch{}
        if(updatePanel!=null)updatePanel();
    }
    void FinishExit(){
        timer.Stop();
        if(hotkeyAvailable)try{Glass.UnregisterHotKey(window.Handle,1);}catch{}
        hotkeyAvailable=false;
        if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
        if(panel!=null){try{panel.Hide();panel.Dispose();}catch{}panel=null;}
        context.ExitThread();
    }
}
