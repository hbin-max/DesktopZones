using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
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
    string legacy="{\"Version\":1,\"Zones\":[{\"Name\":\"旧版布局\",\"X\":0.1,\"Y\":0.1,\"W\":0.3,\"H\":0.3}]}";File.WriteAllText(Path.Combine(root,"legacy.json"),legacy);var legacyLayout=Store.ReadFile(Path.Combine(root,"legacy.json"));check(legacyLayout.Zones[0].TitleAlpha==217&&legacyLayout.Zones[0].TitleFont=="黑体"&&legacyLayout.Zones[0].TitleBold&&legacyLayout.Zones[0].Style==ZoneStyles.Classic&&legacyLayout.Zones[0].ShowTitle&&legacyLayout.Zones[0].BorderWidth==1&&legacyLayout.TrimOnClose&&legacyLayout.HotkeyHide,"legacy layout receives valid defaults for all Scheme B fields");
    var transparentZone=new Zone{TitleAlpha=0,Alpha=72,Name="透明标题测试"};using(var emptyTitle=new Bitmap(400,400))using(var gg=Graphics.FromImage(emptyTitle)){Rectangle label;var body=new Rectangle(20,120,300,240);var frame=Overlay.HeaderFrame(gg,transparentZone.Name,body,1.5f,20,"黑体",out label);Overlay.DrawZone(gg,transparentZone,body,1.5f,false,false,20,"黑体");bool foundText=false;for(int py=label.Top;py<label.Bottom;py++)for(int px=Math.Max(label.Left,frame.Left+40);px<Math.Min(label.Right,frame.Right-40);px++)if(emptyTitle.GetPixel(px,py).A>72)foundText=true;check(!foundText,"fully transparent title also removes its shadow while retaining panel");}

    // --- Scheme B New Tests ---
    bool allPctExact=true;
    for(int pct=0;pct<=100;pct++){
     if(Zone.ByteToPercent(Zone.PercentToByte(pct))!=pct){allPctExact=false;break;}
     if(Zone.AlphaToTransparency(Zone.TransparencyToAlpha(pct))!=pct){allPctExact=false;break;}
    }
    check(allPctExact,"all 101 integer percentages (0..100) round-trip without decimal jumping");

    foreach(var styleKey in ZoneStyles.All){
     var sz=new Zone{Name="效果测试",Subtitle="副标题",Style=styleKey,Alpha=84,BorderWidth=2,BorderAlpha=180,SoftShadow=true,TitleStyle=ZoneTitleStyles.Pill,TitleAlign=ZoneTitleAligns.Left};
     sz.Normalize();
     using(var sbmp=new Bitmap(320,240))using(var sg=Graphics.FromImage(sbmp)){
      Overlay.DrawZone(sg,sz,new Rectangle(30,50,240,140),1f,false,false,18f,"黑体");
      check(sbmp.GetPixel(150,120).A>0&&sbmp.GetPixel(0,0).A==0,"visual style renders cleanly: "+styleKey);
     }
    }

    var rich=Layout.Default();
    rich.Zones[0].Style=ZoneStyles.Liquid;
    rich.Zones[0].Subtitle="每周五整理";
    rich.Zones[0].BlurStrength=9;
    rich.Zones[0].TitleSize=28;
    rich.Zones[0].HeaderExtra=18;
    rich.Zones[0].TitleShadow=false;
    rich.Zones[0].ShowTitle=false;
    rich.Zones[0].TitleStyle=ZoneTitleStyles.Bar;
    rich.Zones[0].TitleAlign=ZoneTitleAligns.Right;
    rich.Zones[0].BorderWidth=3;
    rich.Zones[0].BorderAlpha=204;
    rich.Zones[0].SoftShadow=true;
    rich.Zones[0].Locked=true;
    rich.Zones[0].Hidden=true;
    rich.ShowGuides=false;
    rich.DoubleClickOpensSettings=false;
    rich.HotkeyHide=false;
    rich.AutoMonitorProfile=true;
    rich.WindowBackdrop="mica";
    rich.TaskbarEnabled=true;
    rich.TaskbarMode="acrylic";
    rich.TaskbarHideLine=false;
    rich.TaskbarMaximizedNormal=false;
    rich.Profiles.Add(new LayoutProfile{Name="日常办公",Zones=Layout.CloneZones(rich.Zones,false)});
    store.Save(rich);
    var richRead=store.Read();
    check(richRead.Zones[0].Style==ZoneStyles.Liquid&&richRead.Zones[0].Subtitle=="每周五整理"&&richRead.Zones[0].BlurStrength==9&&richRead.Zones[0].TitleSize==28&&richRead.Zones[0].HeaderExtra==18&&!richRead.Zones[0].TitleShadow&&!richRead.Zones[0].ShowTitle&&richRead.Zones[0].TitleStyle==ZoneTitleStyles.Bar&&richRead.Zones[0].TitleAlign==ZoneTitleAligns.Right&&richRead.Zones[0].BorderWidth==3&&richRead.Zones[0].BorderAlpha==204&&richRead.Zones[0].SoftShadow&&richRead.Zones[0].Locked&&richRead.Zones[0].Hidden,"all new Route 1 & Scheme B zone properties persist accurately");
    check(!richRead.ShowGuides&&!richRead.DoubleClickOpensSettings&&!richRead.HotkeyHide&&richRead.AutoMonitorProfile&&richRead.WindowBackdrop=="mica"&&richRead.TaskbarEnabled&&richRead.TaskbarMode=="acrylic"&&!richRead.TaskbarHideLine&&!richRead.TaskbarMaximizedNormal&&richRead.Profiles.Count==1&&richRead.Profiles[0].Name=="日常办公","profiles, window backdrop, taskbar settings, and layout settings persist accurately");

    string tbJson=TaskbarManager.BuildSettingsJson("acrylic",true,true);
    check(tbJson.Contains("\"accent\": \"acrylic\"")&&tbJson.Contains("\"show_line\": false")&&tbJson.Contains("\"maximized_window_appearance\""),"TaskbarManager generates valid TranslucentTB settings JSON");
    var installedPortable=Path.Combine(root,"portable-installed");
    var stagedPortable=Path.Combine(root,"portable-staged");
    Directory.CreateDirectory(installedPortable);
    Directory.CreateDirectory(stagedPortable);
    File.WriteAllText(Path.Combine(installedPortable,"TranslucentTB.exe"),"old");
    File.WriteAllText(Path.Combine(installedPortable,"old-component.dll"),"old dependency");
    bool invalidPortableRejected=false;
    try{TaskbarManager.ReplacePortableDirectory(stagedPortable,installedPortable,Directory.Move);}
    catch(InvalidDataException){invalidPortableRejected=true;}
    check(invalidPortableRejected&&File.Exists(Path.Combine(installedPortable,"old-component.dll")),"invalid portable reinstall leaves the original installation intact");
    File.WriteAllText(Path.Combine(stagedPortable,"TranslucentTB.exe"),"new");
    File.WriteAllText(Path.Combine(stagedPortable,"new-component.dll"),"new dependency");
    bool simulatedFailure=false;
    try{
     TaskbarManager.ReplacePortableDirectory(stagedPortable,installedPortable,delegate(string from,string to){
      if(from==stagedPortable)throw new IOException("Simulated install swap failure");
      Directory.Move(from,to);
     });
    }catch(IOException){simulatedFailure=true;}
    check(simulatedFailure&&File.ReadAllText(Path.Combine(installedPortable,"TranslucentTB.exe"))=="old"&&File.Exists(Path.Combine(installedPortable,"old-component.dll")),"failed portable reinstall restores the whole original directory");
    Directory.Move(installedPortable,installedPortable+".previous");
    TaskbarManager.ReplacePortableDirectory(stagedPortable,installedPortable,Directory.Move);
    check(File.ReadAllText(Path.Combine(installedPortable,"TranslucentTB.exe"))=="new"&&File.Exists(Path.Combine(installedPortable,"new-component.dll"))&&!Directory.Exists(installedPortable+".previous"),"portable reinstall resumes after an interrupted directory swap");
    var monitors=Layout.Default();
    monitors.AutoMonitorProfile=true;
    monitors.Zones[0].Name="Layout A";
    monitors.RememberMonitorLayout("A");
    monitors.Zones[0].Name="Layout B";
    monitors.RememberMonitorLayout("B");
    check(monitors.RestoreMonitorLayout("A")&&monitors.SwitchMonitorLayout("A","B")&&monitors.Zones[0].Name=="Layout B","switching monitor configurations restores the destination layout");
    monitors.RememberMonitorLayout("B");
    var monitorStore=new Store(Path.Combine(root,"monitors.json"));
    monitorStore.Save(monitors);
    var reloadedMonitors=monitorStore.Read();
    check(reloadedMonitors.SwitchMonitorLayout(null,"A")&&reloadedMonitors.Zones[0].Name=="Layout A","returning to the original monitor configuration restores its own layout after restart");
    reloadedMonitors.Zones[0].Name="Layout A edited";
    check(reloadedMonitors.SwitchMonitorLayout("A","C")==false&&reloadedMonitors.Zones[0].Name=="Layout A edited","an unknown monitor configuration starts from the current layout");
    check(reloadedMonitors.SwitchMonitorLayout("C","B")&&reloadedMonitors.SwitchMonitorLayout("B","A")&&reloadedMonitors.Zones[0].Name=="Layout A edited","monitor transitions preserve edits without overwriting other snapshots");
    for(int i=0;i<14;i++)reloadedMonitors.RememberMonitorLayout("Recent "+i);
    check(reloadedMonitors.MonitorLayouts.Count==12&&reloadedMonitors.MonitorLayouts[0].Signature=="Recent 13","monitor snapshot limit keeps the most recent configurations");

    var original=Layout.Default();
    original.Profiles.Add(new LayoutProfile{Name="Existing profile"});
    var configStore=new Store(Path.Combine(root,"import.json"));
    configStore.Save(original);
    var importController=new Controller(original,configStore);
    var incoming=Layout.Default();
    incoming.Zones[0].Name="Imported zone";
    incoming.SnapToGrid=false;
    incoming.HotkeySettings=false;
    incoming.WindowBackdrop="mica";
    incoming.TaskbarMode="acrylic";
    incoming.RememberMonitorLayout("Monitor in backup");
    var exportFile=new Store(Path.Combine(root,"export.json"));
    exportFile.Save(incoming);
    importController.ImportConfiguration(exportFile.Read());
    var savedConfiguration=configStore.Read();
    check(savedConfiguration.Zones[0].Name=="Imported zone"&&savedConfiguration.Profiles.Count==0&&!savedConfiguration.HotkeySettings&&!savedConfiguration.SnapToGrid&&savedConfiguration.WindowBackdrop=="mica"&&savedConfiguration.TaskbarMode=="acrylic"&&savedConfiguration.MonitorLayouts.Count==1,"configuration import restores settings, monitor snapshots, and an empty profile list");
    check(importController.Undo()&&configStore.Read().Profiles.Count==1&&configStore.Read().SnapToGrid&&importController.Redo()&&!configStore.Read().SnapToGrid,"undo and redo restore the whole persisted configuration");
    var invalidImport=Layout.Default();
    for(int i=0;i<201;i++)invalidImport.Zones.Add(new Zone());
    bool rejected=false;
    try{importController.ImportConfiguration(invalidImport);}catch(InvalidDataException){rejected=true;}
    check(rejected&&!importController.Layout.SnapToGrid&&configStore.Read().Zones[0].Name=="Imported zone","an invalid import leaves the active and saved configuration intact");
    importController.Dispose();

    using(var hb=new Bitmap(400,400))using(var hg=Graphics.FromImage(hb)){
     Rectangle c0, c1;
     var bRect=new Rectangle(40,180,260,160);
     var fDefault=Overlay.HeaderFrame(hg,"标题",bRect,1.5f,20,"黑体",out c0,true,0);
     var fExtended=Overlay.HeaderFrame(hg,"标题",bRect,1.5f,28,"黑体",out c1,true,20);
     check(fExtended.Top<fDefault.Top-25,"TitleSize and HeaderExtra cleanly extend card top header upward");
    }

    string[] tplKeys={"quad","left_focus","three_col","dock","ultrawide"};
    using(var gBmp=new Bitmap(16,16))using(var gg=Graphics.FromImage(gBmp)){
     foreach(var tk in tplKeys){
      var tz=Layout.BuildTemplate(tk,Screen.PrimaryScreen.DeviceName);
      check(tz.Count>=3,"grid template builds valid zones: "+tk);
      // Simulate real 150% DPI grid snap + upward title header expansion: zero overlap permitted!
      foreach(var zItem in tz){
       var snappedR=DesktopMetrics.SnapRectangle(zItem.Pixels(Screen.PrimaryScreen),Screen.PrimaryScreen.WorkingArea,new Point(0,154),new Size(115,163),false);
       zItem.FromPixels(snappedR,Screen.PrimaryScreen);
      }
      Layout.SeparateOverlaps(tz,Screen.PrimaryScreen,78,24);
      var frames=new Rectangle[tz.Count];
      for(int idx=0;idx<tz.Count;idx++){
       Rectangle cap;
       frames[idx]=Overlay.HeaderFrame(gg,tz[idx].Name,tz[idx].Pixels(Screen.PrimaryScreen),1.5f,20,"黑体",out cap,true);
      }
      bool overlapFound=false;
      for(int a=0;a<frames.Length;a++)for(int b=a+1;b<frames.Length;b++)if(frames[a].IntersectsWith(frames[b]))overlapFound=true;
      check(!overlapFound,"grid template has zero visual overlap after snapping & title headers: "+tk);
     }
    }

    bool wpFound;
    var wpPalettes=Effects.ExtractWallpaperPalettes(out wpFound);
    check(wpPalettes!=null&&wpPalettes.Length==3,"wallpaper smart palette returns 3 presets");

    using(var fakeWp=new Bitmap(120,80))
    using(var fg=Graphics.FromImage(fakeWp)){
     fg.Clear(Color.FromArgb(255,40,50,60));
     var lowBlur=new Zone{Name="低透毛玻璃",Style=ZoneStyles.Blur,Alpha=20,R=240,G=245,B=255,BlurStrength=6};
     var highBlur=new Zone{Name="高浓毛玻璃",Style=ZoneStyles.Blur,Alpha=200,R=240,G=245,B=255,BlurStrength=6};
     var clearZone=new Zone{Name="零模糊半透",Style=ZoneStyles.Blur,Alpha=20,R=240,G=245,B=255,BlurStrength=0};
     Color cLow, cHigh, cClear;
     using(var b1=new Bitmap(240,180))using(var g1=Graphics.FromImage(b1)){Overlay.DrawZone(g1,lowBlur,new Rectangle(20,40,180,100),1f,false,false,18f,"黑体",fakeWp,new Size(240,180));cLow=b1.GetPixel(110,100);}
     using(var b2=new Bitmap(240,180))using(var g2=Graphics.FromImage(b2)){Overlay.DrawZone(g2,highBlur,new Rectangle(20,40,180,100),1f,false,false,18f,"黑体",fakeWp,new Size(240,180));cHigh=b2.GetPixel(110,100);}
     using(var b3=new Bitmap(240,180))using(var g3=Graphics.FromImage(b3)){Overlay.DrawZone(g3,clearZone,new Rectangle(20,40,180,100),1f,false,false,18f,"黑体",null,new Size(240,180));cClear=b3.GetPixel(110,100);}
     check(cLow.A>=220&&cHigh.A>=220&&cHigh.R>cLow.R+35&&cClear.A<60,"blur glass replaces sharp backdrop cleanly and tint scales with Alpha ("+cLow.R+" vs "+cHigh.R+", clearA="+cClear.A+")");
    }

    string snapJson=Layout.SerializeZones(rich.Zones);
    var snapBack=Layout.DeserializeZones(snapJson);
    check(snapBack.Count==rich.Zones.Count&&snapBack[0].Subtitle=="每周五整理"&&snapBack[0].Style==ZoneStyles.Liquid,"undo/redo zone snapshot serialization round-trip");

    log.AppendLine("TOTAL "+passed+" PASS; 0 FAIL");
   }catch(Exception e){log.AppendLine(e.ToString());Environment.ExitCode=1;}
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"selftest-result.txt"),log.ToString(),Encoding.UTF8);
  }

  internal static void CaptureUi(string outDir){
   Directory.CreateDirectory(outDir);
   var layout=Layout.Default();
   layout.Zones[0].Style=ZoneStyles.Liquid;layout.Zones[0].Subtitle="每周五清理";layout.Zones[0].SoftShadow=true;layout.Zones[0].BorderWidth=2;
   layout.Zones[1].Style=ZoneStyles.Frosted;layout.Zones[1].R=212;layout.Zones[1].G=232;layout.Zones[1].B=255;layout.Zones[1].TitleStyle=ZoneTitleStyles.Bar;
   layout.Zones[2].Style=ZoneStyles.Card;layout.Zones[2].R=32;layout.Zones[2].G=40;layout.Zones[2].B=58;layout.Zones[2].Alpha=145;layout.Zones[2].TitleStyle=ZoneTitleStyles.Pill;
   layout.Zones[3].Style=ZoneStyles.Outline;layout.Zones[3].R=140;layout.Zones[3].G=210;layout.Zones[3].B=255;layout.Zones[3].Locked=true;
   layout.Profiles.Add(new LayoutProfile{Name="日常办公",Zones=Layout.CloneZones(layout.Zones,false)});
   layout.Profiles.Add(new LayoutProfile{Name="极简专注",Zones=Layout.BuildTemplate("three_col",Screen.PrimaryScreen.DeviceName)});

   var ctrl=new Controller(layout);
   using(var ed=new Editor(ctrl)){
    ed.StartPosition=FormStartPosition.Manual;
    ed.Location=new Point(-32000,-32000);
    ed.ShowInTaskbar=false;
    ed.Show();
    Action<string> snap=delegate(string name){
     ed.Refresh();
     Application.DoEvents();
     using(var bmp=new Bitmap(ed.Width,ed.Height)){
      ed.DrawToBitmap(bmp,new Rectangle(0,0,ed.Width,ed.Height));
      bmp.Save(Path.Combine(outDir,name),ImageFormat.Png);
     }
    };
    ed.SelectPage(0);snap("page0-single.png");
    ed.ScrollActiveTo(380);snap("page0-single-bottom.png");
    ctrl.SetSelection(new[]{layout.Zones[0],layout.Zones[1],layout.Zones[2]});
    ed.RefreshAll();ed.SelectPage(0);ed.ScrollActiveTo(380);snap("page0-multi-bottom.png");
    ed.SelectPage(1);snap("page1-appearance.png");
    ed.ScrollActiveTo(1080);snap("page1-appearance-bottom.png");
    ed.SelectPage(2);snap("page2-profiles.png");
    ed.SelectPage(3);snap("page3-interaction.png");
    ed.SelectPage(4);snap("page3-shortcuts.png");
    ed.SelectPage(5);snap("page4-general.png");
    ed.Hide();
   }

   // Also render a real-wallpaper Refractive Liquid Glass visual showcase
   var screen=Screen.PrimaryScreen;
   var sharpWp=Effects.GetSharpWallpaper(screen);
   var softWp=Effects.GetBlurredWallpaper(screen,IntPtr.Zero,2);
   using(var demo=new Bitmap(1280,800,PixelFormat.Format32bppArgb))
   using(var g=Graphics.FromImage(demo)){
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    if(sharpWp!=null){
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
     g.DrawImage(sharpWp,0,0,demo.Width,demo.Height);
    }else{
     using(var lg=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,demo.Width,demo.Height),Color.FromArgb(30,52,92),Color.FromArgb(208,144,96),45f))
      g.FillRectangle(lg,0,0,demo.Width,demo.Height);
    }
    var z1=new Zone{Name="工作台 · 液态玻璃",Subtitle="边缘折射 + 通透微雾",Style=ZoneStyles.Liquid,Alpha=118,R=235,G=244,B=255,Radius=28,BorderWidth=2,BorderAlpha=195,SoftShadow=true,TitleSize=22,TitleAlign=ZoneTitleAligns.Left};
    var z2=new Zone{Name="AI之家 · 轻透液态",Style=ZoneStyles.Liquid,Alpha=76,R=245,G=248,B=255,Radius=30,BorderWidth=1,BorderAlpha=185,SoftShadow=true,TitleSize=22,TitleAlign=ZoneTitleAligns.Center};
    Overlay.DrawZone(g,z1,new Rectangle(90,140,480,540),1.25f,false,false,z1.TitleSize,"黑体",softWp,demo.Size,sharpWp);
    Overlay.DrawZone(g,z2,new Rectangle(680,220,500,420),1.25f,false,false,z2.TitleSize,"黑体",softWp,demo.Size,sharpWp);
    demo.Save(Path.Combine(outDir,"liquid-glass-demo.png"),ImageFormat.Png);
   }
  }

  internal static void BenchMemory(){
   var sb=new StringBuilder();
   Action<string> rec=delegate(string stage){
    using(var p=System.Diagnostics.Process.GetCurrentProcess()){
     p.Refresh();
     sb.AppendLine(string.Format("{0}: WorkingSet={1:0.00} MB, Private={2:0.00} MB, ManagedHeap={3:0.00} MB, Handles={4}",
      stage,p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0,GC.GetTotalMemory(false)/1048576.0,p.HandleCount));
    }
   };
   var layout=Layout.Default();
   layout.Zones[0].Style=ZoneStyles.Liquid;
   layout.Zones[1].Style=ZoneStyles.Frosted;
   layout.Zones[2].Style=ZoneStyles.Card;
   layout.Zones[3].Style=ZoneStyles.Outline;
   var ctrl=new Controller(layout);
   var screen=Screen.PrimaryScreen;
   // Simulate full-screen overlay render (2560x1600 LOH bitmap)
   using(var full=new Bitmap(screen.Bounds.Width,screen.Bounds.Height,PixelFormat.Format32bppArgb))
   using(var g=Graphics.FromImage(full)){
    foreach(var z in layout.Zones)Overlay.DrawZone(g,z,z.Pixels(screen),1.5f,false,false,20,"黑体");
   }
   rec("AfterBackgroundOverlayRender");
   Native.TrimMemory();
   rec("IdleBackgroundAfterTrim");

   var ed=new Editor(ctrl);
   ed.StartPosition=FormStartPosition.Manual;
   ed.Location=new Point(-32000,-32000);
   ed.ShowInTaskbar=false;
   ed.Show();
   for(int i=0;i<5;i++){ed.SelectPage(i);ed.Refresh();Application.DoEvents();}
   rec("WithEditorOpenAll5Pages");

   ed.Dispose();
   ed=null;
   Effects.ClearWallpaperCache();
   Native.TrimMemory();
   rec("AfterClosingEditorAndTrim");
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bench-result.txt"),sb.ToString(),Encoding.UTF8);
  }
 }
}
