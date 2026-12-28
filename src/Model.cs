using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

namespace DesktopZones {
  [DataContract] public class Zone {
  [DataMember] public string Id=Guid.NewGuid().ToString("N");
  [DataMember] public string Name="新分区";
  [DataMember] public string Subtitle="";
  [DataMember] public string ScreenName;
  // Fractions of the monitor working area preserve layouts across scale/resolution changes.
  [DataMember] public double X=.1,Y=.1,W=.28,H=.35;
  [DataMember] public int Alpha=72, R=225,G=239,B=250;
  [DataMember] public int TextR=245,TextG=249,TextB=255;
  [DataMember] public int Radius=22;
  [DataMember] public int TitleAlpha=217;
  [DataMember] public string TitleFont="黑体";
  [DataMember] public int TitleSize=20;
  [DataMember] public int HeaderExtra=0;
  [DataMember] public bool TitleBold=true;
  [DataMember] public bool TitleShadow=true;
  [DataMember] public bool ShowTitle=true;
  [DataMember] public string TitleStyle="plain";
  [DataMember] public string TitleAlign="center";
  [DataMember] public string Style="classic";
  [DataMember] public int BlurStrength=5;
  [DataMember] public string CustomImage="";
  [DataMember] public int BorderWidth=1;
  [DataMember] public int BorderAlpha=140;
  [DataMember] public bool SoftShadow=false;
  [DataMember] public bool Locked=false;
  [DataMember] public bool Hidden=false;
  [DataMember] public string ZoneMode="frame";
  [DataMember] public string FolderPath="";
  [DataMember] public bool Collapsed=false;
  [DataMember] public string CapsuleStyle="pill";
  [DataMember] public string CapsuleCorner="round";
  [DataMember] public string CapsuleLength="medium";
  [DataMember] public bool ShowCapsuleIcon=false;
  [DataMember] public string CapsuleIcon="folder";
  [DataMember] public string ExpandTrigger="click";
  [DataMember] public string ContentView="grid";
  [DataMember] public bool AutoCollapse=true;
  [DataMember] public bool ExpandFollowsCapsule=false;
  [DataMember] public bool CapsuleSnap=false;
  [DataMember] public bool CapsuleLocked=false;
  [DataMember] public double CapsuleX=-1, CapsuleY=-1;

  [OnDeserializing] void TitleDefaults(StreamingContext context){
   Subtitle="";
   TitleAlpha=217;
   TitleFont="黑体";
   TitleSize=20;
   HeaderExtra=0;
   TitleBold=true;
   TitleShadow=true;
   ShowTitle=true;
   TitleStyle="plain";
   TitleAlign="center";
   Style="classic";
   BlurStrength=5;
   CustomImage="";
   BorderWidth=1;
   BorderAlpha=140;
   SoftShadow=false;
   Locked=false;
   Hidden=false;
   ZoneMode="frame";
   FolderPath="";
   Collapsed=false;
   CapsuleStyle="pill";
   CapsuleCorner="round";
   CapsuleLength="medium";
   ShowCapsuleIcon=false;
   CapsuleIcon="folder";
   ExpandTrigger="click";
   ContentView="grid";
   AutoCollapse=true;
   ExpandFollowsCapsule=false;
   CapsuleSnap=false;
   CapsuleLocked=false;
   CapsuleX=-1;
   CapsuleY=-1;
  }

  internal static int PercentToByte(int percent){return Clamp((int)Math.Round(percent*255.0/100.0,MidpointRounding.AwayFromZero),0,255);}
  internal static int ByteToPercent(int value){return Clamp((int)Math.Round(value*100.0/255.0,MidpointRounding.AwayFromZero),0,100);}
  internal static int TransparencyToAlpha(int transparencyPercent){return PercentToByte(100-Clamp(transparencyPercent,0,100));}
  internal static int AlphaToTransparency(int alpha){return 100-ByteToPercent(alpha);}

  internal Zone Clone(bool preserveId=false){
   return new Zone{
    Id=preserveId?Id:Guid.NewGuid().ToString("N"),
    Name=Name,
    Subtitle=Subtitle,
    ScreenName=ScreenName,
    X=X,Y=Y,W=W,H=H,
    Alpha=Alpha,R=R,G=G,B=B,
    TextR=TextR,TextG=TextG,TextB=TextB,
    Radius=Radius,
    TitleAlpha=TitleAlpha,
    TitleFont=TitleFont,
    TitleSize=TitleSize,
    HeaderExtra=HeaderExtra,
    TitleBold=TitleBold,
    TitleShadow=TitleShadow,
    ShowTitle=ShowTitle,
    TitleStyle=TitleStyle,
    TitleAlign=TitleAlign,
    Style=Style,
    BlurStrength=BlurStrength,
    CustomImage=CustomImage,
    BorderWidth=BorderWidth,
    BorderAlpha=BorderAlpha,
    SoftShadow=SoftShadow,
    Locked=Locked,
    Hidden=Hidden,
    ZoneMode=ZoneMode,
    FolderPath=FolderPath,
    Collapsed=Collapsed,
    CapsuleStyle=CapsuleStyle,
    CapsuleCorner=CapsuleCorner,
    CapsuleLength=CapsuleLength,
    ShowCapsuleIcon=ShowCapsuleIcon,
    CapsuleIcon=CapsuleIcon,
    ExpandTrigger=ExpandTrigger,
    ContentView=ContentView,
    AutoCollapse=AutoCollapse,
    ExpandFollowsCapsule=ExpandFollowsCapsule,
    CapsuleSnap=CapsuleSnap,
    CapsuleLocked=CapsuleLocked,
    CapsuleX=CapsuleX,
    CapsuleY=CapsuleY
   };
  }

  internal void CopyAppearanceFrom(Zone src){
   if(src==null)return;
   Alpha=src.Alpha;R=src.R;G=src.G;B=src.B;
   TextR=src.TextR;TextG=src.TextG;TextB=src.TextB;
   Radius=src.Radius;
   TitleAlpha=src.TitleAlpha;
   TitleFont=src.TitleFont;
   TitleSize=src.TitleSize;
   HeaderExtra=src.HeaderExtra;
   TitleBold=src.TitleBold;
   TitleShadow=src.TitleShadow;
   ShowTitle=src.ShowTitle;
   TitleStyle=src.TitleStyle;
   TitleAlign=src.TitleAlign;
   Style=src.Style;
   BlurStrength=src.BlurStrength;
   CustomImage=src.CustomImage;
   BorderWidth=src.BorderWidth;
   BorderAlpha=src.BorderAlpha;
   SoftShadow=src.SoftShadow;
   CapsuleStyle=src.CapsuleStyle;
   CapsuleCorner=src.CapsuleCorner;
   CapsuleLength=src.CapsuleLength;
   ShowCapsuleIcon=src.ShowCapsuleIcon;
   CapsuleIcon=src.CapsuleIcon;
   ExpandTrigger=src.ExpandTrigger;
   ContentView=src.ContentView;
   AutoCollapse=src.AutoCollapse;
   ExpandFollowsCapsule=src.ExpandFollowsCapsule;
   CapsuleSnap=src.CapsuleSnap;
   CapsuleLocked=src.CapsuleLocked;
  }

  internal void Normalize(){
   X=Valid(X,.1);Y=Valid(Y,.1);W=Valid(W,.28);H=Valid(H,.35);
   W=Math.Max(.06,Math.Min(1,W));H=Math.Max(.06,Math.Min(1,H));X=Math.Max(0,Math.Min(1-W,X));Y=Math.Max(0,Math.Min(1-H,Y));
   Alpha=Clamp(Alpha,15,220);R=Clamp(R,0,255);G=Clamp(G,0,255);B=Clamp(B,0,255);
   TextR=Clamp(TextR,0,255);TextG=Clamp(TextG,0,255);TextB=Clamp(TextB,0,255);
   Radius=Clamp(Radius,0,80);
   TitleAlpha=Clamp(TitleAlpha,0,255);
   if(string.IsNullOrWhiteSpace(TitleFont))TitleFont="黑体";
   TitleSize=Clamp(TitleSize,10,48);
   HeaderExtra=Clamp(HeaderExtra,-10,60);
   Style=ZoneStyles.Normalize(Style);
   BlurStrength=Clamp(BlurStrength,0,12);
   if(CustomImage==null)CustomImage="";
   CustomImage=CustomImage.Trim();
   TitleStyle=ZoneTitleStyles.Normalize(TitleStyle);
   TitleAlign=ZoneTitleAligns.Normalize(TitleAlign);
   BorderWidth=Clamp(BorderWidth,0,4);
   BorderAlpha=Clamp(BorderAlpha,0,255);
   if(Subtitle==null)Subtitle="";
   Subtitle=Subtitle.Trim();
   if(Subtitle.Length>40)Subtitle=Subtitle.Substring(0,40);
   if(string.IsNullOrWhiteSpace(Name))Name=Ui.Text("未命名分区","Untitled zone");
   if(Name.Length>60)Name=Name.Substring(0,60);
   if(string.IsNullOrWhiteSpace(Id))Id=Guid.NewGuid().ToString("N");
   ZoneMode=ZoneModes.Normalize(ZoneMode);
   FolderPath=(FolderPath??"").Trim();
   CapsuleStyle=CapsuleStyles.Normalize(CapsuleStyle);
   CapsuleCorner=CapsuleCorners.Normalize(CapsuleCorner);
   CapsuleLength=CapsuleLengths.Normalize(CapsuleLength);
   CapsuleIcon=CapsuleIcons.Normalize(CapsuleIcon);
   ExpandTrigger=ExpandTriggers.Normalize(ExpandTrigger);
   ContentView=ContentViews.Normalize(ContentView);
   if(double.IsNaN(CapsuleX)||double.IsInfinity(CapsuleX)||CapsuleX<0)CapsuleX=-1;
   else CapsuleX=Math.Max(0,Math.Min(0.96,CapsuleX));
   if(double.IsNaN(CapsuleY)||double.IsInfinity(CapsuleY)||CapsuleY<0)CapsuleY=-1;
   else CapsuleY=Math.Max(0,Math.Min(0.96,CapsuleY));
  }

  internal bool UsesCapsuleWindow(bool hostedDesktopMode){
   if(ZoneMode==ZoneModes.Portal)return true;
   if(hostedDesktopMode)return true;
   return ZoneMode==ZoneModes.Hosted&&Collapsed;
  }

  internal Point CapsulePixelOrigin(Screen s,Size capsuleSize){
   var a=s.WorkingArea;
   double fx=CapsuleX>=0?CapsuleX:X;
   double fy=CapsuleY>=0?CapsuleY:Y;
   int px=a.X+(int)Math.Round(fx*a.Width);
   int py=a.Y+(int)Math.Round(fy*a.Height);
   px=Math.Max(a.Left,Math.Min(Math.Max(a.Left,a.Right-capsuleSize.Width),px));
   py=Math.Max(a.Top,Math.Min(Math.Max(a.Top,a.Bottom-capsuleSize.Height),py));
   return new Point(px,py);
  }

  internal void SetCapsuleFromPixels(Point screenTopLeft,Screen s){
   var a=s.WorkingArea;
   CapsuleX=Math.Max(0,Math.Min(0.96,(screenTopLeft.X-a.X)/(double)Math.Max(1,a.Width)));
   CapsuleY=Math.Max(0,Math.Min(0.96,(screenTopLeft.Y-a.Y)/(double)Math.Max(1,a.Height)));
  }

  static double Valid(double n,double fallback){return double.IsNaN(n)||double.IsInfinity(n)?fallback:n;}
  static int Clamp(int n,int lo,int hi){return Math.Max(lo,Math.Min(hi,n));}
  internal Rectangle Pixels(Screen s){var a=s.WorkingArea;return new Rectangle(a.X-s.Bounds.X+(int)Math.Round(X*a.Width),a.Y-s.Bounds.Y+(int)Math.Round(Y*a.Height),(int)Math.Round(W*a.Width),(int)Math.Round(H*a.Height));}
  internal void FromPixels(Rectangle r,Screen s){var a=s.WorkingArea;X=(r.X-(a.X-s.Bounds.X))/(double)a.Width;Y=(r.Y-(a.Y-s.Bounds.Y))/(double)a.Height;W=r.Width/(double)a.Width;H=r.Height/(double)a.Height;Normalize();}
  public override string ToString(){return Name;}
 }

