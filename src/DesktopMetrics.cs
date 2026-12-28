using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

namespace DesktopZones {
 internal sealed class DesktopMetrics {
  [StructLayout(LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Unicode)] struct LOGFONT {
   public int Height,Width,Escapement,Orientation,Weight;
   public byte Italic,Underline,StrikeOut,CharSet,OutPrecision,ClipPrecision,Quality,PitchAndFamily;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string FaceName;
  }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SystemParametersInfoForDpi(uint action,uint size,ref LOGFONT font,uint flags,uint dpi);
  [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr w);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
  [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
  [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr VirtualAllocEx(IntPtr p,IntPtr address,UIntPtr size,uint allocation,uint protect);
  [DllImport("kernel32.dll")]static extern bool VirtualFreeEx(IntPtr p,IntPtr address,UIntPtr size,uint type);
  [DllImport("kernel32.dll")]static extern bool ReadProcessMemory(IntPtr p,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr read);
  [DllImport("kernel32.dll")]static extern bool WriteProcessMemory(IntPtr p,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr written);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr p);
  internal int StepX,StepY;
  internal Point Origin;
  internal float IconFontPixels=18,TitleFontPixels=20;
  internal string TitleFontName="SimHei";
  internal string FontName="Microsoft YaHei UI";
  internal bool GridAvailable;
  string statusChinese="桌面尚未就绪，正在等待重试";
  string statusEnglish="Waiting for the desktop. Retrying shortly.";
  internal bool GridEstimated;
  internal string Status {get{
   if(GridEstimated)return Ui.Text("网格吸附可用（暂用系统间距）","Grid snap ready using system spacing");
   if(GridAvailable)return Ui.Text("网格对齐可用","Grid snap ready");
   return Ui.Text(statusChinese,statusEnglish);
  }}
  internal int IconCount;
  DesktopMetrics Unavailable(string chinese,string english){
   statusChinese=chinese;
   statusEnglish=english;
   return this;
  }
  internal string Calibration;
  internal readonly List<Point> Positions=new List<Point>();
  internal readonly List<Rectangle> ItemBounds=new List<Rectangle>();
  internal int RowGap;
  internal static DesktopMetrics Read(){
   var m=new DesktopMetrics();Native.FindHost(false);var def=Native.FindWindowEx(Native.IconHost,IntPtr.Zero,"SHELLDLL_DefView",null);var view=Native.FindWindowEx(def,IntPtr.Zero,"SysListView32",null);
   if(view==IntPtr.Zero)return m.Unavailable("无法读取桌面网格；暂不吸附","Desktop grid unavailable. Snapping paused.");
   uint dpi=GetDpiForWindow(view);if(dpi<96)dpi=96;
   var lf=new LOGFONT();if(SystemParametersInfoForDpi(0x001F,(uint)Marshal.SizeOf(typeof(LOGFONT)),ref lf,0,dpi)){m.IconFontPixels=Math.Abs(lf.Height);m.FontName=lf.FaceName;}
   m.TitleFontPixels=m.IconFontPixels+2;
   IntPtr packed;
   if(Native.SendMessageTimeout(view,0x1033,IntPtr.Zero,IntPtr.Zero,2,400,out packed)==IntPtr.Zero)
    return m.Unavailable("读取网格超时；暂不吸附","Reading the desktop grid timed out. Snapping paused.");
   long bits=packed.ToInt64();m.StepX=(int)(bits&0xffff);m.StepY=(int)((bits>>16)&0xffff);
   if(m.StepX<20||m.StepY<20)return m.Unavailable("网格数据不可用；暂不吸附","Grid spacing unavailable. Snapping paused.");
   Native.RECT vr;
   if(!Native.GetWindowRect(view,out vr))return m.Unavailable("无法读取网格起点；暂不吸附","Could not read grid origin. Snapping paused.");
   m.Origin=new Point(vr.L,vr.T);
   // Read both the anchor and full icon+label bounds. The anchor is NOT the
   // cell boundary (on this desktop it is 17 px to the right of that boundary).
   IntPtr total;Native.SendMessageTimeout(view,0x1004,IntPtr.Zero,IntPtr.Zero,2,400,out total);int count=Math.Min(512,Math.Max(0,total.ToInt32()));
   uint pid;GetWindowThreadProcessId(view,out pid);IntPtr process=OpenProcess(0x0038,false,pid);IntPtr memory=IntPtr.Zero;
   bool completed=true;
   try{if(process!=IntPtr.Zero){memory=VirtualAllocEx(process,IntPtr.Zero,new UIntPtr(16),0x3000,0x04);if(memory!=IntPtr.Zero){for(int i=0;i<count;i++){
    IntPtr result;completed=Native.SendMessageTimeout(view,0x1010,new IntPtr(i),memory,2,400,out result)!=IntPtr.Zero;if(!completed)break;if(result==IntPtr.Zero)continue;
    var buffer=new byte[16];UIntPtr read;if(!ReadProcessMemory(process,memory,buffer,new UIntPtr(8),out read)||read.ToUInt64()!=8)continue;var position=new Point(vr.L+BitConverter.ToInt32(buffer,0),vr.T+BitConverter.ToInt32(buffer,4));
    Array.Clear(buffer,0,buffer.Length);if(!WriteProcessMemory(process,memory,buffer,new UIntPtr(16),out read))continue;
    completed=Native.SendMessageTimeout(view,0x100E,new IntPtr(i),memory,2,400,out result)!=IntPtr.Zero;if(!completed)break;
    if(result==IntPtr.Zero||!ReadProcessMemory(process,memory,buffer,new UIntPtr(16),out read)||read.ToUInt64()!=16)continue;
    var bounds=Rectangle.FromLTRB(vr.L+BitConverter.ToInt32(buffer,0),vr.T+BitConverter.ToInt32(buffer,4),vr.L+BitConverter.ToInt32(buffer,8),vr.T+BitConverter.ToInt32(buffer,12));
    if(bounds.Width<1||bounds.Height<1)continue;m.Positions.Add(position);m.ItemBounds.Add(bounds);
   }}}}
   finally{if(memory!=IntPtr.Zero&&completed)VirtualFreeEx(process,memory,UIntPtr.Zero,0x8000);if(process!=IntPtr.Zero)CloseHandle(process);}
   m.Calibrate();
   return m;
  }
  internal void Calibrate(){
   IconCount=Positions.Count;
   if(IconCount>=2){
    StepX=MeasuredPitch(Positions.Select(p=>p.X),StepX);
    StepY=MeasuredPitch(Positions.Select(p=>p.Y),StepY);
   }
   if(IconCount>0)Origin=BoundaryOrigin(Positions,ItemBounds,new Size(StepX,StepY),out RowGap);
   GridEstimated=IconCount<2||RowGap<8;
   Calibration="sampleCount="+IconCount+" boundaryOrigin="+Origin+" rowGap="+RowGap+" estimated="+GridEstimated;
   Positions.Clear();
   ItemBounds.Clear();
   GridAvailable=true;
  }
  static int Mod(int n,int d){return (n%d+d)%d;}
  static int Mode(IEnumerable<int> values){return values.GroupBy(n=>n).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).First().Key;}
  static int MeasuredPitch(IEnumerable<int> values,int fallback){var sorted=values.Distinct().OrderBy(n=>n).ToArray();var gaps=new List<int>();for(int i=1;i<sorted.Length;i++){int d=sorted[i]-sorted[i-1];if(d>=fallback*.8&&d<=fallback*1.2)gaps.Add(d);}return gaps.Count==0?fallback:Mode(gaps);}
  internal static Point BoundaryOrigin(IList<Point> positions,IList<Rectangle> bounds,Size step,out int gap){
   if(positions.Count==0||positions.Count!=bounds.Count)throw new ArgumentException("Missing icon calibration samples");
   int anchorX=Mode(positions.Select(p=>Mod(p.X,step.Width))),anchorY=Mode(positions.Select(p=>Mod(p.Y,step.Height)));
   var accepted=Enumerable.Range(0,positions.Count).Where(i=>Mod(positions[i].X,step.Width)==anchorX&&Mod(positions[i].Y,step.Height)==anchorY).ToArray();
   int leftOffset=Mode(accepted.Select(i=>bounds[i].Left-positions[i].X));
   int topOffset=accepted.Min(i=>bounds[i].Top-positions[i].Y),bottomOffset=accepted.Max(i=>bounds[i].Bottom-positions[i].Y);
   gap=step.Height-(bottomOffset-topOffset);
   int boundaryY=(int)Math.Round(anchorY+(bottomOffset+topOffset-step.Height)/2.0,MidpointRounding.AwayFromZero);
   // Horizontal bounds include the whole label cell. Vertical boundaries sit
   // halfway through the empty gap between the largest label row and the next.
   return new Point(Mod(anchorX+leftOffset,step.Width),Mod(boundaryY,step.Height));
  }
  internal Rectangle Snap(Rectangle local,Screen screen,bool resizing){
   var area=screen.WorkingArea;var global=new Rectangle(local.X+screen.Bounds.X,local.Y+screen.Bounds.Y,local.Width,local.Height);
   var result=SnapRectangle(global,area,Origin,new Size(StepX,StepY),resizing);
   result.Offset(-screen.Bounds.X,-screen.Bounds.Y);return result;
  }
  internal static Rectangle SnapRectangle(Rectangle r,Rectangle area,Point origin,Size step,bool resizing){
   if(step.Width<1||step.Height<1)return r;
   int minX=(int)Math.Ceiling((area.Left-origin.X)/(double)step.Width),maxX=(int)Math.Floor((area.Right-origin.X)/(double)step.Width);
   int minY=(int)Math.Ceiling((area.Top-origin.Y)/(double)step.Height),maxY=(int)Math.Floor((area.Bottom-origin.Y)/(double)step.Height);
   if(maxX-minX<1||maxY-minY<1)return r;
   int minCols=Math.Min(maxX-minX,Math.Max(1,(int)Math.Ceiling(area.Width*.06/step.Width))),minRows=Math.Min(maxY-minY,Math.Max(1,(int)Math.Ceiling(area.Height*.06/step.Height)));
   int cols=Math.Max(minCols,Math.Min(maxX-minX,(int)Math.Round(r.Width/(double)step.Width))),rows=Math.Max(minRows,Math.Min(maxY-minY,(int)Math.Round(r.Height/(double)step.Height)));
   int left=Math.Max(minX,Math.Min(maxX-(resizing?minCols:cols),(int)Math.Round((r.Left-origin.X)/(double)step.Width))),top=Math.Max(minY,Math.Min(maxY-(resizing?minRows:rows),(int)Math.Round((r.Top-origin.Y)/(double)step.Height)));
   if(resizing){int right=Math.Max(left+minCols,Math.Min(maxX,(int)Math.Round((r.Right-origin.X)/(double)step.Width))),bottom=Math.Max(top+minRows,Math.Min(maxY,(int)Math.Round((r.Bottom-origin.Y)/(double)step.Height)));cols=right-left;rows=bottom-top;}
   return new Rectangle(origin.X+left*step.Width,origin.Y+top*step.Height,cols*step.Width,rows*step.Height);
  }
  internal static bool IsDesktopBlankPoint(IntPtr listView,Point screenPt){
   if(listView==IntPtr.Zero||!Native.IsWindow(listView))return false;
   Native.RECT vr;
   if(!Native.GetWindowRect(listView,out vr))return false;
   if(!vr.Rect.Contains(screenPt))return false;
   uint pid;
   GetWindowThreadProcessId(listView,out pid);
   if(pid==0)return false;
   IntPtr process=OpenProcess(0x0038,false,pid);
   if(process==IntPtr.Zero)return false;
   IntPtr memory=IntPtr.Zero;
   bool completed=true;
   try{
    memory=VirtualAllocEx(process,IntPtr.Zero,new UIntPtr(32),0x3000,0x04);
    if(memory==IntPtr.Zero)return false;
    var buf=new byte[32];
    BitConverter.GetBytes(screenPt.X-vr.L).CopyTo(buf,0);
    BitConverter.GetBytes(screenPt.Y-vr.T).CopyTo(buf,4);
    UIntPtr written;
    if(!WriteProcessMemory(process,memory,buf,new UIntPtr(32),out written)||written.ToUInt64()!=32)return false;
    IntPtr hit;
    completed=Native.SendMessageTimeout(listView,0x1012,IntPtr.Zero,memory,2,180,out hit)!=IntPtr.Zero; // LVM_HITTEST
    if(!completed)return false;
    return hit.ToInt64()<0;
   }catch{return false;}
   finally{
    if(memory!=IntPtr.Zero&&completed)VirtualFreeEx(process,memory,UIntPtr.Zero,0x8000);
    CloseHandle(process);
   }
  }
  public override string ToString(){return Status+"; origin="+Origin+"; available="+GridAvailable;}
 }
 internal static class Startup {
  const string Key="Software\\Microsoft\\Windows\\CurrentVersion\\Run",Value="DesktopZones";
  internal static string Command {get{return "\""+Application.ExecutablePath+"\" --background";}}
  internal static bool Enabled {get{return StartupGuard.MainEnabled;}}
  internal static void Set(bool enabled){if(enabled)StartupGuard.InstallMain();else StartupGuard.DisableMain();using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key,true)){if(key==null)return;var current=key.GetValue(Value) as string;if(string.Equals(current,Command,StringComparison.OrdinalIgnoreCase))key.DeleteValue(Value,false);}}
 }
}
