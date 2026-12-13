using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class ZoneStyles {
  internal const string Classic="classic", Frosted="frosted", Liquid="liquid", Blur="blur", Outline="outline", Card="card";
  internal static readonly string[] All={Classic,Frosted,Liquid,Blur,Outline,Card};

  internal static string Normalize(string style){
   if(string.IsNullOrWhiteSpace(style))return Classic;
   foreach(var s in All)if(string.Equals(s,style.Trim(),StringComparison.OrdinalIgnoreCase))return s;
   return Classic;
  }

  internal static string DisplayName(string style){
   switch(Normalize(style)){
    case Frosted: return Ui.Text("亚克力玻璃","Acrylic");
    case Liquid:  return Ui.Text("液态玻璃","Liquid");
    case Blur:    return Ui.Text("实景毛玻璃","Blur");
    case Outline: return Ui.Text("极清线框","Outline");
    case Card:    return Ui.Text("柔光卡片","Soft Card");
    default:      return Ui.Text("纯净半透明","Classic");
   }
  }
 }

 internal static class ZoneTitleStyles {
  internal const string Plain="plain", Bar="bar", Pill="pill";
  internal static string Normalize(string value){
   if(string.Equals(value,Bar,StringComparison.OrdinalIgnoreCase))return Bar;
   if(string.Equals(value,Pill,StringComparison.OrdinalIgnoreCase))return Pill;
   return Plain;
  }
 }

 internal static class ZoneTitleAligns {
  internal const string Left="left", Center="center", Right="right";
  internal static string Normalize(string value){
   if(string.Equals(value,Left,StringComparison.OrdinalIgnoreCase))return Left;
   if(string.Equals(value,Right,StringComparison.OrdinalIgnoreCase))return Right;
   return Center;
  }
 }

 internal class StylePreset {
  internal string Key, ZhName, EnName, Style, TitleStyle;
  internal Color Fill, Text;
  internal int Alpha, Radius, BorderWidth, BorderAlpha, TitleAlpha;
  internal bool SoftShadow;
  internal string Label {get{return Ui.Text(ZhName,EnName);}}
  internal void ApplyTo(Zone z){
   if(z==null)return;
   z.Style=Style;
   z.R=Fill.R;z.G=Fill.G;z.B=Fill.B;
   z.Alpha=Alpha;
   z.TextR=Text.R;z.TextG=Text.G;z.TextB=Text.B;
   z.Radius=Radius;
   z.BorderWidth=BorderWidth;
   z.BorderAlpha=BorderAlpha;
   z.SoftShadow=SoftShadow;
   if(!string.IsNullOrEmpty(TitleStyle))z.TitleStyle=TitleStyle;
   if(TitleAlpha>0)z.TitleAlpha=TitleAlpha;
   z.Normalize();
  }
 }

 internal static class Effects {
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]
  static extern bool SystemParametersInfo(uint action,uint param,StringBuilder result,uint winIni);

  static Bitmap grainTile;
  static readonly Dictionary<string,Bitmap> customImageCache=new Dictionary<string,Bitmap>();
  static readonly Dictionary<string,WallpaperCache> wallpaperCaches=new Dictionary<string,WallpaperCache>();
  static readonly Dictionary<string,WallpaperSources> wallpaperSources=new Dictionary<string,WallpaperSources>();

  sealed class WallpaperCache:IDisposable {
   internal string Key;
   internal readonly Dictionary<int,Bitmap> Blurred=new Dictionary<int,Bitmap>();
   internal Bitmap Small,Sharp;
   internal bool MismatchedAspect;
   public void Dispose(){
    foreach(var bitmap in Blurred.Values)bitmap.Dispose();
    if(Small!=null)Small.Dispose();
    if(Sharp!=null)Sharp.Dispose();
   }
  }

  [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IDesktopWallpaper {
   [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] string path);
   [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] out string path);
   [PreserveSig] int GetMonitorDevicePathAt(uint index,[MarshalAs(UnmanagedType.LPWStr)] out string monitor);
   [PreserveSig] int GetMonitorDevicePathCount(out uint count);
   [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor,out Native.RECT bounds);
  }

  static bool TryGetSystemWallpaper(Screen display,out string path){
   path=null;
   object instance=null;
   try{
    instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
    var wallpaper=(IDesktopWallpaper)instance;
    var id=FindWallpaperMonitor(wallpaper,display.Bounds);
    if(id!=null)return wallpaper.GetWallpaper(id,out path)==0;
   }catch(COMException){}catch(InvalidCastException){}
   finally{if(instance!=null)Marshal.ReleaseComObject(instance);}
   return false;
  }

  static string FindWallpaperMonitor(IDesktopWallpaper wallpaper,Rectangle display){
   uint count;
   if(wallpaper.GetMonitorDevicePathCount(out count)!=0)return null;
   string matched=null;
   for(uint i=0;i<count;i++){
    string id;
    Native.RECT bounds;
    if(wallpaper.GetMonitorDevicePathAt(i,out id)!=0||wallpaper.GetMonitorRECT(id,out bounds)!=0)continue;
    if(Rectangle.FromLTRB(bounds.L,bounds.T,bounds.R,bounds.B)!=display)continue;
    if(matched!=null)return null;
    matched=id;
   }
   return matched;
  }

  internal static string WallpaperMonitorIdentity(Rectangle bounds){
   object instance=null;
   try{
    instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
    return FindWallpaperMonitor((IDesktopWallpaper)instance,bounds);
   }catch(COMException){return null;}catch(InvalidCastException){return null;}
   finally{if(instance!=null)Marshal.ReleaseComObject(instance);}
  }

  internal static StylePreset[] BuiltInPresets(){
   return new[]{
    new StylePreset{
     Key="liquid_glass",ZhName="液态玻璃",EnName="Liquid Glass",
     Style=ZoneStyles.Liquid,Fill=Color.FromArgb(228,242,255),Text=Color.FromArgb(250,252,255),
     Alpha=74,Radius=26,BorderWidth=2,BorderAlpha=195,SoftShadow=true,TitleStyle=ZoneTitleStyles.Plain,TitleAlpha=235
    },
    new StylePreset{
     Key="minimal_frost",ZhName="极简磨砂",EnName="Minimal Frost",
     Style=ZoneStyles.Frosted,Fill=Color.FromArgb(240,244,248),Text=Color.FromArgb(250,252,255),
     Alpha=68,Radius=20,BorderWidth=1,BorderAlpha=145,SoftShadow=false,TitleStyle=ZoneTitleStyles.Plain,TitleAlpha=224
    },
    new StylePreset{
     Key="midnight_space",ZhName="暗夜深空",EnName="Midnight Space",
     Style=ZoneStyles.Card,Fill=Color.FromArgb(24,30,44),Text=Color.FromArgb(236,242,255),
     Alpha=142,Radius=22,BorderWidth=1,BorderAlpha=115,SoftShadow=true,TitleStyle=ZoneTitleStyles.Bar,TitleAlpha=238
    },
    new StylePreset{
     Key="warm_paper",ZhName="暖纸淡墨",EnName="Warm Paper",
     Style=ZoneStyles.Frosted,Fill=Color.FromArgb(250,242,228),Text=Color.FromArgb(46,40,36),
     Alpha=155,Radius=18,BorderWidth=1,BorderAlpha=150,SoftShadow=true,TitleStyle=ZoneTitleStyles.Pill,TitleAlpha=232
    }
   };
  }

  static Bitmap GetGrainTile(){
   if(grainTile!=null)return grainTile;
   // Ultra-fine 128x128 Windows Fluent Acrylic micro-noise (subtle tactile grain, never muddy)
   var bmp=new Bitmap(128,128,PixelFormat.Format32bppArgb);
   var rng=new Random(20261205);
   for(int y=0;y<128;y++){
    for(int x=0;x<128;x++){
     int v=rng.Next(256);
     int a=v>165?(v-165)/10:v<85?(85-v)/12:0;
     int lum=v>128?255:18;
     bmp.SetPixel(x,y,Color.FromArgb(Math.Min(11,a),lum,lum,lum));
    }
   }
   grainTile=bmp;
   return grainTile;
  }

  static ColorMatrix BuildVibrancyMatrix(float saturation,float opacity){
   float sr=(1f-saturation)*0.3086f;
   float sg=(1f-saturation)*0.6094f;
   float sb=(1f-saturation)*0.0820f;
   return new ColorMatrix(new[]{
    new[]{sr+saturation, sr,            sr,            0f, 0f},
    new[]{sg,            sg+saturation, sg,            0f, 0f},
    new[]{sb,            sb,            sb+saturation, 0f, 0f},
    new[]{0f,            0f,            0f,            opacity, 0f},
    new[]{0f,            0f,            0f,            0f, 1f}
   });
  }

  static bool IsWallpaperEngineRunning(){
   try{
    foreach(var name in new[]{"wallpaper64","wallpaper32"}){
     var ps=Process.GetProcessesByName(name);
     bool any=ps.Length>0;
     foreach(var p in ps)p.Dispose();
     if(any)return true;
    }
   }catch{}
   return false;
  }

  // Tier 3: Standard Windows static wallpaper path
  internal static string ResolveStaticWallpaperPath(Screen display=null){
   // Never return the hidden Windows static wallpaper (e.g. default blue Bloom) while Wallpaper Engine
   // is actively rendering a live scene on top of it — otherwise zones would blur the wrong hidden wallpaper!
   if(IsWallpaperEngineRunning()||HasProcess("Lively")||HasProcess("Lively.UI.WinUI"))return null;
   display=display??Screen.PrimaryScreen;
   string current;
   if(display!=null&&TryGetSystemWallpaper(display,out current))return File.Exists(current)?current:null;
   if(Screen.AllScreens.Length!=1)return null;
   try{
    var sb=new StringBuilder(520);
    if(SystemParametersInfo(0x0073,(uint)sb.Capacity,sb,0)){
     var p=sb.ToString();
     if(!string.IsNullOrWhiteSpace(p)&&File.Exists(p))return p;
    }
   }catch{}
   return null;
  }

  static bool HasProcess(string name){
   try{
    var processes=Process.GetProcessesByName(name);
    foreach(var process in processes)process.Dispose();
    return processes.Length>0;
   }catch{return false;}
  }

  // Tier 1: Capture exact pixel-aligned live wallpaper frame from Wallpaper Engine render window only
  // (Never captures Explorer's SysListView32 / SHELLDLL_DefView or uses GetWindowDC, which would double-capture icons & our overlay.)
  static Bitmap TryCaptureLiveWallpaperWindow(Screen display,IntPtr hostHwnd){
   if(display==null)return null;
   try{
    uint selfPid=(uint)Process.GetCurrentProcess().Id;
    var wePids=new HashSet<uint>();
    foreach(var name in new[]{"wallpaper64","wallpaper32"}){
     foreach(var p in Process.GetProcessesByName(name)){
      try{wePids.Add((uint)p.Id);}catch{}
      finally{p.Dispose();}
     }
    }
    if(wePids.Count==0)return null;

    var candidates=new List<IntPtr>();
    Action<IntPtr> addIfWeWindow=delegate(IntPtr h){
     if(h==IntPtr.Zero||!Native.IsWindowVisible(h)||candidates.Contains(h))return;
     uint pid;Native.GetWindowThreadProcessId(h,out pid);
     if(pid==selfPid||!wePids.Contains(pid))return;
     string cls=Native.Class(h);
     if(cls=="SysListView32"||cls=="SHELLDLL_DefView"||cls=="WorkerW"||cls=="Progman")return;
     Native.RECT r;
     if(Native.GetWindowRect(h,out r)&&(r.R-r.L)>=400&&(r.B-r.T)>=300){
      candidates.Add(h);
     }
    };

    if(hostHwnd!=IntPtr.Zero){
     Native.EnumChildWindows(hostHwnd,delegate(IntPtr child,IntPtr lp){addIfWeWindow(child);return true;},IntPtr.Zero);
    }
    Native.EnumWindows(delegate(IntPtr w,IntPtr lp){
     addIfWeWindow(w);
     if(Native.Class(w)=="WorkerW"||Native.Class(w)=="Progman"){
      Native.EnumChildWindows(w,delegate(IntPtr ch,IntPtr lp2){addIfWeWindow(ch);return true;},IntPtr.Zero);
     }
     return true;
    },IntPtr.Zero);

    foreach(var hwnd in candidates.OrderBy(h=>{
     Native.RECT bounds;
     return Native.GetWindowRect(h,out bounds)&&Rectangle.FromLTRB(bounds.L,bounds.T,bounds.R,bounds.B)==display.Bounds?0:1;
    })){
     Native.RECT r;if(!Native.GetWindowRect(hwnd,out r))continue;
     int w=r.R-r.L, h=r.B-r.T;
     if(w<400||h<300)continue;
     var windowBounds=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
     if(!windowBounds.Contains(display.Bounds))continue;
     using(var full=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
      bool ok=false;
      using(var g=Graphics.FromImage(full)){
       IntPtr hdc=g.GetHdc();
       try{
        ok=Native.PrintWindow(hwnd,hdc,2); // PW_RENDERFULLCONTENT
       }finally{g.ReleaseHdc(hdc);}
      }
      if(!ok||!HasVisibleContent(full))continue;
      int bw=Math.Max(64,display.Bounds.Width/6), bh=Math.Max(64,display.Bounds.Height/6);
      var small=new Bitmap(bw,bh,PixelFormat.Format32bppArgb);
      using(var g=Graphics.FromImage(small)){
       g.InterpolationMode=InterpolationMode.HighQualityBilinear;
       g.PixelOffsetMode=PixelOffsetMode.Half;
       var crop=new Rectangle(display.Bounds.X-r.L,display.Bounds.Y-r.T,display.Bounds.Width,display.Bounds.Height);
       g.DrawImage(full,new Rectangle(0,0,bw,bh),crop,GraphicsUnit.Pixel);
      }
      LogWallpaperSource("Tier1 live hwnd="+hwnd+" cls="+Native.Class(hwnd)+" rect="+w+"x"+h);
      return small;
     }
    }
   }catch{}
   return null;
  }

  static void LogWallpaperSource(string msg){
   try{
    string dir=StartupGuard.Data(".");
    if(Directory.Exists(dir))File.WriteAllText(Path.Combine(dir,"wallpaper-source.txt"),DateTime.Now.ToString("s")+" "+msg,Encoding.UTF8);
   }catch{}
  }

  static bool HasVisibleContent(Bitmap bmp){
   int minL=255, maxL=0, nonBlack=0;
   for(int gy=1;gy<=7;gy++){
    int y=bmp.Height*gy/8;
    for(int gx=1;gx<=9;gx++){
     int x=bmp.Width*gx/10;
     var c=bmp.GetPixel(x,y);
     int lum=(c.R*3+c.G*6+c.B)/10;
     if(lum>12)nonBlack++;
     if(lum<minL)minL=lum;
     if(lum>maxL)maxL=lum;
    }
   }
   return nonBlack>=6 && (maxL-minL)>=10;
  }

  static Bitmap DownscaleImageFile(string path,int targetW,int targetH){
   bool ignored;
   return DownscaleImageFile(path,targetW,targetH,out ignored);
  }

  static Bitmap DownscaleImageFile(string path,int targetW,int targetH,out bool mismatchedAspect){
   mismatchedAspect=false;
   try{
    byte[] raw=File.ReadAllBytes(path);
    using(var ms=new MemoryStream(raw))
    using(var img=Image.FromStream(ms)){
     double imgAsp=(double)img.Width/Math.Max(1,img.Height);
     double tgtAsp=(double)targetW/Math.Max(1,targetH);
     if(Math.Abs(imgAsp-tgtAsp)>0.28)mismatchedAspect=true;
     var small=new Bitmap(targetW,targetH,PixelFormat.Format32bppArgb);
     using(var g=Graphics.FromImage(small)){
      g.InterpolationMode=InterpolationMode.HighQualityBilinear;
      double scale=Math.Max((double)targetW/img.Width,(double)targetH/img.Height);
      int dw=(int)Math.Round(img.Width*scale), dh=(int)Math.Round(img.Height*scale);
      g.DrawImage(img,(targetW-dw)/2,(targetH-dh)/2,dw,dh);
     }
     return small;
    }
   }catch{return null;}
  }

  internal static string CapturedWallpaperPath(Screen display){
   string key=display==null?"default":display.DeviceName+"|"+display.Bounds.Width+"x"+display.Bounds.Height;
   using(var sha=SHA256.Create()){
    return StartupGuard.Data("wallpaper-cache-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-","").Substring(0,24)+".png");
   }
  }

  static string ResolveCapturedWallpaperPath(Screen display){
   try{
    string p=CapturedWallpaperPath(display);
    return File.Exists(p)?p:null;
   }catch{return null;}
  }

  internal static StylePreset[] ExtractWallpaperPalettes(out bool fromWallpaper,IntPtr hostHwnd=default(IntPtr)){
   fromWallpaper=false;
   Color avg=Color.FromArgb(148,136,126);
   Color accent=Color.FromArgb(182,148,118);

   Bitmap sample=null;
   try{
    string capPath=ResolveCapturedWallpaperPath(Screen.PrimaryScreen);
    if(capPath!=null)sample=DownscaleImageFile(capPath,64,36);
    if(sample==null&&hostHwnd!=IntPtr.Zero)sample=TryCaptureLiveWallpaperWindow(Screen.PrimaryScreen,hostHwnd);
    if(sample==null){
     string wePath=IsWallpaperEngineRunning()?WallpaperEngine.ResolvePreview(Screen.PrimaryScreen):null;
     if(wePath!=null)sample=DownscaleImageFile(wePath,64,36);
    }
    if(sample==null){
     string stPath=ResolveStaticWallpaperPath();
     if(stPath!=null)sample=DownscaleImageFile(stPath,64,36);
    }
    if(sample!=null){
     long sr=0,sg=0,sb=0,count=0;
     double bestScore=-1;Color bestAccent=avg;
     int stepX=Math.Max(1,sample.Width/32), stepY=Math.Max(1,sample.Height/18);
     for(int y=0;y<sample.Height;y+=stepY){
      for(int x=0;x<sample.Width;x+=stepX){
       var c=sample.GetPixel(x,y);
       sr+=c.R;sg+=c.G;sb+=c.B;count++;
       int max=Math.Max(c.R,Math.Max(c.G,c.B)), min=Math.Min(c.R,Math.Min(c.G,c.B));
       double sat=max==0?0:(double)(max-min)/max;
       double lum=(0.299*c.R+0.587*c.G+0.114*c.B)/255.0;
       double score=sat*(1.0-Math.Abs(lum-0.55));
       if(score>bestScore){bestScore=score;bestAccent=c;}
      }
     }
     if(count>0){
      avg=Color.FromArgb((int)(sr/count),(int)(sg/count),(int)(sb/count));
      accent=bestAccent;fromWallpaper=true;
     }
    }
   }catch{}
   finally{if(sample!=null)sample.Dispose();}

   double avgLum=(0.299*avg.R+0.587*avg.G+0.114*avg.B)/255.0;
   Color harmonicFill=Blend(accent,Color.White,avgLum>0.58?0.42:0.55);
   Color harmonicText=avgLum>0.65?Color.FromArgb(26,32,44):Color.FromArgb(250,252,255);
   Color mistFill=Blend(avg,Color.FromArgb(238,242,248),0.62);
   Color mistText=avgLum>0.62?Color.FromArgb(34,38,46):Color.FromArgb(248,250,255);
   Color contrastFill=avgLum>0.52?Blend(avg,Color.FromArgb(20,26,38),0.74):Blend(avg,Color.FromArgb(246,248,252),0.72);
   Color contrastText=avgLum>0.52?Color.FromArgb(246,250,255):Color.FromArgb(26,30,38);

   return new[]{
    new StylePreset{Key="wp_harmonic",ZhName="清透同色",EnName="Harmonic",Style=ZoneStyles.Liquid,Fill=harmonicFill,Text=harmonicText,Alpha=76,Radius=24,BorderWidth=2,BorderAlpha=180,SoftShadow=true,TitleStyle=ZoneTitleStyles.Plain,TitleAlpha=232},
    new StylePreset{Key="wp_mist",ZhName="柔雾低饱和",EnName="Muted Mist",Style=ZoneStyles.Frosted,Fill=mistFill,Text=mistText,Alpha=88,Radius=20,BorderWidth=1,BorderAlpha=140,SoftShadow=false,TitleStyle=ZoneTitleStyles.Plain,TitleAlpha=224},
    new StylePreset{Key="wp_contrast",ZhName="高对比护眼",EnName="High Contrast",Style=ZoneStyles.Card,Fill=contrastFill,Text=contrastText,Alpha=146,Radius=22,BorderWidth=1,BorderAlpha=135,SoftShadow=true,TitleStyle=ZoneTitleStyles.Bar,TitleAlpha=240}
   };
  }

  static Color Blend(Color a,Color b,double t){
   return Color.FromArgb(ClampByte((int)Math.Round(a.R*(1-t)+b.R*t)),ClampByte((int)Math.Round(a.G*(1-t)+b.G*t)),ClampByte((int)Math.Round(a.B*(1-t)+b.B*t)));
  }

  internal static void ClearWallpaperCache(){
   foreach(var cache in wallpaperCaches.Values)cache.Dispose();
   wallpaperCaches.Clear();
   wallpaperSources.Clear();
   foreach(var kv in customImageCache)kv.Value.Dispose();
   customImageCache.Clear();
  }

  internal static Bitmap GetCustomZoneImage(string path){
   if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))return null;
   string key;
   try{key=path+"|"+File.GetLastWriteTimeUtc(path).Ticks;}catch{return null;}
   Bitmap cached;
   if(customImageCache.TryGetValue(key,out cached))return cached;
   if(customImageCache.Count>=8){
    foreach(var kv in customImageCache)kv.Value.Dispose();
    customImageCache.Clear();
   }
   try{
    byte[] raw=File.ReadAllBytes(path);
    using(var ms=new MemoryStream(raw))
    using(var img=Image.FromStream(ms)){
     int maxEdge=640;
     double scale=Math.Min(1.0,(double)maxEdge/Math.Max(1,Math.Max(img.Width,img.Height)));
     int tw=Math.Max(16,(int)Math.Round(img.Width*scale));
     int th=Math.Max(16,(int)Math.Round(img.Height*scale));
     var bmp=new Bitmap(tw,th,PixelFormat.Format32bppArgb);
     using(var g=Graphics.FromImage(bmp)){
      g.InterpolationMode=InterpolationMode.HighQualityBilinear;
      g.DrawImage(img,0,0,tw,th);
     }
     customImageCache[key]=bmp;
     return bmp;
    }
   }catch{return null;}
  }

  sealed class WallpaperSources {
   internal string Capture,Engine,Static;
   internal DateTime Checked;
   internal Rectangle DisplayBounds;
  }

  static WallpaperSources ResolveWallpaperSources(Screen display){
   WallpaperSources prior;
   var now=DateTime.UtcNow;
   if(wallpaperSources.TryGetValue(display.DeviceName,out prior)&&prior.DisplayBounds==display.Bounds&&
      (now-prior.Checked).TotalMilliseconds>=0&&(now-prior.Checked).TotalMilliseconds<500)return prior;
   if(wallpaperSources.Count>=16)wallpaperSources.Clear();
   bool engineRunning=IsWallpaperEngineRunning();
   var sources=new WallpaperSources{
    Checked=now,DisplayBounds=display.Bounds,
    Capture=ResolveCapturedWallpaperPath(display),
    Engine=engineRunning?WallpaperEngine.ResolvePreview(display):null,
    Static=engineRunning?null:ResolveStaticWallpaperPath(display)
   };
   wallpaperSources[display.DeviceName]=sources;
   return sources;
  }

  static string ImageStamp(string path){
   if(path==null)return "";
   try{return path+"|"+File.GetLastWriteTimeUtc(path).Ticks;}
   catch(IOException){return path;}catch(UnauthorizedAccessException){return path;}
  }

  static WallpaperCache CacheForDisplay(Screen display,WallpaperSources sources){
   string key=display.Bounds+"|"+ImageStamp(sources.Capture)+"|"+ImageStamp(sources.Engine)+"|"+ImageStamp(sources.Static);
   WallpaperCache cache;
   if(wallpaperCaches.TryGetValue(display.DeviceName,out cache)){
    if(cache.Key==key)return cache;
    cache.Dispose();
   }else if(wallpaperCaches.Count>=16){
    string oldest=wallpaperCaches.Keys.First();
    wallpaperCaches[oldest].Dispose();
    wallpaperCaches.Remove(oldest);
   }
   cache=new WallpaperCache{Key=key};
   wallpaperCaches[display.DeviceName]=cache;
   return cache;
  }

  internal static Bitmap GetBlurredWallpaper(Screen display,IntPtr hostHwnd=default(IntPtr),int blurStrength=5){
   if(display==null||blurStrength<=0)return null;
   int r=Math.Max(1,Math.Min(16,blurStrength));
   var sources=ResolveWallpaperSources(display);
   var cache=CacheForDisplay(display,sources);
   Bitmap cached;
   if(cache.Blurred.TryGetValue(r,out cached))return cached;
   if(cache.Blurred.Count>=6){
    int oldest=cache.Blurred.Keys.First();
    cache.Blurred[oldest].Dispose();
    cache.Blurred.Remove(oldest);
   }
   if(cache.Small==null){
    int width=Math.Max(64,display.Bounds.Width/6),height=Math.Max(64,display.Bounds.Height/6);
    cache.Small=CaptureWallpaperScaled(display,hostHwnd,sources.Capture,sources.Engine,sources.Static,width,height,out cache.MismatchedAspect);
    if(cache.Small==null)return null;
   }
   var small=new Bitmap(cache.Small);
   try{
    int radius=cache.MismatchedAspect?Math.Max(r+4,12):Math.Max(1,(int)Math.Round(r*1.45));
    FastBoxBlur(small,radius);
    FastBoxBlur(small,radius);
    FastBoxBlur(small,Math.Max(1,radius-1));
    cache.Blurred[r]=small;
    return small;
   }catch{small.Dispose();throw;}
  }

  internal static Bitmap GetSharpWallpaper(Screen display,IntPtr hostHwnd=default(IntPtr)){
   if(display==null)return null;
   var sources=ResolveWallpaperSources(display);
   var cache=CacheForDisplay(display,sources);
   if(cache.Sharp==null){
    int width=Math.Max(160,display.Bounds.Width/3),height=Math.Max(100,display.Bounds.Height/3);
    bool mismatch;
    cache.Sharp=CaptureWallpaperScaled(display,hostHwnd,sources.Capture,sources.Engine,sources.Static,width,height,out mismatch);
   }
   return cache.Sharp;
  }

  static Bitmap CaptureWallpaperScaled(Screen display,IntPtr hostHwnd,string capPath,string wePath,string staticPath,int targetW,int targetH,out bool mismatchedAspect){
   mismatchedAspect=false;
   if(capPath!=null){
    var b=DownscaleImageFile(capPath,targetW,targetH,out mismatchedAspect);
    if(b!=null){LogWallpaperSource("Tier0 captured="+capPath);return b;}
   }
   Bitmap live=TryCaptureLiveWallpaperWindow(display,hostHwnd);
   if(live!=null){
    if(live.Width==targetW&&live.Height==targetH)return live;
    var resized=new Bitmap(targetW,targetH,PixelFormat.Format32bppArgb);
    using(var g=Graphics.FromImage(resized)){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(live,0,0,targetW,targetH);}
    live.Dispose();
    return resized;
   }
   if(wePath!=null){
    var b=DownscaleImageFile(wePath,targetW,targetH,out mismatchedAspect);
    if(b!=null){
     if(mismatchedAspect){
      // Square workshop thumbnail (e.g. 240x240 preview.gif) never aligns spatially with a widescreen desktop;
      // discard it and fall through to static wallpaper or user-captured live wallpaper.
      b.Dispose();
      LogWallpaperSource("Tier2 skipped mismatched preview="+wePath);
     }else{
      LogWallpaperSource("Tier2 wePath="+wePath);
      return b;
     }
    }
   }
   if(staticPath!=null){
    var b=DownscaleImageFile(staticPath,targetW,targetH,out mismatchedAspect);
    if(b!=null){LogWallpaperSource("Tier3 staticPath="+staticPath);return b;}
   }
   return null;
  }

  static void FastBoxBlur(Bitmap bmp,int radius){
   if(radius<1)return;
   int w=bmp.Width, h=bmp.Height;
   var rect=new Rectangle(0,0,w,h);
   var data=bmp.LockBits(rect,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
   try{
    int stride=data.Stride, total=stride*h;
    var src=new byte[total];var tmp=new byte[total];
    Marshal.Copy(data.Scan0,src,0,total);
    int div=radius*2+1;
    for(int y=0;y<h;y++){
     int row=y*stride, sb=0, sg=0, sr=0;
     for(int i=-radius;i<=radius;i++){int o=row+Math.Max(0,Math.Min(w-1,i))*4;sb+=src[o];sg+=src[o+1];sr+=src[o+2];}
     for(int x=0;x<w;x++){
      int o=row+x*4;tmp[o]=(byte)(sb/div);tmp[o+1]=(byte)(sg/div);tmp[o+2]=(byte)(sr/div);tmp[o+3]=255;
      int oo=row+Math.Max(0,x-radius)*4, io=row+Math.Min(w-1,x+radius+1)*4;
      sb+=src[io]-src[oo];sg+=src[io+1]-src[oo+1];sr+=src[io+2]-src[oo+2];
     }
    }
    for(int x=0;x<w;x++){
     int sb=0, sg=0, sr=0;
     for(int i=-radius;i<=radius;i++){int o=Math.Max(0,Math.Min(h-1,i))*stride+x*4;sb+=tmp[o];sg+=tmp[o+1];sr+=tmp[o+2];}
     for(int y=0;y<h;y++){
      int o=y*stride+x*4;src[o]=(byte)(sb/div);src[o+1]=(byte)(sg/div);src[o+2]=(byte)(sr/div);src[o+3]=255;
      int oo=Math.Max(0,y-radius)*stride+x*4, io=Math.Min(h-1,y+radius+1)*stride+x*4;
      sb+=tmp[io]-tmp[oo];sg+=tmp[io+1]-tmp[oo+1];sr+=tmp[io+2]-tmp[oo+2];
     }
    }
    Marshal.Copy(src,0,data.Scan0,total);
   }finally{bmp.UnlockBits(data);}
  }

  static int ClampByte(int v){return Math.Max(0,Math.Min(255,v));}

  static void DrawSoftDropShadow(Graphics g,Rectangle frame,float radius,float scale,int passes){
   for(int i=passes;i>=1;i--){
    var sr=frame;
    sr.Offset(0,(int)Math.Ceiling(i*2.0f*scale));
    sr.Inflate((int)Math.Ceiling(i*1.4f*scale),(int)Math.Ceiling(i*1.4f*scale));
    using(var sp=Overlay.Rounded(sr,radius+i*1.2f*scale))
    using(var sb=new SolidBrush(Color.FromArgb(14*(passes+1-i),8,14,26)))g.FillPath(sb,sp);
   }
  }

  // True iOS 26 / LiquidDesk pixel-level refractive Liquid Glass renderer:
  // Computes exact rounded-rect SDF, Snell-style convex bevel lens refraction,
  // subtle RGB chromatic dispersion along curved rim, airy micro-frosted center, and directional Fresnel glint.
  static Bitmap RenderLiquidRefraction(Zone z,Rectangle frame,float radius,Bitmap sharpWp,Bitmap softWp,Size displaySize){
   if(frame.Width<8||frame.Height<8||sharpWp==null||displaySize.Width<=0||displaySize.Height<=0)return null;
   int maxDim=Math.Max(frame.Width,frame.Height);
   float bufScale=maxDim>460?(460f/maxDim):1f;
   int bw=Math.Max(12,(int)Math.Round(frame.Width*bufScale));
   int bh=Math.Max(12,(int)Math.Round(frame.Height*bufScale));
   float rad=Math.Min(radius*bufScale,Math.Min(bw,bh)*0.48f);
   float bevel=Math.Max(8f*bufScale,Math.Min(22f*bufScale,Math.Max(rad*0.76f,14f*bufScale)));

   var srcSharp=sharpWp;
   var srcSoft=softWp??sharpWp;
   var outBmp=new Bitmap(bw,bh,PixelFormat.Format32bppArgb);
   BitmapData dSharp=null,dSoft=null,dOut=null;
   bool complete=false;
   try{
    dSharp=srcSharp.LockBits(new Rectangle(0,0,srcSharp.Width,srcSharp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
    dSoft=srcSoft!=srcSharp?srcSoft.LockBits(new Rectangle(0,0,srcSoft.Width,srcSoft.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb):dSharp;
    dOut=outBmp.LockBits(new Rectangle(0,0,bw,bh),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
    int sw1=srcSharp.Width, sh1=srcSharp.Height, st1=dSharp.Stride;
    var pSharp=new byte[st1*sh1];
    Marshal.Copy(dSharp.Scan0,pSharp,0,pSharp.Length);

    int sw2=srcSoft.Width, sh2=srcSoft.Height, st2=dSoft.Stride;
    byte[] pSoft=(srcSoft!=srcSharp)?new byte[st2*sh2]:pSharp;
    if(srcSoft!=srcSharp)Marshal.Copy(dSoft.Scan0,pSoft,0,pSoft.Length);

    int ost=dOut.Stride;
    var pOut=new byte[ost*bh];

    float cx=bw*0.5f, cy=bh*0.5f;
    float hx=Math.Max(0f,cx-rad), hy=Math.Max(0f,cy-rad);
    float sx1=(float)sw1/displaySize.Width, sy1=(float)sh1/displaySize.Height;
    float sx2=(float)sw2/displaySize.Width, sy2=(float)sh2/displaySize.Height;
    float invBufScale=1f/bufScale;

    // Replace sharp background cleanly inside the glass lens (no double-exposure ghosting!)
    // while keeping tint wash delicate and controlled by overall opacity (z.Alpha).
    float glassOpacity=z.BlurStrength>0?0.97f:Math.Max(0.45f,Math.Min(1.0f,(float)Math.Pow(z.Alpha/180.0,0.55)));
    float tintW=Math.Min(0.32f,(z.Alpha/255f)*0.36f);
    float invTint=1f-tintW;
    float tr=z.R*tintW, tg=z.G*tintW, tb=z.B*tintW;

    for(int y=0;y<bh;y++){
     float dy=y-cy, ay=dy<0?-dy:dy;
     float qy=ay-hy, oy=qy>0?qy:0f;
     float worldY=frame.Y+y*invBufScale;
     int rowOff=y*ost;
     for(int x=0;x<bw;x++){
      float dx=x-cx, ax=dx<0?-dx:dx;
      float qx=ax-hx, ox=qx>0?qx:0f;
      float outD=(ox>0||oy>0)?(float)Math.Sqrt(ox*ox+oy*oy):0f;
      float inD=Math.Min(qx>qy?qx:qy,0f);
      float sdf=outD+inD-rad;
      if(sdf>=0.8f)continue;

      float cov=sdf<-0.5f?1f:Math.Max(0f,Math.Min(1f,0.5f-sdf));
      float distFromEdge=-sdf;
      float worldX=frame.X+x*invBufScale;

      float cr, cg, cb;
      float bevelGlint=0f;
      if(distFromEdge<bevel){
       float t=Math.Max(0f,Math.Min(1f,1f-(distFromEdge/bevel)));
       // Exact analytical outward normal of rounded-rect SDF
       float nx=0f, ny=0f;
       if(outD>1e-4f){
        nx=(dx>=0?ox:-ox)/outD;
        ny=(dy>=0?oy:-oy)/outD;
       }else if(qx>qy){
        nx=dx>=0?1f:-1f;
       }else{
        ny=dy>=0?1f:-1f;
       }

       // Snell convex bevel refraction: bends nearby wallpaper strongly along the curved crystal rim
       float curve=t*t*(0.55f+0.45f*t);
       float dispWorld=(bevel*invBufScale)*1.12f*curve;

       // Subtle RGB chromatic dispersion (crystal prism split along the curved edge)
       float rX=(worldX-nx*dispWorld*1.18f)*sx1, rY=(worldY-ny*dispWorld*1.18f)*sy1;
       float gX=(worldX-nx*dispWorld*1.00f)*sx1, gY=(worldY-ny*dispWorld*1.00f)*sy1;
       float bX=(worldX-nx*dispWorld*0.82f)*sx1, bY=(worldY-ny*dispWorld*0.82f)*sy1;

       float sr=SampleChannelBilinear(pSharp,sw1,sh1,st1,rX,rY,2);
       float sg=SampleChannelBilinear(pSharp,sw1,sh1,st1,gX,gY,1);
       float sb=SampleChannelBilinear(pSharp,sw1,sh1,st1,bX,bY,0);

       // Blend smoothly from gently blurred center into crystal-sharp refracted rim
       float softBlend=1f-(t*t);
       if(softBlend>0.02f){
        float wx2=worldX*sx2, wy2=worldY*sy2;
        float mr=SampleChannelBilinear(pSoft,sw2,sh2,st2,wx2,wy2,2);
        float mg=SampleChannelBilinear(pSoft,sw2,sh2,st2,wx2,wy2,1);
        float mb=SampleChannelBilinear(pSoft,sw2,sh2,st2,wx2,wy2,0);
        cr=sr*(1f-softBlend)+mr*softBlend;
        cg=sg*(1f-softBlend)+mg*softBlend;
        cb=sb*(1f-softBlend)+mb*softBlend;
       }else{
        cr=sr;cg=sg;cb=sb;
       }

       // Subtle crystal caustic glow + directional Fresnel specular glint (top-left & bottom-right)
       float lightDot=nx*(-0.7071f)+ny*(-0.7071f);
       float topLeft=lightDot>0f?lightDot:0f;
       float botRight=lightDot<0f?-lightDot:0f;
       float rimSpec=t*t*t*(topLeft*92f+botRight*56f);
       float edgeLift=t*t*16f;
       bevelGlint=rimSpec+edgeLift;
      }else{
       // Airy lightly-blurred crystal center
       float wx2=worldX*sx2, wy2=worldY*sy2;
       cr=SampleChannelBilinear(pSoft,sw2,sh2,st2,wx2,wy2,2);
       cg=SampleChannelBilinear(pSoft,sw2,sh2,st2,wx2,wy2,1);
       cb=SampleChannelBilinear(pSoft,sw2,sh2,st2,wx2,wy2,0);
      }

      // Gentle upper sheen + delicate color wash
      float yRatio=(float)y/bh;
      float topSheen=yRatio<0.32f?(1f-yRatio/0.32f)*14f:0f;
      float fr=cr*invTint+tr+bevelGlint+topSheen;
      float fg=cg*invTint+tg+bevelGlint+topSheen;
      float fb=cb*invTint+tb+bevelGlint*1.04f+topSheen;

      int o=rowOff+x*4;
      pOut[o]=(byte)(fb>255f?255:fb<0f?0:(int)fb);
      pOut[o+1]=(byte)(fg>255f?255:fg<0f?0:(int)fg);
      pOut[o+2]=(byte)(fr>255f?255:fr<0f?0:(int)fr);
      // Rim slightly more solid than center so the crystal glass silhouette always gleams crisply
      float localOpacity=distFromEdge<bevel?Math.Min(1f,glassOpacity+(1f-distFromEdge/bevel)*0.22f):glassOpacity;
      pOut[o+3]=(byte)ClampByte((int)Math.Round(255f*localOpacity*cov));
     }
    }
    Marshal.Copy(pOut,0,dOut.Scan0,pOut.Length);
    complete=true;
   }finally{
    if(dOut!=null)outBmp.UnlockBits(dOut);
    if(dSoft!=null&&srcSoft!=srcSharp)srcSoft.UnlockBits(dSoft);
    if(dSharp!=null)srcSharp.UnlockBits(dSharp);
    if(!complete)outBmp.Dispose();
   }
   return outBmp;
  }

  static float SampleChannelBilinear(byte[] buf,int w,int h,int stride,float fx,float fy,int ch){
   if(fx<0f)fx=0f;else if(fx>w-1.001f)fx=w-1.001f;
   if(fy<0f)fy=0f;else if(fy>h-1.001f)fy=h-1.001f;
   int x0=(int)fx, y0=(int)fy;
   int x1=x0+1<w?x0+1:x0, y1=y0+1<h?y0+1:y0;
   float tx=fx-x0, ty=fy-y0;
   int r0=y0*stride, r1=y1*stride;
   float v00=buf[r0+x0*4+ch], v10=buf[r0+x1*4+ch];
   float v01=buf[r1+x0*4+ch], v11=buf[r1+x1*4+ch];
   return (v00+(v10-v00)*tx)*(1f-ty)+(v01+(v11-v01)*tx)*ty;
  }

  static void DrawBlurredBackdrop(Graphics g,Bitmap blurredWallpaper,Rectangle frame,Size displaySize,float vibrancy,float opacity){
   if(blurredWallpaper==null||displaySize.Width<=0||displaySize.Height<=0||opacity<=0.01f)return;
   float sx=(float)blurredWallpaper.Width/displaySize.Width;
   float sy=(float)blurredWallpaper.Height/displaySize.Height;
   var srcRect=new RectangleF(frame.X*sx,frame.Y*sy,frame.Width*sx,frame.Height*sy);
   var prevOffset=g.PixelOffsetMode;
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.PixelOffsetMode=PixelOffsetMode.Half;
   using(var ia=new ImageAttributes()){
    ia.SetWrapMode(WrapMode.TileFlipXY);
    ia.SetColorMatrix(BuildVibrancyMatrix(vibrancy,opacity),ColorMatrixFlag.Default,ColorAdjustType.Bitmap);
    var destPts=new[]{new PointF(frame.Left,frame.Top),new PointF(frame.Right,frame.Top),new PointF(frame.Left,frame.Bottom)};
    g.DrawImage(blurredWallpaper,destPts,srcRect,GraphicsUnit.Pixel,ia);
   }
   g.PixelOffsetMode=prevOffset;
  }

  internal static void DrawZoneSurface(Graphics g,Zone z,Rectangle frame,float radius,float scale,bool edit,bool selected,Bitmap blurredWallpaper,Size displaySize,Bitmap sharpWallpaper=null,bool nativeBackdrop=false,bool skipRim=false){
   string style=ZoneStyles.Normalize(z.Style);
   int bw=Math.Max(0,Math.Min(4,z.BorderWidth));
   int ba=ClampByte(z.BorderAlpha);
   bool hasBlur=blurredWallpaper!=null&&z.BlurStrength>0&&displaySize.Width>0&&displaySize.Height>0;
   // Full backdrop replacement prevents blurry-on-sharp ghosting, matching TranslucentTB / DWM Acrylic physics.
   float blurCover=z.BlurStrength<=1?0.84f:0.98f;

   if(z.SoftShadow || style==ZoneStyles.Card)DrawSoftDropShadow(g,frame,radius,scale,style==ZoneStyles.Card?3:2);
   else if(style==ZoneStyles.Liquid)DrawSoftDropShadow(g,frame,radius,scale,2);
   else if(style==ZoneStyles.Frosted)DrawSoftDropShadow(g,frame,radius,scale,1);

   using(var path=Overlay.Rounded(frame,radius)){
    if(!string.IsNullOrWhiteSpace(z.CustomImage)){
     var customBmp=GetCustomZoneImage(z.CustomImage);
     if(customBmp!=null){
      var stImg=g.Save();g.SetClip(path);
      float imgOpacity=Math.Max(0.12f,Math.Min(1.0f,(float)(z.Alpha/220.0)));
      double sc=Math.Max((double)frame.Width/customBmp.Width,(double)frame.Height/customBmp.Height);
      int dw=(int)Math.Round(customBmp.Width*sc), dh=(int)Math.Round(customBmp.Height*sc);
      int dx=frame.X+(frame.Width-dw)/2, dy=frame.Y+(frame.Height-dh)/2;
      using(var ia=new ImageAttributes()){
       ia.SetColorMatrix(new ColorMatrix{Matrix33=imgOpacity},ColorMatrixFlag.Default,ColorAdjustType.Bitmap);
       g.InterpolationMode=InterpolationMode.HighQualityBilinear;
       g.DrawImage(customBmp,new Rectangle(dx,dy,dw,dh),0,0,customBmp.Width,customBmp.Height,GraphicsUnit.Pixel,ia);
      }
      g.Restore(stImg);
      if(!skipRim)DrawSelectionOrRim(g,path,scale,edit,selected,Color.FromArgb(ba,255,255,255),bw);
      return;
     }
    }
    if(style==ZoneStyles.Classic){
     if(hasBlur){
      var stC=g.Save();g.SetClip(path);
      DrawBlurredBackdrop(g,blurredWallpaper,frame,displaySize,1.08f,blurCover);
      g.Restore(stC);
     }
     int fillA=hasBlur?ClampByte((int)Math.Round(z.Alpha*0.62)):z.Alpha;
     using(var brush=new SolidBrush(Color.FromArgb(fillA,z.R,z.G,z.B)))g.FillPath(brush,path);
     int rimA=edit?190:Math.Min(ba,130);
     if(!skipRim)DrawSelectionOrRim(g,path,scale,edit,selected,Color.FromArgb(rimA,240,248,255),bw);
     return;
    }

    if(style==ZoneStyles.Outline){
     if(hasBlur){
      var stO=g.Save();g.SetClip(path);
      DrawBlurredBackdrop(g,blurredWallpaper,frame,displaySize,1.06f,blurCover*0.92f);
      g.Restore(stO);
     }
     int washAlpha=Math.Max(10,z.Alpha/4);
     using(var brush=new SolidBrush(Color.FromArgb(washAlpha,z.R,z.G,z.B)))g.FillPath(brush,path);
     int effW=Math.Max(1,bw);
     if(!skipRim){
      using(var glowPen=new Pen(Color.FromArgb(Math.Min(110,ba/2+30),z.R,z.G,z.B),Math.Max(3f,(effW+2.6f)*scale))){
       glowPen.LineJoin=LineJoin.Round;g.DrawPath(glowPen,path);
      }
      var rimCol=Color.FromArgb(Math.Min(245,Math.Max(140,ba+55)),z.R,z.G,z.B);
      DrawSelectionOrRim(g,path,scale,edit,selected,rimCol,Math.Max(1.6f,(effW+0.6f)));
     }
     return;
    }

    if(style==ZoneStyles.Card){
     if(hasBlur){
      var stK=g.Save();g.SetClip(path);
      DrawBlurredBackdrop(g,blurredWallpaper,frame,displaySize,1.06f,blurCover);
      g.Restore(stK);
     }
     int topA=hasBlur?ClampByte((int)Math.Round(z.Alpha*0.72)):ClampByte(z.Alpha+22);
     int botA=hasBlur?ClampByte((int)Math.Round(z.Alpha*0.58)):ClampByte(z.Alpha+10);
     var topCol=Color.FromArgb(topA,ClampByte(z.R+18),ClampByte(z.G+18),ClampByte(z.B+18));
     var botCol=Color.FromArgb(botA,ClampByte(z.R-16),ClampByte(z.G-16),ClampByte(z.B-12));
     using(var lg=new LinearGradientBrush(frame,topCol,botCol,LinearGradientMode.Vertical))g.FillPath(lg,path);
     if(!skipRim){
      var state=g.Save();g.SetClip(path);
      using(var hi=new Pen(Color.FromArgb(Math.Min(130,ba),255,255,255),Math.Max(1f,1.4f*scale)))g.DrawLine(hi,frame.Left,frame.Top+1,frame.Right,frame.Top+1);
      g.Restore(state);
      DrawSelectionOrRim(g,path,scale,edit,selected,Color.FromArgb(ba,255,255,255),bw);
     }
     return;
    }

    if(style==ZoneStyles.Blur){
     // TranslucentTB-grade Creamy Gaussian Blur: full-replacement blurred backdrop + airy translucent tint veil
     var state=g.Save();g.SetClip(path);
     if(hasBlur){
      DrawBlurredBackdrop(g,blurredWallpaper,frame,displaySize,1.16f,blurCover);
     }else{
      int aTop=ClampByte((int)Math.Round(z.Alpha*0.58)), aBot=ClampByte((int)Math.Round(z.Alpha*0.44));
      using(var fb=new LinearGradientBrush(frame,Color.FromArgb(aTop,ClampByte(z.R+18),ClampByte(z.G+18),ClampByte(z.B+20)),Color.FromArgb(aBot,ClampByte(z.R-6),ClampByte(z.G-4),ClampByte(z.B-2)),135f))
       g.FillRectangle(fb,frame);
     }
     int tintA=hasBlur?ClampByte((int)Math.Round(z.Alpha*0.52)):ClampByte((int)Math.Round(z.Alpha*0.18));
     using(var tint=new SolidBrush(Color.FromArgb(tintA,z.R,z.G,z.B)))g.FillRectangle(tint,frame);
     if(!skipRim){
      var topBand=new Rectangle(frame.X,frame.Y,frame.Width,Math.Max(8,frame.Height/4));
      using(var sheen=new LinearGradientBrush(topBand,Color.FromArgb(26,255,255,255),Color.FromArgb(0,255,255,255),LinearGradientMode.Vertical))
       g.FillRectangle(sheen,topBand);
     }
     g.Restore(state);
     if(!skipRim)DrawSelectionOrRim(g,path,scale,edit,selected,Color.FromArgb(ba,255,255,255),bw);
     return;
    }

    if(style==ZoneStyles.Frosted){
     // Windows 11 Fluent / TranslucentTB Acrylic 4-Layer Pipeline:
     // 1) 100%-replacement deep Gaussian blur with 1.22x vibrancy boost
     // 2) Luminosity-balanced translucent tint wash (controlled by z.Alpha)
     // 3) Ultra-fine 128x128 Fluent tactile micro-noise grain
     // 4) Delicate inner specular bevel edge
     var state=g.Save();g.SetClip(path);
     if(hasBlur){
      DrawBlurredBackdrop(g,blurredWallpaper,frame,displaySize,1.22f,blurCover);
      int lumA=ClampByte((int)Math.Round(z.Alpha*0.60));
      using(var lum=new LinearGradientBrush(frame,
        Color.FromArgb(ClampByte(lumA+14),ClampByte(z.R+14),ClampByte(z.G+14),ClampByte(z.B+16)),
        Color.FromArgb(Math.Max(16,lumA-10),ClampByte(z.R-10),ClampByte(z.G-8),ClampByte(z.B-6)),135f)){
       g.FillRectangle(lum,frame);
      }
     }else{
      int aTop=ClampByte((int)Math.Round(z.Alpha*0.95)), aBot=ClampByte((int)Math.Round(z.Alpha*0.72));
      using(var lg=new LinearGradientBrush(frame,
        Color.FromArgb(aTop,ClampByte(z.R+22),ClampByte(z.G+22),ClampByte(z.B+24)),
        Color.FromArgb(aBot,ClampByte(z.R-10),ClampByte(z.G-8),ClampByte(z.B-6)),135f)){
       g.FillRectangle(lg,frame);
      }
     }
     if(z.Alpha>=20){
      using(var tb=new TextureBrush(GetGrainTile(),WrapMode.Tile))g.FillRectangle(tb,frame);
     }
     if(!skipRim&&bw>0){
      var inner=Rectangle.Inflate(frame,-1,-1);
      if(inner.Width>4&&inner.Height>4){
       using(var ip=Overlay.Rounded(inner,Math.Max(0,radius-1)))
       using(var bevel=new LinearGradientBrush(frame,Color.FromArgb(Math.Min(165,ba+28),255,255,255),Color.FromArgb(14,255,255,255),115f))
       using(var bp=new Pen(bevel,Math.Max(1.1f,(bw+0.25f)*scale)))g.DrawPath(bp,ip);
      }
     }
     g.Restore(state);
     if(!skipRim)DrawSelectionOrRim(g,path,scale,edit,selected,Color.FromArgb(ba,255,255,255),bw);
     return;
    }

    if(style==ZoneStyles.Liquid){
     var state=g.Save();g.SetClip(path);
     Bitmap crystalSrc=sharpWallpaper??blurredWallpaper;
     if(crystalSrc!=null&&displaySize.Width>0&&displaySize.Height>0){
      using(var refracted=RenderLiquidRefraction(z,frame,radius,crystalSrc,blurredWallpaper??crystalSrc,displaySize)){
       if(refracted!=null){
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        g.DrawImage(refracted,frame);
       }
      }
     }else{
      // Optical fallback when no wallpaper bitmap is supplied
      int baseA=ClampByte((int)Math.Round(z.Alpha*0.82));
      using(var body=new LinearGradientBrush(frame,
        Color.FromArgb(ClampByte(baseA+18),ClampByte(z.R+28),ClampByte(z.G+30),ClampByte(z.B+34)),
        Color.FromArgb(ClampByte(Math.Max(14,baseA-14)),ClampByte(z.R+6),ClampByte(z.G+10),ClampByte(z.B+18)),130f))
       g.FillRectangle(body,frame);
      int sheenH=Math.Max(14,(int)(frame.Height*0.34));
      var sheenRect=new Rectangle(frame.X,frame.Y,frame.Width,sheenH);
      using(var sheen=new LinearGradientBrush(sheenRect,Color.FromArgb(68,255,255,255),Color.FromArgb(0,255,255,255),LinearGradientMode.Vertical))
       g.FillRectangle(sheen,sheenRect);
     }
     g.Restore(state);

     // Razor-thin directional Fresnel glass rim (bright top-left & bottom-right arcs, whisper-quiet sides!)
     if(skipRim)return;
     if(edit&&selected){
      using(var pen=new Pen(Color.FromArgb(255,0,122,255),Math.Max(2.2f,2.4f*scale)))g.DrawPath(pen,path);
     }else if(bw>0){
      using(var outerGrad=new LinearGradientBrush(frame,Color.FromArgb(Math.Min(245,ba+85),255,255,255),Color.FromArgb(Math.Min(215,ba+55),240,248,255),135f)){
       var blend=new ColorBlend(4){
        Colors=new[]{
         Color.FromArgb(Math.Min(245,ba+85),255,255,255),
         Color.FromArgb(Math.Min(42,ba/4),230,242,255),
         Color.FromArgb(Math.Min(36,ba/4),255,244,248),
         Color.FromArgb(Math.Min(210,ba+50),255,255,255)
        },
        Positions=new[]{0f,0.36f,0.68f,1f}
       };
       outerGrad.InterpolationColors=blend;
       using(var pen=new Pen(outerGrad,Math.Max(1.1f,(0.6f+bw*0.55f)*scale)))g.DrawPath(pen,path);
      }
     }
    }
   }
  }

  static void DrawSelectionOrRim(Graphics g,GraphicsPath path,float scale,bool edit,bool selected,Color normalColor,float normalWidth=1f){
   if(edit&&selected){
    using(var pen=new Pen(Color.FromArgb(255,0,122,255),Math.Max(2.2f,2.4f*scale)))g.DrawPath(pen,path);
    return;
   }
   if(normalWidth<=0f||normalColor.A<=0)return;
   using(var pen=new Pen(normalColor,Math.Max(1f,normalWidth*scale)))g.DrawPath(pen,path);
  }
 }
}