 [DataContract] public class LayoutProfile {
  [DataMember] public string Name="";
  [DataMember] public List<Zone> Zones=new List<Zone>();
 }

 [DataContract] public class MonitorLayoutSnapshot {
  [DataMember] public string Signature="";
  [DataMember] public List<Zone> Zones=new List<Zone>();
 }

 [DataContract] public class TaskbarStateConfig {
  [DataMember] public bool Enabled=true;
  [DataMember] public string Accent="clear"; // normal, opaque, clear, blur, acrylic
  [DataMember] public string ColorHex="#00000000"; // #RRGGBBAA
  [DataMember] public bool ShowLine=false;
  [DataMember] public bool ShowPeek=true;
  [DataMember] public double BlurRadius=9.0;

  internal void Normalize(bool alwaysEnabled){
   if(alwaysEnabled)Enabled=true;
   Accent=TaskbarManager.NormalizeMode(Accent);
   if(string.IsNullOrWhiteSpace(ColorHex)||!ColorHex.StartsWith("#")||(ColorHex.Length!=7&&ColorHex.Length!=9))ColorHex=DefaultColorFor(Accent);
   BlurRadius=Math.Max(0.0,Math.Min(75.0,BlurRadius));
  }

  internal static string DefaultColorFor(string accent){
   if(accent=="acrylic")return "#14182080";
   if(accent=="blur")return "#00000024";
   if(accent=="opaque")return "#181C24FF";
   return "#00000000";
  }

  internal static Color ParseColor(string hex,out int alpha){
   alpha=0;
   if(string.IsNullOrWhiteSpace(hex))return Color.FromArgb(20,24,32);
   string h=hex.Trim().TrimStart('#');
   try{
    if(h.Length==6){
     alpha=255;
     return Color.FromArgb(Convert.ToInt32(h.Substring(0,2),16),Convert.ToInt32(h.Substring(2,2),16),Convert.ToInt32(h.Substring(4,2),16));
    }
    if(h.Length==8){
     alpha=Convert.ToInt32(h.Substring(6,2),16);
     return Color.FromArgb(Convert.ToInt32(h.Substring(0,2),16),Convert.ToInt32(h.Substring(2,2),16),Convert.ToInt32(h.Substring(4,2),16));
    }
   }catch{}
   return Color.FromArgb(20,24,32);
  }

  internal static string FormatHex(Color c,int alpha){
   int a=Math.Max(0,Math.Min(255,alpha));
   return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}",c.R,c.G,c.B,a);
  }
 }

 [DataContract] public class Layout {
  [DataMember] public int Version=1;
  [DataMember] public List<Zone> Zones=new List<Zone>();
  [DataMember] public bool SnapToGrid=true;
  [DataMember] public bool ShowGuides=true;
  [DataMember] public bool DoubleClickOpensSettings=true;
  [DataMember] public bool DoubleClickDesktopHide=false;
  [DataMember] public string DoubleClickDesktopHideMode="pure";
  [DataMember] public string BackupSchedule="daily";
  [DataMember] public bool HotkeySettings=true;
  [DataMember] public int SettingsModifiers=3;
  [DataMember] public int SettingsKey=0x44;           // Ctrl + Alt + D
  [DataMember] public bool HotkeyCloseEditor=true;
  [DataMember] public int CloseEditorModifiers=3;
  [DataMember] public int CloseEditorKey=0x51;        // Ctrl + Alt + Q
  [DataMember] public bool HotkeyExitApp=true;
  [DataMember] public int ExitAppModifiers=3;
  [DataMember] public int ExitAppKey=0x58;            // Ctrl + Alt + X
  [DataMember] public bool HotkeyHide=true;
  [DataMember] public int HideModifiers=3;
  [DataMember] public int HideKey=0x48;               // Ctrl + Alt + H
  [DataMember] public bool HotkeyPureWallpaper=true;
  [DataMember] public int PureWallpaperModifiers=3;
  [DataMember] public int PureWallpaperKey=0x42;      // Ctrl + Alt + B (avoids WeChat Ctrl+Alt+W)
  [DataMember] public bool HotkeyEditDesktop=true;
  [DataMember] public int EditDesktopModifiers=3;
  [DataMember] public int EditDesktopKey=0x45;        // Ctrl + Alt + E
  [DataMember] public bool TrimOnClose=true;
  [DataMember] public bool AutoMonitorProfile=false;
  [DataMember] public bool HostedDesktopMode=false;
  [DataMember] public string LooseIconsPolicy="capsule";
  [DataMember] public string WindowBackdrop="solid";
  [DataMember] public bool TaskbarEnabled=false;
  [DataMember] public string TaskbarMode="clear";
  [DataMember] public bool TaskbarHideLine=true;
  [DataMember] public bool TaskbarMaximizedNormal=true;
  [DataMember] public TaskbarStateConfig TaskbarDesktop;
  [DataMember] public TaskbarStateConfig TaskbarVisible;
  [DataMember] public TaskbarStateConfig TaskbarMaximized;
  [DataMember] public TaskbarStateConfig TaskbarStart;
  [DataMember] public TaskbarStateConfig TaskbarSearch;
  [DataMember] public TaskbarStateConfig TaskbarTaskView;
  [DataMember] public TaskbarStateConfig TaskbarBatterySaver;
  [DataMember] public List<LayoutProfile> Profiles=new List<LayoutProfile>();
  [DataMember] public List<MonitorLayoutSnapshot> MonitorLayouts=new List<MonitorLayoutSnapshot>();
  [DataMember(EmitDefaultValue=false)] public string LastMonitorSignature;

  [OnDeserializing] void Defaults(StreamingContext context){
   SnapToGrid=true;
   ShowGuides=true;
   DoubleClickOpensSettings=true;
   DoubleClickDesktopHide=false;
   DoubleClickDesktopHideMode="pure";
   BackupSchedule="daily";
   HotkeySettings=true;SettingsModifiers=3;SettingsKey=0x44;
   HotkeyCloseEditor=true;CloseEditorModifiers=3;CloseEditorKey=0x51;
   HotkeyExitApp=true;ExitAppModifiers=3;ExitAppKey=0x58;
   HotkeyHide=true;HideModifiers=3;HideKey=0x48;
   HotkeyPureWallpaper=true;PureWallpaperModifiers=3;PureWallpaperKey=0x42;
   HotkeyEditDesktop=true;EditDesktopModifiers=3;EditDesktopKey=0x45;
   TrimOnClose=true;
   AutoMonitorProfile=false;
   HostedDesktopMode=false;
   LooseIconsPolicy="capsule";
   WindowBackdrop="solid";
   TaskbarEnabled=false;
   TaskbarMode="clear";
   TaskbarHideLine=true;
   TaskbarMaximizedNormal=true;
   Profiles=new List<LayoutProfile>();
   MonitorLayouts=new List<MonitorLayoutSnapshot>();
  }

  public void Normalize(){Normalize(true);}
  internal void Normalize(bool rebindScreens){
   if(WindowBackdrop!="mica"&&WindowBackdrop!="acrylic")WindowBackdrop="solid";
   if(LooseIconsPolicy!="hide")LooseIconsPolicy="capsule";
   if(!new[]{"zones","icons","both","pure"}.Contains(DoubleClickDesktopHideMode))DoubleClickDesktopHideMode="pure";
   if(BackupSchedule!="off"&&BackupSchedule!="weekly")BackupSchedule="daily";
   if(SettingsModifiers<=0)SettingsModifiers=3;if(SettingsKey<=0)SettingsKey=0x44;
   if(CloseEditorModifiers<=0)CloseEditorModifiers=3;if(CloseEditorKey<=0)CloseEditorKey=0x51;
   if(ExitAppModifiers<=0)ExitAppModifiers=3;if(ExitAppKey<=0)ExitAppKey=0x58;
   if(HideModifiers<=0)HideModifiers=3;if(HideKey<=0)HideKey=0x48;
   if(PureWallpaperModifiers<=0)PureWallpaperModifiers=3;if(PureWallpaperKey<=0)PureWallpaperKey=0x42;
   if(EditDesktopModifiers<=0)EditDesktopModifiers=3;if(EditDesktopKey<=0)EditDesktopKey=0x45;
   TaskbarMode=TaskbarManager.NormalizeMode(TaskbarMode);
   EnsureTaskbarStates();
   if(Zones==null)Zones=new List<Zone>();
   if(Zones.Count>200)throw new InvalidDataException(Ui.Text("配置分区超过 200 个，请检查配置文件。","The layout contains more than 200 zones."));
   Zones=Zones.Where(z=>z!=null).ToList();
   foreach(var z in Zones){
    z.Normalize();
    if(rebindScreens&&!Screen.AllScreens.Any(s=>s.DeviceName==z.ScreenName))z.ScreenName=Screen.PrimaryScreen.DeviceName;
   }
   if(Profiles==null)Profiles=new List<LayoutProfile>();
   Profiles=Profiles.Where(p=>p!=null&&!string.IsNullOrWhiteSpace(p.Name)).Take(24).ToList();
   foreach(var p in Profiles){
    p.Name=p.Name.Trim();
    if(p.Name.Length>40)p.Name=p.Name.Substring(0,40);
    if(p.Zones==null)p.Zones=new List<Zone>();
    p.Zones=p.Zones.Where(z=>z!=null).Take(200).ToList();
    foreach(var z in p.Zones)z.Normalize();
   }
   if(MonitorLayouts==null)MonitorLayouts=new List<MonitorLayoutSnapshot>();
   MonitorLayouts=MonitorLayouts.Where(m=>m!=null&&!string.IsNullOrWhiteSpace(m.Signature)).Take(12).ToList();
   foreach(var m in MonitorLayouts){
    if(m.Zones==null)m.Zones=new List<Zone>();
    m.Zones=m.Zones.Where(z=>z!=null).Take(200).ToList();
    foreach(var z in m.Zones)z.Normalize();
   }
  }

  internal void EnsureTaskbarStates(){
   string baseAccent=TaskbarManager.NormalizeMode(TaskbarMode);
   string baseCol=TaskbarStateConfig.DefaultColorFor(baseAccent);
   bool showLine=!TaskbarHideLine;
   if(TaskbarDesktop==null)TaskbarDesktop=new TaskbarStateConfig{Enabled=true,Accent=baseAccent,ColorHex=baseCol,ShowLine=showLine,ShowPeek=false,BlurRadius=9.0};
   if(TaskbarVisible==null)TaskbarVisible=new TaskbarStateConfig{Enabled=false,Accent=baseAccent,ColorHex=baseCol,ShowLine=showLine,ShowPeek=true,BlurRadius=9.0};
   if(TaskbarMaximized==null)TaskbarMaximized=new TaskbarStateConfig{Enabled=false,Accent=TaskbarMaximizedNormal?"normal":baseAccent,ColorHex=TaskbarMaximizedNormal?"#00000000":baseCol,ShowLine=TaskbarMaximizedNormal||showLine,ShowPeek=true,BlurRadius=9.0};
   if(TaskbarStart==null)TaskbarStart=new TaskbarStateConfig{Enabled=false,Accent="normal",ColorHex="#00000000",ShowLine=true,ShowPeek=true,BlurRadius=9.0};
   if(TaskbarSearch==null)TaskbarSearch=new TaskbarStateConfig{Enabled=false,Accent="normal",ColorHex="#00000000",ShowLine=true,ShowPeek=true,BlurRadius=9.0};
   if(TaskbarTaskView==null)TaskbarTaskView=new TaskbarStateConfig{Enabled=true,Accent="normal",ColorHex="#00000000",ShowLine=true,ShowPeek=false,BlurRadius=9.0};
   if(TaskbarBatterySaver==null)TaskbarBatterySaver=new TaskbarStateConfig{Enabled=true,Accent="opaque",ColorHex="#181C24FF",ShowLine=false,ShowPeek=true,BlurRadius=9.0};
   TaskbarDesktop.Normalize(true);
   TaskbarVisible.Normalize(false);
   TaskbarMaximized.Normalize(false);
   TaskbarStart.Normalize(false);
   TaskbarSearch.Normalize(false);
   TaskbarTaskView.Normalize(false);
   TaskbarBatterySaver.Normalize(false);
  }

  internal void ResetTaskbarStates(){
   TaskbarMode="clear";TaskbarHideLine=true;TaskbarMaximizedNormal=true;
   TaskbarDesktop=null;TaskbarVisible=null;TaskbarMaximized=null;
   TaskbarStart=null;TaskbarSearch=null;TaskbarTaskView=null;TaskbarBatterySaver=null;
   EnsureTaskbarStates();
  }

  internal TaskbarStateConfig GetTaskbarState(string key){
   EnsureTaskbarStates();
   switch(key){
    case "visible": return TaskbarVisible;
    case "maximized": return TaskbarMaximized;
    case "start": return TaskbarStart;
    case "search": return TaskbarSearch;
    case "task_view": return TaskbarTaskView;
    case "battery": return TaskbarBatterySaver;
    default: return TaskbarDesktop;
   }
  }

  internal static List<Zone> CloneZones(IEnumerable<Zone> zones,bool preserveIds=true){
   var list=new List<Zone>();
   if(zones==null)return list;
   foreach(var z in zones)if(z!=null)list.Add(z.Clone(preserveIds));
   return list;
  }

  internal void RememberMonitorLayout(string signature){
   if(string.IsNullOrWhiteSpace(signature))return;
   MonitorLayouts.RemoveAll(item=>item.Signature==signature);
   MonitorLayouts.Insert(0,new MonitorLayoutSnapshot{Signature=signature,Zones=CloneZones(Zones)});
   if(MonitorLayouts.Count>12)MonitorLayouts.RemoveRange(12,MonitorLayouts.Count-12);
   LastMonitorSignature=signature;
  }

  internal bool RestoreMonitorLayout(string signature){
   var snapshot=MonitorLayouts.FirstOrDefault(item=>item.Signature==signature);
   if(snapshot==null)return false;
   Zones=CloneZones(snapshot.Zones);
   return true;
  }

  internal bool SwitchMonitorLayout(string previous,string current){
   if(!AutoMonitorProfile||previous==current)return false;
   // On cold start the saved snapshot retains the original monitor assignments.
   if(previous!=null)RememberMonitorLayout(previous);
   else if(LastMonitorSignature==current)return false;
   return RestoreMonitorLayout(current);
  }

  internal static string SerializeZones(List<Zone> zones){
   using(var ms=new MemoryStream()){
    new DataContractJsonSerializer(typeof(List<Zone>)).WriteObject(ms,zones??new List<Zone>());
    return Encoding.UTF8.GetString(ms.ToArray());
   }
  }

  internal static List<Zone> DeserializeZones(string json){
   using(var ms=new MemoryStream(Encoding.UTF8.GetBytes(json))){
    var list=(List<Zone>)new DataContractJsonSerializer(typeof(List<Zone>)).ReadObject(ms);
    if(list==null)return new List<Zone>();
    foreach(var z in list)z.Normalize();
    return list;
   }
  }

  internal static List<Zone> BuildTemplate(string key,string screenName){
   string s=string.IsNullOrWhiteSpace(screenName)?Screen.PrimaryScreen.DeviceName:screenName;
   var list=new List<Zone>();
   if(key=="quad"){
    list.Add(new Zone{Name=Ui.Text("常用工作","Workspace"),ScreenName=s,X=.04,Y=.08,W=.43,H=.35,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("重要资料","Important"),ScreenName=s,X=.53,Y=.08,W=.43,H=.35,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("素材归档","Assets"),ScreenName=s,X=.04,Y=.55,W=.43,H=.36,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("临时收件箱","Inbox"),ScreenName=s,X=.53,Y=.55,W=.43,H=.36,Style=ZoneStyles.Liquid});
   }else if(key=="left_focus"){
    list.Add(new Zone{Name=Ui.Text("核心项目","Main Focus"),ScreenName=s,X=.04,Y=.08,W=.45,H=.83,Style=ZoneStyles.Frosted});
    list.Add(new Zone{Name=Ui.Text("常用工具","Tools"),ScreenName=s,X=.54,Y=.08,W=.42,H=.35,Style=ZoneStyles.Frosted});
    list.Add(new Zone{Name=Ui.Text("待办与临时","Queue"),ScreenName=s,X=.54,Y=.55,W=.42,H=.36,Style=ZoneStyles.Frosted});
   }else if(key=="three_col"){
    list.Add(new Zone{Name=Ui.Text("日常高频","Daily"),ScreenName=s,X=.04,Y=.09,W=.28,H=.82,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("进行中","In Progress"),ScreenName=s,X=.36,Y=.09,W=.28,H=.82,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("归档参考","Archive"),ScreenName=s,X=.68,Y=.09,W=.28,H=.82,Style=ZoneStyles.Liquid});
   }else if(key=="dock"){
    list.Add(new Zone{Name=Ui.Text("工作区","Work"),ScreenName=s,X=.04,Y=.08,W=.43,H=.50,Style=ZoneStyles.Card});
    list.Add(new Zone{Name=Ui.Text("创意与参考","Reference"),ScreenName=s,X=.53,Y=.08,W=.43,H=.50,Style=ZoneStyles.Card});
    list.Add(new Zone{Name=Ui.Text("快捷停靠栏","Quick Dock"),ScreenName=s,X=.04,Y=.70,W=.92,H=.22,Style=ZoneStyles.Liquid});
   }else if(key=="ultrawide"){
    list.Add(new Zone{Name=Ui.Text("常用软件","Apps"),ScreenName=s,X=.02,Y=.08,W=.18,H=.83,Style=ZoneStyles.Frosted});
    list.Add(new Zone{Name=Ui.Text("主项目","Primary"),ScreenName=s,X=.23,Y=.08,W=.24,H=.35,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("文档素材","Documents"),ScreenName=s,X=.23,Y=.55,W=.24,H=.36,Style=ZoneStyles.Liquid});
    list.Add(new Zone{Name=Ui.Text("工具箱","Utilities"),ScreenName=s,X=.50,Y=.08,W=.22,H=.83,Style=ZoneStyles.Frosted});
    list.Add(new Zone{Name=Ui.Text("临时区","Temp"),ScreenName=s,X=.75,Y=.08,W=.22,H=.83,Style=ZoneStyles.Frosted});
   }else{
    return Default().Zones;
   }
   foreach(var z in list)z.Normalize();
   return list;
  }

  // Guarantees zero visual overlap (including upward-extending title bands) after grid snapping
  internal static void SeparateOverlaps(List<Zone> zones,Screen screen,int headerAllowancePx,int minGapPx){
   if(zones==null||zones.Count<2||screen==null)return;
   var area=screen.WorkingArea;
   int minSepY=Math.Max(16,headerAllowancePx+minGapPx);
   int minSepX=Math.Max(10,minGapPx);
   var rects=new Rectangle[zones.Count];
   for(int i=0;i<zones.Count;i++)rects[i]=zones[i].Pixels(screen);

   for(int pass=0;pass<3;pass++){
    for(int i=0;i<zones.Count;i++){
     for(int j=i+1;j<zones.Count;j++){
      if(zones[i].ScreenName!=zones[j].ScreenName)continue;
      var a=rects[i];var b=rects[j];
      // Check horizontal overlap -> enforce vertical separation (including title band of lower zone)
      bool xOverlap=a.Left<b.Right-4 && b.Left<a.Right-4;
      bool yOverlap=a.Top<b.Bottom+minSepY && b.Top<a.Bottom+minSepY;
      if(xOverlap && yOverlap){
       // Decide whether this pair is stacked vertically or side-by-side
       int dx=Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left);
       int dy=Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top);
       if(dx>=dy){
        // Vertically stacked: upper shrinks bottom or lower moves top down
        int upperIdx=a.Top<=b.Top?i:j;
        int lowerIdx=upperIdx==i?j:i;
        var up=rects[upperIdx];var lo=rects[lowerIdx];
        int needed=up.Bottom+minSepY-lo.Top;
        if(needed>0){
         int cutUp=Math.Min(needed/2+needed%2,Math.Max(0,up.Height-90));
         up.Height-=cutUp;
         int rem=needed-cutUp;
         if(rem>0){
          int shiftLo=Math.Min(rem,Math.Max(0,lo.Height-90));
          lo.Y+=shiftLo;lo.Height-=shiftLo;
         }
         rects[upperIdx]=up;rects[lowerIdx]=lo;
        }
       }else{
        // Side-by-side: enforce horizontal gap
        int leftIdx=a.Left<=b.Left?i:j;
        int rightIdx=leftIdx==i?j:i;
        var lt=rects[leftIdx];var rt=rects[rightIdx];
        int needed=lt.Right+minSepX-rt.Left;
        if(needed>0){
         int cutLt=Math.Min(needed,Math.Max(0,lt.Width-100));
         lt.Width-=cutLt;
         rects[leftIdx]=lt;
        }
       }
      }
     }
    }
   }
   for(int i=0;i<zones.Count;i++)zones[i].FromPixels(rects[i],screen);
  }

  internal static Layout Default(){
   var l=new Layout();string s=Screen.PrimaryScreen.DeviceName;
   l.Zones.Add(new Zone{Name=Ui.Text("常用文件","Frequently used"),ScreenName=s,X=.25,Y=.10,W=.22,H=.78});
   l.Zones.Add(new Zone{Name=Ui.Text("重要文件","Important files"),ScreenName=s,X=.70,Y=.10,W=.26,H=.33});
   l.Zones.Add(new Zone{Name=Ui.Text("临时文件","Temporary files"),ScreenName=s,X=.49,Y=.54,W=.19,H=.34});
   l.Zones.Add(new Zone{Name=Ui.Text("正在进行","In progress"),ScreenName=s,X=.70,Y=.54,W=.26,H=.34});
   return l;
  }
 }

 internal static class ZoneModes {
  internal const string Frame="frame", Portal="portal", Hosted="hosted";
  internal static string Normalize(string v){
   if(string.Equals(v,Portal,StringComparison.OrdinalIgnoreCase))return Portal;
   if(string.Equals(v,Hosted,StringComparison.OrdinalIgnoreCase))return Hosted;
   return Frame;
  }
 }

 internal static class CapsuleStyles {
  internal const string Icon="icon", Pill="pill";
  internal static string Normalize(string v){
   return string.Equals(v,Icon,StringComparison.OrdinalIgnoreCase)?Icon:Pill;
  }
 }

 internal static class CapsuleCorners {
  internal const string Round="round", Square="square";
  internal static string Normalize(string v){
   return string.Equals(v,Square,StringComparison.OrdinalIgnoreCase)?Square:Round;
  }
 }

 internal static class CapsuleLengths {
  internal const string Short="short", Medium="medium", Long="long";
  internal static string Normalize(string v){
   if(string.Equals(v,Short,StringComparison.OrdinalIgnoreCase))return Short;
   if(string.Equals(v,Long,StringComparison.OrdinalIgnoreCase))return Long;
   return Medium;
  }
 }

 internal static class ExpandTriggers {
  internal const string Click="click", Hover="hover";
  internal static string Normalize(string v){
   return string.Equals(v,Hover,StringComparison.OrdinalIgnoreCase)?Hover:Click;
  }
 }

 internal static class ContentViews {
  internal const string Grid="grid", List="list";
  internal static string Normalize(string v){
   return string.Equals(v,List,StringComparison.OrdinalIgnoreCase)?List:Grid;
  }
 }

 internal class Store {
  internal readonly string FileName;
  internal string Warning;
  internal Store(string path){FileName=path;}
  internal Layout Read(){
   if(!File.Exists(FileName))return Layout.Default();
   try{return ReadFile(FileName);}catch(Exception e){
    if(File.Exists(FileName+".bak")){try{var l=ReadFile(FileName+".bak");Warning=Ui.Text("布局文件读取失败，已恢复上一份备份。","Could not read the layout. The previous backup was restored.");return l;}catch{}}
    Warning=Ui.Text("布局文件读取失败，已显示默认布局。损坏文件保留在原处。\n","Could not read the layout. The default layout is shown. The damaged file was kept.\n")+e.Message;return Layout.Default();
   }
  }
  internal static Layout ReadFile(string path){
   string txt=File.ReadAllText(path,Encoding.UTF8).TrimStart('\uFEFF');
   using(var ms=new MemoryStream(Encoding.UTF8.GetBytes(txt)))return ReadConfiguration(ms);
  }
  static Layout ReadConfiguration(Stream stream,bool rebindScreens=true){
   var layout=(Layout)new DataContractJsonSerializer(typeof(Layout)).ReadObject(stream);
   if(layout==null||layout.Version!=1)throw new InvalidDataException(Ui.Text("不支持的布局格式","Unsupported layout format"));
   layout.Normalize(rebindScreens);
   return layout;
  }
  internal static string Serialize(Layout layout){
   using(var stream=new MemoryStream()){
    new DataContractJsonSerializer(typeof(Layout)).WriteObject(stream,layout);
    return Encoding.UTF8.GetString(stream.ToArray());
   }
  }
  internal static Layout Deserialize(string json){
   string clean=(json??"").TrimStart('\uFEFF');
   using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(clean)))return ReadConfiguration(stream);
  }
  internal void Save(Layout l){
   l.Normalize(false);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FileName)));string temp=FileName+".tmp";
   using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){new DataContractJsonSerializer(typeof(Layout)).WriteObject(f,l);f.Flush(true);}
   // Read back before replacing the previous valid layout.
   using(var stream=File.OpenRead(temp))ReadConfiguration(stream,false);
   if(File.Exists(FileName))File.Replace(temp,FileName,FileName+".bak");else File.Move(temp,FileName);
  }
 }
}
