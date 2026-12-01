using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace DesktopZones {
 [DataContract] public class Zone {
  [DataMember] public string Id=Guid.NewGuid().ToString("N");
  [DataMember] public string Name="新分区";
  [DataMember] public string ScreenName;
  // Fractions of the monitor working area preserve layouts across scale/resolution changes.
  [DataMember] public double X=.1,Y=.1,W=.28,H=.35;
  [DataMember] public int Alpha=72, R=225,G=239,B=250;
  [DataMember] public int TextR=245,TextG=249,TextB=255;
  [DataMember] public int Radius=22;
  [DataMember] public int TitleAlpha=217;
  [DataMember] public string TitleFont="黑体";
  [DataMember] public bool TitleBold=true;
  [OnDeserializing] void TitleDefaults(StreamingContext context){TitleAlpha=217;TitleFont="黑体";TitleBold=true;}
  internal void Normalize(){
   X=Valid(X,.1);Y=Valid(Y,.1);W=Valid(W,.28);H=Valid(H,.35);
   W=Math.Max(.06,Math.Min(1,W));H=Math.Max(.06,Math.Min(1,H));X=Math.Max(0,Math.Min(1-W,X));Y=Math.Max(0,Math.Min(1-H,Y));
   Alpha=Clamp(Alpha,15,220);R=Clamp(R,0,255);G=Clamp(G,0,255);B=Clamp(B,0,255);TextR=Clamp(TextR,0,255);TextG=Clamp(TextG,0,255);TextB=Clamp(TextB,0,255);Radius=Clamp(Radius,0,80);
   TitleAlpha=Clamp(TitleAlpha,0,255);if(string.IsNullOrWhiteSpace(TitleFont))TitleFont="黑体";
   if(string.IsNullOrWhiteSpace(Name))Name=Ui.Text("未命名分区","Untitled zone");if(Name.Length>60)Name=Name.Substring(0,60);
   if(string.IsNullOrWhiteSpace(Id))Id=Guid.NewGuid().ToString("N");
  }
  static double Valid(double n,double fallback){return double.IsNaN(n)||double.IsInfinity(n)?fallback:n;}
  static int Clamp(int n,int lo,int hi){return Math.Max(lo,Math.Min(hi,n));}
  internal Rectangle Pixels(Screen s){var a=s.WorkingArea;return new Rectangle(a.X-s.Bounds.X+(int)Math.Round(X*a.Width),a.Y-s.Bounds.Y+(int)Math.Round(Y*a.Height),(int)Math.Round(W*a.Width),(int)Math.Round(H*a.Height));}
  internal void FromPixels(Rectangle r,Screen s){var a=s.WorkingArea;X=(r.X-(a.X-s.Bounds.X))/(double)a.Width;Y=(r.Y-(a.Y-s.Bounds.Y))/(double)a.Height;W=r.Width/(double)a.Width;H=r.Height/(double)a.Height;Normalize();}
  public override string ToString(){return Name;}
 }
 [DataContract] public class Layout {
  [DataMember] public int Version=1;
  [DataMember] public List<Zone> Zones=new List<Zone>();
  [DataMember] public bool SnapToGrid=true;
  [OnDeserializing] void Defaults(StreamingContext context){SnapToGrid=true;}
  public void Normalize(){
   if(Zones==null)Zones=new List<Zone>();if(Zones.Count>200)throw new InvalidDataException(Ui.Text("配置分区超过 200 个，请检查配置文件。","The layout contains more than 200 zones."));
   Zones=Zones.Where(z=>z!=null).ToList();foreach(var z in Zones){z.Normalize();if(!Screen.AllScreens.Any(s=>s.DeviceName==z.ScreenName))z.ScreenName=Screen.PrimaryScreen.DeviceName;}
  }
  internal static Layout Default(){var l=new Layout();string s=Screen.PrimaryScreen.DeviceName;
   l.Zones.Add(new Zone{Name=Ui.Text("常用文件","Frequently used"),ScreenName=s,X=.25,Y=.13,W=.22,H=.69});
   l.Zones.Add(new Zone{Name=Ui.Text("重要文件","Important files"),ScreenName=s,X=.7,Y=.13,W=.26,H=.32});
   l.Zones.Add(new Zone{Name=Ui.Text("临时文件","Temporary files"),ScreenName=s,X=.49,Y=.5,W=.19,H=.32});
   l.Zones.Add(new Zone{Name=Ui.Text("正在进行","In progress"),ScreenName=s,X=.7,Y=.5,W=.26,H=.32});return l;}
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
  internal static Layout ReadFile(string path){using(var f=File.OpenRead(path)){var l=(Layout)new DataContractJsonSerializer(typeof(Layout)).ReadObject(f);if(l==null || l.Version!=1)throw new InvalidDataException(Ui.Text("不支持的布局格式","Unsupported layout format"));l.Normalize();return l;}}
  internal void Save(Layout l){
   l.Normalize();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FileName)));string temp=FileName+".tmp";
   using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){new DataContractJsonSerializer(typeof(Layout)).WriteObject(f,l);f.Flush(true);}
   // Read back before replacing the previous valid layout.
   ReadFile(temp);
   if(File.Exists(FileName))File.Replace(temp,FileName,FileName+".bak");else File.Move(temp,FileName);
  }
 }
}
