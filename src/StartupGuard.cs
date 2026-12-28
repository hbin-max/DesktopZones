using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class StartupGuard {
  internal const string ReceiverTitle="DesktopZones.Control.v1";
  internal static string TaskName {get{return "DesktopZones-StartupCheck-"+WindowsIdentity.GetCurrent().User.Value;}}
  internal static string MainTaskName {get{return "DesktopZones-AutoStart-"+WindowsIdentity.GetCurrent().User.Value;}}
  internal static string Root {get{return AppDomain.CurrentDomain.BaseDirectory;}}
  static readonly Lazy<string> dataDirectory=new Lazy<string>(delegate{
   return ResolveDataDirectory(Root,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
  });
  internal static string Data(string name){return Path.Combine(dataDirectory.Value,name);}
  internal static string ResolveDataDirectory(string applicationRoot,string localAppData){
   string portable=Path.Combine(applicationRoot,"data");
   string key;
   using(var sha=SHA256.Create()){
    var root=Path.GetFullPath(applicationRoot).TrimEnd('\\').ToUpperInvariant();
    key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root))).Replace("-","").Substring(0,24);
   }
   string fallback=Path.Combine(localAppData,"DesktopZones","portable",key);
   // Once a fallback exists, continue using it if the installation later becomes writable.
   if(!Directory.Exists(fallback)&&TryWritableDirectory(portable))return portable;
   Directory.CreateDirectory(fallback);
   foreach(string name in new[]{"layout.json","layout.json.bak","icon-ledger.json","icon-ledger.json.bak","language.txt","startup-preference.txt","notes.json","notes.json.bak","inbox.json"}){
    string source=Path.Combine(portable,name),target=Path.Combine(fallback,name);
    try{if(File.Exists(source)&&!File.Exists(target))File.Copy(source,target,false);}
    catch(IOException){}catch(UnauthorizedAccessException){}
   }
   return fallback;
  }
  static bool TryWritableDirectory(string path){
   try{
    Directory.CreateDirectory(path);
    string test=Path.Combine(path,".write-test-"+Guid.NewGuid().ToString("N"));
    using(var file=new FileStream(test,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){}
    // An existing read-only layout still cannot be replaced even if new files may be created.
    foreach(string name in new[]{"layout.json","icon-ledger.json","language.txt","startup-preference.txt"}){
     string file=Path.Combine(path,name);
     if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReadOnly)!=0)return false;
    }
    return true;
   }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }
  internal static void LogError(string filename,Exception error){
   try{File.AppendAllText(Data(filename),error+Environment.NewLine,Encoding.UTF8);}catch{}
  }
  static string VisibilityMarker {get{return Data("pure-wallpaper-"+Process.GetCurrentProcess().SessionId+".txt");}}
  static List<IntPtr> ShellWindows(){
   var handles=Native.FindTaskbars();
   IntPtr desktop=Native.FindDesktopListView();
   if(desktop!=IntPtr.Zero)handles.Add(desktop);
   return handles;
  }
  static string WindowIdentity(IntPtr window){
   uint pid;
   Native.GetWindowThreadProcessId(window,out pid);
   try{
    using(var process=Process.GetProcessById((int)pid)){
     return window.ToInt64()+"|"+pid+"|"+process.StartTime.ToUniversalTime().Ticks;
    }
   }catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}catch(System.ComponentModel.Win32Exception){return null;}
  }
  internal static void HideShellForPureWallpaper(bool includeTaskbars=true){
   var windows=new Dictionary<IntPtr,string>();
   var desktop=Native.FindDesktopListView();
   if(!includeTaskbars&&(desktop==IntPtr.Zero||Native.Class(desktop)!="SysListView32"))throw new InvalidOperationException(Ui.Text("桌面尚未就绪","Desktop unavailable"));
   foreach(var handle in includeTaskbars?ShellWindows():new List<IntPtr>{desktop}){
    if(!Native.IsWindowVisible(handle))continue;
    var identity=WindowIdentity(handle);
    if(identity!=null)windows[handle]=identity;
   }
   string marker=VisibilityMarker;
   string temp=marker+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    File.WriteAllLines(temp,windows.Values);
    if(File.Exists(marker))File.Replace(temp,marker,null);
    else File.Move(temp,marker);
   }finally{if(File.Exists(temp))File.Delete(temp);}
   foreach(var handle in windows.Keys)Native.ShowWindow(handle,0);
  }
  internal static void RestorePureWallpaper(){
   try{
    string marker=VisibilityMarker;
    if(!File.Exists(marker))return;
    var saved=new HashSet<string>(File.ReadAllLines(marker));
    var current=ShellWindows();
    // Explorer may still be starting. Keep the record for the main application or next check.
    if(current.Count==0)return;
    foreach(var handle in current){
     if(saved.Contains(WindowIdentity(handle))){
      Native.ShowWindow(handle,5);
      Native.InvalidateRect(handle,IntPtr.Zero,true);
     }
    }
    File.Delete(marker);
   }catch(Exception error){LogError("visibility-recovery.log",error);}
  }
  [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
  static string SessionKey {get{return Process.GetCurrentProcess().SessionId+"-"+DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()).ToString("yyyyMMddHHmm");}}
  internal static string ExitMarker {get{return Data("intentional-exit-"+SessionKey+".txt");}}
  internal static int MainStatus(){var w=Native.FindWindow(null,ReceiverTitle);if(w==IntPtr.Zero)return 0;IntPtr result;if(Native.SendMessageTimeout(w,0x8007,IntPtr.Zero,IntPtr.Zero,2,1500,out result)==IntPtr.Zero)return 0;return result.ToInt32();}
  static object Connect(){dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));service.Connect();return service;}
  internal static string Xml(){string sid=SecurityElement.Escape(WindowsIdentity.GetCurrent().User.Value),exe=SecurityElement.Escape(Application.ExecutablePath),dir=SecurityElement.Escape(Root);
   return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><RegistrationInfo><Description>桌面分区登录后独立健康检查；异常时提示启动和修复，不访问桌面文件。</Description></RegistrationInfo><Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT60S</Delay><UserId>"+sid+"</UserId></LogonTrigger></Triggers><Principals><Principal id=\"User\"><UserId>"+sid+"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden><RunOnlyIfIdle>false</RunOnlyIfIdle><WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT3M</ExecutionTimeLimit><Priority>7</Priority></Settings><Actions Context=\"User\"><Exec><Command>"+exe+"</Command><Arguments>--startup-check</Arguments><WorkingDirectory>"+dir+"</WorkingDirectory></Exec></Actions></Task>";
  }
  internal static string MainXml(){return Xml().Replace("PT60S","PT10S").Replace("--startup-check","--background").Replace("PT3M","PT0S").Replace("<Priority>7</Priority>","<Priority>7</Priority><RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure>").Replace("桌面分区登录后独立健康检查；异常时提示启动和修复，不访问桌面文件。","桌面分区主程序：用户登录后自动启动；失败后每分钟重试，最多三次。");}
  internal static void InstallMain(){dynamic service=null,folder=null,task=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.RegisterTask(MainTaskName,MainXml(),6,WindowsIdentity.GetCurrent().User.Value,null,3,null);File.WriteAllText(Data("startup-main-task.xml"),(string)task.Xml,Encoding.Unicode);}finally{Release(task);Release(folder);Release(service);}}
  internal static bool MainEnabled {get{dynamic service=null,folder=null,task=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.GetTask(MainTaskName);if(!(bool)task.Enabled)return false;dynamic action=task.Definition.Actions.Item(1);try{return string.Equals((string)action.Path,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)&&(string)action.Arguments=="--background";}finally{Release(action);}}catch{return false;}finally{Release(task);Release(folder);Release(service);}}}
  internal static void DisableMain(){dynamic service=null,folder=null,task=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.GetTask(MainTaskName);task.Enabled=false;}catch(COMException e){if(e.ErrorCode!=unchecked((int)0x80070002))throw;}finally{Release(task);Release(folder);Release(service);}}
  internal static void Trace(string message){try{Directory.CreateDirectory(Data("."));File.AppendAllText(Data("startup-main.log"),DateTime.UtcNow.ToString("o")+" pid="+Process.GetCurrentProcess().Id+" session="+Process.GetCurrentProcess().SessionId+" "+message+Environment.NewLine,Encoding.UTF8);}catch{}}
  internal static void Install(){dynamic service=null,folder=null,task=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.RegisterTask(TaskName,Xml(),6,WindowsIdentity.GetCurrent().User.Value,null,3,null);File.WriteAllText(Data("startup-check-task.xml"),(string)task.Xml,Encoding.Unicode);}finally{Release(task);Release(folder);Release(service);}}
  internal static bool Enabled {get{dynamic service=null,folder=null,task=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.GetTask(TaskName);if(!(bool)task.Enabled)return false;dynamic action=task.Definition.Actions.Item(1);try{return string.Equals((string)action.Path,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)&&(string)action.Arguments=="--startup-check";}finally{Release(action);}}catch{return false;}finally{Release(task);Release(folder);Release(service);}}}
  internal static void Disable(){dynamic service=null,folder=null,task=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.GetTask(TaskName);task.Enabled=false;}catch(System.Runtime.InteropServices.COMException e){if(e.ErrorCode!=unchecked((int)0x80070002))throw;}finally{Release(task);Release(folder);Release(service);}}
  static void Release(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.FinalReleaseComObject(o);}
  internal static string Configure(bool enable){if(enable){Startup.Set(true);Install();File.WriteAllText(Data("startup-preference.txt"),"enabled");return Ui.Text("开机启动已启用","Startup enabled");}Startup.Set(false);Disable();File.WriteAllText(Data("startup-preference.txt"),"disabled");return Ui.Text("开机启动已关闭","Startup disabled");}
  internal static void Initialize(){Directory.CreateDirectory(Data("."));string marker=Data("startup-configured-v3.txt");if(!File.Exists(marker)){bool enabled=File.Exists(Data("startup-preference.txt"))?File.ReadAllText(Data("startup-preference.txt"))!="disabled":LegacyEnabled();string result=Configure(enabled);File.WriteAllText(marker,DateTime.UtcNow.ToString("o")+" "+result);Trace("migration "+result);}}
  static bool LegacyEnabled(){using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run")){return MainEnabled||Enabled||(key!=null&&key.GetValue("DesktopZones")!=null)||!File.Exists(Data("startup-configured-v2.txt"));}}
  internal static void StartCheckTask(){dynamic service=null,folder=null,task=null,running=null;try{service=Connect();folder=service.GetFolder("\\");task=folder.GetTask(TaskName);running=task.Run(null);}finally{Release(running);Release(task);Release(folder);Release(service);}}
  internal static void Run(bool demo){
   Directory.CreateDirectory(Data("."));int status=MainStatus();bool exited=File.Exists(ExitMarker);
   if(status==0&&!demo)RestorePureWallpaper();
   if(status==0&&File.Exists(Data("hosted-active.flag"))){
    try{Native.SetDesktopIconsVisible(true);File.Delete(Data("hosted-active.flag"));Trace("restored desktop icons after unclean exit");}catch{}
   }
   File.AppendAllText(Data("startup-check.log"),DateTime.UtcNow.ToString("o")+" mainStatus="+status+" intentionalExit="+exited+" demo="+demo+Environment.NewLine);
   if(!demo&&!exited&&status!=1){try{if(status==0){Trace("guard automatic recovery requested");Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--background"){UseShellExecute=true,WorkingDirectory=Root});}var deadline=DateTime.UtcNow.AddSeconds(30);do{System.Threading.Thread.Sleep(1000);status=MainStatus();}while(status!=1&&DateTime.UtcNow<deadline);Trace("guard recovery result="+status);if(status==1)return;}catch(Exception e){Trace("guard recovery failed: "+e);}}
   if(!ShouldRemind(status,exited,demo))return;
   Ui.Load();
   Application.Run(new GuardDialog(status,demo));
  }
  internal static bool ShouldRemind(int status,bool intentionallyExited,bool demo){return demo||(!intentionallyExited&&status!=1);}
 }
 internal sealed class GuardDialog:Form {
  readonly Label status=new Label();
  internal GuardDialog(int code,bool demo){
   Text=Ui.Text("桌面分区 · 启动提醒","DesktopZones Startup Alert");Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(720,470);StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;
   var heading=new Label{Text=demo?Ui.Text("启动异常提醒（演示）","Startup alert (preview)"):code==2?Ui.Text("桌面分区已启动，但背景层未就绪","DesktopZones is running, but the desktop layer is unavailable"):Ui.Text("未检测到桌面分区正常运行","DesktopZones did not start normally"),Font=new Font(Font.FontFamily,15,FontStyle.Bold),AutoSize=true,Location=new Point(22,22)};Controls.Add(heading);
   var text=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=BackColor,Location=new Point(24,72),Size=new Size(670,270),Text=Ui.Text("可以先点“立即启动 / 打开设置”恢复。\r\n\r\n若仍未显示分区，请检查：\r\n1. Windows“设置 → 应用 → 启动”中是否允许桌面分区启动。\r\n2. 若程序文件夹被移动，请从新位置打开并点击“修复开机启动”。\r\n3. 若桌面层暂未就绪，稍候在设置中重试。","Choose Start / open settings to recover.\r\n\r\nIf zones are still missing:\r\n1. Check Windows Settings → Apps → Startup.\r\n2. If you moved the app, open it from the new folder and choose Repair startup.\r\n3. If the desktop layer is not ready yet, retry in a moment.")};Controls.Add(text);
   var start=new Button{Text=Ui.Text("立即启动 / 打开设置","Start / open settings"),Location=new Point(24,375),Size=new Size(205,38)};start.Click+=delegate{try{var window=Native.FindWindow(null,StartupGuard.ReceiverTitle);if(window!=IntPtr.Zero)Native.PostMessage(window,0x8005,IntPtr.Zero,IntPtr.Zero);else Process.Start(new ProcessStartInfo(Application.ExecutablePath){UseShellExecute=true,WorkingDirectory=StartupGuard.Root});status.Text=Ui.Text("已请求启动。若未出现设置，请按上方排查步骤处理。","Startup requested. If settings do not open, follow the steps above.");}catch(Exception e){status.Text=Ui.Text("启动失败：","Could not start: ")+e.Message;}};Controls.Add(start);
   var setting=new Button{Text=Ui.Text("打开 Windows 启动设置","Open Windows startup settings"),Location=new Point(243,375),Size=new Size(245,38)};setting.Click+=delegate{try{Process.Start(new ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true});}catch(Exception e){status.Text=e.Message;}};Controls.Add(setting);
   var close=new Button{Text=Ui.Text("稍后处理","Later"),Location=new Point(510,375),Size=new Size(180,38)};close.Click+=delegate{Close();};Controls.Add(close);status.SetBounds(24,430,670,32);Controls.Add(status);AutoScaleDimensions=new SizeF(96,96);
  }
 }
}
