using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class SelfTest {
  internal static void Run(){var log=new StringBuilder();int passed=0;string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"selftest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
   Action<bool,string> check=delegate(bool ok,string message){if(!ok)throw new Exception("FAIL: "+message);passed++;log.AppendLine("PASS: "+message);};
   try{
    var z=new Zone{X=double.NaN,Y=-20,W=5,H=double.PositiveInfinity,Alpha=999,R=-5,Name=""};z.Normalize();check(z.X>=0&&z.Y>=0&&z.W<=1&&z.X+z.W<=1&&z.Y+z.H<=1,"invalid and out-of-bounds geometry normalized");check(z.Alpha==220&&z.R==0&&z.Name==Ui.Text("未命名分区","Untitled zone"),"invalid appearance normalized");
    var languagePath=Path.Combine(root,"language.txt");
    check(Ui.ReadPreference(languagePath)==Ui.Auto,"missing language preference follows Windows");
    Ui.WritePreference(languagePath,Ui.English);
    check(Ui.ReadPreference(languagePath)==Ui.English&&Ui.Resolve(Ui.English,"zh-CN")==Ui.English,"English choice persists and overrides Windows");
    Ui.WritePreference(languagePath,Ui.Chinese);
    check(Ui.ReadPreference(languagePath)==Ui.Chinese&&Ui.Resolve(Ui.Chinese,"en-US")==Ui.Chinese,"Chinese choice replaces the previous choice and overrides Windows");
    Ui.WritePreference(languagePath,Ui.Auto);
    check(Ui.ReadPreference(languagePath)==Ui.Auto&&Ui.Resolve(Ui.Auto,"zh-CN")==Ui.Chinese&&Ui.Resolve(Ui.Auto,"de-DE")==Ui.English,"automatic language follows Chinese Windows and falls back to English");
    File.WriteAllText(languagePath,"invalid");
    check(Ui.ReadPreference(languagePath)==Ui.Auto,"invalid language preference falls back to automatic");
    var s=Screen.PrimaryScreen;var expected=new Rectangle(s.WorkingArea.Width/4,s.WorkingArea.Height/5,s.WorkingArea.Width/3,s.WorkingArea.Height/3);z.FromPixels(expected,s);var actual=z.Pixels(s);check(Math.Abs(actual.X-expected.X)<=1&&Math.Abs(actual.Width-expected.Width)<=1,"pixel/fraction conversion round trip");
    var store=new Store(Path.Combine(root,"layout.json"));var l=Layout.Default();l.Zones[0].Name="中文测试 🌿";store.Save(l);var first=store.Read();check(first.Zones.Count==4&&first.Zones[0].Name=="中文测试 🌿","unicode layout persistence");
    l.Zones[0].Name="已更新";store.Save(l);check(store.Read().Zones[0].Name=="已更新"&&File.Exists(store.FileName+".bak"),"atomic replace with previous backup");
    File.WriteAllText(store.FileName,"broken");var restored=store.Read();check(restored.Zones[0].Name=="中文测试 🌿"&&store.Warning!=null,"corrupt primary recovers backup");
    l.Zones.Clear();store.Save(l);check(store.Read().Zones.Count==0,"zero zones persist without reset");
    l.Zones.Add(new Zone{ScreenName="disconnected-monitor",X=.98,W=.3});l.Normalize();check(l.Zones[0].ScreenName==Screen.PrimaryScreen.DeviceName&&l.Zones[0].X<=.7,"disconnected monitor and bounds recover");
    using(var bitmap=new Bitmap(400,300))using(var g=Graphics.FromImage(bitmap)){Overlay.DrawZone(g,l.Zones[0],new Rectangle(20,20,200,150),1,false,false);check(bitmap.GetPixel(80,100).A>0&&bitmap.GetPixel(0,0).A==0,"per-pixel background opacity and outside transparency");}
    var area=new Rectangle(0,0,2560,1528);var origin=new Point(3,2);var step=new Size(116,164);var snapped=DesktopMetrics.SnapRectangle(new Rectangle(590,390,563,1054),area,origin,step,false);
    check((snapped.Left-origin.X)%step.Width==0&&(snapped.Top-origin.Y)%step.Height==0&&snapped.Width%step.Width==0&&snapped.Height%step.Height==0,"all four edges snap to actual lattice phase");
    check(area.Contains(snapped),"snapped rectangle remains inside work area");
    check(DesktopMetrics.SnapRectangle(snapped,area,origin,step,false)==snapped,"snapping is idempotent");
    var grown=DesktopMetrics.SnapRectangle(new Rectangle(snapped.X,snapped.Y,2300,1600),area,origin,step,true);check(grown.Left==snapped.Left&&grown.Top==snapped.Top&&area.Contains(grown),"resize preserves top-left and clips right/bottom to grid");
    var secondScreen=new Rectangle(-1920,-200,1920,1080);var negative=DesktopMetrics.SnapRectangle(new Rectangle(-2100,-320,560,600),secondScreen,new Point(-1917,-198),new Size(116,164),false);check(secondScreen.Contains(negative),"negative-coordinate monitor clamps to grid");
    var loaded=store.Read();check(loaded.SnapToGrid,"grid setting survives persistence");
    var xml=new System.Xml.XmlDocument();xml.LoadXml(StartupGuard.Xml());var ns=new System.Xml.XmlNamespaceManager(xml.NameTable);ns.AddNamespace("t","http://schemas.microsoft.com/windows/2004/02/mit/task");check(xml.SelectSingleNode("//t:LogonTrigger/t:Delay",ns).InnerText=="PT60S"&&xml.SelectSingleNode("//t:Exec/t:Arguments",ns).InnerText=="--startup-check","guard logon trigger delay and isolated arguments");
    check(xml.SelectSingleNode("//t:RunLevel",ns).InnerText=="LeastPrivilege"&&xml.SelectSingleNode("//t:LogonType",ns).InnerText=="InteractiveToken","guard uses current interactive user without elevation");
    var mainXml=new System.Xml.XmlDocument();mainXml.LoadXml(StartupGuard.MainXml());var mainNs=new System.Xml.XmlNamespaceManager(mainXml.NameTable);mainNs.AddNamespace("t","http://schemas.microsoft.com/windows/2004/02/mit/task");
    check(mainXml.SelectSingleNode("//t:LogonTrigger/t:Delay",mainNs).InnerText=="PT10S"&&mainXml.SelectSingleNode("//t:Exec/t:Arguments",mainNs).InnerText=="--background","main logon task is separate from guard and launches background app");
    check(mainXml.SelectSingleNode("//t:ExecutionTimeLimit",mainNs).InnerText=="PT0S","resident main task has no scheduler execution time limit");
    check(mainXml.SelectSingleNode("//t:RestartOnFailure/t:Interval",mainNs).InnerText=="PT1M"&&mainXml.SelectSingleNode("//t:RestartOnFailure/t:Count",mainNs).InnerText=="3","failed main task retries at bounded one minute intervals");
    check(mainXml.SelectSingleNode("//t:DisallowStartIfOnBatteries",mainNs).InnerText=="false"&&mainXml.SelectSingleNode("//t:LogonType",mainNs).InnerText=="InteractiveToken","main auto start works on battery in interactive desktop session");
    check(StartupGuard.ShouldRemind(0,false,false),"missing main program requests recovery reminder");
    check(StartupGuard.ShouldRemind(2,false,false),"unhealthy desktop layer requests recovery reminder");
    check(!StartupGuard.ShouldRemind(1,false,false),"healthy program produces no reminder");
    check(!StartupGuard.ShouldRemind(0,true,false),"intentional user exit does not produce false alarm");
    // Regression fixture from the actual Explorer scan: icon anchors are 17 px
    // inside the cell; a two-line label occupies 138 px below its anchor.
    var anchors=new[]{new Point(247,1143),new Point(17,2),new Point(132,165),new Point(362,328)};
    var labels=new[]{Rectangle.FromLTRB(230,1146,344,1257),Rectangle.FromLTRB(0,5,114,116),Rectangle.FromLTRB(115,168,229,303),Rectangle.FromLTRB(345,331,459,466)};
    int gap;var boundary=DesktopMetrics.BoundaryOrigin(anchors,labels,new Size(115,163),out gap);
    check(boundary.X==0&&boundary.Y==154&&gap==28,"actual icon/label fixture calibrates to cell edges and row gaps, not anchor points");
    var corrected=DesktopMetrics.SnapRectangle(new Rectangle(362,491,575,978),new Rectangle(0,0,2560,1528),boundary,new Size(115,163),false);
    check(corrected.Left==345&&corrected.Top==480,"reported desktop misalignment regression: left 362->345 and top 491->480");
    check(corrected.Left<=345&&corrected.Left+575>=919,"aligned cell boundary encloses whole icon columns");
    using(var canvas=new Bitmap(800,800))using(var graphics=Graphics.FromImage(canvas)){
     Rectangle caption;var body=new Rectangle(100,200,400,500);var frame=Overlay.HeaderFrame(graphics,"常用文件",body,1.5f,20,"SimHei",out caption);
     check(frame.Top<body.Top&&frame.Left==body.Left&&frame.Right==body.Right&&frame.Bottom==body.Bottom,"title frame extends upward without changing body sides or bottom");
     check(frame.Contains(caption)&&caption.Top>frame.Top,"enlarged title stays fully padded inside the frame");
     check(body.Top-frame.Top<=45,"compact header extends upward no more than 45 physical pixels at 150 percent DPI");
     Rectangle longCaption;var longFrame=Overlay.HeaderFrame(graphics,"完整显示的较长标题文字需要自动换行",new Rectangle(100,400,180,300),1.5f,20,"SimHei",out longCaption);
     check(longCaption.Height>caption.Height&&longFrame.Contains(longCaption),"long titles wrap instead of ellipsis or clipping");
     Rectangle edgeCaption;var edgeFrame=Overlay.HeaderFrame(graphics,"屏幕顶端",new Rectangle(100,2,400,300),1.5f,20,"SimHei",out edgeCaption);check(edgeFrame.Top==0&&edgeFrame.Contains(edgeCaption),"title at screen top remains inside visible frame");
     using(var titleFont=new Font("SimHei",32,FontStyle.Bold,GraphicsUnit.Pixel))check(titleFont.Bold&&(titleFont.Name=="SimHei"||titleFont.Name=="黑体"),"installed SimHei font uses bold weight");
    }
    var styled=Layout.Default();styled.Zones[0].TitleAlpha=128;styled.Zones[0].TitleFont="宋体";styled.Zones[0].TitleBold=false;store.Save(styled);var readStyled=store.Read();
    check(readStyled.Zones[0].TitleAlpha==128&&readStyled.Zones[0].TitleFont=="宋体"&&!readStyled.Zones[0].TitleBold,"title transparency font and bold persist independently");
    check(readStyled.Zones[1].TitleAlpha==217&&readStyled.Zones[1].TitleBold,"title style changes do not alter other zones");
    string legacy="{\"Version\":1,\"Zones\":[{\"Name\":\"旧版布局\",\"X\":0.1,\"Y\":0.1,\"W\":0.3,\"H\":0.3}]}";File.WriteAllText(Path.Combine(root,"legacy.json"),legacy);var legacyLayout=Store.ReadFile(Path.Combine(root,"legacy.json"));check(legacyLayout.Zones[0].TitleAlpha==217&&legacyLayout.Zones[0].TitleFont=="黑体"&&legacyLayout.Zones[0].TitleBold,"legacy layout receives valid title style defaults");
    var transparentZone=new Zone{TitleAlpha=0,Alpha=72,Name="透明标题测试"};using(var emptyTitle=new Bitmap(400,400))using(var gg=Graphics.FromImage(emptyTitle)){Rectangle label;var body=new Rectangle(20,120,300,240);var frame=Overlay.HeaderFrame(gg,transparentZone.Name,body,1.5f,20,"黑体",out label);Overlay.DrawZone(gg,transparentZone,body,1.5f,false,false,20,"黑体");bool foundText=false;for(int py=label.Top;py<label.Bottom;py++)for(int px=Math.Max(label.Left,frame.Left+40);px<Math.Min(label.Right,frame.Right-40);px++)if(emptyTitle.GetPixel(px,py).A>72)foundText=true;check(!foundText,"fully transparent title also removes its shadow while retaining panel");}
    log.AppendLine("TOTAL "+passed+" PASS; 0 FAIL");
   }catch(Exception e){log.AppendLine(e.ToString());Environment.ExitCode=1;}
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"selftest-result.txt"),log.ToString(),Encoding.UTF8);
  }
 }
}
