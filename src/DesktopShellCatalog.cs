using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DesktopZones {
 internal sealed class ShellItemInfo {
  internal string ZoneId="";
  internal string DisplayName="";
  internal string FilePath="";
  internal string ParsingName="";
  internal bool IsDirectory;
  internal bool IsVirtual;
  internal bool IsPublicDesktop;
  internal bool CanMoveToPortal;
  internal bool SkipDesktopPosition;
  internal int DesktopX;
  internal int DesktopY;
  internal Rectangle ScreenBounds;
 }

 internal static class DesktopShellCatalog {
  internal const int MaxFolderItems=300;
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
  static extern IntPtr SHGetFileInfo(string pszPath,uint dwFileAttributes,ref SHFILEINFO psfi,uint cbFileInfo,uint uFlags);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
  static extern IntPtr SHGetFileInfo(IntPtr pidl,uint dwFileAttributes,ref SHFILEINFO psfi,uint cbFileInfo,uint uFlags);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
  static extern int SHParseDisplayName(string pszName,IntPtr pbc,out IntPtr ppidl,uint sfgaoIn,out uint psfgaoOut);
  [DllImport("ole32.dll")]
  static extern void CoTaskMemFree(IntPtr pv);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
  static extern void SHChangeNotify(int wEventId,uint uFlags,string dwItem1,string dwItem2);
  [DllImport("user32.dll",SetLastError=true)] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
  [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
  [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr VirtualAllocEx(IntPtr p,IntPtr address,UIntPtr size,uint allocation,uint protect);
  [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr p,IntPtr address,UIntPtr size,uint type);
  [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr p,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr read);
  [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr p,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr written);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr p);
  [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)]
  static extern int StrRetToBuf(IntPtr pstr,IntPtr pidl,StringBuilder pszBuf,uint cchBuf);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
  static extern int SHCreateItemFromParsingName(string pszPath,IntPtr pbc,ref Guid riid,out IShellItemCom ppv);

  [DllImport("gdi32.dll")]
  static extern int GetObject(IntPtr hgdiobj,int cbBuffer,out BITMAP lpvObject);
  [DllImport("gdi32.dll")]
  static extern int GetDIBits(IntPtr hdc,IntPtr hbmp,uint uStartScan,uint cScanLines,byte[] lpvBits,ref BITMAPINFO_FLAT lpbmi,uint uUsage);
  [DllImport("gdi32.dll")]
  static extern bool DeleteObject(IntPtr hObject);

  [StructLayout(LayoutKind.Sequential)]
  struct BITMAP {
   public int bmType, bmWidth, bmHeight, bmWidthBytes;
   public short bmPlanes, bmBitsPixel;
   public IntPtr bmBits;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct BITMAPINFO_FLAT {
   public uint biSize;
   public int biWidth, biHeight;
   public short biPlanes, biBitCount;
   public uint biCompression, biSizeImage;
   public int biXPelsPerMeter, biYPelsPerMeter;
   public uint biClrUsed, biClrImportant;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct SHELL_SIZE { public int cx, cy; }
  [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IShellItemImageFactoryCom {
   [PreserveSig] int GetImage(SHELL_SIZE size,int flags,out IntPtr phbm);
  }

  [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IShellItemCom {
   [PreserveSig] int BindToHandler(IntPtr pbc,ref Guid bhid,ref Guid riid,out IntPtr ppv);
   [PreserveSig] int GetParent(out IShellItemCom ppsi);
   [PreserveSig] int GetDisplayName(uint sigdnName,out IntPtr ppszName);
   [PreserveSig] int GetAttributes(uint sfgaoMask,out uint psfgaoAttribs);
   [PreserveSig] int Compare(IShellItemCom psi,uint hint,out int piOrder);
  }
  [ComImport,Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IFileOperationCom {
   [PreserveSig] int Advise(IntPtr pfops,out uint pdwCookie);
   [PreserveSig] int Unadvise(uint dwCookie);
   [PreserveSig] int SetOperationFlags(uint dwOperationFlags);
   [PreserveSig] int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string pszMessage);
   [PreserveSig] int SetProgressDialog(IntPtr popd);
   [PreserveSig] int SetProperties(IntPtr pproparray);
   [PreserveSig] int SetOwnerWindow(IntPtr hwndOwner);
   [PreserveSig] int ApplyPropertiesToItem(IShellItemCom psiItem);
   [PreserveSig] int ApplyPropertiesToItems(IntPtr punkItems);
   [PreserveSig] int RenameItem(IShellItemCom psiItem,[MarshalAs(UnmanagedType.LPWStr)] string pszNewName,IntPtr pfopsItem);
   [PreserveSig] int RenameItems(IntPtr pUnkItems,[MarshalAs(UnmanagedType.LPWStr)] string pszNewName);
   [PreserveSig] int MoveItem(IShellItemCom psiItem,IShellItemCom psiDestinationFolder,[MarshalAs(UnmanagedType.LPWStr)] string pszNewName,IntPtr pfopsItem);
   [PreserveSig] int MoveItems(IntPtr punkItems,IShellItemCom psiDestinationFolder);
   [PreserveSig] int CopyItem(IShellItemCom psiItem,IShellItemCom psiDestinationFolder,[MarshalAs(UnmanagedType.LPWStr)] string pszNewName,IntPtr pfopsItem);
   [PreserveSig] int CopyItems(IntPtr punkItems,IShellItemCom psiDestinationFolder);
   [PreserveSig] int DeleteItem(IShellItemCom psiItem,IntPtr pfopsItem);
   [PreserveSig] int DeleteItems(IntPtr punkItems);
   [PreserveSig] int NewItem(IShellItemCom psiDestinationFolder,uint dwFileAttributes,[MarshalAs(UnmanagedType.LPWStr)] string pszName,[MarshalAs(UnmanagedType.LPWStr)] string pszTemplateName,IntPtr pfopsItem);
   [PreserveSig] int PerformOperations();
   [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool pfAnyOperationsAborted);
  }

  internal sealed class ShellMovePair {
   internal string SourcePath;
   internal string DestPath;
   internal bool IsDirectory;
   internal bool Copy;
   internal bool Succeeded;
   internal string Error;
   internal object Tag;
  }

  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct SHFILEINFO {
   public IntPtr hIcon;
   public int iIcon;
   public uint dwAttributes;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string szDisplayName;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string szTypeName;
  }

  const uint SHGFI_ICON=0x000000100;
  const uint SHGFI_LARGEICON=0x000000000;
  const uint SHGFI_SMALLICON=0x000000001;
  const uint SHGFI_PIDL=0x000000008;
  const uint SHGFI_USEFILEATTRIBUTES=0x000000010;
  const uint SHGFI_DISPLAYNAME=0x000000200;

  internal static bool IsSafePortalFolder(string path,out string reason){
   reason=null;
   if(string.IsNullOrWhiteSpace(path)){
    reason=Ui.Text("请选择一个有效的本地文件夹路径。","Please select a valid local folder path.");
    return false;
   }
   string clean=path.Trim();
   if(clean.StartsWith("\\\\")){
    reason=Ui.Text("暂不支持网络共享（UNC）目录，以防断网时桌面卡顿。","Network UNC paths are disabled to prevent UI stalls.");
    return false;
   }
   string full;
   try{full=Path.GetFullPath(clean).TrimEnd('\\');}
   catch(Exception ex){reason=ex.Message;return false;}
   if(full.Length<=2&&full.EndsWith(":")){
    reason=Ui.Text("禁止直接绑定磁盘根目录，请选择子文件夹。","Cannot bind a drive root directly. Choose a subfolder.");
    return false;
   }
   string root=Path.GetPathRoot(full);
   if(!string.IsNullOrEmpty(root)&&string.Equals(full+"\\",root,StringComparison.OrdinalIgnoreCase)){
    reason=Ui.Text("禁止直接绑定磁盘根目录，请选择子文件夹。","Cannot bind a drive root directly. Choose a subfolder.");
    return false;
   }
   string winDir=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
   string pfDir=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\');
   string pf86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).TrimEnd('\\');
   if(IsSameOrChildPath(full,winDir)||IsSameOrChildPath(full,pfDir)||(!string.IsNullOrEmpty(pf86)&&IsSameOrChildPath(full,pf86))){
    reason=Ui.Text("禁止绑定系统目录或程序安装目录。","Cannot bind Windows or Program Files directories.");
    return false;
   }
   return true;
  }

  static bool IsSameOrChildPath(string path,string parent){
   if(string.IsNullOrWhiteSpace(parent))return false;
   string p=parent.TrimEnd('\\');
   return string.Equals(path,p,StringComparison.OrdinalIgnoreCase)
    ||path.StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase);
  }

  internal static List<ShellItemInfo> EnumerateFolder(string folderPath,int maxItems,out bool truncated){
   truncated=false;
   var result=new List<ShellItemInfo>();
   string reason;
   if(!IsSafePortalFolder(folderPath,out reason)||!Directory.Exists(folderPath))return result;
   int cap=Math.Max(1,Math.Min(MaxFolderItems,maxItems));
   try{
    var dirs=Directory.GetDirectories(folderPath).OrderBy(d=>Path.GetFileName(d),StringComparer.CurrentCultureIgnoreCase);
    foreach(var d in dirs){
     if(IsHiddenOrSystemEntry(d,true))continue;
     if(result.Count>=cap){truncated=true;return result;}
     result.Add(new ShellItemInfo{
      DisplayName=Path.GetFileName(d),
      FilePath=d,
      ParsingName=d,
      IsDirectory=true,
      CanMoveToPortal=true
     });
    }
    var files=Directory.GetFiles(folderPath).OrderBy(f=>Path.GetFileName(f),StringComparer.CurrentCultureIgnoreCase);
    foreach(var f in files){
     string fn=Path.GetFileName(f);
     if(string.Equals(fn,"desktop.ini",StringComparison.OrdinalIgnoreCase)
        ||string.Equals(fn,"thumbs.db",StringComparison.OrdinalIgnoreCase)
        ||fn.StartsWith("~$"))continue;
     if(IsHiddenOrSystemEntry(f,false))continue;
     if(result.Count>=cap){truncated=true;return result;}
     string ext=Path.GetExtension(f);
     string disp=(string.Equals(ext,".lnk",StringComparison.OrdinalIgnoreCase)||string.Equals(ext,".url",StringComparison.OrdinalIgnoreCase))
      ?Path.GetFileNameWithoutExtension(f):fn;
     result.Add(new ShellItemInfo{
      DisplayName=disp,
      FilePath=f,
      ParsingName=f,
      IsDirectory=false,
      CanMoveToPortal=true
     });
    }
   }catch{}
   return result;
  }

  static bool IsHiddenOrSystemEntry(string path,bool isDir){
   try{
    var attr=File.GetAttributes(path);
    return (attr&(FileAttributes.Hidden|FileAttributes.System))!=0;
   }catch{return false;}
  }

  static Bitmap TryExtractHighResBitmap(string parsingOrPath,int px){
   if(string.IsNullOrWhiteSpace(parsingOrPath)||px<=32)return null;
   IntPtr unk=IntPtr.Zero;
   IntPtr hbm=IntPtr.Zero;
   try{
    Guid iid=typeof(IShellItemImageFactoryCom).GUID;
    if(SHCreateItemFromParsingName(parsingOrPath,IntPtr.Zero,ref iid,out unk)!=0||unk==IntPtr.Zero)return null;
    var factory=(IShellItemImageFactoryCom)Marshal.GetObjectForIUnknown(unk);
    int fetchPx=Math.Max(px,256);
    if(factory.GetImage(new SHELL_SIZE{cx=fetchPx,cy=fetchPx},0x00,out hbm)!=0||hbm==IntPtr.Zero){
     if(factory.GetImage(new SHELL_SIZE{cx=px,cy=px},0x00,out hbm)!=0||hbm==IntPtr.Zero)return null;
    }
    BITMAP bm;
    if(GetObject(hbm,Marshal.SizeOf(typeof(BITMAP)),out bm)==0||bm.bmWidth<=0||bm.bmHeight<=0)return null;
    int w=bm.bmWidth, h=bm.bmHeight;
    var bmi=new BITMAPINFO_FLAT{
     biSize=(uint)Marshal.SizeOf(typeof(BITMAPINFO_FLAT)),
     biWidth=w,biHeight=-h,biPlanes=1,biBitCount=32,biCompression=0
    };
    var buf=new byte[w*h*4];
    IntPtr hdc=Native.GetDC(IntPtr.Zero);
    int scan=0;
    try{scan=GetDIBits(hdc,hbm,0,(uint)h,buf,ref bmi,0);}
    finally{Native.ReleaseDC(IntPtr.Zero,hdc);}
    if(scan==0)return null;
    bool hasAlpha=false;
    for(int i=3;i<buf.Length;i+=4){if(buf[i]!=0){hasAlpha=true;break;}}
    if(!hasAlpha)return null;
    using(var straightSrc=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
     var bd=straightSrc.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
     try{
      for(int y=0;y<h;y++){
       Marshal.Copy(buf,y*w*4,IntPtr.Add(bd.Scan0,y*bd.Stride),w*4);
      }
     }finally{straightSrc.UnlockBits(bd);}
     var crisp=new Bitmap(px,px,PixelFormat.Format32bppPArgb);
     using(var g=Graphics.FromImage(crisp)){
      g.CompositingMode=CompositingMode.SourceCopy;
      g.CompositingQuality=CompositingQuality.HighQuality;
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;
      g.SmoothingMode=SmoothingMode.HighQuality;
      g.PixelOffsetMode=PixelOffsetMode.HighQuality;
      g.DrawImage(straightSrc,new Rectangle(0,0,px,px),new Rectangle(0,0,w,h),GraphicsUnit.Pixel);
     }
     return crisp;
    }
   }catch{
    return null;
   }finally{
    if(hbm!=IntPtr.Zero)DeleteObject(hbm);
    if(unk!=IntPtr.Zero)Marshal.Release(unk);
   }
  }

  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
  static extern int SHCreateItemFromParsingName(string pszPath,IntPtr pbc,ref Guid riid,out IntPtr ppv);

  internal static Bitmap ExtractIconBitmap(ShellItemInfo item,bool large,int desiredPx=0){
   if(item==null)return null;
   if(large&&desiredPx>32){
    string target=item.IsVirtual?item.ParsingName:item.FilePath;
    var hi=TryExtractHighResBitmap(target,desiredPx);
    if(hi!=null)return hi;
   }
   IntPtr hIcon=IntPtr.Zero;
   IntPtr pidl=IntPtr.Zero;
   try{
    var shfi=new SHFILEINFO();
    uint flags=SHGFI_ICON|(large?SHGFI_LARGEICON:SHGFI_SMALLICON);
    if(item.IsVirtual&&!string.IsNullOrWhiteSpace(item.ParsingName)){
     uint sfgao;
     if(SHParseDisplayName(item.ParsingName,IntPtr.Zero,out pidl,0,out sfgao)==0&&pidl!=IntPtr.Zero){
      SHGetFileInfo(pidl,0,ref shfi,(uint)Marshal.SizeOf(typeof(SHFILEINFO)),flags|SHGFI_PIDL);
      hIcon=shfi.hIcon;
     }
    }else if(!string.IsNullOrWhiteSpace(item.FilePath)){
     SHGetFileInfo(item.FilePath,0,ref shfi,(uint)Marshal.SizeOf(typeof(SHFILEINFO)),flags);
     hIcon=shfi.hIcon;
     if(hIcon==IntPtr.Zero){
      uint attr=item.IsDirectory?0x10u:0x80u;
      SHGetFileInfo(item.FilePath,attr,ref shfi,(uint)Marshal.SizeOf(typeof(SHFILEINFO)),flags|SHGFI_USEFILEATTRIBUTES);
      hIcon=shfi.hIcon;
     }
    }
    if(hIcon==IntPtr.Zero)return null;
    using(var ico=Icon.FromHandle(hIcon)){
     return ico.ToBitmap();
    }
   }catch{
    return null;
   }finally{
    if(hIcon!=IntPtr.Zero)Native.DestroyIcon(hIcon);
    if(pidl!=IntPtr.Zero)CoTaskMemFree(pidl);
   }
  }

  internal static bool OpenItem(ShellItemInfo item,out string error){
   error=null;
   if(item==null){error="Empty item";return false;}
   string target=!string.IsNullOrWhiteSpace(item.FilePath)?item.FilePath:item.ParsingName;
   if(string.IsNullOrWhiteSpace(target)){error="Missing target";return false;}
   try{
    if(item.IsVirtual&&target.StartsWith("::")){
     Process.Start(new ProcessStartInfo("explorer.exe","shell:::"+target){UseShellExecute=true});
    }else{
     Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
    }
    return true;
   }catch(Exception ex){
    error=ex.Message;
    return false;
   }
  }

  internal static List<ShellItemInfo> CaptureDesktopItems(){
   var items=new List<ShellItemInfo>();
   IntPtr view=Native.FindDesktopListView();
   if(view==IntPtr.Zero)return items;

   Native.RECT vr;
   Native.GetWindowRect(view,out vr);
   IntPtr totalPtr;
   if(Native.SendMessageTimeout(view,0x1004,IntPtr.Zero,IntPtr.Zero,2,400,out totalPtr)==IntPtr.Zero)return items;
   int count=Math.Min(512,Math.Max(0,totalPtr.ToInt32()));
   if(count==0)return items;

   uint pid;
   GetWindowThreadProcessId(view,out pid);
   IntPtr proc=OpenProcess(0x0038,false,pid);
   if(proc==IntPtr.Zero)return items;

   // Build candidate lookup from user Desktop and Public Desktop
   string userDesk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
   string pubDesk=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
   var userEntries=CollectDesktopDirectoryEntries(userDesk,false);
   var pubEntries=CollectDesktopDirectoryEntries(pubDesk,true);
   var usedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

   IntPtr remotePos=IntPtr.Zero, remoteLvItem=IntPtr.Zero, remoteText=IntPtr.Zero;
   bool safeFree=true;
   try{
    remotePos=VirtualAllocEx(proc,IntPtr.Zero,new UIntPtr(16),0x3000,0x04);
    remoteLvItem=VirtualAllocEx(proc,IntPtr.Zero,new UIntPtr(96),0x3000,0x04);
    remoteText=VirtualAllocEx(proc,IntPtr.Zero,new UIntPtr(520),0x3000,0x04);
    if(remotePos==IntPtr.Zero||remoteLvItem==IntPtr.Zero||remoteText==IntPtr.Zero)return items;

    var posBuf=new byte[16];
    var textBuf=new byte[520];
    // 64-bit LVITEMW layout: mask(0)=1, pszText(24)=remoteText, cchTextMax(32)=260
    var lvItemBuf=new byte[96];

    for(int i=0;i<count;i++){
     IntPtr res;
     if(Native.SendMessageTimeout(view,0x1010,new IntPtr(i),remotePos,2,400,out res)==IntPtr.Zero){safeFree=false;break;}
     if(res==IntPtr.Zero)continue;
     UIntPtr read;
     if(!ReadProcessMemory(proc,remotePos,posBuf,new UIntPtr(8),out read)||read.ToUInt64()!=8)continue;
     int anchorX=vr.L+BitConverter.ToInt32(posBuf,0);
     int anchorY=vr.T+BitConverter.ToInt32(posBuf,4);

     Array.Clear(posBuf,0,posBuf.Length);
     if(!WriteProcessMemory(proc,remotePos,posBuf,new UIntPtr(16),out read))continue;
     if(Native.SendMessageTimeout(view,0x100E,new IntPtr(i),remotePos,2,400,out res)==IntPtr.Zero){safeFree=false;break;}
     if(res==IntPtr.Zero||!ReadProcessMemory(proc,remotePos,posBuf,new UIntPtr(16),out read)||read.ToUInt64()!=16)continue;
     var bounds=Rectangle.FromLTRB(
      vr.L+BitConverter.ToInt32(posBuf,0),
      vr.T+BitConverter.ToInt32(posBuf,4),
      vr.L+BitConverter.ToInt32(posBuf,8),
      vr.T+BitConverter.ToInt32(posBuf,12));

     Array.Clear(lvItemBuf,0,lvItemBuf.Length);
     BitConverter.GetBytes(1).CopyTo(lvItemBuf,0); // LVIF_TEXT
     BitConverter.GetBytes(remoteText.ToInt64()).CopyTo(lvItemBuf,24);
     BitConverter.GetBytes(260).CopyTo(lvItemBuf,32);
     Array.Clear(textBuf,0,textBuf.Length);
     if(!WriteProcessMemory(proc,remoteText,textBuf,new UIntPtr(520),out read))continue;
     if(!WriteProcessMemory(proc,remoteLvItem,lvItemBuf,new UIntPtr(96),out read))continue;
     if(Native.SendMessageTimeout(view,0x1073,new IntPtr(i),remoteLvItem,2,400,out res)==IntPtr.Zero){safeFree=false;break;}
     if(!ReadProcessMemory(proc,remoteText,textBuf,new UIntPtr(520),out read))continue;

     string label=ReadNullTerminatedUnicode(textBuf);
     if(string.IsNullOrWhiteSpace(label))continue;

     var matched=MatchDesktopEntry(label,userEntries,pubEntries,usedPaths);
     matched.DesktopX=anchorX-vr.L;
     matched.DesktopY=anchorY-vr.T;
     matched.ScreenBounds=bounds;
     items.Add(matched);
    }
   }finally{
    if(safeFree){
     if(remotePos!=IntPtr.Zero)VirtualFreeEx(proc,remotePos,UIntPtr.Zero,0x8000);
     if(remoteLvItem!=IntPtr.Zero)VirtualFreeEx(proc,remoteLvItem,UIntPtr.Zero,0x8000);
     if(remoteText!=IntPtr.Zero)VirtualFreeEx(proc,remoteText,UIntPtr.Zero,0x8000);
    }
    CloseHandle(proc);
   }
   return items;
  }

  internal static bool IsItemInsideZone(Rectangle zoneAbs,Rectangle itemBounds){
   if(zoneAbs.Width<=0||zoneAbs.Height<=0||itemBounds.Width<=0||itemBounds.Height<=0)return false;
   var c=new Point(itemBounds.X+itemBounds.Width/2,itemBounds.Y+itemBounds.Height/2);
   if(zoneAbs.Contains(c))return true;
   var inter=Rectangle.Intersect(zoneAbs,itemBounds);
   if(inter.Width<=0||inter.Height<=0)return false;
   double interArea=(double)inter.Width*inter.Height;
   double itemArea=(double)itemBounds.Width*itemBounds.Height;
   return itemArea>0&&(interArea/itemArea)>=0.40;
  }

  internal static List<ShellItemInfo> CaptureZoneItems(Zone zone,Screen screen){
   var list=new List<ShellItemInfo>();
   if(zone==null||screen==null)return list;
   var zr=zone.Pixels(screen);
   // Translate working-area-relative pixels to absolute virtual screen coordinates.
   var zoneAbs=new Rectangle(screen.Bounds.X+zr.X,screen.Bounds.Y+zr.Y,zr.Width,zr.Height);
   foreach(var it in CaptureDesktopItems()){
    if(IsItemInsideZone(zoneAbs,it.ScreenBounds)){
     it.ZoneId=zone.Id;
     list.Add(it);
    }
   }
   return list;
  }

  internal static void NotifyDesktopItemChanged(bool isDir,bool created,string path){
   try{
    int ev=created?(isDir?0x00000008:0x00000002):(isDir?0x00000010:0x00000004);
    SHChangeNotify(ev,0x0005|0x3000,path,null); // SHCNF_PATHW | SHCNF_FLUSHNOWAIT
   }catch{}
  }

  internal static void NotifyDesktopUpdated(){
   try{
    string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    if(!string.IsNullOrEmpty(desk))SHChangeNotify(0x00001000,0x0005|0x1000,desk,null); // SHCNE_UPDATEDIR | SHCNF_FLUSH
    string pub=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    if(!string.IsNullOrEmpty(pub)&&!string.Equals(pub,desk,StringComparison.OrdinalIgnoreCase)){
     SHChangeNotify(0x00001000,0x0005|0x1000,pub,null);
    }
   }catch{}
  }

  static bool IsAccessDeniedException(Exception ex){
   if(ex is UnauthorizedAccessException||ex is System.Security.SecurityException)return true;
   if(ex is IOException&&ex.HResult==-2147024891)return true; // E_ACCESSDENIED
   return false;
  }

  internal static int MoveItemsWithShellFallback(IList<ShellMovePair> pairs,IntPtr ownerHwnd,out string firstError){
   firstError=null;
   if(pairs==null||pairs.Count==0)return 0;
   var needsShell=new List<ShellMovePair>();
   int succeeded=0;

   // Fast managed move first; queue ACL-protected items (e.g. Public Desktop) for one batched UAC-capable Shell call.
   foreach(var p in pairs){
    if(p==null||string.IsNullOrWhiteSpace(p.SourcePath)||string.IsNullOrWhiteSpace(p.DestPath))continue;
    p.Succeeded=false;p.Error=null;
    bool isDir=Directory.Exists(p.SourcePath);
    bool isFile=!isDir&&File.Exists(p.SourcePath);
    if(!isDir&&!isFile){
     p.Error="Source path not found";
     if(firstError==null)firstError=p.Error;
     continue;
    }
    p.IsDirectory=isDir;
    string destDir=Path.GetDirectoryName(p.DestPath);
    if(string.IsNullOrEmpty(destDir)){
     p.Error="Invalid destination folder";
     if(firstError==null)firstError=p.Error;
     continue;
    }
    try{
      if(string.Equals(Path.GetFullPath(p.SourcePath),Path.GetFullPath(p.DestPath),StringComparison.OrdinalIgnoreCase)||
         (isDir&&IsSameOrChildPath(Path.GetFullPath(p.DestPath),Path.GetFullPath(p.SourcePath)))){
       throw new IOException(Ui.Text("不能将项目放入自身或其子目录。","An item cannot be transferred into itself or a descendant."));
      }
      if(File.Exists(p.DestPath)||Directory.Exists(p.DestPath))throw new IOException(Ui.Text("目标名称已被占用。","The destination already exists."));
      if(!Directory.Exists(destDir))Directory.CreateDirectory(destDir);
      if(isDir&&(p.Copy||!string.Equals(Path.GetPathRoot(p.SourcePath),Path.GetPathRoot(p.DestPath),StringComparison.OrdinalIgnoreCase))){
       needsShell.Add(p);
       continue;
      }
      if(isDir)Directory.Move(p.SourcePath,p.DestPath);
      else if(p.Copy)File.Copy(p.SourcePath,p.DestPath,false);
      else File.Move(p.SourcePath,p.DestPath);
     p.Succeeded=true;
     succeeded++;
    }catch(Exception ex){
     if(IsAccessDeniedException(ex)){
      needsShell.Add(p);
     }else{
      p.Error=ex.Message;
      if(firstError==null)firstError=ex.Message;
     }
    }
   }

   if(needsShell.Count>0){
    string shellErr;
    succeeded+=TryShellMoveBatch(needsShell,ownerHwnd,out shellErr);
    if(shellErr!=null&&firstError==null)firstError=shellErr;
   }
   return succeeded;
  }

  internal static int TryShellMoveBatch(IList<ShellMovePair> pairs,IntPtr ownerHwnd,out string error){
   error=null;
   if(pairs==null||pairs.Count==0)return 0;
   var createdItems=new List<object>();
   IFileOperationCom fo=null;
   try{
    Type foType=Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09"));
    if(foType==null){error="Shell IFileOperation unavailable";return 0;}
    fo=(IFileOperationCom)Activator.CreateInstance(foType);
    // Keep collision prompts enabled so a concurrently created destination is not overwritten silently.
    fo.SetOperationFlags(0x00000200u|0x00800000u|0x00040000u);
    if(ownerHwnd!=IntPtr.Zero)fo.SetOwnerWindow(ownerHwnd);

    Guid iidItem=typeof(IShellItemCom).GUID;
    var queued=new List<ShellMovePair>();
    foreach(var p in pairs){
     if(p==null||string.IsNullOrWhiteSpace(p.SourcePath)||string.IsNullOrWhiteSpace(p.DestPath))continue;
     string destDir=Path.GetDirectoryName(p.DestPath);
     string newName=Path.GetFileName(p.DestPath);
     if(string.IsNullOrEmpty(destDir)||string.IsNullOrEmpty(newName))continue;
     try{if(!Directory.Exists(destDir))Directory.CreateDirectory(destDir);}catch{}
     IShellItemCom siSrc,siDst;
     int hSrc=SHCreateItemFromParsingName(p.SourcePath,IntPtr.Zero,ref iidItem,out siSrc);
     int hDst=SHCreateItemFromParsingName(destDir,IntPtr.Zero,ref iidItem,out siDst);
     if(siSrc!=null)createdItems.Add(siSrc);
     if(siDst!=null)createdItems.Add(siDst);
     if(hSrc!=0||hDst!=0||siSrc==null||siDst==null){
      p.Error="Shell item creation failed (0x"+hSrc.ToString("X")+"/0x"+hDst.ToString("X")+")";
      if(error==null)error=p.Error;
      continue;
     }
     int hMove=p.Copy?fo.CopyItem(siSrc,siDst,newName,IntPtr.Zero):fo.MoveItem(siSrc,siDst,newName,IntPtr.Zero);
     if(hMove==0){
      queued.Add(p);
     }else{
      p.Error="MoveItem failed (0x"+hMove.ToString("X")+")";
      if(error==null)error=p.Error;
     }
    }

    if(queued.Count==0)return 0;
    int hrPerf=fo.PerformOperations();
    bool aborted=false;
    fo.GetAnyOperationsAborted(out aborted);

    int moved=0;
    foreach(var p in queued){
     bool destExists=p.IsDirectory?Directory.Exists(p.DestPath):File.Exists(p.DestPath);
     bool srcGone=p.IsDirectory?!Directory.Exists(p.SourcePath):!File.Exists(p.SourcePath);
     if(destExists&&(p.Copy?(!aborted&&hrPerf==0&&!srcGone):srcGone)){
      p.Succeeded=true;
      moved++;
     }else{
      p.Error=aborted
       ?Ui.Text("用户已取消管理员授权或文件操作被中止。","Administrator confirmation or file move was cancelled.")
       :("Shell move failed (0x"+hrPerf.ToString("X")+")");
      if(error==null)error=p.Error;
     }
    }
    return moved;
   }catch(Exception ex){
    error=ex.Message;
    return 0;
   }finally{
    foreach(var obj in createdItems){
     try{Marshal.ReleaseComObject(obj);}catch{}
    }
    if(fo!=null){
     try{Marshal.ReleaseComObject(fo);}catch{}
    }
   }
  }

  [ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
  interface IShellWindowsCom {
   int get_Count();
   object Item(object index);
   object _NewEnum();
   void Register(object pid,int hwnd,int swClass,out int plCookie);
   void RegisterPending(int lThreadId,ref object pvarloc,ref object pvarlocRoot,int swClass,out int plCookie);
   void Revoke(int lCookie);
   void OnNavigate(int lCookie,ref object pvarloc);
   void OnActivated(int lCookie,bool fActive);
   [return:MarshalAs(UnmanagedType.IDispatch)]
   object FindWindowSW(ref object pvarloc,ref object pvarlocRoot,int swClass,out int pHWND,int swfwOptions);
  }
  [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IServiceProviderCom {
   [PreserveSig] int QueryService(ref Guid guidService,ref Guid riid,[MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);
  }
  [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IShellBrowserCom {
   void GetWindow(out IntPtr phwnd);
   void ContextSensitiveHelp(bool fEnterMode);
   void InsertMenusSB(IntPtr hmenuShared,IntPtr lpMenuWidths);
   void SetMenuSB(IntPtr hmenuShared,IntPtr holemenuRes,IntPtr hwndActiveObject);
   void RemoveMenusSB(IntPtr hmenuShared);
   void SetStatusTextSB([MarshalAs(UnmanagedType.LPWStr)] string pszStatusText);
   void EnableModelessSB(bool fEnable);
   void TranslateAcceleratorSB(IntPtr pmsg,ushort wID);
   void BrowseObject(IntPtr pidl,uint wFlags);
   void GetViewStateStream(uint grfMode,out object ppStrm);
   void GetControlWindow(uint id,out IntPtr phwnd);
   void SendControlMsg(uint id,uint uMsg,IntPtr wParam,IntPtr lParam,out IntPtr pret);
   void QueryActiveShellView([MarshalAs(UnmanagedType.Interface)] out object ppshv);
  }
  [ComImport,Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IFolderView2Com {
   [PreserveSig] int GetCurrentViewMode(out uint pViewMode);
   [PreserveSig] int SetCurrentViewMode(uint ViewMode);
   [PreserveSig] int GetFolder(ref Guid riid,[MarshalAs(UnmanagedType.IUnknown)] out object ppv);
   [PreserveSig] int Item(int iItemIndex,out IntPtr ppidl);
   [PreserveSig] int ItemCount(uint uFlags,out int pcItems);
   [PreserveSig] int Items(uint uFlags,ref Guid riid,[MarshalAs(UnmanagedType.IUnknown)] out object ppv);
   [PreserveSig] int GetSelectionMarkedItem(out int piItem);
   [PreserveSig] int GetFocusedItem(out int piItem);
   [PreserveSig] int GetItemPosition(IntPtr pidl,out COMPOINT ppt);
   [PreserveSig] int GetSpacing(out COMPOINT ppt);
   [PreserveSig] int GetDefaultSpacing(out COMPOINT ppt);
   [PreserveSig] int GetAutoArrange();
   [PreserveSig] int SelectItem(int iItem,uint dwFlags);
   [PreserveSig] int SelectAndPositionItems(uint cidl,[MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] IntPtr[] apidl,[MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] COMPOINT[] apt,uint dwFlags);
  }
  [ComImport,Guid("000214E6-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IShellFolderCom {
   [PreserveSig] int ParseDisplayName(IntPtr hwnd,IntPtr pbc,[MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName,out uint pchEaten,out IntPtr ppidl,ref uint pdwAttributes);
   [PreserveSig] int EnumObjects(IntPtr hwnd,uint grfFlags,out IntPtr ppenumIDList);
   [PreserveSig] int BindToObject(IntPtr pidl,IntPtr pbc,ref Guid riid,out IntPtr ppv);
   [PreserveSig] int BindToStorage(IntPtr pidl,IntPtr pbc,ref Guid riid,out IntPtr ppv);
   [PreserveSig] int CompareIDs(IntPtr lParam,IntPtr pidl1,IntPtr pidl2);
   [PreserveSig] int CreateViewObject(IntPtr hwndOwner,ref Guid riid,out IntPtr ppv);
   [PreserveSig] int GetAttributesOf(uint cidl,[MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl,ref uint rgfInOut);
   [PreserveSig] int GetUIObjectOf(IntPtr hwndOwner,uint cidl,[MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl,ref Guid riid,IntPtr rgfReserved,out IntPtr ppv);
   [PreserveSig] int GetDisplayNameOf(IntPtr pidl,uint uFlags,IntPtr pName);
  }
  [StructLayout(LayoutKind.Sequential)] struct COMPOINT { public int X; public int Y; }

  static bool TryPositionViaFolderView(IList<IconRestoreTarget> targets,out int matchedCount,out int applied,out bool autoArrange){
   matchedCount=0;applied=0;autoArrange=false;
   var allPidls=new List<IntPtr>();
   var shellObjects=new List<object>();
   IntPtr srMem=IntPtr.Zero;
   try{
    Type swType=Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"));
    if(swType==null)return false;
    var sw=(IShellWindowsCom)Activator.CreateInstance(swType);
    shellObjects.Add(sw);
    object loc=null,root=null;
    int hwnd;
    object disp=sw.FindWindowSW(ref loc,ref root,8 /*SWC_DESKTOP*/,out hwnd,1 /*SWFO_NEEDDISPATCH*/);
    if(disp==null)return false;
    shellObjects.Add(disp);
    var sp=(IServiceProviderCom)disp;
    Guid sidTop=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
    Guid iidSB=typeof(IShellBrowserCom).GUID;
    object sbObj;
    if(sp.QueryService(ref sidTop,ref iidSB,out sbObj)!=0||sbObj==null)return false;
    shellObjects.Add(sbObj);
    object svObj;
    ((IShellBrowserCom)sbObj).QueryActiveShellView(out svObj);
    if(svObj!=null)shellObjects.Add(svObj);
    var fv=svObj as IFolderView2Com;
    if(fv==null)return false;
    if(fv.GetAutoArrange()==0){autoArrange=true;return true;}
    int cnt;
    if(fv.ItemCount(0,out cnt)!=0||cnt<=0)return false;
    Guid iidSF=typeof(IShellFolderCom).GUID;
    object sfObj;
    if(fv.GetFolder(ref iidSF,out sfObj)!=0||sfObj==null)return false;
    shellObjects.Add(sfObj);
    var sf=(IShellFolderCom)sfObj;

    var byName=new Dictionary<string,List<int>>(StringComparer.OrdinalIgnoreCase);
    srMem=Marshal.AllocHGlobal(520);
    var textBuf=new StringBuilder(260);
    for(int i=0;i<cnt;i++){
     IntPtr pidl;
     if(fv.Item(i,out pidl)!=0||pidl==IntPtr.Zero){allPidls.Add(IntPtr.Zero);continue;}
     allPidls.Add(pidl);
     foreach(uint uFlags in new uint[]{0u,0x8000u /*SHGDN_FORPARSING*/}){
      if(sf.GetDisplayNameOf(pidl,uFlags,srMem)==0){
       textBuf.Clear();
       if(StrRetToBuf(srMem,pidl,textBuf,260)==0){
        string s=textBuf.ToString();
        if(!string.IsNullOrWhiteSpace(s)){
         string key=s;
         if(!string.IsNullOrWhiteSpace(key)){
          List<int> list;
          if(!byName.TryGetValue(key,out list)){list=new List<int>();byName[key]=list;}
          if(!list.Contains(i))list.Add(i);
         }
        }
       }
      }
     }
    }

    var usedIdx=new HashSet<int>();
    var movePidls=new List<IntPtr>();
    var movePts=new List<COMPOINT>();
    foreach(var t in targets){
     if(t==null||string.IsNullOrWhiteSpace(t.FileName))continue;
     string stem=Path.GetFileNameWithoutExtension(t.FileName);
     int hitIdx=-1;
     string[] keys=string.IsNullOrWhiteSpace(t.FullPath)?new[]{t.FileName,t.DisplayName??"",stem}:new[]{t.FullPath};
     foreach(var k in keys){
      if(string.IsNullOrWhiteSpace(k))continue;
      List<int> list;
      if(byName.TryGetValue(k,out list)&&list.Count==1&&!usedIdx.Contains(list[0]))hitIdx=list[0];
      if(hitIdx>=0)break;
     }
     if(hitIdx<0||hitIdx>=allPidls.Count||allPidls[hitIdx]==IntPtr.Zero)continue;
     usedIdx.Add(hitIdx);
     matchedCount++;
     t.MatchedOnce=true;
     movePidls.Add(allPidls[hitIdx]);
     movePts.Add(new COMPOINT{X=t.DesktopX,Y=t.DesktopY});
    }
    if(movePidls.Count==0)return false;
    int hr=fv.SelectAndPositionItems((uint)movePidls.Count,movePidls.ToArray(),movePts.ToArray(),0x200 /*SVSI_POSITIONITEM*/);
    if(hr==0){
     applied=movePidls.Count;
     return true;
    }
    return false;
   }catch{
    return false;
   }finally{
    if(srMem!=IntPtr.Zero)Marshal.FreeHGlobal(srMem);
    foreach(var p in allPidls)if(p!=IntPtr.Zero)Marshal.FreeCoTaskMem(p);
    for(int i=shellObjects.Count-1;i>=0;i--){
     try{Marshal.ReleaseComObject(shellObjects[i]);}catch(InvalidComObjectException){}
    }
   }
  }

  internal static int TrySetDesktopIconPositions(IList<IconRestoreTarget> targets,out int matchedCount){
   bool autoArrange;
   return TrySetDesktopIconPositions(targets,out matchedCount,out autoArrange);
  }

  internal static int TrySetDesktopIconPositions(IList<IconRestoreTarget> targets,out int matchedCount,out bool autoArrange){
   matchedCount=0;
   autoArrange=false;
   if(targets==null||targets.Count==0)return 0;
   int comMatched,comApplied;
   if(TryPositionViaFolderView(targets,out comMatched,out comApplied,out autoArrange)){
    matchedCount=comMatched;
    return comApplied;
   }
   IntPtr view=Native.FindDesktopListView();
   if(view==IntPtr.Zero)return 0;
   if((Native.GetWindowLong(view,-16)&0x0100)!=0){autoArrange=true;return 0;} // LVS_AUTOARRANGE
   IntPtr totalPtr;
   if(Native.SendMessageTimeout(view,0x1004,IntPtr.Zero,IntPtr.Zero,2,400,out totalPtr)==IntPtr.Zero)return 0;
   int count=Math.Min(512,Math.Max(0,totalPtr.ToInt32()));
   if(count==0)return 0;
   uint pid;
   GetWindowThreadProcessId(view,out pid);
   IntPtr proc=OpenProcess(0x0038,false,pid);
   if(proc==IntPtr.Zero)return 0;

   // Build index lookup by lowercase label -> list of item indices in SysListView32
   var labelMap=new Dictionary<string,List<int>>(StringComparer.OrdinalIgnoreCase);
   IntPtr remoteLv=IntPtr.Zero, remoteTxt=IntPtr.Zero;
   bool safeFree=true;
   int applied=0;
   try{
    remoteLv=VirtualAllocEx(proc,IntPtr.Zero,new UIntPtr(96),0x3000,0x04);
    remoteTxt=VirtualAllocEx(proc,IntPtr.Zero,new UIntPtr(520),0x3000,0x04);
    if(remoteLv==IntPtr.Zero||remoteTxt==IntPtr.Zero)return 0;
    var lv=new byte[96];
    var tb=new byte[520];
    for(int i=0;i<count;i++){
     UIntPtr w;
     Array.Clear(lv,0,lv.Length);
     BitConverter.GetBytes(1).CopyTo(lv,0);
     BitConverter.GetBytes(remoteTxt.ToInt64()).CopyTo(lv,24);
     BitConverter.GetBytes(260).CopyTo(lv,32);
     Array.Clear(tb,0,tb.Length);
     if(!WriteProcessMemory(proc,remoteTxt,tb,new UIntPtr(520),out w))continue;
     if(!WriteProcessMemory(proc,remoteLv,lv,new UIntPtr(96),out w))continue;
     IntPtr res;
     if(Native.SendMessageTimeout(view,0x1073,new IntPtr(i),remoteLv,2,400,out res)==IntPtr.Zero){safeFree=false;break;}
     if(!ReadProcessMemory(proc,remoteTxt,tb,new UIntPtr(520),out w))continue;
     string label=ReadNullTerminatedUnicode(tb);
     if(string.IsNullOrWhiteSpace(label))continue;
     List<int> idxs;
     if(!labelMap.TryGetValue(label,out idxs)){idxs=new List<int>();labelMap[label]=idxs;}
     idxs.Add(i);
    }

    var usedIndices=new HashSet<int>();
    var ptBuf=new byte[8];
    foreach(var t in targets){
     if(t==null||!string.IsNullOrWhiteSpace(t.FullPath)||string.IsNullOrWhiteSpace(t.FileName))continue;
     string stem=Path.GetFileNameWithoutExtension(t.FileName);
     int hitIdx=-1;
     string[] candidates={t.DisplayName??"",t.FileName,stem};
     foreach(var key in candidates){
      if(string.IsNullOrWhiteSpace(key))continue;
      List<int> list;
      if(labelMap.TryGetValue(key,out list)&&list.Count==1&&!usedIndices.Contains(list[0]))hitIdx=list[0];
      if(hitIdx>=0)break;
     }
     if(hitIdx<0)continue;
     usedIndices.Add(hitIdx);
     matchedCount++;
     t.MatchedOnce=true;
     BitConverter.GetBytes(t.DesktopX).CopyTo(ptBuf,0);
     BitConverter.GetBytes(t.DesktopY).CopyTo(ptBuf,4);
     UIntPtr w2;
     if(WriteProcessMemory(proc,remoteLv,ptBuf,new UIntPtr(8),out w2)){
      IntPtr r2;
      if(Native.SendMessageTimeout(view,0x1031,new IntPtr(hitIdx),remoteLv,2,400,out r2)!=IntPtr.Zero){
       applied++;
      }
     }
    }
    if(applied>0)Native.InvalidateRect(view,IntPtr.Zero,true);
   }finally{
    if(safeFree){
     if(remoteLv!=IntPtr.Zero)VirtualFreeEx(proc,remoteLv,UIntPtr.Zero,0x8000);
     if(remoteTxt!=IntPtr.Zero)VirtualFreeEx(proc,remoteTxt,UIntPtr.Zero,0x8000);
    }
    CloseHandle(proc);
   }
   return applied;
  }

  internal static bool TrySetDesktopIconPosition(string fileName,int localX,int localY){
   if(string.IsNullOrWhiteSpace(fileName))return false;
   int matched;
   return TrySetDesktopIconPositions(new[]{new IconRestoreTarget{FileName=fileName,DisplayName=Path.GetFileNameWithoutExtension(fileName),DesktopX=localX,DesktopY=localY}},out matched)>0;
  }

  sealed class RawDeskEntry {
   internal string FullPath, Name, Stem, ShellDisplayName;
   internal bool IsDir, IsPublic;
  }

  static List<RawDeskEntry> CollectDesktopDirectoryEntries(string dir,bool isPublic){
   var list=new List<RawDeskEntry>();
   if(string.IsNullOrWhiteSpace(dir)||!Directory.Exists(dir))return list;
   try{
    foreach(var d in Directory.GetDirectories(dir)){
     if(IsHiddenOrSystemEntry(d,true))continue;
     string fn=Path.GetFileName(d);
     list.Add(new RawDeskEntry{FullPath=d,Name=fn,Stem=fn,IsDir=true,IsPublic=isPublic});
    }
    foreach(var f in Directory.GetFiles(dir)){
     if(IsHiddenOrSystemEntry(f,false))continue;
     string fn=Path.GetFileName(f);
     if(string.Equals(fn,"desktop.ini",StringComparison.OrdinalIgnoreCase))continue;
     list.Add(new RawDeskEntry{FullPath=f,Name=fn,Stem=Path.GetFileNameWithoutExtension(f),IsDir=false,IsPublic=isPublic});
    }
   }catch{}
   return list;
  }

  static ShellItemInfo MatchDesktopEntry(string label,List<RawDeskEntry> userEntries,List<RawDeskEntry> pubEntries,HashSet<string> usedPaths){
   RawDeskEntry hit=FindUnusedEntry(userEntries,label,true,usedPaths)
    ??FindUnusedEntry(userEntries,label,false,usedPaths)
    ??FindUnusedEntry(pubEntries,label,true,usedPaths)
    ??FindUnusedEntry(pubEntries,label,false,usedPaths);
   string clsid=ResolveVirtualClsid(label);
   if(hit==null&&string.IsNullOrEmpty(clsid)){
    var candidates=userEntries.Concat(pubEntries).Where(e=>!usedPaths.Contains(e.FullPath)&&
     string.Equals(LoadDesktopDisplayName(e),label,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
    if(candidates.Length==1)hit=candidates[0];
   }
   if(hit!=null){
    usedPaths.Add(hit.FullPath);
    return new ShellItemInfo{
     DisplayName=label,
     FilePath=hit.FullPath,
     ParsingName=hit.FullPath,
     IsDirectory=hit.IsDir,
     IsPublicDesktop=hit.IsPublic,
     IsVirtual=false,
     CanMoveToPortal=true
    };
   }
   return new ShellItemInfo{
    DisplayName=label,
    FilePath="",
    ParsingName=clsid,
    IsDirectory=true,
    IsVirtual=true,
    CanMoveToPortal=false
   };
  }

  static string LoadDesktopDisplayName(RawDeskEntry entry){
   if(entry.ShellDisplayName==null){
    var info=new SHFILEINFO();
    IntPtr result=SHGetFileInfo(entry.FullPath,0,ref info,(uint)Marshal.SizeOf(typeof(SHFILEINFO)),SHGFI_DISPLAYNAME);
    entry.ShellDisplayName=result==IntPtr.Zero?"":info.szDisplayName??"";
   }
   return entry.ShellDisplayName;
  }

  static RawDeskEntry FindUnusedEntry(List<RawDeskEntry> entries,string label,bool exactFileName,HashSet<string> used){
   foreach(var e in entries){
    if(used.Contains(e.FullPath))continue;
    if(exactFileName&&string.Equals(e.Name,label,StringComparison.OrdinalIgnoreCase))return e;
    if(!exactFileName&&string.Equals(e.Stem,label,StringComparison.OrdinalIgnoreCase))return e;
   }
   return null;
  }

  static string ResolveVirtualClsid(string label){
   if(string.IsNullOrWhiteSpace(label))return "";
   if(label.IndexOf("此电脑",StringComparison.OrdinalIgnoreCase)>=0||label.IndexOf("This PC",StringComparison.OrdinalIgnoreCase)>=0||label.IndexOf("Computer",StringComparison.OrdinalIgnoreCase)>=0)
    return "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
   if(label.IndexOf("回收站",StringComparison.OrdinalIgnoreCase)>=0||label.IndexOf("Recycle Bin",StringComparison.OrdinalIgnoreCase)>=0)
    return "::{645FF040-5081-101B-9F08-00AA002F954E}";
   if(label.IndexOf("控制面板",StringComparison.OrdinalIgnoreCase)>=0||label.IndexOf("Control Panel",StringComparison.OrdinalIgnoreCase)>=0)
    return "::{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}";
   if(label.IndexOf("网络",StringComparison.OrdinalIgnoreCase)>=0||string.Equals(label,"Network",StringComparison.OrdinalIgnoreCase))
    return "::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}";
   if(string.Equals(label,Environment.UserName,StringComparison.OrdinalIgnoreCase))
    return "::{59031A47-3F72-44A7-89C5-5595FE6B30EE}";
   return "";
  }

  static string ReadNullTerminatedUnicode(byte[] buf){
   int zeroByte=-1;
   for(int i=0;i+1<buf.Length;i+=2){
    if(buf[i]==0&&buf[i+1]==0){zeroByte=i;break;}
   }
   int len=zeroByte>=0?zeroByte:buf.Length;
   return len==0?"":Encoding.Unicode.GetString(buf,0,len);
  }
 }
}
