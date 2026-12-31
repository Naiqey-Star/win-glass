// WinGlass Auto 11 | Windows 11 x64 / ARM64 | .NET Framework 4.8 / 4.8.1
// Event-driven window discovery with bounded polling and short readiness retry.
// Restore Flow's independent live backdrop + foreground matte composition.
// Owns and restores only targeted opacity; keeps failed restorations pending.
// Preserve the visible opacity and glass layers of windows below the target.
// csc /platform:x64 /target:winexe /optimize+ /codepage:65001 GlassAuto.cs
// The live lower scene and foreground are independent visual groups.
// A local foreground matte preserves contrast for text and icons.
// The DWM shared-thumbnail entry point (#147) is undocumented. Keep this experimental build separate.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32;
using System.Threading;

[assembly: System.Reflection.AssemblyVersion(Release.Version + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(Release.Version + ".0")]

static class Release { internal const string Version="2.0.22"; }

// Native Windows 11 Windows.UI.Composition HostBackdropBrush engine.
// Used for ordinary backdrop mode (!cfg.Protect) to avoid undocumented #147
// thumbnail cloning and legacy DComp Gaussian filter dirty-rect flicker.
static class HostBackdrop {
    [StructLayout(LayoutKind.Sequential)] struct DQOpts { public int size,threadType,aptType; }
    [StructLayout(LayoutKind.Sequential)] internal struct Vec2 { public float x,y; }

    [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(DQOpts opts,out IntPtr ctrl);
    [DllImport("combase.dll",CharSet=CharSet.Unicode)] static extern int WindowsCreateString(string s,int len,out IntPtr hs);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hs);
    [DllImport("combase.dll")] static extern int RoInitialize(int initType);
    [DllImport("combase.dll")] static extern int RoActivateInstance(IntPtr classId,out IntPtr instance);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr classId,ref Guid iid,out IntPtr factory);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int sz);

    const int DwmUseHostBackdropBrush=17;
    const int LoadStatusSucceeded=2;

    static readonly Guid IidCompositor=new Guid("b403ca50-7f8c-4e83-985f-cc45060036d8");
    static readonly Guid IidCompositor3=new Guid("c9dd8ef0-6eb1-4e3c-a658-675d9c64d4ab");
    static readonly Guid IidCompositor5=new Guid("48ea31ad-7fcd-4076-a79c-90cc4b852c9b");
    static readonly Guid IidCompositor6=new Guid("7a38b2bd-cec8-4eeb-830f-d8d07aedebc3");
    static readonly Guid IidDesktopInterop=new Guid("29E691FA-4567-4DCA-B319-D0F207EB6807");
    static readonly Guid IidCompositionTarget=new Guid("a1bea8ba-d726-4663-8129-6b5e7927ffa6");
    static readonly Guid IidVisual=new Guid("117e202d-a859-4c89-873b-c2aa566788e3");
    static readonly Guid IidCompositionBrush=new Guid("ab0d7608-30c0-40e9-b568-b60a6bd1fb46");
    static readonly Guid IidEffectSourceParameterFactory=new Guid("b3d9f276-aba3-4724-acf3-d0397464db1c");
    static readonly Guid IidCompositionGeometry=new Guid("e985217c-6a17-4207-abd8-5fd3dd612a9d");
    static readonly Guid IidCompositionClip=new Guid("1ccd2a52-cfc7-4ace-9983-146bb8eb6a3c");
    static readonly Guid IidPropertyValueStatics=new Guid("629bdbc8-d932-4ff4-96b9-8d96c5c1e858");
    static readonly Guid IidClosable=new Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e");
    static readonly Guid IidGraphicsEffect=new Guid("cb51c0ce-8fe6-4636-b202-861faa07d8f3");
    static readonly Guid IidGraphicsEffectSource=new Guid("2d8f9ddc-4339-4eb9-9216-f9deb75658a2");

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Method0(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int OutPtr(IntPtr self,out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int InPtr(IntPtr self,IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int InBool(IntPtr self,[MarshalAs(UnmanagedType.I1)] bool v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int InPtrOutPtr(IntPtr self,IntPtr a,out IntPtr b);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateTargetDel(IntPtr self,IntPtr hwnd,int topmost,out IntPtr target);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetSrcParam(IntPtr self,IntPtr nameHstr,IntPtr brush);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateSingleDel(IntPtr self,float v,out IntPtr pv);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateUInt32Del(IntPtr self,uint v,out IntPtr pv);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetInt(IntPtr self,out int v);

    // Use [ComImport] for WinRT methods passing/returning Vec2 so the CLR's
    // COM marshaler handles both x64 and ARM64 AAPCS64 HFA float registers.
    [ComImport,Guid("117e202d-a859-4c89-873b-c2aa566788e3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IVisualCom {
        [PreserveSig] int GetIids(out uint count,out IntPtr iids);
        [PreserveSig] int GetRuntimeClassName(out IntPtr name);
        [PreserveSig] int GetTrustLevel(out int level);
        [PreserveSig] int _6(); [PreserveSig] int _7(); [PreserveSig] int _8(); [PreserveSig] int _9();
        [PreserveSig] int _10(); [PreserveSig] int _11(); [PreserveSig] int _12(); [PreserveSig] int _13();
        [PreserveSig] int _14();
        [PreserveSig] int put_Clip(IntPtr clip);
        [PreserveSig] int _16(); [PreserveSig] int _17(); [PreserveSig] int _18();
        [PreserveSig] int put_IsVisible([MarshalAs(UnmanagedType.I1)] bool value);
        [PreserveSig] int _20(); [PreserveSig] int _21(); [PreserveSig] int _22(); [PreserveSig] int _23();
        [PreserveSig] int _24(); [PreserveSig] int _25(); [PreserveSig] int _26(); [PreserveSig] int _27();
        [PreserveSig] int _28(); [PreserveSig] int _29(); [PreserveSig] int _30(); [PreserveSig] int _31();
        [PreserveSig] int _32(); [PreserveSig] int _33(); [PreserveSig] int _34();
        [PreserveSig] int get_Size(out Vec2 value);
        [PreserveSig] int put_Size(Vec2 value);
    }
    [ComImport,Guid("8770c822-1d50-4b8b-b013-7c9a0e46935f"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IRoundedRectCom {
        [PreserveSig] int GetIids(out uint count,out IntPtr iids);
        [PreserveSig] int GetRuntimeClassName(out IntPtr name);
        [PreserveSig] int GetTrustLevel(out int level);
        [PreserveSig] int get_CornerRadius(out Vec2 value);
        [PreserveSig] int put_CornerRadius(Vec2 value);
        [PreserveSig] int _8(); [PreserveSig] int _9();
        [PreserveSig] int get_Size(out Vec2 value);
        [PreserveSig] int put_Size(Vec2 value);
    }

    [ComImport,Guid("cb51c0ce-8fe6-4636-b202-861faa07d8f3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGraphicsEffect {
        [PreserveSig] int GetIids(out uint count,out IntPtr iids);
        [PreserveSig] int GetRuntimeClassName(out IntPtr name);
        [PreserveSig] int GetTrustLevel(out int level);
        [PreserveSig] int get_Name(out IntPtr name);
        [PreserveSig] int put_Name(IntPtr name);
    }
    [ComImport,Guid("2d8f9ddc-4339-4eb9-9216-f9deb75658a2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGraphicsEffectSource {
        [PreserveSig] int GetIids(out uint count,out IntPtr iids);
        [PreserveSig] int GetRuntimeClassName(out IntPtr name);
        [PreserveSig] int GetTrustLevel(out int level);
    }
    [ComImport,Guid("2fc57384-a068-44d7-a331-30982fcf7177"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGraphicsEffectD2D1Interop {
        [PreserveSig] int GetEffectId(out Guid id);
        [PreserveSig] int GetNamedPropertyMapping([MarshalAs(UnmanagedType.LPWStr)] string name,out uint index,out uint mapping);
        [PreserveSig] int GetPropertyCount(out uint count);
        [PreserveSig] int GetProperty(uint index,out IntPtr value);
        [PreserveSig] int GetSource(uint index,out IntPtr source);
        [PreserveSig] int GetSourceCount(out uint count);
    }

    sealed class BlurEffectDef : IGraphicsEffect,IGraphicsEffectSource,IGraphicsEffectD2D1Interop {
        static readonly Guid ClsidD2D1GaussianBlur=new Guid("1feb6d69-2fe6-4ac9-8c58-1d7f93e7a6a5");
        readonly IntPtr pvStatics,srcParam;
        readonly float sigma;
        internal BlurEffectDef(IntPtr pvStatics,IntPtr srcParam,float sigma){
            this.pvStatics=pvStatics;this.srcParam=srcParam;this.sigma=sigma;
        }
        public int GetIids(out uint c,out IntPtr iids){c=0;iids=IntPtr.Zero;return 0;}
        public int GetRuntimeClassName(out IntPtr n){n=HStr("WinGlass.GaussianBlurEffect");return 0;}
        public int GetTrustLevel(out int l){l=0;return 0;}
        public int get_Name(out IntPtr n){n=HStr("Blur");return 0;}
        public int put_Name(IntPtr n){return 0;}
        public int GetEffectId(out Guid id){id=ClsidD2D1GaussianBlur;return 0;}
        public int GetNamedPropertyMapping(string prop,out uint index,out uint mapping){
            if(prop=="BlurAmount"){index=0;mapping=1;return 0;}
            if(prop=="Optimization"){index=1;mapping=1;return 0;}
            if(prop=="BorderMode"){index=2;mapping=1;return 0;}
            index=0;mapping=0;return unchecked((int)0x80070057);
        }
        public int GetPropertyCount(out uint count){count=3;return 0;}
        public int GetProperty(uint index,out IntPtr value){
            if(index==0)return Vt<CreateSingleDel>(pvStatics,14)(pvStatics,sigma,out value);
            if(index==1)return Vt<CreateUInt32Del>(pvStatics,11)(pvStatics,1u,out value);
            if(index==2)return Vt<CreateUInt32Del>(pvStatics,11)(pvStatics,1u,out value);
            value=IntPtr.Zero;return unchecked((int)0x80070057);
        }
        public int GetSource(uint index,out IntPtr source){
            if(index==0){Marshal.AddRef(srcParam);source=srcParam;return 0;}
            source=IntPtr.Zero;return unchecked((int)0x80070057);
        }
        public int GetSourceCount(out uint count){count=1;return 0;}
    }

    static bool initialized,available;
    static IntPtr dqc,compositor,icomp,icomp3,icomp5,icomp6,idesk,pvStatics,hBackdrop,srcParam,srcAsGfx;
    static readonly Dictionary<int,IntPtr> factories=new Dictionary<int,IntPtr>();

    static IntPtr HStr(string s){
        IntPtr h;
        int hr=WindowsCreateString(s,s.Length,out h);
        if(hr<0)throw new Exception("WindowsCreateString "+hr.ToString("X8"));
        return h;
    }
    static void Check(int hr,string action){
        if(hr<0)throw new Exception(action+" "+hr.ToString("X8"));
    }
    static T Vt<T>(IntPtr obj,int slot) where T:class{
        return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),typeof(T));
    }
    static IntPtr QI(IntPtr obj,Guid iid){
        IntPtr p;
        Check(Marshal.QueryInterface(obj,ref iid,out p),"QI "+iid);
        return p;
    }
    static void Rel(ref IntPtr p){
        IntPtr q=p;p=IntPtr.Zero;
        if(q!=IntPtr.Zero)try{Marshal.Release(q);}catch{}
    }
    internal static void ReleaseCom<T>(ref T rcw) where T:class{
        T q=rcw;rcw=null;
        if(q!=null)try{Marshal.ReleaseComObject(q);}catch{}
    }
    internal static void CloseAndRelease(ref IntPtr p){
        IntPtr q=p;p=IntPtr.Zero;
        if(q==IntPtr.Zero)return;
        try{
            Guid iid=IidClosable;
            IntPtr closable;
            if(Marshal.QueryInterface(q,ref iid,out closable)==0&&closable!=IntPtr.Zero){
                try{Vt<Method0>(closable,6)(closable);}catch{}
                finally{try{Marshal.Release(closable);}catch{}}
            }
        }catch{}
        try{Marshal.Release(q);}catch{}
    }
    static bool TransparencyEnabled(){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){
                if(key==null)return true;
                object raw=key.GetValue("EnableTransparency");
                if(raw is int)return (int)raw!=0;
            }
        }catch{}
        return true;
    }
    internal static bool CanUse(){
        if(!TransparencyEnabled())return false;
        return TryInit();
    }
    static bool TryInit(){
        if(initialized)return available;
        initialized=true;
        IntPtr clsComp=IntPtr.Zero,clsPV=IntPtr.Zero,clsSrc=IntPtr.Zero,srcFactory=IntPtr.Zero;
        try{
            int ro=RoInitialize(0);
            if(ro<0&&ro!=unchecked((int)0x80010106))return false;
            int dq=CreateDispatcherQueueController(new DQOpts{size=12,threadType=2,aptType=2},out dqc);
            if(dq<0&&dq!=unchecked((int)0x800700B7))return false;
            clsComp=HStr("Windows.UI.Composition.Compositor");
            Check(RoActivateInstance(clsComp,out compositor),"Activate Compositor");
            icomp=QI(compositor,IidCompositor);
            icomp3=QI(compositor,IidCompositor3);
            icomp5=QI(compositor,IidCompositor5);
            icomp6=QI(compositor,IidCompositor6);
            idesk=QI(compositor,IidDesktopInterop);
            clsPV=HStr("Windows.Foundation.PropertyValue");
            Guid iidPV=IidPropertyValueStatics;
            Check(RoGetActivationFactory(clsPV,ref iidPV,out pvStatics),"PVStatics");
            clsSrc=HStr("Windows.UI.Composition.CompositionEffectSourceParameter");
            Guid iidSrc=IidEffectSourceParameterFactory;
            Check(RoGetActivationFactory(clsSrc,ref iidSrc,out srcFactory),"SrcFactory");
            hBackdrop=HStr("backdrop");
            Check(Vt<InPtrOutPtr>(srcFactory,6)(srcFactory,hBackdrop,out srcParam),"CreateSrcParam");
            srcAsGfx=QI(srcParam,IidGraphicsEffectSource);
            available=true;
            return true;
        }catch(Exception ex){
            Debug.WriteLine("HostBackdrop init failed: "+ex);
            available=false;
            return false;
        }finally{
            Rel(ref srcFactory);
            if(clsSrc!=IntPtr.Zero)WindowsDeleteString(clsSrc);
            if(clsPV!=IntPtr.Zero)WindowsDeleteString(clsPV);
            if(clsComp!=IntPtr.Zero)WindowsDeleteString(clsComp);
        }
    }
    static IntPtr GetFactory(int blurPercent){
        IntPtr cached;
        if(factories.TryGetValue(blurPercent,out cached))return cached;
        float sigma=Settings.HostBackdropExtraSigma(blurPercent);
        if(sigma<=0f)throw new ArgumentOutOfRangeException("blurPercent");
        IntPtr blurUnk=IntPtr.Zero,blurIface=IntPtr.Zero,factory=IntPtr.Zero;
        try{
            var def=new BlurEffectDef(pvStatics,srcAsGfx,sigma);
            blurUnk=Marshal.GetIUnknownForObject(def);
            blurIface=QI(blurUnk,IidGraphicsEffect);
            Check(Vt<InPtrOutPtr>(icomp,11)(icomp,blurIface,out factory),"CreateEffectFactory");
            int status;
            Check(Vt<GetInt>(factory,8)(factory,out status),"Effect LoadStatus");
            if(status!=LoadStatusSucceeded)throw new Exception("Effect LoadStatus "+status);
            factories[blurPercent]=factory;
            IntPtr result=factory;factory=IntPtr.Zero;
            return result;
        }finally{
            Rel(ref factory);
            Rel(ref blurIface);
            Rel(ref blurUnk);
        }
    }
    internal static void SetWindowFlag(IntPtr hwnd,bool enable){
        int val=enable?1:0;
        Check(DwmSetWindowAttribute(hwnd,DwmUseHostBackdropBrush,ref val,4),"DWMWA_USE_HOSTBACKDROPBRUSH");
    }
    internal static void TryClearWindowFlag(IntPtr hwnd){
        try{int val=0;DwmSetWindowAttribute(hwnd,DwmUseHostBackdropBrush,ref val,4);}catch{}
    }
    internal static void CreateTarget(IntPtr hwnd,out IntPtr target,out IntPtr targetBase){
        target=IntPtr.Zero;targetBase=IntPtr.Zero;
        Check(Vt<CreateTargetDel>(idesk,3)(idesk,hwnd,1,out target),"CreateDesktopWindowTarget");
        try{targetBase=QI(target,IidCompositionTarget);}
        catch{CloseAndRelease(ref target);throw;}
    }
    internal static void CreateSprite(out IntPtr sprite,out IntPtr visual,out IVisualCom visualCom){
        sprite=IntPtr.Zero;visual=IntPtr.Zero;visualCom=null;
        Check(Vt<OutPtr>(icomp,22)(icomp,out sprite),"CreateSpriteVisual");
        try{
            visual=QI(sprite,IidVisual);
            visualCom=(IVisualCom)Marshal.GetTypedObjectForIUnknown(sprite,typeof(IVisualCom));
        }catch{
            ReleaseCom(ref visualCom);
            Rel(ref visual);
            CloseAndRelease(ref sprite);
            throw;
        }
    }
    internal static void CreateRoundedClip(out IntPtr rounded,out IRoundedRectCom roundedCom,out IntPtr geomClip,IntPtr visual){
        rounded=IntPtr.Zero;roundedCom=null;geomClip=IntPtr.Zero;
        IntPtr geom=IntPtr.Zero,clip=IntPtr.Zero;
        try{
            Check(Vt<OutPtr>(icomp5,20)(icomp5,out rounded),"CreateRoundedRectangleGeometry");
            roundedCom=(IRoundedRectCom)Marshal.GetTypedObjectForIUnknown(rounded,typeof(IRoundedRectCom));
            geom=QI(rounded,IidCompositionGeometry);
            Check(Vt<InPtrOutPtr>(icomp6,7)(icomp6,geom,out geomClip),"CreateGeometricClip");
            clip=QI(geomClip,IidCompositionClip);
            Check(Vt<InPtr>(visual,15)(visual,clip),"put_Clip");
        }catch{
            CloseAndRelease(ref geomClip);
            ReleaseCom(ref roundedCom);
            CloseAndRelease(ref rounded);
            throw;
        }finally{
            Rel(ref clip);
            Rel(ref geom);
        }
    }
    internal static void CreateBackdrop(out IntPtr hbb,out IntPtr hbbBrush){
        hbb=IntPtr.Zero;hbbBrush=IntPtr.Zero;
        Check(Vt<OutPtr>(icomp3,6)(icomp3,out hbb),"CreateHostBackdropBrush");
        try{hbbBrush=QI(hbb,IidCompositionBrush);}
        catch{CloseAndRelease(ref hbb);throw;}
    }
    internal static void CreateBlurBrush(int blurPercent,IntPtr hbbBrush,out IntPtr effectBrush,out IntPtr effectAsBrush){
        effectBrush=IntPtr.Zero;effectAsBrush=IntPtr.Zero;
        IntPtr factory=GetFactory(blurPercent);
        Check(Vt<OutPtr>(factory,6)(factory,out effectBrush),"CreateBrush");
        try{
            Check(Vt<SetSrcParam>(effectBrush,7)(effectBrush,hBackdrop,hbbBrush),"SetSourceParameter");
            effectAsBrush=QI(effectBrush,IidCompositionBrush);
        }catch{
            CloseAndRelease(ref effectBrush);
            throw;
        }
    }
    internal static void SetVisualSize(IVisualCom visual,float w,float h){
        Check(visual.put_Size(new Vec2{x=w,y=h}),"put_Size");
    }
    internal static void ClearVisualClip(IVisualCom visual){
        Check(visual.put_Clip(IntPtr.Zero),"clear_Clip");
    }
    internal static void SetVisualVisible(IVisualCom visual,bool visible){
        Check(visual.put_IsVisible(visible),"put_IsVisible");
    }
    internal static void SetSpriteBrush(IntPtr sprite,IntPtr brush){
        Check(Vt<InPtr>(sprite,7)(sprite,brush),"put_Brush");
    }
    internal static void SetRoundedRect(IRoundedRectCom rounded,float w,float h,float r){
        Check(rounded.put_Size(new Vec2{x=w,y=h}),"RRSize");
        Check(rounded.put_CornerRadius(new Vec2{x=r,y=r}),"RRCorner");
    }
    internal static void SetRoot(IntPtr targetBase,IntPtr visual){
        Check(Vt<InPtr>(targetBase,7)(targetBase,visual),"put_Root");
    }
    internal static void RequestCommit(){
        IntPtr asyncOp;
        if(Vt<OutPtr>(icomp5,25)(icomp5,out asyncOp)>=0&&asyncOp!=IntPtr.Zero)
            Rel(ref asyncOp);
    }
}

sealed class Settings {
    internal const int MinBlurPercent=30,MaxBlurPercent=100;
    internal const float SystemBlurSigma=30f,MaxExtraBlurSigma=250f;
    public bool Blur=true;
    public int BlurPercent=30, Alpha=25, Tolerance=4, Feather=93, Shade=18, Mode=0;
    public bool Protect;
    const string ValueName="AppearanceV2",LegacyValueName="AppearanceV1";

    internal static float HostBackdropExtraSigma(int percent){
        if(percent<=MinBlurPercent)return 0f;
        if(percent>=MaxBlurPercent)return MaxExtraBlurSigma;
        double maxTotal=Math.Sqrt(SystemBlurSigma*SystemBlurSigma+MaxExtraBlurSigma*MaxExtraBlurSigma);
        double t=(percent-MinBlurPercent)/(double)(MaxBlurPercent-MinBlurPercent);
        double target=SystemBlurSigma*Math.Pow(maxTotal/SystemBlurSigma,t);
        double extra=Math.Sqrt(Math.Max(0.0,target*target-SystemBlurSigma*SystemBlurSigma));
        return (float)Math.Min(MaxExtraBlurSigma,extra);
    }
    internal static float DCompSigma(bool blur,int percent){
        if(!blur)return 0f;
        if(percent<=MinBlurPercent)return SystemBlurSigma;
        if(percent>=MaxBlurPercent)return MaxExtraBlurSigma;
        double t=(percent-MinBlurPercent)/(double)(MaxBlurPercent-MinBlurPercent);
        return (float)Math.Min(MaxExtraBlurSigma,SystemBlurSigma*Math.Pow(MaxExtraBlurSigma/SystemBlurSigma,t));
    }

    internal static Settings Load(string path){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(path)){
                if(key==null)return new Settings();
                object v2Raw=key.GetValue(ValueName);
                if(v2Raw!=null){
                    var b=v2Raw as byte[];
                    if(b!=null&&b.Length==8&&b[0]<=1&&b[1]>=MinBlurPercent&&b[1]<=MaxBlurPercent&&
                       b[2]<=100&&b[3]<=32&&b[4]<=100&&b[5]<=65&&b[6]<=3&&b[7]<=1)
                        return new Settings{Blur=b[0]==1,BlurPercent=b[1],Alpha=b[2],Tolerance=b[3],
                            Feather=b[4],Shade=b[5],Mode=b[6],Protect=b[7]==1};
                    return new Settings();
                }
                var legacy=key.GetValue(LegacyValueName) as byte[];
                if(legacy!=null&&legacy.Length==7&&legacy[0]<=48&&legacy[1]<=100&&legacy[2]<=32&&
                   legacy[3]<=100&&legacy[4]<=65&&legacy[5]<=3&&legacy[6]<=1){
                    int oldRadius=legacy[0];
                    int migrated=oldRadius<=10?MinBlurPercent:
                        Math.Max(MinBlurPercent,Math.Min(MaxBlurPercent,MinBlurPercent+(oldRadius-10)*20/38));
                    return new Settings{Blur=oldRadius>0,BlurPercent=migrated,Alpha=legacy[1],
                        Tolerance=legacy[2],Feather=legacy[3],Shade=legacy[4],Mode=legacy[5],Protect=legacy[6]==1};
                }
            }
        }catch(Exception ex){Debug.WriteLine(ex);}
        return new Settings();
    }

    internal bool Save(string path){
        try{
            // Keep all eight bounded values together in one per-user update.
            byte[] data={(byte)(Blur?1:0),(byte)BlurPercent,(byte)Alpha,(byte)Tolerance,(byte)Feather,
                         (byte)Shade,(byte)Mode,(byte)(Protect?1:0)};
            using(var key=Registry.CurrentUser.CreateSubKey(path))
                key.SetValue(ValueName,data,RegistryValueKind.Binary);
            return true;
        }catch(Exception ex){Debug.WriteLine(ex);return false;}
    }
}

// Apply before the first HWND is created. WinForms otherwise requests
// WS_EX_APPWINDOW even if the overlay also specifies WS_EX_TOOLWINDOW.
class TrayForm : Form {
    const int AppWindow=0x00040000,ToolWindow=0x00000080;
    internal TrayForm(){ShowInTaskbar=false;}
    protected override CreateParams CreateParams {
        get{
            var p=base.CreateParams;
            p.ExStyle=(p.ExStyle&~AppWindow)|ToolWindow;
            return p;
        }
    }
}

// One observation per visible lifetime, shared by discovery and every backdrop.
// This runs on the UI thread. Moving, activating or resizing does not restart it.
sealed class WindowGate {
    internal const int DelayMs=100;
    struct Entry { public uint pid,thread; public long since; }
    readonly Dictionary<IntPtr,Entry> seen=new Dictionary<IntPtr,Entry>();
    readonly Stopwatch clock=Stopwatch.StartNew();
    long next=long.MaxValue;
    internal bool Ready(IntPtr h,uint pid,uint thread){
        return Observe(h,pid,thread,clock.ElapsedMilliseconds);
    }
    internal bool Observe(IntPtr h,uint pid,uint thread,long now){
        if(thread==0||pid==0)return false;
        Entry e;
        if(!seen.TryGetValue(h,out e)||e.pid!=pid||e.thread!=thread){
            e=new Entry{pid=pid,thread=thread,since=now};
            seen[h]=e;
        }
        if(now-e.since>=DelayMs)return true;
        next=Math.Min(next,e.since+DelayMs);
        return false;
    }
    internal bool ScanDue{get{return clock.ElapsedMilliseconds>=next;}}
    internal void Forget(IntPtr h){seen.Remove(h);}
    internal void BeginScan(){next=long.MaxValue;}
    internal void Prune(HashSet<IntPtr> visible){
        foreach(var h in new List<IntPtr>(seen.Keys))if(!visible.Contains(h))Forget(h);
    }
}

class Glass : TrayForm {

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
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08200020;return p;}}
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void OnPaintBackground(PaintEventArgs e){}
    readonly Settings cfg;
    readonly WindowGate gate;
    public Glass(Settings settings,WindowGate gate=null){cfg=settings;this.gate=gate;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;}

    // Win11 compositor interop (x64 / ARM64). Select the fill once, then DWM does the per-frame work.
    // The live stack has two parts: the blurred lower windows, then an aligned copy
    // of the selected window weighted by per-pixel contrast. Where the copy
    // is opaque, blending the actual window over it reproduces the same foreground.
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice3(IntPtr rendering, ref Guid iid,out IntPtr device);
    [DllImport("dwmapi.dll",EntryPoint="#147")] static extern int MakeWindow(IntPtr dest,IntPtr src,int flags,ref Thumb props,IntPtr device,out IntPtr visual,out IntPtr thumbnail);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr h);
    [DllImport("user32")] static extern IntPtr GetTopWindow(IntPtr h);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int size);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string cls,string name);
    [StructLayout(LayoutKind.Sequential,Pack=1)] struct Thumb{public int flags;public Rect dest,src;public byte alpha;public int visible,client;}
    static string ClassOf(IntPtr w){var sb=new System.Text.StringBuilder(256);GetClassName(w,sb,256);return sb.ToString();}
    static void Check(int hr,string action){if(hr<0)throw new Exception(action+" "+hr.ToString("X8"));}
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Method(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WithPtr(IntPtr self,IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WithFloat(IntPtr self,float v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WithInt(IntPtr self,int v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Create(IntPtr self,out IntPtr ptr);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int NewTarget(IntPtr self,IntPtr hwnd,int top,out IntPtr ptr);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Add(IntPtr self,IntPtr child,int above,IntPtr reference);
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
    IntPtr device,d3,output,root,blur,alternate,viewport,clip;
    bool useHostBackdrop,hbVisible;
    IntPtr hbTarget,hbTargetBase,hbSprite,hbVisual,hbRounded,hbGeomClip,hbBackdrop,hbBackdropBrush,hbEffectBrush,hbEffectAsBrush;
    HostBackdrop.IVisualCom hbVisualCom;
    HostBackdrop.IRoundedRectCom hbRoundedCom;
    int hbBrushPercent=-1;
    [DllImport("user32")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32")] static extern int GetWindowRgn(IntPtr h,IntPtr region);
    [DllImport("user32")] static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
    [DllImport("gdi32")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32")] static extern int OffsetRgn(IntPtr region,int x,int y);
    [DllImport("gdi32")] static extern bool EqualRgn(IntPtr a,IntPtr b);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
    int corner=-1;
    bool customRegion;
    long nextShape;
    Point previousPointer;
    float baseSigma;
    bool refreshPhase;
    internal bool PointerMoving{get;private set;}
    internal static int Corner(int pref,int style,bool square,uint dpi){
        if(square||pref==1||(pref==0&&(style&0x00C40000)==0))return 0;
        return (int)Math.Round((pref==3?4:8)*(dpi==0?96:dpi)/96.0);
    }
    bool SyncRegion(Rectangle b){
        // Explicit app regions use window coordinates, including invisible resize margins.
        IntPtr region=CreateRectRgn(0,0,0,0);
        if(region==Z)return customRegion;
        try{
            Rect wr;
            if(GetWindowRgn(target,region)>1&&GetWindowRect(target,out wr)){
                OffsetRgn(region,wr.l-b.Left,wr.t-b.Top);
                if(customRegion){
                    IntPtr current=CreateRectRgn(0,0,0,0);
                    try{if(current!=Z&&GetWindowRgn(Handle,current)>1&&EqualRgn(current,region))return true;}
                    finally{if(current!=Z)DeleteObject(current);}
                }
                if(SetWindowRgn(Handle,region,true)!=0){region=Z;customRegion=true;}
            }else if(customRegion&&SetWindowRgn(Handle,Z,true)!=0)customRegion=false;
            return customRegion;
        }finally{if(region!=Z)DeleteObject(region);}
    }
    bool SyncShape(Rectangle b){
        int pref;
        if(Attr(target,33,out pref,4)!=0)pref=1;
        var work=Screen.FromRectangle(b).WorkingArea;
        bool snapped=(Math.Abs(work.Top-b.Top)<=1&&Math.Abs(work.Bottom-b.Bottom)<=1)||
                     (Math.Abs(work.Left-b.Left)<=1&&Math.Abs(work.Right-b.Right)<=1);
        bool custom=SyncRegion(b);
        int radius=Corner(pref,Style(target,-16),custom||IsZoomed(target)||snapped,GetDpiForWindow(target));
        if(radius==corner&&b.Size==last.Size)return false;
        if(useHostBackdrop){
            HostBackdrop.SetRoundedRect(hbRoundedCom,b.Width,b.Height,radius);
            corner=radius;
            return true;
        }
        // IDCompositionRectangleClip is in local coordinates, outside the blur.
        Check(Call<WithFloat>(clip,4)(clip,0),"Clip left");
        Check(Call<WithFloat>(clip,6)(clip,0),"Clip top");
        Check(Call<WithFloat>(clip,8)(clip,b.Width),"Clip right");
        Check(Call<WithFloat>(clip,10)(clip,b.Height),"Clip bottom");
        for(int slot=12;slot<=26;slot+=2)
            Check(Call<WithFloat>(clip,slot)(clip,radius),"Corner radius");
        corner=radius;
        return true;
    }
    long nextRefresh;
    bool RefreshBackdrop(Rectangle b,bool sceneChanged){
        Point point;
#if WIN_GLASS_TEST
        if(TestPointer.HasValue)point=TestPointer.Value;
        else
#endif
        if(!GetCursorPos(out point))point=previousPointer;
        bool wasMoving=PointerMoving;
        PointerMoving=point!=previousPointer&&b.Contains(point);
        previousPointer=point;
        // Live DWM visuals update independently. A cursor or sprite crossing a
        // stationary window must not rebuild the Gaussian kernel every frame.
        if(!cfg.Protect)return false;
        long now=clock.ElapsedMilliseconds;
        if(!PointerMoving&&!wasMoving&&(sceneChanged||now<nextRefresh))return false;
        nextRefresh=now+24;
        refreshPhase=!refreshPhase;
        Check(Call<WithPtr>(root,10)(root,refreshPhase?alternate:blur),"Refresh protected Gaussian");
        return true;
    }
    Rectangle last;
    bool lastBlur;
    int lastBlurPercent=-1;
    // Detach visuals in the same transaction that installs their replacements.
    // Unregistering a live thumbnail first can expose the desktop for a frame.
    readonly List<Surface> retired=new List<Surface>();
    void ReleaseRetired(){
        foreach(var layer in retired)layer.Free();
        retired.Clear();
    }
    void Commit(){
        Check(Call<Method>(device,3)(device),"Commit");
        // Commit queues the replacement asynchronously. Only fence actual
        // thumbnail retirements, never cursor updates or position-only moves.
        if(retired.Count!=0)Check(Call<Method>(device,4)(device),"WaitForCommitCompletion");
        ReleaseRetired();
    }
    void ShutdownHostBackdrop(){
        if(hbTargetBase!=Z){try{HostBackdrop.SetRoot(hbTargetBase,Z);}catch{}}
        if(hbSprite!=Z){try{HostBackdrop.SetSpriteBrush(hbSprite,Z);}catch{}}
        if(hbVisualCom!=null){try{HostBackdrop.ClearVisualClip(hbVisualCom);}catch{}}
        Drop(ref hbTargetBase);
        Drop(ref hbVisual);
        HostBackdrop.ReleaseCom(ref hbVisualCom);
        HostBackdrop.ReleaseCom(ref hbRoundedCom);
        Drop(ref hbBackdropBrush);
        Drop(ref hbEffectAsBrush);
        HostBackdrop.CloseAndRelease(ref hbTarget);
        HostBackdrop.CloseAndRelease(ref hbSprite);
        HostBackdrop.CloseAndRelease(ref hbGeomClip);
        HostBackdrop.CloseAndRelease(ref hbRounded);
        HostBackdrop.CloseAndRelease(ref hbEffectBrush);
        HostBackdrop.CloseAndRelease(ref hbBackdrop);
        if(useHostBackdrop&&IsHandleCreated)HostBackdrop.TryClearWindowFlag(Handle);
        useHostBackdrop=false;hbVisible=false;hbBrushPercent=-1;corner=-1;lastBlur=false;lastBlurPercent=-1;
    }
    void ShutdownDComp(){
        ReleaseRetired();
        foreach(var layer in layers)layer.Free();
        layers.Clear();hasWE=false;
        FreeForeground();Drop(ref viewport);Drop(ref clip);Drop(ref root);Drop(ref blur);Drop(ref alternate);
        if(output!=Z){
            Drop(ref output);
            if(device!=Z)try{Call<Method>(device,3)(device);}catch{}
        }
        refreshPhase=false;PointerMoving=false;corner=-1;nextShape=0;nextRefresh=0;
        Drop(ref d3);Drop(ref device);
        lastBlur=false;lastBlurPercent=-1;calibrated=false;depth=0;
    }
    void Shutdown(){
        Unwatch();
        ShutdownHostBackdrop();
        ShutdownDComp();
        last=Rectangle.Empty;
    }
    void UpdateHostBackdropBrush(int blurPercent,bool visible){
        if(!visible){
            if(hbVisible){HostBackdrop.SetVisualVisible(hbVisualCom,false);hbVisible=false;}
            return;
        }
        int pct=Math.Max(Settings.MinBlurPercent,Math.Min(Settings.MaxBlurPercent,blurPercent));
        if(pct<=Settings.MinBlurPercent){
            if(hbBrushPercent!=Settings.MinBlurPercent||hbBackdrop==Z||hbEffectBrush!=Z){
                IntPtr nextBackdrop=Z,nextBackdropBrush=Z;
                try{
                    HostBackdrop.CreateBackdrop(out nextBackdrop,out nextBackdropBrush);
                    HostBackdrop.SetSpriteBrush(hbSprite,nextBackdropBrush);
                }catch{
                    Drop(ref nextBackdropBrush);
                    HostBackdrop.CloseAndRelease(ref nextBackdrop);
                    throw;
                }
                Drop(ref hbEffectAsBrush);
                HostBackdrop.CloseAndRelease(ref hbEffectBrush);
                Drop(ref hbBackdropBrush);
                HostBackdrop.CloseAndRelease(ref hbBackdrop);
                hbBackdrop=nextBackdrop;
                hbBackdropBrush=nextBackdropBrush;
                hbEffectBrush=Z;
                hbEffectAsBrush=Z;
                hbBrushPercent=Settings.MinBlurPercent;
            }
        }else if(hbBrushPercent!=pct||hbEffectBrush==Z){
            IntPtr nextBackdrop=Z,nextBackdropBrush=Z,nextEffect=Z,nextAsBrush=Z;
            try{
                HostBackdrop.CreateBackdrop(out nextBackdrop,out nextBackdropBrush);
                HostBackdrop.CreateBlurBrush(pct,nextBackdropBrush,out nextEffect,out nextAsBrush);
                HostBackdrop.SetSpriteBrush(hbSprite,nextAsBrush);
            }catch{
                Drop(ref nextAsBrush);
                HostBackdrop.CloseAndRelease(ref nextEffect);
                Drop(ref nextBackdropBrush);
                HostBackdrop.CloseAndRelease(ref nextBackdrop);
                throw;
            }
            Drop(ref hbEffectAsBrush);
            HostBackdrop.CloseAndRelease(ref hbEffectBrush);
            Drop(ref hbBackdropBrush);
            HostBackdrop.CloseAndRelease(ref hbBackdrop);
            hbBackdrop=nextBackdrop;
            hbBackdropBrush=nextBackdropBrush;
            hbEffectBrush=nextEffect;
            hbEffectAsBrush=nextAsBrush;
            hbBrushPercent=pct;
        }
        if(!hbVisible){HostBackdrop.SetVisualVisible(hbVisualCom,true);hbVisible=true;}
    }
    void BeginHostBackdrop(Rectangle b){
        HostBackdrop.SetWindowFlag(Handle,true);
        HostBackdrop.CreateTarget(Handle,out hbTarget,out hbTargetBase);
        HostBackdrop.CreateSprite(out hbSprite,out hbVisual,out hbVisualCom);
        HostBackdrop.CreateRoundedClip(out hbRounded,out hbRoundedCom,out hbGeomClip,hbVisual);
        HostBackdrop.SetVisualSize(hbVisualCom,b.Width,b.Height);
        HostBackdrop.SetRoundedRect(hbRoundedCom,b.Width,b.Height,0);
        bool blurOn=cfg.Blur;
        int blurPct=cfg.BlurPercent;
        bool wantVisible=blurOn&&cfg.Alpha>0;
        hbVisible=true;
        UpdateHostBackdropBrush(blurPct,wantVisible);
        HostBackdrop.SetRoot(hbTargetBase,hbVisual);
        useHostBackdrop=true;
        corner=-1;
        lastBlur=blurOn;
        lastBlurPercent=blurPct;
    }
    void BeginScene(Rectangle b){
        if(!cfg.Protect&&HostBackdrop.CanUse()){
            try{BeginHostBackdrop(b);return;}
            catch(Exception ex){
                Debug.WriteLine("HostBackdrop attach failed, falling back to DComp: "+ex);
                ShutdownHostBackdrop();
            }
        }
        BeginDComp();
    }
    void BeginDComp(){
        Guid desktop=new Guid("5f4633fe-1e08-4cb8-8c75-ce24333f5602"),effects=new Guid("0987cb06-f916-48bf-8d35-ce7641781bd9");
        Check(DCompositionCreateDevice3(Z,ref desktop,out device),"DComp");
        Check(Marshal.QueryInterface(device,ref effects,out d3),"Device3");
        Check(Call<NewTarget>(device,24)(device,Handle,1,out output),"Target");
        Check(Call<Create>(device,6)(device,out root),"Visual");
        Check(Call<Create>(d3,24)(d3,out blur),"Gaussian");
        Check(Call<WithInt>(blur,6)(blur,1),"Border");
        Check(Call<Create>(d3,24)(d3,out alternate),"Gaussian refresh");
        Check(Call<WithInt>(alternate,6)(alternate,1),"Border");
        Check(Call<WithPtr>(root,10)(root,blur),"Effect");
        Check(Call<Create>(device,6)(device,out viewport),"Window viewport");
        Check(Call<Create>(device,22)(device,out clip),"Window clip");
        Check(Call<WithPtr>(viewport,13)(viewport,clip),"Window corners");
        Check(Call<WithPtr>(output,3)(output,viewport),"Root");
        if(cfg.Protect)BuildForeground();
        else AttachBackdrop();
    }
    // IDCompositionVisual2::SetOpacityMode(LAYER) groups the entire clipped
    // backdrop before blending. A non-unit group opacity keeps this stage
    // distinct while changing any 8-bit channel by at most 0.255 before rounding.
    void AttachBackdrop(){
        Check(Call<Add>(viewport,16)(viewport,root,1,Z),"Backdrop only");
        IntPtr group=Z;
        try{
            Check(Call<Create>(device,21)(device,out group),"Backdrop effect group");
            Check(Call<WithFloat>(group,4)(group,.999f),"Backdrop group opacity");
            Check(Call<WithInt>(viewport,20)(viewport,0),"Layer opacity mode");
            Check(Call<WithPtr>(viewport,10)(viewport,group),"Group backdrop");
        }finally{Drop(ref group);}
    }

    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Attr(IntPtr h,int attr,out int value,int size);
    [DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint value);
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr mod,EventProc cb,uint pid,uint thread,uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void EventProc(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time);
    // All glass workers and this out-of-context hook share the UI thread.
    // Listen once, including our own panel and lower glass windows. Only queue
    // a worker if the moving HWND is actually part of its scene.
    static readonly List<Glass> watchers=new List<Glass>();
    static readonly EventProc geometryEvent=GeometryChanged;
    static IntPtr geometryHook;
    bool queued,syncing,lowerChanged;
    internal bool FrameDriven,PositionPending;
    const int Reposition=0x8031;
    const int MotionTailMs=180;
    long movingUntil;
    internal bool Tracking{get{return clock.ElapsedMilliseconds<movingUntil;}}
    static void GeometryChanged(IntPtr hook,uint ev,IntPtr win,int obj,int child,uint thread,uint time){
        if(win==Z||obj!=0||child!=0)return;
        for(int n=0;n<watchers.Count;n++){
            var g=watchers[n];
            if(g.stopping||!g.IsHandleCreated)continue;
            if(win!=g.target){
                if(!g.layerHandles.Contains(win))continue;
                g.lowerChanged=true;
            }
            if(g.FrameDriven)g.PositionPending=true;
            else if(!g.queued)g.queued=PostMessage(g.Handle,Reposition,Z,Z);
        }
    }
    void Watch(){
        watchers.Add(this);
        if(geometryHook==Z)geometryHook=SetWinEventHook(0x800b,0x800b,Z,geometryEvent,0,0,0);
    }
    void Unwatch(){
        watchers.Remove(this);
        if(watchers.Count==0&&geometryHook!=Z){
            UnhookWinEvent(geometryHook);geometryHook=Z;
        }
        movingUntil=0;lowerChanged=false;layerHandles.Clear();
    }
    static bool Cloaked(IntPtr w){int v;return Attr(w,14,out v,4)==0&&v!=0;}
    static bool ProtectedWindow(IntPtr w){uint value;return GetWindowDisplayAffinity(w,out value)&&value!=0;}
    sealed class Surface{
        public IntPtr hwnd,visual,token;
        public Rectangle bounds;
        public byte opacity;
        public bool wallpaper;
        public Glass glass;
        public uint pid;
        public void Free(){Unreg(ref token);Drop(ref visual);}
    }
    readonly HashSet<IntPtr> layerHandles=new HashSet<IntPtr>();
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
    // Only pair an overlay with its own immediately preceding target. During a
    // Z-order reversal an old dependency can survive until the next rescan.
    bool DependsOn(Glass other,HashSet<Glass> seen){
        if(this==other)return true;
        if(!seen.Add(this))return false;
        foreach(var layer in layers)
            if(layer.glass!=null&&layer.glass.DependsOn(other,seen))return true;
        return false;
    }
    // Input UI belongs to Windows. Never mirror a transient helper as content
    // or keep pushing the glass past it while the pointer/caret moves.
    internal static bool IsHelperClass(string cls,int ex){
        switch(cls){
            case "IME":case "MSCTFIME UI":case "CiceroUIWndFrame":
            case "CandidateWindow":case "CompositionWindow":case "Microsoft.IME.UIManager.CandidateWindow":
            case "DragImage":case "SysDragImage":case "OleDragWindowClass":
            case "ThumbnailDeviceHelperWnd":case "NarratorHelperWindow":case "EdgeUiInputTopWndClass":
            case "Tao Thread Event Target":case "SysShadow":case "tooltips_class32":case "#32768":
                return true;
        }
        // Click-through layered sprites may be activatable (e.g. a floating
        // Chromium tool), even when they are never usable as a background.
        return (ex&0x08000000)!=0&&(ex&(0x80|0x20))!=0 || (ex&0x80020)==0x80020;
    }
    static bool InputHelper(IntPtr h,string cls){
        if(IsHelperClass(cls,Style(h,-20)))return true;
        // Other CoreWindows (including Settings) must still appear behind glass.
        if(cls!="Windows.UI.Core.CoreWindow"&&cls!="Windows.UI.Composition.DesktopWindowContentBridge")return false;
        uint id;GetWindowThreadProcessId(h,out id);
        try{
            using(var process=Process.GetProcessById((int)id)){
                var name=process.ProcessName;
                return name=="TextInputHost"||name=="ChsIME"||name=="InputApp";
            }
        }catch(ArgumentException){return true;}
        catch(InvalidOperationException){return true;}
        catch(System.ComponentModel.Win32Exception){return false;}
    }
    bool InPlace(){
        IntPtr w=GetWindow(target,2);
        for(int i=0;i<64&&w!=Z;i++,w=GetWindow(w,2)){
            if(w==Handle)return true;
            if(!IsWindowVisible(w)||IsIconic(w))continue;
            uint pid;GetWindowThreadProcessId(w,out pid);
            if(pid==selfPid||!InputHelper(w,ClassOf(w)))return false;
        }
        return false;
    }
    Surface NewSurface(IntPtr w,uint pid,Glass glass,Rectangle rect,byte opacity,bool wallpaper,bool shell){
        var box=new Rect{r=rect.Width,b=rect.Height};
        var p=new Thumb{flags=31|0x4000000,dest=box,src=box,alpha=opacity,visible=1};
        IntPtr visual,token;
        if(MakeWindow(Handle,w,wallpaper||shell?2:0,ref p,device,out visual,out token)<0||visual==Z)return null;
        return new Surface{hwnd=w,glass=glass,visual=visual,token=token,opacity=opacity,pid=pid,wallpaper=wallpaper};
    }
    bool SyncLayers(){
        // Traverse from the selected window down, stopping at the live desktop.
        // DWM updates each visual on its own. The scan only manages geometry and Z-order.
        var next=new List<Surface>();
        bool changed=false,moved=false,foundWE=false;
        IntPtr w=GetWindow(target,2);
        int limit=2048;
        while(w!=Z && --limit>0){
            IntPtr below=GetWindow(w,2);
            Rect wr;
            uint id;uint thread=GetWindowThreadProcessId(w,out id);
            TrayForm local=id==selfPid?Control.FromHandle(w) as TrayForm:null;
            Glass glass=local as Glass;
            // Ordinary mode composites the original windows (with their live
            // alpha) in Z order and blurs the resulting stack once. Sampling
            // another WinGlass HWND would introduce a second live render tree.
            // Protected mode still needs the lower foreground correction mask.
            bool includeLocal=local!=null&&!(local is HostForm)&&
                (glass==null||cfg.Protect)&&
                (glass==null||(glass!=this&&!glass.Stopping&&glass.Same()&&
                    glass.InPlace()&&next.Exists(x=>x.hwnd==glass.target)&&
                    !glass.DependsOn(this,new HashSet<Glass>())));
            if(w!=Handle && w!=target && (id!=selfPid||includeLocal) && IsWindowVisible(w)&&!IsIconic(w)&&
               GetWindowRect(w,out wr)&&wr.r>wr.l&&wr.b>wr.t&&!Cloaked(w)&&!ProtectedWindow(w)){
                string cls=ClassOf(w);
                bool worker=cls=="WorkerW",shell=cls=="Progman";
                bool wallpaper=(worker||shell)&&HasWallpaperEngine(w);
                bool icons=worker&&!wallpaper&&FindWindowEx(w,Z,"SHELLDLL_DefView",null)!=Z;
                if(!icons&&(includeLocal||worker||shell||
                    (!InputHelper(w,cls)&&(gate==null||gate.Ready(w,id,thread))))){
                    Rectangle rect=Rectangle.FromLTRB(wr.l,wr.t,wr.r,wr.b);
                    byte opacity=255;int key,flags;byte a;
                    // Original alpha is only for restoring the target on detach.
                    if((Style(w,-20)&Layer)!=0 && GetLayeredWindowAttributes(w,out key,out a,out flags)&&(flags&2)!=0)opacity=a;
                    Surface surface=null;
                    foreach(var entry in layers)if(entry.hwnd==w&&entry.glass==glass&&entry.pid==id&&entry.bounds.Size==rect.Size&&entry.opacity==opacity&&entry.wallpaper==wallpaper){surface=entry;break;}
                    if(surface==null && opacity>0){
                        surface=NewSurface(w,id,glass,rect,opacity,wallpaper,shell);
                        if(surface!=null){layers.Add(surface);changed=true;}
                    }
                    if(surface!=null && !next.Contains(surface)){
                        if(surface.bounds!=rect){Place(surface.visual,rect.X,rect.Y);surface.bounds=rect;moved=true;}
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
            depth=0;foreach(var layer in next)if(layer.glass!=null)depth++;
            Check(Call<Method>(root,18)(root),"RemoveAll");
            foreach(var old in layers)if(!next.Contains(old))retired.Add(old);
            layers.Clear();layers.AddRange(next);
            layerHandles.Clear();
            foreach(var layer in next)layerHandles.Add(layer.hwnd);
            // An explicit reference avoids ambiguous ordering when inserting at the root.
            IntPtr prev=Z;
            for(int i=layers.Count-1;i>=0;i--){
                IntPtr v=layers[i].visual;
                Check(Call<Add>(root,16)(root,v,1,prev),"Stack");
                prev=v;
            }
            hasWE=foundWE;
        }
        return changed||moved;
    }
    // Position-only changes do not require a desktop scan or new thumbnails.
    // A size change requires a new DWM source rectangle in the same update.
    bool SyncGeometry(){
        bool moved=false;
        for(int i=0;i<layers.Count;i++){
            var layer=layers[i];Rect r;uint pid;
            if(!GetWindowRect(layer.hwnd,out r)||r.r<=r.l||r.b<=r.t){nextScan=0;break;}
            var bounds=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
            if(layer.bounds==bounds)continue;
            if(GetWindowThreadProcessId(layer.hwnd,out pid)==0||pid!=layer.pid||
               IsIconic(layer.hwnd)||!IsWindowVisible(layer.hwnd)||Cloaked(layer.hwnd)||ProtectedWindow(layer.hwnd)){
                nextScan=0;break;
            }
            if(bounds.Size!=layer.bounds.Size){
                // Replace only this visual at its existing Z position. Preserve
                // the other live surfaces and clip in the same composition.
                if(layer.wallpaper||ClassOf(layer.hwnd)=="Progman"){nextScan=0;break;}
                var replacement=NewSurface(layer.hwnd,pid,layer.glass,bounds,layer.opacity,false,false);
                if(replacement==null){nextScan=0;break;}
                try{
                    Check(Call<Add>(root,16)(root,replacement.visual,1,layer.visual),"Insert resized layer");
                    Check(Call<WithPtr>(root,17)(root,layer.visual),"Remove previous layer");
                }catch{replacement.Free();throw;}
                retired.Add(layer);
                layers[i]=layer=replacement;
            }
            Place(layer.visual,r.l,r.t);
            layer.bounds=bounds;
            moved=true;
        }
        return moved;
    }
    bool Follow(){bool hardGone;return Follow(out hardGone);}
    bool Follow(out bool hardGone){
        hardGone=false;
        if(stopping){hardGone=true;return false;}
        if(syncing)return true;
        syncing=true;
        try{
            Rect r;
            if(!Same()||!IsWindowVisible(target)||IsIconic(target)||Cloaked(target)||ProtectedWindow(target)){
                hardGone=true;return false;
            }
            if(DwmGetWindowAttribute(target,9,out r,16)!=0||r.r<=r.l||r.b<=r.t)return false;
            var b=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
            bool order=!InPlace();
            bool shown=IsWindowVisible(Handle);
            bool move=last!=b||order||!shown;
            int options=0x210 | (shown?0:0x40) | (order?0:4) | (last.Size==b.Size?1:0);
            // Establish destination HWND geometry and Z-order before registering
            // its DWM surfaces on first attach (the known working Flow path).
            if(!shown&&move&&!SetWindowPos(Handle,target,b.X,b.Y,b.Width,b.Height,options))return false;
            if(!useHostBackdrop&&device==Z)BeginScene(b);
            if(useHostBackdrop){
                bool blurOn=cfg.Blur;
                int blurPct=cfg.BlurPercent;
                long now=clock.ElapsedMilliseconds;
                bool geometry=last!=Rectangle.Empty&&last!=b;
                bool hbDirty=!shown||last.Size!=b.Size;
                if(last.Size!=b.Size)HostBackdrop.SetVisualSize(hbVisualCom,b.Width,b.Height);
                bool wantVisible=blurOn&&cfg.Alpha>0;
                if(blurOn!=lastBlur||blurPct!=lastBlurPercent||wantVisible!=hbVisible){
                    UpdateHostBackdropBrush(blurPct,wantVisible);
                    hbDirty=true;
                }
                if(geometry){
                    movingUntil=now+MotionTailMs;
                    nextShape=Math.Min(nextShape,movingUntil);
                }
                if(last.Size!=b.Size||now>=nextShape){
                    hbDirty|=SyncShape(b);
                    nextShape=Tracking?movingUntil:now+350;
                }
                PointerMoving=false;
                if(move&&shown&&!SetWindowPos(Handle,target,b.X,b.Y,b.Width,b.Height,options))return false;
                if(hbDirty)HostBackdrop.RequestCommit();
                last=b;lastBlur=blurOn;lastBlurPercent=blurPct;
                return true;
            }
            bool dBlur=cfg.Blur;
            int dBlurPct=cfg.BlurPercent;
            bool dirty=move||dBlur!=lastBlur||dBlurPct!=lastBlurPercent;
            if(move){Place(root,-b.X,-b.Y);if(container!=Z)UpdateImage(b);}
            int priorDepth=depth;
            long dNow=clock.ElapsedMilliseconds;
            bool dGeometry=last!=Rectangle.Empty&&last!=b;
            bool checkLower=lowerChanged||dGeometry||Tracking;
            lowerChanged=false;
            if(checkLower&&!order&&dNow<nextScan&&SyncGeometry()){
                dirty=true;dGeometry=true;
            }
            if(order||dNow>=nextScan||layers.Count==0){
                bool changed=SyncLayers();
                dirty|=changed;
                if(changed&&last!=Rectangle.Empty&&checkLower)dGeometry=true;
                nextScan=clock.ElapsedMilliseconds+125;
            }
            if(dBlur!=lastBlur||dBlurPct!=lastBlurPercent||depth!=priorDepth){
                if(depth!=priorDepth)UpdateShadowRadius();
                float sigma=Settings.DCompSigma(dBlur,dBlurPct);
                baseSigma=sigma==0f?0f:sigma+Math.Min(depth,6)*.04f;
                if(!cfg.Protect)refreshPhase=false;
                Check(Call<WithFloat>(blur,5)(blur,baseSigma),"Sigma");
                Check(Call<WithFloat>(alternate,5)(alternate,baseSigma),"Refresh sigma");
            }
            if(dGeometry){
                movingUntil=dNow+MotionTailMs;
                // Check the final corner/snap state once motion settles.
                nextShape=Math.Min(nextShape,movingUntil);
            }
            if(last.Size!=b.Size||dNow>=nextShape){
                dirty|=SyncShape(b);
                nextShape=Tracking?movingUntil:dNow+350;
            }
            if(dBlur&&cfg.Alpha>0)dirty|=RefreshBackdrop(b,dirty);
            else PointerMoving=false;
            if(move&&shown&&!SetWindowPos(Handle,target,b.X,b.Y,b.Width,b.Height,options))return false;
            if(dirty)Commit();
            last=b;lastBlur=dBlur;lastBlurPercent=dBlurPct;
            return true;
        }finally{syncing=false;}
    }

    IntPtr stack,face,faceId,container,source,composite;
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetMatrix(IntPtr self,[In]float[] m);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetTable(IntPtr self,[In]float[] values,int count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Input(IntPtr self,int index,IntPtr other,int flags);
    IntPtr edgeCurve,edgeMask,matte,clean,soft,shadow;
    IntPtr localBound,localBase,difference,localMatte;
    bool textured=false;int treatment=0;
    Color mainColor;
    bool calibrated,strokeAttached;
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
        Check(Call<WithPtr>(viewport,10)(viewport,Z),"Clear backdrop group");
        Check(Call<WithInt>(viewport,20)(viewport,-1),"Inherit protected opacity mode");
        Check(Call<Create>(device,6)(device,out stack),"Stack");
        Check(Call<Method>(viewport,18)(viewport),"Detach backdrop");
        Check(Call<Add>(viewport,16)(viewport,stack,1,Z),"Protected viewport");
        Check(Call<Add>(stack,16)(stack,root,1,Z),"Background");
        Check(Call<Create>(device,6)(device,out container),"Text group");

        Check(Call<Add>(stack,16)(stack,container,1,root),"Text");
        Check(Call<Create>(device,6)(device,out strokes),"Stroke group");
        // Only individual foreground edges contribute. Never grow or fill regions.
        source=Effect(26);
        edgeCurve=Effect(32);edgeMask=Effect(26);In(edgeMask,0,edgeCurve);
        Matrix(edgeMask,0,0,0,1, 0,0,0,1, 0,0,0,1, 0,0,0,0, 0,0,0,0);
        // Ramp the extra copy from zero at 2/3 coverage to full at 1.
        // Leave faint antialiasing to the existing feathered foreground.
        coverage=Effect(26);In(coverage,0,edgeMask);
        Matrix(coverage,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,3, 0,0,0,-2);
        ink=Effect(33);In(ink,0,source);In(ink,1,coverage);
        Check(Call<WithInt>(ink,4)(ink,2),"Stroke clip");
        Check(Call<WithPtr>(strokes,10)(strokes,ink),"Stroke effect");
        // C = a F + (1-a) B. Remove the old matte in premultiplied RGBA.
        matte=Effect(26);In(matte,0,edgeMask);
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
        In(localMatte,0,localBound);In(localMatte,1,edgeMask);
        soft=Effect(24);In(soft,0,edgeMask);

        Check(Call<WithInt>(soft,6)(soft,1),"Border");
        shadow=Effect(26);In(shadow,0,soft);
        composite=Effect(33);In(composite,0,shadow);In(composite,1,clean);
    }
    void UpdateShadowRadius(){
        if(soft!=Z)Check(Call<WithFloat>(soft,5)(soft,1.65f+Math.Min(depth,6)*.04f),"Soft shadow");
    }
    void Key(Color bg){
        mainColor=bg;
        Check(Call<WithInt>(localBound,4)(localBound,treatment==3?3:2),"Local polarity");
        In(edgeCurve,0,textured?difference:source);
        In(clean,1,textured?localMatte:matte);
        int[] rgb=textured?new int[]{0,0,0}:new int[]{bg.R,bg.G,bg.B};
        for(int k=0;k<3;k++){
            float[] edge=new float[256];
            for(int j=0;j<edge.Length;j++){
                float delta=Math.Abs(j-rgb[k]);
                float d=Math.Max(0,delta-cfg.Tolerance)/(textured?36f:cfg.Tolerance==0?1f:6f);
                float weight=Math.Min(1,d*d);
                float span=textured?138:(j>=rgb[k]?255-rgb[k]:rgb[k]);
                float peak=Math.Max(2,span*cfg.Feather/100f);
                edge[j]=cfg.Feather==0?weight:Math.Min(1,delta/(peak*3))*weight;
            }
            Check(Call<SetTable>(edgeCurve,4+k)(edgeCurve,edge,256),"Soft coverage");
        }
        // Separate shadow kernels in nested live windows as well as the scene blurs.
        UpdateShadowRadius();
        Matrix(matte,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,-1, bg.R/255f,bg.G/255f,bg.B/255f,1);
        Matrix(shadow,0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,cfg.Shade/100f, 0,0,0,0);
    }

    static int[] Pixels(Bitmap bmp){
        var d=bmp.LockBits(new Rectangle(Point.Empty,bmp.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try{int[] v=new int[bmp.Width*bmp.Height];Marshal.Copy(d.Scan0,v,0,v.Length);return v;}
        finally{bmp.UnlockBits(d);}
    }
    // Keep high-contrast strokes on a separate, pointwise path. The neighborhood
    // and shadow filters can lose coverage during partial compositor redraws.
    IntPtr strokes,strokeFace,strokeId,coverage,ink;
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
            if(strokeAttached)UpdateStrokes(size);
            frame=size;
        }
        Place(strokes,wr.l-b.Left,wr.t-b.Top);
        Place(container,wr.l-b.Left,wr.t-b.Top);
    }
    void UpdateStrokes(Size size){
        Check(Call<Method>(strokes,18)(strokes),"Clear strokes");
        Unreg(ref strokeId);Drop(ref strokeFace);
        if(size.IsEmpty)return;
        var full=new Rect{r=size.Width,b=size.Height};
        var p=new Thumb{flags=31|0x4000000,dest=full,src=full,alpha=255,visible=1};
        Check(MakeWindow(Handle,target,0,ref p,device,out strokeFace,out strokeId),"Stroke surface");
        Check(Call<Add>(strokes,16)(strokes,strokeFace,1,Z),"Stroke content");
    }
    void FreeForeground(){
        Unreg(ref strokeId);Drop(ref strokeFace);Drop(ref ink);Drop(ref coverage);Drop(ref strokes);
        strokeAttached=false;
        frame=Size.Empty;
        Drop(ref localMatte);Drop(ref difference);Drop(ref localBase);Drop(ref localBound);
        Drop(ref shadow);Drop(ref soft);Drop(ref clean);Drop(ref matte);
        Drop(ref edgeCurve);Drop(ref edgeMask);
        Unreg(ref faceId);Drop(ref face);Drop(ref source);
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

    Color SampleBackground(){
        Rect client;
        Point origin=Point.Empty;
        if(!GetClientRect(target,out client)||!ClientToScreen(target,ref origin))throw new Exception("无法定位应用内容");
        var bounds=Rectangle.Intersect(new Rectangle(origin.X,origin.Y,client.r,client.b),SystemInformation.VirtualScreen);
        if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0||ProtectedWindow(target))throw new Exception("无法选取窗口底色");
        // Only the most frequent flat fill is retained. Ignore other windows covering the client.
        using(var pixels=new Bitmap(bounds.Width,bounds.Height)){
            using(var dc=Graphics.FromImage(pixels))dc.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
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
        bool needStrokes=cfg.Protect&&!textured;
        if(needStrokes!=strokeAttached){
            UpdateStrokes(needStrokes?frame:Size.Empty);
            if(needStrokes)Check(Call<Add>(stack,16)(stack,strokes,1,container),"Strokes");
            else Check(Call<WithPtr>(stack,17)(stack,strokes),"Hide strokes");
            strokeAttached=needStrokes;
        }
        Commit();
    }
    void Calibrate(){
        // Sample while the target still shows its real pixels, before changing native opacity.
        DwmFlush();
        treatment=cfg.Mode;
        textured=treatment>=2;
#if WIN_GLASS_TEST
        if(testColor.HasValue){
            mainColor=testColor.Value;flatShare=1;meanLuma=(mainColor.R*3+mainColor.G*6+mainColor.B)/10.0;
        }else
#endif
        mainColor=SampleBackground();
        calibrated=true;
        ConfigureMode(true);
    }
    void ConfigureMode(bool initial){
        treatment=cfg.Mode;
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
    // Keep the lower window's original blur. On this DWM compositor, matching
    // stacked blur kernels can drop an intermediate surface. Separate them
    // by a fraction of a pixel; a zero radius must remain exactly zero.
    int depth;
    void ApplyModeAlpha(){
        if(stopping||!Same())return;
        if(revealStart<0&&!Apply(NativeAlpha(cfg.Alpha)))throw new Exception("无法设置窗口透明度");
    }

    const int Layer=0x80000;
    // Alpha zero makes a layered window click-through. Keep the native hit target alive.
    static int NativeAlpha(int percent){return Math.Max(2,255-Math.Max(0,Math.Min(100,percent))*255/100);}
    IntPtr target; uint owner,ownerThread; bool hadLayer,owned,mutationAttempted,stopping;
    byte origAlpha=255; int origKey,origFlags;
    bool Same(){uint p;return target!=Z&&GetWindowThreadProcessId(target,out p)==ownerThread&&ownerThread!=0&&p==owner;}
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
        revealStart=-1;revealFromAlpha=255;exitActive=false;exitStart=-1;lostLayerAt=-1;
        if(IsHandleCreated)ShowWindow(Handle,0);
        try{Shutdown();}catch{}
        hadLayer=false;owned=false;mutationAttempted=false;target=Z;owner=ownerThread=0;queued=false;
        return true;
    }
    bool Attach(IntPtr h,int opacity){
        if(!ReleaseTarget()||h==IntPtr.Zero||h==GetShellWindow()||ClassOf(h)=="WorkerW"||ClassOf(h)=="Progman"||InputHelper(h,ClassOf(h))||ProtectedWindow(h)||(Style(h,-20)&(8|0x80))!=0)return false;
        int ex=Style(h,-20);
        hadLayer=(ex&Layer)!=0;
        int k=0,f=0;byte a=255;
        if(hadLayer&&(!GetLayeredWindowAttributes(h,out k,out a,out f)||f!=2))return false;
        origKey=k;origAlpha=a;origFlags=f;
        ownerThread=GetWindowThreadProcessId(h,out owner);if(ownerThread==0)return false;
        target=h;stopping=false;lostLayerAt=-1;exitActive=false;exitStart=-1;revealFromAlpha=255;
        Watch();
#if WIN_GLASS_TEST
        var timing=Stopwatch.StartNew();
#endif
        if(!Follow()){ReleaseTarget();return false;}
#if WIN_GLASS_TEST
        TestSceneMs=timing.ElapsedMilliseconds;timing.Restart();
#endif
        if(cfg.Protect)Calibrate();
#if WIN_GLASS_TEST
        TestCalibrationMs=timing.ElapsedMilliseconds;timing.Restart();
#endif
        if(!Same()){ReleaseTarget();return false;}
        mutationAttempted=true;
        if(!hadLayer){
            // Preserve any style bits that changed since the calibration sample.
            SetStyle(h,-20,Style(h,-20)|Layer);
        }
        owned=(Style(h,-20)&Layer)!=0;
        if(!owned||!Apply(255)){ReleaseTarget();return false;}
        revealStart=cfg.Alpha>0?clock.ElapsedMilliseconds:-1;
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
    internal Point? TestPointer;
    internal Rectangle TestBounds(IntPtr h){
        var layer=layers.Find(x=>x.hwnd==h);
        return layer==null?Rectangle.Empty:layer.bounds;
    }
    internal static int TestWatchers{get{return watchers.Count;}}
    internal int TestCorner{get{return corner;}}
    internal bool TestHasCopy{get{return stack!=Z||container!=Z||faceId!=Z||strokeId!=Z||edgeMask!=Z;}}
    internal bool TestCalibrated{get{return calibrated;}}
    internal bool TestContains(IntPtr h){return layers.Exists(x=>x.hwnd==h);}
    internal bool TestInPlace(){return InPlace();}
    internal bool TestHostBackdrop{get{return useHostBackdrop;}}
    internal static int TestThumbSize{get{return Marshal.SizeOf(typeof(Thumb));}}
    internal bool TestIndependent(IntPtr[] handles,int top){
        if(useHostBackdrop)return true;
        if(layers.Exists(x=>x.glass!=null))return false;
        int previous=-1;
        for(int n=top-1;n>=0;n--){
            int index=layers.FindIndex(x=>x.hwnd==handles[n]);
            if(index<=previous)return false;
            previous=index;
        }
        return true;
    }
    internal long TestSceneMs,TestCalibrationMs,TestOpacityMs;
    Color? testColor;
    int testRestoreFailures;
    internal void FailNextRestoreForTest(){testRestoreFailures++;}
    // Only available in the separately compiled fixture harness. The production
    // binary always runs actual automatic sampling/calibration.
    internal bool StartFixture(IntPtr h,Color color){testColor=color;try{return Attach(h,255);}finally{testColor=null;}}
#endif
    // Each window has its own timeline. Use elapsed time, not a count of timer ticks.
    const int RevealMs=300;
    internal const int ExitHoldMs=60,ExitFadeMs=220,ExitMs=ExitHoldMs+ExitFadeMs;
    long revealStart=-1;
    int revealFromAlpha=255;
    long exitStart=-1;
    int exitStartAlpha,exitEndAlpha;
    bool exitActive;
    internal bool Revealing{get{return revealStart>=0&&!stopping;}}
    internal bool Exiting{get{return exitActive&&!stopping;}}
    internal static int RevealOpacity(int percent,long elapsed){return RevealOpacity(255,percent,elapsed);}
    internal static int RevealOpacity(int startAlpha,int percent,long elapsed){
        double t=Math.Max(0,Math.Min(1,elapsed/(double)RevealMs));
        double progress=t*t*(3-2*t);
        int v=startAlpha+(int)Math.Round((NativeAlpha(percent)-startAlpha)*progress);
        return Math.Max(0,Math.Min(255,v));
    }
    internal static int ExitOpacity(int startAlpha,int endAlpha,long elapsed){
        if(elapsed<=ExitHoldMs)return startAlpha;
        double t=Math.Max(0,Math.Min(1,(elapsed-ExitHoldMs)/(double)ExitFadeMs));
        double progress=t*t*(3-2*t);
        int v=startAlpha+(int)Math.Round((endAlpha-startAlpha)*progress);
        return Math.Max(0,Math.Min(255,v));
    }
    bool BeginExit(long now){
        if(stopping)return false;
        if(!exitActive){
            int k=0,f=0;byte a=0;
            bool hasAttr=(Style(target,-20)&Layer)!=0&&GetLayeredWindowAttributes(target,out k,out a,out f)&&(f&2)!=0;
            exitStartAlpha=hasAttr?a:NativeAlpha(cfg.Alpha);
            exitEndAlpha=hadLayer?origAlpha:255;
            exitStart=now;
            exitActive=true;
            revealStart=-1;
            lostLayerAt=-1;
        }
        return StepExit(now);
    }
    bool StepExit(long now){
        if(stopping||!Same()||!IsWindowVisible(target)||IsIconic(target)||Cloaked(target)||ProtectedWindow(target))return false;
        long elapsed=now-exitStart;
        if(elapsed>=ExitMs)return false;
        bool hardGone=false;
        try{Follow(out hardGone);}catch{}
        if(hardGone)return false;
        // Keep alpha untouched during the first 60 ms so brief glitches are invisible.
        if(elapsed<ExitHoldMs)return true;
        int nextAlpha=ExitOpacity(exitStartAlpha,exitEndAlpha,elapsed);
        if((Style(target,-20)&Layer)!=0){
            try{Apply(nextAlpha);}catch{}
        }
        return true;
    }
    void CancelExit(long now){
        if(!exitActive)return;
        long elapsed=now-exitStart;
        exitActive=false;
        exitStart=-1;
        // Still inside the zero-change hold period: resume without touching alpha or replaying fade.
        if(elapsed<ExitHoldMs)return;
        int k,f;byte a;
        if((Style(target,-20)&Layer)!=0&&GetLayeredWindowAttributes(target,out k,out a,out f)&&(f&2)!=0){
            int dest=NativeAlpha(cfg.Alpha);
            if(a!=dest){revealStart=now;revealFromAlpha=a;}
        }
    }
    long lostLayerAt=-1;
    internal bool Tick(){return Tick(true);}
    internal bool Tick(bool keepEligible){
        PositionPending=false;
        if(stopping||!Same()||!IsWindowVisible(target)||IsIconic(target)||Cloaked(target)||ProtectedWindow(target))return false;
        long now=clock.ElapsedMilliseconds;
        if(!keepEligible)return BeginExit(now);
        bool hardGone=false,followed=false;
        try{followed=Follow(out hardGone);}catch{}
        if(hardGone)return false;
        if(!followed)return BeginExit(now);
        // Only cancel a pending exit once both eligibility and Follow succeed.
        if(exitActive)CancelExit(now);
        // Keep the scene alive through transient style changes.
        bool missing=(Style(target,-20)&Layer)==0;
        int key,flags;byte alpha;
        bool reset=!missing&&revealStart<0&&cfg.Alpha>0&&
            (lostLayerAt>=0||IsZoomed(target))&&
            GetLayeredWindowAttributes(target,out key,out alpha,out flags)&&flags==2&&alpha==255;
        if(missing||reset){
            if(lostLayerAt<0)lostLayerAt=now;
            if(now-lostLayerAt<100)return true;
            lostLayerAt=-1;
            if(!Same())return false;
            if(missing)SetStyle(target,-20,Style(target,-20)|Layer);
            if(revealStart<0)return Apply(NativeAlpha(cfg.Alpha));
        }
        lostLayerAt=-1;
        if(revealStart<0)return true;
        long elapsed=now-revealStart;
        if(elapsed>=RevealMs)revealStart=-1;
        return Apply(RevealOpacity(revealFromAlpha,cfg.Alpha,elapsed));
    }
    internal bool Stop(){return ReleaseTarget();}
    internal bool SetBackdrop(int percent){
        if(stopping||exitActive||!Same())return false;
        revealStart=-1; // Direct slider input wins over an unfinished entrance.
        try{
            if(!Apply(NativeAlpha(percent)))return false;
            if(useHostBackdrop){
                bool wantVisible=cfg.Blur&&percent>0;
                if(wantVisible!=hbVisible){
                    UpdateHostBackdropBrush(cfg.BlurPercent,wantVisible);
                    HostBackdrop.RequestCommit();
                }
            }
            return true;
        }catch{return false;}
    }
    internal void RefreshBlur(){
        if(stopping||exitActive||!Same())return;
        bool blurOn=cfg.Blur;
        int blurPct=cfg.BlurPercent;
        if(useHostBackdrop){
            bool wantVisible=blurOn&&cfg.Alpha>0;
            if(blurOn!=lastBlur||blurPct!=lastBlurPercent||wantVisible!=hbVisible){
                UpdateHostBackdropBrush(blurPct,wantVisible);
                HostBackdrop.RequestCommit();
                lastBlur=blurOn;
                lastBlurPercent=blurPct;
            }
            return;
        }
        if(blur!=Z){
            float sigma=Settings.DCompSigma(blurOn,blurPct);
            baseSigma=sigma==0f?0f:sigma+Math.Min(depth,6)*.04f;
            if(!cfg.Protect)refreshPhase=false;
            Check(Call<WithFloat>(blur,5)(blur,baseSigma),"Sigma");
            Check(Call<WithFloat>(alternate,5)(alternate,baseSigma),"Refresh sigma");
            Commit();
            lastBlur=blurOn;
            lastBlurPercent=blurPct;
        }
    }
    internal void RefreshColor(){
        if(stopping||!Same())return;
        if(container!=Z){Key(mainColor);Commit();}
    }
    internal void RefreshProtection(){
        if(stopping||exitActive||!Same())return;
        Rectangle bounds=last;
        if(!cfg.Protect){
            if(useHostBackdrop){
                ApplyModeAlpha();
                return;
            }
            if(device!=Z&&HostBackdrop.CanUse()){
                ShutdownDComp();
                BeginScene(bounds);
                if(useHostBackdrop){
                    SyncShape(bounds);
                    HostBackdrop.RequestCommit();
                }else{
                    Place(root,-bounds.X,-bounds.Y);
                    SyncLayers();
                    baseSigma=Settings.DCompSigma(cfg.Blur,cfg.BlurPercent);
                    Check(Call<WithFloat>(blur,5)(blur,baseSigma),"Sigma");
                    Check(Call<WithFloat>(alternate,5)(alternate,baseSigma),"Refresh sigma");
                    SyncShape(bounds);
                    Commit();
                }
                lastBlur=cfg.Blur;
                lastBlurPercent=cfg.BlurPercent;
                ApplyModeAlpha();
                return;
            }
            refreshPhase=false;
            Check(Call<WithPtr>(root,10)(root,blur),"Restore primary blur");
            Check(Call<WithFloat>(blur,5)(blur,baseSigma),"Restore radius");
            if(stack!=Z){
                // Reparent the backdrop before releasing every foreground resource.
                Check(Call<Method>(viewport,18)(viewport),"Detach protected viewport");
                Check(Call<Method>(stack,18)(stack),"Detach protection");
                AttachBackdrop();
                Commit();
                FreeForeground();
            }
            ApplyModeAlpha();
            return;
        }
        if(useHostBackdrop){
            ShutdownHostBackdrop();
            BeginDComp();
            Place(root,-bounds.X,-bounds.Y);
            UpdateImage(bounds);
            SyncLayers();
            float sigma=Settings.DCompSigma(cfg.Blur,cfg.BlurPercent);
            baseSigma=sigma==0f?0f:sigma+Math.Min(depth,6)*.04f;
            Check(Call<WithFloat>(blur,5)(blur,baseSigma),"Sigma");
            Check(Call<WithFloat>(alternate,5)(alternate,baseSigma),"Refresh sigma");
            SyncShape(bounds);
            lastBlur=cfg.Blur;
            lastBlurPercent=cfg.BlurPercent;
        }else{
            refreshPhase=false;
            Check(Call<WithPtr>(root,10)(root,blur),"Restore primary blur");
            Check(Call<WithFloat>(blur,5)(blur,baseSigma),"Restore radius");
            if(stack==Z){
                BuildForeground();
                UpdateImage(bounds);
            }
        }
        if(!calibrated){
            if(!Apply(255))throw new Exception("无法读取原始底色");
            Calibrate();
            ApplyModeAlpha();
        }else ConfigureMode(false);
    }
    internal void ReloadMode(){
        if(stopping||!Same()||container==Z)return;
        ConfigureMode(false);
    }

    // ---- Window eligibility, fullscreen detection ----
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder name,int size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate bool EnumProc(IntPtr h,IntPtr l);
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
        // Auto-hide taskbars can leave the whole monitor available to maximized
        // apps, including custom frames with WS_POPUP or no native caption.
        int st=Style(h,-16);
        bool overhang=raw.l<mi.rcMonitor.l-tol||raw.t<mi.rcMonitor.t-tol||
                      raw.r>mi.rcMonitor.r+tol||raw.b>mi.rcMonitor.b+tol;
        return FullscreenStyle(st,IsZoomed(h),overhang);
    }
    internal static bool FullscreenStyle(int st,bool maximized,bool overhang){
        bool caption=(st&0x00C00000)==0x00C00000;
        bool popup=(st&0x80000000)!=0;
        bool resizable=(st&0x00040000)!=0;
        if(maximized&&(caption||resizable||overhang))return false;
        return !caption||popup;
    }
    internal static bool IsEligible(IntPtr h){
        if(h==Z||h==GetShellWindow())return false;
        uint id;if(GetWindowThreadProcessId(h,out id)==0||id==selfPid)return false;
        if(!IsWindowVisible(h)||IsIconic(h)||Cloaked(h)||ProtectedWindow(h))return false;
        string cls=ClassOf(h);
        if(cls=="WorkerW"||cls=="Progman"||cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd"||
           InputHelper(h,cls))return false;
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
    internal static List<IntPtr> FindWindows(WindowGate gate){
        var list=new List<IntPtr>();
        var visible=new HashSet<IntPtr>();
        gate.BeginScan();
        bool complete=EnumWindows((h,l)=>{
            if(!IsWindowVisible(h)||IsIconic(h)||Cloaked(h))return true;
            uint pid;uint tid=GetWindowThreadProcessId(h,out pid);
            if(tid!=0&&pid!=selfPid){
                visible.Add(h);
                if(gate.Ready(h,pid,tid)&&IsEligible(h))list.Add(h);
            }
            return true;
        },Z);
        if(complete)gate.Prune(visible);
        return list;
    }
    internal static bool Ready(IntPtr h,WindowGate gate){
        uint pid;uint tid=GetWindowThreadProcessId(h,out pid);
        return gate.Ready(h,pid,tid);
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
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Callback(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time);
    readonly List<IntPtr> pending=new List<IntPtr>();
    readonly Callback proc;
    readonly IntPtr receiver;
    IntPtr objects,foreground;
    bool posted,disposed;
    internal bool Active{get{return objects!=IntPtr.Zero&&foreground!=IntPtr.Zero;}}
    readonly WindowGate gate;
    internal WindowArrival(IntPtr receiver,WindowGate gate,uint pid=0){
        this.receiver=receiver;this.gate=gate;proc=OnEvent;
        // WINEVENT_OUTOFCONTEXT | SKIPOWNPROCESS, on the UI message-pump thread.
        objects=SetWinEventHook(0x8000,0x8003,IntPtr.Zero,proc,pid,0,2);
        foreground=SetWinEventHook(3,3,IntPtr.Zero,proc,pid,0,2);
    }
    void OnEvent(IntPtr hook,uint ev,IntPtr hwnd,int obj,int child,uint thread,uint time){
        if(disposed||hwnd==IntPtr.Zero||obj!=0||child!=0)return;
        if(ev==0x8001||ev==0x8003){
            gate.Forget(hwnd);pending.Remove(hwnd);return;
        }
        if(GetAncestor(hwnd,2)!=hwnd)return;
        if(ev==0x8000)gate.Forget(hwnd);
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

sealed class PauseKey : IDisposable {
    // Low byte is a virtual key. Bits 8..11 match MOD_ALT/CONTROL/SHIFT/WIN.
    internal const int Default=(int)Keys.F1;
    const string ValueName="PauseShortcutV1";
    readonly string path;
    readonly IntPtr hwnd;
    internal int Value{get;private set;}
    internal int ActiveId{get;private set;}
    internal static bool Valid(int value){
        if(value==0)return true;
        int k=value&255;
        return value>=0&&value<=0xfff&&k>=8&&k<=254&&k!=16&&k!=17&&k!=18&&
            k!=91&&k!=92&&(k<160||k>165)&&k!=229&&k!=231&&Enum.IsDefined(typeof(Keys),k);
    }
    internal static string Name(int value){
        if(value==0)return "未绑定";
        int k=value&255;
        string name=k>=48&&k<=57?((char)k).ToString():new KeysConverter().ConvertToString((Keys)k);
        return ((value&512)!=0?"Ctrl + ":"")+((value&256)!=0?"Alt + ":"")+
            ((value&1024)!=0?"Shift + ":"")+((value&2048)!=0?"Win + ":"")+name;
    }
    internal static int Read(string path){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(path)){
                object raw=key==null?null:key.GetValue(ValueName);
                if(raw is int&&Valid((int)raw))return (int)raw;
            }
        }catch(Exception ex){Debug.WriteLine(ex);}
        return Default;
    }
    internal PauseKey(IntPtr handle,string settings){
        hwnd=handle;path=settings;Value=Read(path);
        if(Value!=0&&Register(1,Value))ActiveId=1;
    }
    bool Register(int id,int value){
        return Glass.RegisterHotKey(hwnd,id,0x4000|(value>>8),value&255);
    }
    internal string Change(int value){
        if(!Valid(value))return "请选择一个有效的主键。";
        if(value==Value&&(ActiveId!=0||value==0))return null;
        // Reserve the new combination first. An occupied key must never disarm the old one.
        int next=value==0?0:(ActiveId==1?2:1);
        if(next!=0&&!Register(next,value))return "组合键被占用或由系统保留，请换一组。原设置已保留。";
        try{
            using(var key=Registry.CurrentUser.CreateSubKey(path))
                key.SetValue(ValueName,value,RegistryValueKind.DWord);
        }catch(Exception ex){
            Debug.WriteLine(ex);
            if(next!=0)Glass.UnregisterHotKey(hwnd,next);
            return "无法保存快捷键，原设置已保留。";
        }
        if(ActiveId!=0)Glass.UnregisterHotKey(hwnd,ActiveId);
        ActiveId=next;Value=value;
        return null;
    }
    public void Dispose(){
        if(ActiveId!=0)Glass.UnregisterHotKey(hwnd,ActiveId);
        ActiveId=0;
    }
}

sealed class ShortcutDialog : TrayForm {
    [DllImport("user32")] static extern short GetKeyState(int key);
    readonly CheckBox[] mods=new CheckBox[4];
    readonly int[] bits={512,256,1024,2048};
    readonly ComboBox main=new ComboBox();
    readonly List<int> codes=new List<int>();
    readonly Button record=new Button();
    readonly Label help=new Label();
    bool recording;
    internal int Selection{
        get{
            if(main.SelectedIndex<=0)return 0;
            int value=codes[main.SelectedIndex];
            for(int i=0;i<4;i++)if(mods[i].Checked)value|=bits[i];
            return value;
        }
        set{
            main.SelectedIndex=codes.IndexOf(value&255);
            for(int i=0;i<4;i++)mods[i].Checked=(value&bits[i])!=0;
            Describe();
        }
    }
    void Describe(){
        help.ForeColor=Color.FromArgb(76,93,111);
        help.Text=recording?"请按组合键，Esc 取消录制。":Selection==0?"停用后仍可从托盘暂停或恢复。":
            Selection<256&&Selection>=32&&Selection<112?"此单键会在所有软件中生效，可能影响输入。":"可勾选修饰键并选择主键，也可以直接录制。";
        record.Text=recording?"取消录制":"录制组合键";
    }
    internal ShortcutDialog(PauseKey binding){
        Text="暂停 / 恢复快捷键";Font=new Font("Microsoft YaHei UI",10);
        FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(444,202);MaximizeBox=MinimizeBox=false;
        BackColor=Color.FromArgb(247,249,252);
        string[] names={"Ctrl","Alt","Shift","Win"};
        for(int i=0;i<4;i++){
            mods[i]=new CheckBox{Text=names[i],Left=20+i*104,Top=12,Width=93,Height=30};
            mods[i].CheckedChanged+=(s,e)=>Describe();Controls.Add(mods[i]);
        }
        main.SetBounds(20,54,250,32);main.DropDownStyle=ComboBoxStyle.DropDownList;main.AccessibleName="主键";
        for(int k=0;k<=254;k++)if(PauseKey.Valid(k)){codes.Add(k);main.Items.Add(PauseKey.Name(k));}
        main.SelectedIndexChanged+=(s,e)=>Describe();Controls.Add(main);
        record.SetBounds(280,51,143,34);Controls.Add(record);
        record.Click+=(s,e)=>{recording=!recording;Describe();};
        record.LostFocus+=(s,e)=>{if(recording){recording=false;Describe();}};
        help.SetBounds(20,94,410,49);help.Font=new Font(Font.FontFamily,9);Controls.Add(help);
        var reset=new Button{Left=20,Top=150,Width=108,Height=34,Text="恢复 F1"};
        var clear=new Button{Left=135,Top=150,Width=75,Height=34,Text="清除"};
        var cancel=new Button{Left=250,Top=150,Width=80,Height=34,Text="取消",DialogResult=DialogResult.Cancel};
        var apply=new Button{Left=338,Top=150,Width=85,Height=34,Text="保存"};
        Controls.AddRange(new Control[]{reset,clear,cancel,apply});CancelButton=cancel;
        reset.Click+=(s,e)=>Selection=PauseKey.Default;
        clear.Click+=(s,e)=>Selection=0;
        apply.Click+=(s,e)=>{
            string error=binding.Change(Selection);
            if(error==null){DialogResult=DialogResult.OK;return;}
            help.ForeColor=Color.Firebrick;help.Text=error;
        };
        Selection=binding.Value;
    }
    bool CaptureKey(ref Message m){
        if(!recording||(m.Msg!=0x100&&m.Msg!=0x104))return false;
        int k=unchecked((int)m.WParam.ToInt64());
        if(k==27){recording=false;Describe();return true;}
        if(!PauseKey.Valid(k)||k==0)return true;
        var held=ModifierKeys;
        recording=false;
        Selection=k|((held&Keys.Control)!=0?512:0)|((held&Keys.Alt)!=0?256:0)|
            ((held&Keys.Shift)!=0?1024:0)|((GetKeyState(91)|GetKeyState(92))<0?2048:0);
        return true;
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){return CaptureKey(ref m)||base.ProcessCmdKey(ref m,k);}
    protected override bool ProcessKeyPreview(ref Message m){return CaptureKey(ref m)||base.ProcessKeyPreview(ref m);}
}

sealed class HostForm : TrayForm {
    internal const int MsgToggle=0x8001,MsgShow=0x8002,MsgExit=0x8003,MsgArrival=0x8004,MsgFrame=0x8005;
    Action<int> handler;
    internal PauseKey Shortcut;
    internal bool Editing;
    internal HostForm(){
        ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        Location=new Point(-32000,-32000);Size=new Size(32,32);Text="WinGlassAutoHost";
    }
    internal void SetHandler(Action<int> value){handler=value;}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){
            if(!Editing&&Shortcut!=null&&Shortcut.ActiveId!=0&&unchecked((int)m.WParam.ToInt64())==Shortcut.ActiveId&&handler!=null)handler(1);
            return;
        }
        if(m.Msg==MsgToggle){if(handler!=null)handler(1);return;}
        if(m.Msg==MsgShow){if(handler!=null)handler(2);return;}
        if(m.Msg==MsgExit){if(handler!=null)handler(3);return;}
        if(m.Msg==MsgArrival){if(handler!=null)handler(4);return;}
        if(m.Msg==MsgFrame){if(handler!=null)handler(5);return;}
        base.WndProc(ref m);
    }
}

// Only the wait runs off-thread. All HWND and visual updates stay on the UI thread.
sealed class FrameClock : IDisposable {
    [DllImport("dcomp.dll")]static extern int DCompositionWaitForCompositorClock(uint count,IntPtr events,uint timeout);
    [DllImport("user32")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    readonly ManualResetEvent active=new ManualResetEvent(false);
    readonly Thread thread;
    readonly IntPtr hwnd;
    volatile bool stopped;
    int pending;
    internal FrameClock(IntPtr destination){
        hwnd=destination;
        thread=new Thread(Wait){IsBackground=true,Name="WinGlass compositor clock"};
        thread.Start();
    }
    internal void Enable(bool enabled){if(enabled)active.Set();else active.Reset();}
    internal void Acknowledge(){Interlocked.Exchange(ref pending,0);}
    void Wait(){
        try{
            while(active.WaitOne()&&!stopped){
                if(DCompositionWaitForCompositorClock(0,IntPtr.Zero,80)!=0){
                    // Display asleep, session changing or timeout. Avoid a busy loop.
                    Thread.Sleep(100);continue;
                }
                if(!stopped&&active.WaitOne(0)&&Interlocked.Exchange(ref pending,1)==0&&
                    !PostMessage(hwnd,HostForm.MsgFrame,IntPtr.Zero,IntPtr.Zero))Acknowledge();
            }
        }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
    }
    public void Dispose(){
        stopped=true;active.Set();
        if(thread.Join(250))active.Dispose();
    }
}

sealed class Host {
    readonly Settings cfg;
    readonly string settingsPath;
    internal Host(string path=@"Software\WinGlass\Auto"){
        settingsPath=path;
        cfg=Settings.Load(path);
    }
    readonly List<Glass> workers=new List<Glass>();
    readonly WindowGate gate=new WindowGate();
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
    bool paused,exiting;
    long nextScan,nextPanelUpdate;
    FrameClock frames;
    long lastSignal=-1000,lastTick=-1000;
    bool ticking,fast;
    void StartFrames(){
        frames=new FrameClock(window.Handle);
        timer.Tick+=(s,e)=>{
            if(workers.Count==0||clock.ElapsedMilliseconds-lastSignal>=65)RunTick(false);
        };
        timer.Start();
    }
    void RunTick(bool signal){
        if(ticking||frames==null)return;
        long now=clock.ElapsedMilliseconds;
        if(signal){
            lastSignal=now;
            if(workers.Count==0||(!fast&&now-lastTick<23&&!workers.Exists(w=>w.PositionPending)))return;
        }
        ticking=true;
        try{
            lastTick=now;
            foreach(var w in workers)w.FrameDriven=signal;
            Tick();
#if WIN_GLASS_TEST
            if(fixtureSuspend)return;
#endif
            if(frames!=null)frames.Enable(workers.Count!=0);
        }finally{ticking=false;}
    }
    void StopFrames(){
        timer.Stop();
        if(frames!=null){frames.Dispose();frames=null;}
    }

    internal void Run(){
        window=new HostForm();
        window.SetHandler(OnCommand);
        var hwnd=window.Handle;
        window.Shortcut=new PauseKey(hwnd,settingsPath);
        CreateTray();
        CreatePanel();
        arrival=new WindowArrival(hwnd,gate);
        StartFrames();
        nextScan=0;
        try{Application.Run(context);}finally{StopFrames();if(arrival!=null){arrival.Dispose();arrival=null;}}
        window.Shortcut.Dispose();
    }

    void OnCommand(int cmd){
        if(cmd==1)TogglePause();
        else if(cmd==2)ShowPanel();
        else if(cmd==3)Exit();
        else if(cmd==4)ProcessArrivals();
        else if(cmd==5&&frames!=null){
            try{RunTick(true);}finally{if(frames!=null)frames.Acknowledge();}
        }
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
        panel=new TrayForm{Text="WinGlass " + Release.Version,ClientSize=new Size(452,548),StartPosition=FormStartPosition.CenterScreen,
            Font=new Font("Microsoft YaHei UI",10),BackColor=Color.FromArgb(247,249,252),FormBorderStyle=FormBorderStyle.FixedSingle,MinimizeBox=false,MaximizeBox=false};
        panel.SuspendLayout();
        panel.AutoScaleDimensions=new SizeF(96,96);panel.AutoScaleMode=AutoScaleMode.Dpi;
        var header=Caption(panel,"实时背景模糊 · 自动",22,10,230,36,ink);
        header.Font=new Font(panel.Font.FontFamily,15,FontStyle.Bold);
        var status=Caption(panel,"",208,10,219,36,teal);status.TextAlign=ContentAlignment.MiddleRight;
        var keys=Caption(panel,"",22,46,305,31,muted);
        keys.Font=new Font(panel.Font.FontFamily,9);
        keys.AutoEllipsis=true;
        var edit=new Button{Text="更改快捷键",Left=326,Top=46,Width=104,Height=31,Cursor=Cursors.Hand};
        panel.Controls.Add(edit);
        Action showShortcut=()=>{
            var binding=window==null?null:window.Shortcut;
            int value=binding==null?PauseKey.Read(settingsPath):binding.Value;
            bool conflict=binding!=null&&value!=0&&binding.ActiveId==0;
            keys.Text=conflict?PauseKey.Name(value)+" 不可用，请更换快捷键":
                "暂停 / 恢复    "+PauseKey.Name(value);
            keys.ForeColor=conflict?Color.Firebrick:muted;
            if(pauseItem!=null)pauseItem.ShortcutKeyDisplayString=conflict||value==0?"":PauseKey.Name(value);
        };
        showShortcut();
        edit.Click+=(s,e)=>{
            if(window==null||window.Shortcut==null||exiting)return;
            window.Editing=true;
            try{using(var dialog=new ShortcutDialog(window.Shortcut))dialog.ShowDialog(panel);}
            finally{window.Editing=false;showShortcut();}
        };
        Caption(panel,"背景类型",22,85,88,29,ink);
        var mode=new ComboBox{Left=113,Top=86,Width=194,DropDownStyle=ComboBoxStyle.DropDownList};
        mode.Items.AddRange(new object[]{"自动判断","纯色底","纹理背景 · 浅色字","纹理背景 · 深色字"});
        mode.SelectedIndex=cfg.Mode;panel.Controls.Add(mode);
        var controls=new TrackBar[5];var vals=new Label[5];var tags=new Label[5];
        string[] names={"模糊强度","背景透出比例","底色容差","边缘羽化","柔影强度"};
        int[] min={Settings.MinBlurPercent,0,0,0,0},max={Settings.MaxBlurPercent,100,32,100,65},defaults={cfg.BlurPercent,cfg.Alpha,cfg.Tolerance,cfg.Feather,cfg.Shade};
        var blurToggle=new CheckBox{Checked=cfg.Blur,Text="启用背景模糊",ForeColor=ink,Left=22,Top=127,Width=190,Height=25,Cursor=Cursors.Hand};
        panel.Controls.Add(blurToggle);
        for(int i=0;i<5;i++){
            int y=128+58*i+(i>=2?38:0);
            if(i>0)tags[i]=Caption(panel,names[i],22,y,204,23,ink);
            vals[i]=Caption(panel,"",i==0?216:220,y,i==0?211:207,23,teal);vals[i].TextAlign=ContentAlignment.MiddleRight;
            controls[i]=Slider(panel,y+23,min[i],max[i],defaults[i]);
            controls[i].AccessibleName=names[i];
        }
        var blurSlider=controls[0];var alpha=controls[1];var threshold=controls[2];
        blurSlider.LargeChange=5;
        blurSlider.Enabled=cfg.Blur;
        var check=new CheckBox{Checked=cfg.Protect,Text="保护文字和图标（实验性）",ForeColor=ink,Left=24,Top=244,Width=360,Height=30,Cursor=Cursors.Hand};
        panel.Controls.Add(check);
        const string hint="通过托盘菜单可暂停、打开面板或完全退出。\n全屏窗口（如浏览器 F11、全屏游戏）不会应用。";
        var note=Caption(panel,hint,22,460,409,64,muted);
        note.Font=new Font(panel.Font.FontFamily,9);
        panel.ResumeLayout(true);

        Action expand=()=>{
            panel.SuspendLayout();
            for(int i=2;i<5;i++)
                tags[i].Visible=vals[i].Visible=controls[i].Visible=cfg.Protect;
            note.Top=(cfg.Protect?controls[4].Bottom:check.Bottom)+check.Height/4;
            panel.ClientSize=new Size(panel.ClientSize.Width,note.Bottom+check.Height/4);
            panel.ResumeLayout(true);
            if(panel.Visible){
                var area=Screen.FromControl(panel).WorkingArea;
                if(panel.Bottom>area.Bottom)panel.Top=Math.Max(area.Top,area.Bottom-panel.Height);
            }
        };
        expand();
        Action labels=()=>{
            if(!cfg.Blur){
                vals[0].Text="已关闭";
                vals[0].ForeColor=muted;
            }else if(blurSlider.Value<=Settings.MinBlurPercent){
                vals[0].Text=blurSlider.Value+"%（系统默认）";
                vals[0].ForeColor=teal;
            }else{
                vals[0].Text=blurSlider.Value+"%";
                vals[0].ForeColor=teal;
            }
            vals[1].Text=alpha.Value+"%";
            vals[2].Text=threshold.Value==0?"精确匹配":threshold.Value.ToString();
            vals[3].Text=controls[3].Value+"%";
            vals[4].Text=controls[4].Value+"%";

        };
        labels();
        Action changed=()=>{
            labels();
            note.Text=cfg.Save(settingsPath)?hint:"无法保存设置，本次更改仅在退出前有效。";
        };
        updatePanel=()=>{
            int restoring=workers.FindAll(w=>w.Stopping).Count;
            string text=restoring>0?(restoring+" 个窗口待恢复"):(paused?"已暂停":(workers.Count>0?workers.Count+" 个窗口":"等待窗口"));
            if(status.Text!=text)status.Text=text;
        };
        blurToggle.CheckedChanged+=(s,e)=>{
            cfg.Blur=blurToggle.Checked;
            blurSlider.Enabled=cfg.Blur;
            changed();
            for(int i=workers.Count-1;i>=0;i--){
                if(workers[i].Stopping)continue;
                try{workers[i].RefreshBlur();}catch{DropAt(i);}
            }
        };
        blurSlider.ValueChanged+=(s,e)=>{
            cfg.BlurPercent=blurSlider.Value;changed();
            for(int i=workers.Count-1;i>=0;i--){
                if(workers[i].Stopping)continue;
                try{workers[i].RefreshBlur();}catch{DropAt(i);}
            }
        };
        alpha.ValueChanged+=(s,e)=>{
            cfg.Alpha=alpha.Value;changed();
            for(int i=workers.Count-1;i>=0;i--){
                if(workers[i].Stopping)continue;
                try{if(!workers[i].SetBackdrop(cfg.Alpha))DropAt(i);}catch{DropAt(i);}
            }
        };
        EventHandler edges=(s,e)=>{
            cfg.Tolerance=threshold.Value;cfg.Feather=controls[3].Value;cfg.Shade=controls[4].Value;
            changed();
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].RefreshColor();}catch{DropAt(i);}
            }
        };
        for(int i=2;i<5;i++)controls[i].ValueChanged+=edges;
        mode.SelectedIndexChanged+=(s,e)=>{
            cfg.Mode=mode.SelectedIndex;
            changed();
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].ReloadMode();}catch{DropAt(i);}
            }
        };
        check.CheckedChanged+=(s,e)=>{
            cfg.Protect=check.Checked;expand();changed();
            for(int i=workers.Count-1;i>=0;i--){
                try{workers[i].RefreshProtection();}catch{DropAt(i);}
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
            if(workers.Count>0&&timer.Interval!=15)timer.Interval=15;
            ExitAll();
        }else{
            nextScan=0;retry.Clear();failures.Clear();
        }
        if(updatePanel!=null&&panel!=null&&panel.Visible)updatePanel();
    }

    void ExitAll(){
        for(int i=workers.Count-1;i>=0;i--){
            Glass w=workers[i];
            if(w.Stopping){DropAt(i);continue;}
            bool keep=false;
            try{keep=w.Tick(false);}catch{keep=false;}
            if(!keep)DropAt(i);
        }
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
            if(found==null)found=Glass.FindWindows(gate);
            var current=new HashSet<IntPtr>();
            foreach(var w in workers)current.Add(w.TargetHandle);
            int attempted=0;
            foreach(var h in found){
#if WIN_GLASS_TEST
                if(testAllowed!=null&&!testAllowed.Contains(h))continue;
#endif
                if(current.Contains(h)||!Glass.IsEligible(h)||!Glass.Ready(h,gate))continue;
                long at;
                if(retry.TryGetValue(h,out at)&&now<at)continue;
                if(attempted>=MaxStartsPerPass)break;
                // Do not classify a not-yet-paintable or covered window.
                if(!Glass.HasVisiblePoint(h))continue;
                attempted++;
                Glass w=null;
                try{
                    w=new Glass(cfg,gate);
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
        if(useEvents)arrival=new WindowArrival(window.Handle,gate,pid);testPollInterval=interval;nextScan=clock.ElapsedMilliseconds+interval;
        StartFrames();
    }
    internal void FixtureStop(){StopFrames();if(arrival!=null){arrival.Dispose();arrival=null;}RetryStops();if(window!=null)window.Dispose();}
    internal bool FixtureSynced{get{return workers.Exists(w=>w.FrameDriven);}}
    internal Glass FixtureWorker{get{return workers.Count==0?null:workers[0];}}
    internal int FixtureFrames;
    internal void FixtureSuspendClock(){frames.Enable(false);fixtureSuspend=true;}
    bool fixtureSuspend;
    internal bool FixtureHooksActive{get{return arrival!=null&&arrival.Active;}}
#endif

    void RetainOrDispose(Glass w){
        bool restored=false;
        try{restored=w.Stop();}catch{}
        if(restored){try{w.Dispose();}catch{}}
        else if(!workers.Contains(w))workers.Add(w);
    }
    void Tick(){
#if WIN_GLASS_TEST
        if(FixtureSynced)FixtureFrames++;
#endif
        long now=clock.ElapsedMilliseconds;
        if(exiting){RetryStops();if(workers.Count==0)FinishExit();else if(updatePanel!=null)updatePanel();return;}
        if(paused){
            ExitAll();
        }else{
            ProcessArrivals();
            if(now>=nextScan||gate.ScanDue){
#if WIN_GLASS_TEST
                nextScan=now+testPollInterval;
#else
                nextScan=now+FallbackInterval;
#endif
                Scan(now);}
            for(int i=workers.Count-1;i>=0;i--){
                Glass w=workers[i];
                if(w.Stopping){DropAt(i);continue;}
                bool eligible=false;
                try{eligible=Glass.IsEligible(w.TargetHandle)&&Glass.Ready(w.TargetHandle,gate);}catch{}
                bool keep=false;
                try{keep=w.Tick(eligible);}catch{keep=false;}
                if(!keep)DropAt(i);
            }
        }
        // Geometry changes bypass idle throttling on the next compositor signal.
        fast=workers.Exists(w=>w.Tracking||w.Revealing||w.Exiting||w.PointerMoving);
        int interval=fast?15:24;
        if(timer.Interval!=interval)timer.Interval=interval;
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
        if(window!=null&&window.Shortcut!=null)window.Shortcut.Dispose();
        if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
        if(panel!=null){try{panel.Hide();panel.Dispose();}catch{}panel=null;}
        context.ExitThread();
    }
}
