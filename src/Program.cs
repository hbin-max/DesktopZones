using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DesktopZones {
 internal class Receiver:Form {
  internal Action HotKey;
  internal Action RequestExit;
  internal Func<int> Health;
  internal Receiver(){Text=StartupGuard.ReceiverTitle;ShowInTaskbar=false;}
  protected override void WndProc(ref Message m){if((m.Msg==0x0312&&m.WParam.ToInt32()==1||m.Msg==0x8005)&&HotKey!=null)HotKey();if(m.Msg==0x8006&&RequestExit!=null)RequestExit();if(m.Msg==0x8007){m.Result=new IntPtr(Health==null?0:Health());return;}base.WndProc(ref m);}
 }
 internal class Controller:ApplicationContext {
  internal Layout Layout;
  internal Zone Selected;
  internal DesktopMetrics Metrics;
  internal Editor Editor;
  internal readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
  internal readonly List<Overlay> Overlays=new List<Overlay>();
  readonly Store store;
  readonly NotifyIcon tray;
  readonly Receiver receiver=new Receiver();
  readonly System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer{Interval=3000};
  readonly System.Windows.Forms.Timer saveTimer=new System.Windows.Forms.Timer{Interval=700};
  bool editing,exiting,hostMissing,hidden;
  string screens;
  internal Controller(bool background){
   Directory.CreateDirectory(Path.Combine(Root,"data"));if(File.Exists(StartupGuard.ExitMarker))File.Delete(StartupGuard.ExitMarker);store=new Store(Path.Combine(Root,"data","layout.json"));Layout=store.Read();Selected=Layout.Zones.FirstOrDefault();
   StartupGuard.Trace("controller initializing");try{Metrics=DesktopMetrics.Read();}catch(Exception e){Metrics=new DesktopMetrics();StartupGuard.Trace("metrics deferred: "+e.Message);}var handle=receiver.Handle;receiver.HotKey=OpenEditor;receiver.RequestExit=Exit;receiver.Health=delegate{return hostMissing?2:1;};
   bool hotkey=Native.RegisterHotKey(handle,1,0x4000|0x2|0x1,0x44);
   tray=new NotifyIcon{Icon=SystemIcons.Application};
   RefreshTray();
   tray.DoubleClick+=delegate{OpenEditor();};
   tray.Visible=true;
   Editor=new Editor(this);SnapAll();Editor.RefreshList();Rebuild();Save();if(!background)Editor.Show();
   try{StartupGuard.Initialize();Editor.RefreshStartup();}catch(Exception e){Log("Startup configuration: "+e);Editor.Status(Ui.Text("开机启动或兜底检查设置失败，请点击“修复开机启动”：","Could not configure startup or recovery. Choose Repair startup. Details: ")+e.Message);if(background){Editor.Show();MessageBox.Show(Editor,Ui.Text("开机启动或独立检查配置失败：\n","Could not configure startup or recovery:\n")+e.Message+Ui.Text("\n请打开设置，点击“修复开机启动”。","\nOpen settings and choose Repair startup."),Ui.Text("桌面分区 · 配置提醒","DesktopZones Setup Alert"));}}
   if(!hotkey)Editor.Status(Ui.Text("快捷键 Ctrl+Alt+D 被占用，请使用托盘图标打开设置。","Ctrl+Alt+D is unavailable. Open settings from the tray."));
   if(store.Warning!=null)MessageBox.Show(Editor,store.Warning,Ui.Text("布局恢复","Layout Recovery"),MessageBoxButtons.OK,MessageBoxIcon.Information);
   saveTimer.Tick+=delegate{saveTimer.Stop();Save();};
   watch.Tick+=delegate{if(exiting||editing||hidden)return;try{string signature=ScreenSignature();var host=Native.FindHost(false);if(hostMissing||signature!=screens||host==IntPtr.Zero||Overlays.Any(o=>!Native.IsWindow(o.Host)||Native.GetParent(o.Handle)!=host)){Metrics=DesktopMetrics.Read();SnapAll();Rebuild();}}catch(Exception e){Log(e.ToString());}};watch.Start();
   Microsoft.Win32.SystemEvents.SessionEnding+=SessionEnding;
   StartupGuard.Trace("controller ready health="+(hostMissing?2:1));
  }
  void RefreshTray(){
   var previous=tray.ContextMenuStrip;
   var menu=new ContextMenuStrip();
   menu.Items.Add(Ui.Text("打开设置","Open settings"),null,delegate{OpenEditor();});
   menu.Items.Add(Ui.Text("在桌面上调整","Edit on desktop"),null,delegate{StartEdit();});
   menu.Items.Add(Ui.Text("查看桌面","Show desktop"),null,delegate{ViewDesktop(false);});
   menu.Items.Add(Ui.Text("显示 / 隐藏分区","Show / hide zones"),null,delegate{
    hidden=!hidden;
    if(hidden)foreach(var overlay in Overlays)overlay.Hide();else Rebuild();
   });
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add(Ui.Text("退出桌面分区","Exit DesktopZones"),null,delegate{Exit();});
   tray.ContextMenuStrip=menu;
   tray.Text=Ui.Text("桌面分区 · 双击打开设置","DesktopZones · Double-click for settings");
   if(previous!=null)previous.Dispose();
  }
  internal void ChangeLanguage(string preference){
   if(preference==Ui.Preference)return;
   var previous=Editor;
   // Let the ComboBox finish its native selection before replacing the form.
   previous.BeginInvoke((Action)delegate{
    if(Editor!=previous||exiting)return;
    try{Ui.Select(preference);}
    catch(Exception e){
     previous.ResetLanguageSelection();
     previous.Status(Ui.Text("无法保存界面语言：","Could not save the interface language: ")+e.Message);
     Log(e.ToString());
     return;
    }
    var next=new Editor(this);
    var state=previous.WindowState;
    var bounds=state==FormWindowState.Normal?previous.Bounds:previous.RestoreBounds;
    next.StartPosition=FormStartPosition.Manual;
    next.Location=bounds.Location;
    // Restore the physical bounds after WinForms has scaled the new controls.
    next.Load+=delegate{next.Bounds=bounds;next.WindowState=state;};
    Editor=next;
    next.RefreshStartup();
    RefreshTray();
    if(previous.Visible)next.Show();
    previous.Dispose();
    if(next.Visible)next.Activate();
    if(editing)Render();
   });
  }
  string ScreenSignature(){return string.Join(";",Screen.AllScreens.Select(s=>s.DeviceName+s.Bounds+s.WorkingArea));}
  void SessionEnding(object sender,Microsoft.Win32.SessionEndingEventArgs e){Save();}
  internal void Rebuild(){
   foreach(var o in Overlays.ToArray()){o.Dispose();}Overlays.Clear();screens=ScreenSignature();Layout.Normalize();if(hidden)return;
   var host=Native.FindHost(true);
   if(host==IntPtr.Zero){if(!hostMissing){hostMissing=true;TrayTip(Ui.Text("未找到可用的桌面背景层，分区暂时隐藏。请打开设置查看状态。","The desktop background layer is unavailable. Zones are hidden. Open settings for details."));}Editor.Status(Ui.Text("未找到桌面背景层：未采用覆盖图标的替代方式。可稍后重开程序。","The desktop background layer is unavailable. Zones are hidden. Try reopening the app."));return;}
   try{foreach(var s in Screen.AllScreens){var o=new Overlay(this,s);Overlays.Add(o);o.Attach(host);}hostMissing=false;Editor.Status(Ui.Text("分区已挂载 · Ctrl+Alt+D 打开设置 · 关闭设置窗口后仍在托盘运行","Zones are active. Press Ctrl+Alt+D for settings. The app stays in the tray."));WriteDiagnostics();}
   catch(Exception e){hostMissing=true;foreach(var o in Overlays)o.Hide();Log(e.ToString());Editor.Status(Ui.Text("桌面层挂载失败，分区已隐藏：","Could not attach to the desktop. Zones are hidden: ")+e.Message);}
  }
  internal void Render(){foreach(var o in Overlays){try{o.Render();}catch(Exception e){hostMissing=true;Log(e.ToString());o.Hide();Editor.Status(Ui.Text("绘制失败，已隐藏异常分区：","Could not render the affected desktop overlay. It is now hidden: ")+e.Message);}}}
  internal void Save(){try{store.Save(Layout);if(Editor!=null)Editor.Status(Ui.Text("布局已保存 · Ctrl+Alt+D 打开设置 · 原文件位置不变","Layout saved. Press Ctrl+Alt+D for settings."));}catch(Exception e){Log(e.ToString());if(Editor!=null)Editor.Status(Ui.Text("布局保存失败，原配置保留：","Could not save the layout. Previous settings were retained: ")+e.Message);}}
  internal void ScheduleSave(){saveTimer.Stop();saveTimer.Start();}
  internal void SnapZone(Zone z,bool resizing){if(!Layout.SnapToGrid||!Metrics.GridAvailable)return;var s=Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==z.ScreenName)??Screen.PrimaryScreen;z.FromPixels(Metrics.Snap(z.Pixels(s),s,resizing),s);}
  internal void SnapAll(){foreach(var z in Layout.Zones)SnapZone(z,false);}
  internal void Add(Screen s){var z=new Zone{Name=Ui.Text("新分区 ","New zone ")+(Layout.Zones.Count+1),ScreenName=s.DeviceName,X=.35,Y=.24,W=.25,H=.3};Layout.Zones.Add(z);Selected=z;SnapZone(z,false);Save();Render();if(Editor!=null)Editor.RefreshList();}
  internal void OpenEditor(){if(exiting)return;if(editing)FinishEdit();Editor.RefreshList();Editor.Show();Editor.WindowState=FormWindowState.Normal;Editor.Activate();}
  internal void StartEdit(){
   if(editing)return;if(Overlays.Count==0){OpenEditor();return;}Metrics=DesktopMetrics.Read();hidden=false;Editor.Hide();
   Native.ShowDesktop();var delay=new System.Windows.Forms.Timer{Interval=350};delay.Tick+=delegate{delay.Stop();delay.Dispose();editing=true;foreach(var o in Overlays)o.BeginEdit();};delay.Start();
  }
  internal void FinishEdit(){editing=false;Save();Rebuild();}
  internal void ViewDesktop(bool capture){if(editing)FinishEdit();Save();Editor.Hide();Native.ShowDesktop();if(!capture)return;var timer=new System.Windows.Forms.Timer{Interval=1500};timer.Tick+=delegate{timer.Stop();timer.Dispose();try{var r=SystemInformation.VirtualScreen;using(var b=new Bitmap(r.Width,r.Height)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size);b.Save(Path.Combine(Root,"data","desktop-check.png"),ImageFormat.Png);}WriteDiagnostics();TrayTip(Ui.Text("桌面检查图已保存到程序 data 文件夹。","Desktop capture saved in the app's data folder."));}catch(Exception e){Log(e.ToString());TrayTip(Ui.Text("保存检查图失败：","Could not save the desktop capture: ")+e.Message);}};timer.Start();}
  internal void TrayTip(string text){tray.ShowBalloonTip(3500,Ui.Text("桌面分区","DesktopZones"),text,ToolTipIcon.Info);}
  internal void Log(string text){try{File.AppendAllText(Path.Combine(Root,"data","errors.log"),DateTime.Now.ToString("s")+" "+text+Environment.NewLine,Encoding.UTF8);}catch{}}
  internal void WriteDiagnostics(){var b=new StringBuilder();b.AppendLine("UTC="+DateTime.UtcNow.ToString("o"));b.AppendLine(Metrics.ToString());b.AppendLine("Icon host: "+Native.Describe(Native.IconHost));foreach(var o in Overlays){b.AppendLine("Background host: "+Native.Describe(o.Host));b.AppendLine("Overlay: "+Native.Describe(o.Handle));b.AppendLine("Editing="+o.Editing+" monitor="+o.Display.DeviceName);}File.WriteAllText(Path.Combine(Root,"data","diagnostics.txt"),b.ToString(),Encoding.UTF8);File.WriteAllText(Path.Combine(Root,"data","grid-calibration.txt"),Metrics.Calibration??"Calibration unavailable",Encoding.UTF8);}
  internal void Exit(){if(exiting)return;exiting=true;Save();File.WriteAllText(StartupGuard.ExitMarker,DateTime.UtcNow.ToString("o"));watch.Stop();saveTimer.Stop();Microsoft.Win32.SystemEvents.SessionEnding-=SessionEnding;Native.UnregisterHotKey(receiver.Handle,1);tray.Visible=false;tray.Dispose();foreach(var o in Overlays)o.Dispose();Editor.Dispose();receiver.Dispose();watch.Dispose();saveTimer.Dispose();ExitThread();}
 }
 internal static class Program {
  [STAThread] static void Main(string[] args){
   try{try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{Native.SetProcessDPIAware();}
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    if(args.Contains("--selftest")){SelfTest.Run();return;}
    Ui.Load();
    if(args.Contains("--configure-startup")){Directory.CreateDirectory(StartupGuard.Data("."));File.WriteAllText(StartupGuard.Data("startup-configured-v3.txt"),StartupGuard.Configure(!args.Contains("--disable")));return;}
    if(args.Contains("--health-check")){File.WriteAllText(StartupGuard.Data("health-check.txt"),StartupGuard.MainStatus().ToString());return;}
    if(args.Contains("--metrics")){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"metrics.txt"),DesktopMetrics.Read().ToString());return;}
    if(args.Contains("--startup-check")||args.Contains("--guard-demo")){StartupGuard.Run(args.Contains("--guard-demo"));return;}
    if(args.Contains("--request-exit")){Native.PostMessage(Native.FindWindow(null,StartupGuard.ReceiverTitle),0x8006,IntPtr.Zero,IntPtr.Zero);return;}
    StartupGuard.Trace("launch background="+args.Contains("--background"));bool created;using(var mutex=new Mutex(true,"Local\\DesktopZones.Session.v1",out created)){if(!created){StartupGuard.Trace("existing instance");var control=Native.FindWindow(null,StartupGuard.ReceiverTitle);if(control!=IntPtr.Zero){if(!args.Contains("--background"))Native.PostMessage(control,0x8005,IntPtr.Zero,IntPtr.Zero);}else MessageBox.Show(Ui.Text("旧版桌面分区仍在运行，请先从托盘退出旧版后再启动。","An older DesktopZones instance is running. Exit it from the tray and try again."),Ui.Text("桌面分区","DesktopZones"));return;}
     Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);Application.ThreadException+=delegate(object s,ThreadExceptionEventArgs e){File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data","fatal.log"),e.Exception.ToString());MessageBox.Show(Ui.Text("发生错误。请退出程序后重新打开；桌面文件不受影响。\n","An error occurred. Exit and reopen the app. Your desktop files are unaffected.\n")+e.Exception.Message,Ui.Text("桌面分区","DesktopZones"));};
     Application.Run(new Controller(args.Contains("--background")));
    }
   }catch(Exception e){Environment.ExitCode=1;StartupGuard.Trace("startup failed: "+e);File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup-error.txt"),e.ToString());if(!args.Contains("--background"))MessageBox.Show(Ui.Text("无法启动桌面分区：\n","Could not start DesktopZones:\n")+e.Message,Ui.Text("桌面分区","DesktopZones"));}
  }
 }
}
