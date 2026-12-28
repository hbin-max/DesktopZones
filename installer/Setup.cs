using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyProduct("DesktopZones")]
[assembly: AssemblyTitle("DesktopZones Setup")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: AssemblyInformationalVersion("2.2.0")]

namespace DesktopZonesInstaller {
 internal static class Setup {
  const string Product="DesktopZones";
  const string AppName="DesktopZones.exe";
  const string SetupName="DesktopZones-Setup.exe";
  const string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DesktopZones";
  static readonly string SetupPath=Application.ExecutablePath;
  static string InstallRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",Product);}}
  static string ShortcutPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Product+".lnk");}}

  static string Text(string zh,string en){return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh"?zh:en;}

  [STAThread]
  static int Main(string[] args){
   Application.EnableVisualStyles();
   string action=args.Length==0?"":args[0];
   try{
    if(action=="--selftest"){SelfTest();return 0;}
    if(action=="--uninstall"){
     EnsureAppClosed(InstallRoot);
     string installed=Path.Combine(InstallRoot,AppName);
     if(File.Exists(installed)&&FileVersionInfo.GetVersionInfo(installed).FileMinorPart>=2){
      using(var review=Process.Start(new ProcessStartInfo(installed,"--review-uninstall"){UseShellExecute=false})){
       if(review==null)return 1;
       review.WaitForExit();if(review.ExitCode!=0)return 0;
      }
     }else if(MessageBox.Show(Text("无法自动检查归档。请先备份个人文件、便签及绑定目录，不要清理个人数据。\n仍要卸载？","Cannot check archives. Back up your files, notes and linked folders first.\nContinue uninstalling?"),Product,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 0;
     // Run a separate copy so the installed setup EXE can be removed.
     string worker=Path.Combine(Path.GetTempPath(),"DesktopZones-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");
     File.Copy(SetupPath,worker);
     using(var process=Process.Start(new ProcessStartInfo(worker,"--remove-installed "+Process.GetCurrentProcess().Id){UseShellExecute=false})){
      if(process==null)throw new IOException("Could not start the uninstaller.");
     }
     return 0;
    }
    if(action=="--remove-installed"){
     int parent;
     if(args.Length==2&&int.TryParse(args[1],out parent)){
      try{using(var process=Process.GetProcessById(parent))process.WaitForExit(5000);}catch(ArgumentException){}
     }
     EnsureAppClosed(InstallRoot);
     RemoveOwnedStartupTasks(Path.Combine(InstallRoot,AppName));
     Remove(InstallRoot,ShortcutPath,UninstallKey);
     MessageBox.Show(Text("DesktopZones 已卸载。","DesktopZones was uninstalled."),Product);
     return 0;
    }
    if(action!="")return 2;
    string question=Text("安装或更新 DesktopZones？\n\n应用将安装到当前用户目录，并添加到开始菜单。\n\n","Install or update DesktopZones?\n\nSetup will install it for the current user and add a Start menu shortcut.\n\n");
    if(MessageBox.Show(question+InstallRoot,Product,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return 0;
    EnsureAppClosed(InstallRoot);
    Install(InstallRoot,ShortcutPath,UninstallKey);
    MessageBox.Show(Text("安装完成。请从开始菜单打开 DesktopZones。","Installation complete. Open DesktopZones from the Start menu."),Product);
    return 0;
   }catch(Exception e){
    if(action=="--selftest")File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-selftest.txt"),e.ToString());
    else MessageBox.Show(e.Message,Product,MessageBoxButtons.OK,MessageBoxIcon.Error);
    return 1;
   }
  }

  static void EnsureAppClosed(string root){
   var target=Path.Combine(root,AppName);
   foreach(var process in Process.GetProcessesByName(Product)){
    using(process){
     try{
      if(string.Equals(process.MainModule.FileName,target,StringComparison.OrdinalIgnoreCase))
       throw new IOException(Text("请先从系统托盘退出 DesktopZones，再重试。","Exit DesktopZones from the system tray, then try again."));
     }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
   }
  }

  static void Install(string root,string shortcut,string uninstallKey){
   Directory.CreateDirectory(root);
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(AppName))CopyAtomic(stream,Path.Combine(root,AppName));
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE.txt"))CopyAtomic(stream,Path.Combine(root,"LICENSE.txt"));
   var cachedSetup=Path.Combine(root,SetupName);
   if(!string.Equals(cachedSetup,SetupPath,StringComparison.OrdinalIgnoreCase))
    using(var stream=File.OpenRead(SetupPath))CopyAtomic(stream,cachedSetup);
   WriteShortcut(shortcut,Path.Combine(root,AppName),root);
   using(var key=Registry.CurrentUser.CreateSubKey(uninstallKey)){
    key.SetValue("DisplayName",Product);
    key.SetValue("Publisher","hbin-max");
    key.SetValue("InstallLocation",root);
    key.SetValue("DisplayIcon",Path.Combine(root,AppName));
    key.SetValue("UninstallString","\""+cachedSetup+"\" --uninstall");
    key.SetValue("NoModify",1,RegistryValueKind.DWord);
    key.SetValue("NoRepair",1,RegistryValueKind.DWord);
   }
  }

  static void CopyAtomic(Stream stream,string path){
   if(stream==null)throw new InvalidDataException("The installer is missing an embedded file.");
   string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     stream.CopyTo(file);
     file.Flush(true);
    }
    if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
   }finally{if(File.Exists(temporary))File.Delete(temporary);}
  }

  static void WriteShortcut(string path,string target,string workingDirectory){
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic shortcut=null;
   try{
    shortcut=shell.CreateShortcut(path);
    shortcut.TargetPath=target;
    shortcut.WorkingDirectory=workingDirectory;
    shortcut.Save();
   }finally{Release(shortcut);Release(shell);}
  }

  static void Release(object value){if(value!=null&&Marshal.IsComObject(value))Marshal.FinalReleaseComObject(value);}

  static void RemoveOwnedStartupTasks(string executable){
   dynamic service=null,folder=null;
   try{
    service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
    service.Connect();
    folder=service.GetFolder("\\");
    string sid=WindowsIdentity.GetCurrent().User.Value;
    RemoveOwnedTask(folder,"DesktopZones-AutoStart-"+sid,executable,"--background");
    RemoveOwnedTask(folder,"DesktopZones-StartupCheck-"+sid,executable,"--startup-check");
   }finally{Release(folder);Release(service);}
  }

  static void RemoveOwnedTask(dynamic folder,string name,string executable,string args){
   dynamic task=null,definition=null,actions=null,action=null;
   try{
    task=folder.GetTask(name);
    definition=task.Definition;
    actions=definition.Actions;
    if((int)actions.Count!=1)return;
    action=actions.Item(1);
    if((int)action.Type==0&&string.Equals((string)action.Path,executable,StringComparison.OrdinalIgnoreCase)&&(string)action.Arguments==args)
     folder.DeleteTask(name,0);
   }catch(COMException e){if(e.ErrorCode!=unchecked((int)0x80070002))throw;}
   finally{Release(action);Release(actions);Release(definition);Release(task);}
  }

  static void Remove(string root,string shortcut,string uninstallKey){
   File.Delete(Path.Combine(root,AppName));
   File.Delete(Path.Combine(root,"LICENSE.txt"));
   File.Delete(Path.Combine(root,SetupName));
   File.Delete(shortcut);
   Registry.CurrentUser.DeleteSubKey(uninstallKey,false);
   string marker=Path.Combine(root,"data","startup-configured-v3.txt");
   if(File.Exists(marker))File.Delete(marker);
   if(Directory.Exists(root)&&Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root);
  }

  static void SelfTest(){
   var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-test-"+Guid.NewGuid().ToString("N"));
   var root=Path.Combine(folder,"Install");
   var shortcut=Path.Combine(folder,"Programs",Product+".lnk");
   var key=UninstallKey+".Test."+Guid.NewGuid().ToString("N");
   Install(root,shortcut,key);
   if(!File.Exists(Path.Combine(root,AppName))||!File.Exists(shortcut))throw new Exception("Install is incomplete.");
   using(var installed=Registry.CurrentUser.OpenSubKey(key)){
    if(installed==null||!((string)installed.GetValue("UninstallString")).Contains(SetupName))throw new Exception("Uninstall entry is missing.");
   }
   var config=Path.Combine(root,"data","layout.json");
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   File.WriteAllText(config,"test-layout");
   var archive=Path.Combine(folder,"Documents","DesktopZones","Study","draft.txt");
   var ledger=Path.Combine(root,"data","icon-ledger.json");
   var notes=Path.Combine(root,"data","notes.json");
   Directory.CreateDirectory(Path.GetDirectoryName(archive));
   File.WriteAllText(archive,"personal sample");File.WriteAllText(ledger,"test-ledger");File.WriteAllText(notes,"test-notes");
   if(FileVersionInfo.GetVersionInfo(Path.Combine(root,AppName)).FileMinorPart<2)throw new Exception("Missing uninstall review support.");
   Install(root,shortcut,key);
   if(File.ReadAllText(config)!="test-layout")throw new Exception("Reinstall changed the layout.");
   Remove(root,shortcut,key);
   using(var installed=Registry.CurrentUser.OpenSubKey(key)){
    if(installed!=null||File.Exists(Path.Combine(root,AppName))||File.Exists(shortcut)||File.ReadAllText(config)!="test-layout")
     throw new Exception("Uninstall did not remove program files or preserve the layout.");
   }
   if(File.ReadAllText(archive)!="personal sample"||File.ReadAllText(ledger)!="test-ledger"||File.ReadAllText(notes)!="test-notes")
    throw new Exception("Reinstall or uninstall changed the archive, ledger, or sticky notes.");
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"setup-selftest.txt"),"PASS: install, shortcut, registration, reinstall and uninstall preserve layout, archive, ledger and notes.");
  }
 }
}
