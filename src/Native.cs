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
  internal static void ShowDesktop(){
   Type t=Type.GetTypeFromProgID("Shell.Application");object shell=null;
   try{shell=Activator.CreateInstance(t);t.InvokeMember("MinimizeAll",System.Reflection.BindingFlags.InvokeMethod,null,shell,null);}
   finally{if(shell!=null && Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);}
  }
 }
}
