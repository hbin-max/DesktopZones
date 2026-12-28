using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class Native {
  internal delegate bool EnumProc(IntPtr hwnd, IntPtr lparam);
  [StructLayout(LayoutKind.Sequential)] internal struct POINT { public int X,Y; public POINT(int x,int y){X=x;Y=y;} }
  [StructLayout(LayoutKind.Sequential)] internal struct SIZE { public int X,Y; public SIZE(int x,int y){X=x;Y=y;} }
  [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int L,T,R,B; public Rectangle Rect {get{return Rectangle.FromLTRB(L,T,R,B);}} }
  [StructLayout(LayoutKind.Sequential,Pack=1)] internal struct BLEND { public byte Op,Flags,Alpha,Format; }
  [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumProc f,IntPtr p);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls,string title);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,StringBuilder s,int n);
  [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr w);
  [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr w);
  [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr w,out RECT r);
  [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr w);
  [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr SetParent(IntPtr w,IntPtr p);
  [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr w,int i);
  [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr w,int i,int value);
  [DllImport("user32.dll",SetLastError=true)] internal static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
  [DllImport("user32.dll")] internal static extern bool ScreenToClient(IntPtr w,ref POINT p);
  [DllImport("user32.dll")] internal static extern bool UpdateLayeredWindow(IntPtr w,IntPtr dst,ref POINT pt,ref SIZE size,IntPtr src,ref POINT srcpt,int key,ref BLEND blend,int flags);
  [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr w);
  [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr w,IntPtr dc);
  [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
  [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
  [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
  [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr w,int id,uint mods,uint key);
  [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr w,int id);
  [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr w,uint msg,IntPtr wp,IntPtr lp);
  [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr SendMessageTimeout(IntPtr w,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
  [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
  [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
  internal static float WindowDpiScale(IntPtr hwnd){
   try{
    if(hwnd!=IntPtr.Zero){uint d=GetDpiForWindow(hwnd);if(d>=96)return d/96f;}
   }catch{}
   return 1f;
  }
  [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetProcessWorkingSetSize(IntPtr process,IntPtr minSize,IntPtr maxSize);
  [DllImport("psapi.dll",SetLastError=true)] static extern bool EmptyWorkingSet(IntPtr hProcess);
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int attrValue,int attrSize);
  [StructLayout(LayoutKind.Sequential)] internal struct MARGINS { public int L,R,T,B; }
  [DllImport("dwmapi.dll")] internal static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref MARGINS margins);
  [StructLayout(LayoutKind.Sequential)] struct AccentPolicy { public int AccentState; public uint AccentFlags; public uint GradientColor; public int AnimationId; }
  [StructLayout(LayoutKind.Sequential)] struct WindowCompositionAttribData { public int Attribute; public IntPtr Data; public int SizeOfData; }
  [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr hwnd,ref WindowCompositionAttribData data);
  [DllImport("gdi32.dll")] internal static extern IntPtr CreateRoundRectRgn(int x1,int y1,int x2,int y2,int cx,int cy);
  [DllImport("user32.dll")] internal static extern int SetWindowRgn(IntPtr hWnd,IntPtr hRgn,bool bRedraw);
  internal static void ApplyAccentBackdrop(IntPtr hwnd,int accentState,Color tint,int alpha){
   try{
    int a=Math.Max(0,Math.Min(255,alpha));
    if(accentState==4&&a<1)a=1; // DWM Acrylic requires non-zero alpha
    uint abgr=(uint)((a<<24)|(tint.B<<16)|(tint.G<<8)|tint.R);
    var pol=new AccentPolicy{AccentState=accentState,AccentFlags=(accentState==4?0u:2u),GradientColor=abgr,AnimationId=0};
    int sz=Marshal.SizeOf(pol);
    IntPtr ptr=Marshal.AllocHGlobal(sz);
    try{
     Marshal.StructureToPtr(pol,ptr,false);
     var data=new WindowCompositionAttribData{Attribute=19,Data=ptr,SizeOfData=sz}; // WCA_ACCENT_POLICY = 19
     SetWindowCompositionAttribute(hwnd,ref data);
    }finally{Marshal.FreeHGlobal(ptr);}
   }catch{}
  }
  internal static void ExtendGlassFrame(IntPtr hwnd){
   try{
    var m=new MARGINS{L=-1,R=-1,T=-1,B=-1};
    DwmExtendFrameIntoClientArea(hwnd,ref m);
   }catch{}
  }
  [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
  [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")] internal static extern bool PrintWindow(IntPtr hwnd,IntPtr hdcBlt,uint nFlags);
  [DllImport("user32.dll")] internal static extern IntPtr GetWindowDC(IntPtr hWnd);
  [DllImport("gdi32.dll")] internal static extern bool BitBlt(IntPtr hdcDest,int xDest,int yDest,int w,int h,IntPtr hdcSrc,int xSrc,int ySrc,int rop);
  [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint processId);
  [DllImport("user32.dll")] internal static extern bool EnumChildWindows(IntPtr hWndParent,EnumProc lpEnumFunc,IntPtr lParam);
  internal static void ApplyRoundedWindow(IntPtr hwnd,bool rounded=true){
   try{
    int round=rounded?2:1; // DWMWCP_ROUND : DWMWCP_DONOTROUND
    DwmSetWindowAttribute(hwnd,33,ref round,4);
   }catch{}
  }
  internal static void ApplyWindowBackdrop(IntPtr hwnd,string mode){
   try{
    int val=1; // DWMSBT_NONE
    if(string.Equals(mode,"mica",StringComparison.OrdinalIgnoreCase))val=2;
    else if(string.Equals(mode,"acrylic",StringComparison.OrdinalIgnoreCase))val=3;
    DwmSetWindowAttribute(hwnd,38,ref val,4);
   }catch{}
  }
  internal static void TrimMemory(){
   try{
    System.Runtime.GCSettings.LargeObjectHeapCompactionMode=System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
    GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true);
    GC.WaitForPendingFinalizers();
    GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true);
    var proc=GetCurrentProcess();
    EmptyWorkingSet(proc);
    SetProcessWorkingSetSize(proc,new IntPtr(-1),new IntPtr(-1));
   }catch{}
  }
  internal static string Class(IntPtr w){var s=new StringBuilder(256);GetClassName(w,s,256);return s.ToString();}
  internal static IntPtr IconHost;
  internal static IntPtr FindHost(bool request){
   IconHost=IntPtr.Zero;
   EnumWindows(delegate(IntPtr w,IntPtr p){if(FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)IconHost=w;return true;},IntPtr.Zero);
   IntPtr prog=FindWindow("Progman",null);
   // Windows 11 often puts the wallpaper WorkerW inside Progman.
   IntPtr child=IntPtr.Zero;
   while(prog!=IntPtr.Zero && (child=FindWindowEx(prog,child,"WorkerW",null))!=IntPtr.Zero){
    RECT r;GetWindowRect(child,out r);
    if(IsWindowVisible(child) && r.R-r.L>400 && FindWindowEx(child,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero)return child;
   }
   // On older Explorer versions the wallpaper WorkerW follows the icon host.
   if(IconHost!=IntPtr.Zero){
    IntPtr next=FindWindowEx(IntPtr.Zero,IconHost,"WorkerW",null);RECT r;
    if(next!=IntPtr.Zero && IsWindowVisible(next) && GetWindowRect(next,out r) && r.R-r.L>400 && FindWindowEx(next,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero)return next;
   }
   if(request && prog!=IntPtr.Zero){IntPtr result;SendMessageTimeout(prog,0x052C,IntPtr.Zero,IntPtr.Zero,2,1000,out result);return FindHost(false);}
   return IntPtr.Zero;
  }
  internal static string Describe(IntPtr w){RECT r;GetWindowRect(w,out r);return "hwnd="+w+" class="+Class(w)+" parent="+GetParent(w)+" bounds="+r.Rect+" style="+GetWindowLong(w,-16).ToString("X8")+" ex="+GetWindowLong(w,-20).ToString("X8");}
  [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr hWnd,int nCmdShow);
  [DllImport("user32.dll")] internal static extern bool InvalidateRect(IntPtr hWnd,IntPtr lpRect,bool bErase);
  internal static IntPtr FindDesktopListView(){
   IntPtr defView=IntPtr.Zero;
   Action<IntPtr> scanRoot=delegate(IntPtr root){
    if(root==IntPtr.Zero||defView!=IntPtr.Zero)return;
    IntPtr direct=FindWindowEx(root,IntPtr.Zero,"SHELLDLL_DefView",null);
    if(direct!=IntPtr.Zero){defView=direct;return;}
    EnumChildWindows(root,delegate(IntPtr ch,IntPtr p){
     if(Class(ch)=="SHELLDLL_DefView"){defView=ch;return false;}
     return true;
    },IntPtr.Zero);
   };
   scanRoot(FindWindow("Progman",null));
   if(defView==IntPtr.Zero){
    EnumWindows(delegate(IntPtr w,IntPtr p){
     string cls=Class(w);
     if(cls=="WorkerW"||cls=="Progman")scanRoot(w);
     return defView==IntPtr.Zero;
    },IntPtr.Zero);
   }
   if(defView==IntPtr.Zero)return IntPtr.Zero;
   IntPtr lv=FindWindowEx(defView,IntPtr.Zero,"SysListView32",null);
   return lv!=IntPtr.Zero?lv:defView;
  }
  internal static bool AreDesktopIconsVisible(){
   IntPtr lv=FindDesktopListView();
   return lv!=IntPtr.Zero&&IsWindowVisible(lv);
  }
  internal static bool SetDesktopIconsVisible(bool visible){
   IntPtr lv=FindDesktopListView();
   if(lv==IntPtr.Zero)return false;
   ShowWindow(lv,visible?5:0);
   InvalidateRect(lv,IntPtr.Zero,true);
   return true;
  }
  internal static System.Collections.Generic.List<IntPtr> FindTaskbars(){
   var list=new System.Collections.Generic.List<IntPtr>();
   IntPtr mainTb=FindWindow("Shell_TrayWnd",null);
   if(mainTb!=IntPtr.Zero)list.Add(mainTb);
   EnumWindows(delegate(IntPtr w,IntPtr p){
    if(Class(w)=="Shell_SecondaryTrayWnd"&&!list.Contains(w))list.Add(w);
    return true;
   },IntPtr.Zero);
   return list;
  }
  internal static bool AreTaskbarsVisible(){
   foreach(var h in FindTaskbars())if(IsWindowVisible(h))return true;
   return false;
  }
  internal static bool SetTaskbarsVisible(bool visible){
   var bars=FindTaskbars();
   if(bars.Count==0)return false;
   bool ok=false;
   foreach(var h in bars){
    if(ShowWindow(h,visible?5:0)||visible)ok=true;
    if(visible)InvalidateRect(h,IntPtr.Zero,true);
   }
   return ok;
  }
  internal static void ShowDesktop(){
   Type t=Type.GetTypeFromProgID("Shell.Application");object shell=null;
   try{shell=Activator.CreateInstance(t);t.InvokeMember("MinimizeAll",System.Reflection.BindingFlags.InvokeMethod,null,shell,null);}
   finally{if(shell!=null && Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);}
  }
  internal static readonly IntPtr HWND_BOTTOM=new IntPtr(1);
  internal static readonly IntPtr HWND_TOP=IntPtr.Zero;
  [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr hIcon);
  [DllImport("user32.dll")] internal static extern bool GetCursorPos(out POINT pt);
  [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vKey);
  [StructLayout(LayoutKind.Sequential)] internal struct BITMAPINFOHEADER {
   public uint biSize;
   public int biWidth, biHeight;
   public ushort biPlanes, biBitCount;
   public uint biCompression, biSizeImage;
   public int biXPelsPerMeter, biYPelsPerMeter;
   public uint biClrUsed, biClrImportant;
  }
  [StructLayout(LayoutKind.Sequential)] internal struct BITMAPINFO {
   public BITMAPINFOHEADER bmiHeader;
  }
  [DllImport("gdi32.dll")] internal static extern IntPtr CreateDIBSection(IntPtr hdc,ref BITMAPINFO pbmi,uint iUsage,out IntPtr ppvBits,IntPtr hSection,uint dwOffset);
  [DllImport("kernel32.dll",EntryPoint="RtlZeroMemory")] internal static extern void ZeroMemory(IntPtr dest,UIntPtr size);
  [DllImport("winmm.dll")] internal static extern uint timeBeginPeriod(uint period);
  [DllImport("winmm.dll")] internal static extern uint timeEndPeriod(uint period);
  [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(POINT pt);
  internal delegate IntPtr LowLevelMouseProc(int nCode,IntPtr wParam,IntPtr lParam);
  [StructLayout(LayoutKind.Sequential)] internal struct MSLLHOOKSTRUCT {
   public POINT pt;
   public uint mouseData, flags, time;
   public IntPtr dwExtraInfo;
  }
  [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr SetWindowsHookEx(int idHook,LowLevelMouseProc lpfn,IntPtr hMod,uint dwThreadId);
  [DllImport("user32.dll",SetLastError=true)] internal static extern bool UnhookWindowsHookEx(IntPtr hhk);
  [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hhk,int nCode,IntPtr wParam,IntPtr lParam);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string lpModuleName);

  internal static bool IsDesktopShellClass(string className){
   return className=="SysListView32"||className=="SHELLDLL_DefView"||className=="WorkerW"||className=="Progman";
  }

  internal static bool TryClassifyDesktopWindow(IntPtr hwnd,out IntPtr listView,out bool iconsVisible){
   listView=FindDesktopListView();
   iconsVisible=listView!=IntPtr.Zero&&IsWindowVisible(listView);
   if(hwnd==IntPtr.Zero||listView==IntPtr.Zero||Class(listView)!="SysListView32")return false;
   if(iconsVisible&&hwnd==listView)return true;
   // When Pure Wallpaper hides SysListView32, clicks land directly on SHELLDLL_DefView, WorkerW, or Progman owned by Explorer.
   string cls=Class(hwnd);
   if(!IsDesktopShellClass(cls))return false;
   IntPtr prog=FindWindow("Progman",null);
   if(prog==IntPtr.Zero)return false;
   uint expPid, hitPid;
   GetWindowThreadProcessId(prog,out expPid);
   GetWindowThreadProcessId(hwnd,out hitPid);
   if(hitPid!=expPid)return false;
   var def=GetParent(listView);
   return hwnd==def||(!iconsVisible&&(hwnd==GetParent(def)||hwnd==prog));
  }
 }
}
