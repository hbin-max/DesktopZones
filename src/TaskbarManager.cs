using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;

namespace DesktopZones {
 internal static class TaskbarManager {
  internal static readonly string[] Modes={"normal","opaque","clear","blur","acrylic"};
  const string PortableDownloadUrl="https://github.com/TranslucentTB/TranslucentTB/releases/latest/download/TranslucentTB-portable-x64.zip";
  static Process managedProcess;
  internal static bool PausedForExternal {get;private set;}
  internal static bool IsManaged {get{return !installing&&ManagedProcess()!=null;}}
  internal static bool OtherInstance(int session,int current,int id,int owned){
   return session==current&&id!=owned;
  }
  internal static string ConflictMessage {get{return Ui.Text("发现独立版 TranslucentTB，内置版已暂停。退出独立版后自动恢复。","External TranslucentTB detected. Integration paused until it exits.");}}
  static readonly int sessionId=Process.GetCurrentProcess().SessionId;
  static readonly object installLock=new object();
  static volatile bool installing;

  internal static bool IsInstalling {get{return installing;}}

  internal static string InstallDirectory(){
   return StartupGuard.Data(Path.Combine("integrations","TranslucentTB"));
  }

  static string FindPortable(){
   lock(installLock){
    string target=InstallDirectory();
    string preferred=Path.Combine(target,"TranslucentTB.exe");
    string previous=Path.Combine(target+".previous","TranslucentTB.exe");
    if(File.Exists(preferred))return preferred;
    // A process or power interruption between the two renames leaves a usable copy here.
    if(File.Exists(previous))return previous;
   }
   string legacy=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tools","TranslucentTB","TranslucentTB.exe");
   return File.Exists(legacy)?legacy:null;
  }

  internal static bool IsAvailable {get{return FindPortable()!=null;}}

  internal static string NormalizeMode(string mode){
   if(string.IsNullOrWhiteSpace(mode))return "clear";
   foreach(var m in Modes)if(string.Equals(m,mode.Trim(),StringComparison.OrdinalIgnoreCase))return m;
   return "clear";
  }

  static void AppendStateBlock(StringBuilder sb,string key,TaskbarStateConfig st,bool includeEnabled,bool includeRules,bool trailingComma){
   string accent=NormalizeMode(st.Accent);
   string col=string.IsNullOrWhiteSpace(st.ColorHex)?TaskbarStateConfig.DefaultColorFor(accent):st.ColorHex;
   string blurStr=st.BlurRadius.ToString("0.0",CultureInfo.InvariantCulture);
   sb.AppendLine("  \""+key+"\": {");
   if(includeEnabled)sb.AppendLine("    \"enabled\": "+(st.Enabled?"true":"false")+",");
   sb.AppendLine("    \"accent\": \""+accent+"\",");
   sb.AppendLine("    \"color\": \""+col+"\",");
   sb.AppendLine("    \"show_peek\": "+(st.ShowPeek?"true":"false")+",");
   sb.AppendLine("    \"show_line\": "+(st.ShowLine?"true":"false")+",");
   if(includeRules){
    sb.AppendLine("    \"blur_radius\": "+blurStr+",");
    sb.AppendLine("    \"rules\": { \"window_class\": {}, \"window_title\": {}, \"process_name\": {} }");
   }else{
    sb.AppendLine("    \"blur_radius\": "+blurStr);
   }
   sb.AppendLine("  }"+(trailingComma?",":""));
  }

  // Legacy helper kept for backwards compatibility and unit tests
  internal static string BuildSettingsJson(string mode,bool hideLine,bool maximizedNormal){
   var layout=new Layout{TaskbarMode=mode,TaskbarHideLine=hideLine,TaskbarMaximizedNormal=maximizedNormal};
   layout.EnsureTaskbarStates();
   return BuildSettingsJson(layout);
  }

  internal static string BuildSettingsJson(Layout layout){
   layout.EnsureTaskbarStates();
   var sb=new StringBuilder();
   sb.AppendLine("{");
   AppendStateBlock(sb,"desktop_appearance",layout.TaskbarDesktop,false,false,true);
   AppendStateBlock(sb,"visible_window_appearance",layout.TaskbarVisible,true,true,true);
   AppendStateBlock(sb,"maximized_window_appearance",layout.TaskbarMaximized,true,true,true);
   AppendStateBlock(sb,"start_opened_appearance",layout.TaskbarStart,true,false,true);
   AppendStateBlock(sb,"search_opened_appearance",layout.TaskbarSearch,true,false,true);
   AppendStateBlock(sb,"task_view_opened_appearance",layout.TaskbarTaskView,true,false,true);
   AppendStateBlock(sb,"battery_saver_appearance",layout.TaskbarBatterySaver,true,false,true);
   sb.AppendLine("  \"ignored_windows\": { \"window_class\": [], \"window_title\": [], \"process_name\": [] },");
   sb.AppendLine("  \"disable_saving\": true,");
   sb.AppendLine("  \"verbosity\": \"warn\"");
   sb.AppendLine("}");
   return sb.ToString();
  }

  static void WriteConfig(string directory,Layout layout){
   string json=BuildSettingsJson(layout);
   string path=Path.Combine(directory,"settings.json");
   // Leave legacy configuration intact. Only the managed settings file is ours to update.
   if(File.Exists(path)&&File.ReadAllText(path)==json)return;
   // Write in-place so TranslucentTB's ReadDirectoryChangesW (FILE_NOTIFY_CHANGE_LAST_WRITE) hot-reloads immediately
   var bytes=new UTF8Encoding(false).GetBytes(json);
   using(var fs=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.ReadWrite)){
    fs.Write(bytes,0,bytes.Length);
    fs.Flush();
   }
  }

  internal static void ApplyStateToAll(Layout layout,string sourceKey){
   layout.EnsureTaskbarStates();
   var src=layout.GetTaskbarState(sourceKey);
   foreach(var k in new[]{"desktop","visible","maximized","start","search","task_view","battery"}){
    var dst=layout.GetTaskbarState(k);
    dst.Accent=src.Accent;
    dst.ColorHex=src.ColorHex;
    dst.ShowLine=src.ShowLine;
    dst.ShowPeek=src.ShowPeek;
    dst.BlurRadius=src.BlurRadius;
    if(k!="desktop")dst.Enabled=false;
   }
   layout.TaskbarMode=src.Accent;
   layout.TaskbarHideLine=!src.ShowLine;
  }

  static Process ManagedProcess(){
   if(managedProcess!=null&&managedProcess.HasExited){
    managedProcess.Dispose();
    managedProcess=null;
   }
   return managedProcess;
  }

  internal static bool IsExternalRunning(){
   var owned=ManagedProcess();
   bool found=false;
   foreach(var process in Process.GetProcessesByName("TranslucentTB")){
    using(process){
     try{
      if(OtherInstance(process.SessionId,sessionId,process.Id,owned==null?-1:owned.Id))found=true;
     }catch(InvalidOperationException){}
    }
   }
   return found;
  }

  internal static string Sync(Layout layout){
   if(installing)return null;
   if(!layout.TaskbarEnabled){
    PausedForExternal=false;
    Shutdown();
    return null;
   }
   PausedForExternal=IsExternalRunning();
   if(PausedForExternal){
    Shutdown();
    return ConflictMessage;
   }
   var owned=ManagedProcess();
   var executable=owned==null?FindPortable():owned.StartInfo.FileName;
   if(executable==null)return Ui.Text("尚未安装 TranslucentTB 便携版，点击「一键自动安装」即可。","Portable TranslucentTB is not installed yet. Click One-Click Install.");
   string directory=Path.GetDirectoryName(executable);
   WriteConfig(directory,layout);
   if(owned==null)managedProcess=Process.Start(new ProcessStartInfo(executable){WorkingDirectory=directory,UseShellExecute=false});
   return null;
  }

  internal static string Reload(Layout layout){
   Shutdown();
   return Sync(layout);
  }

  internal static void OpenConfigFile(Layout layout){
   string exe=FindPortable();
   if(exe==null)return;
   string dir=Path.GetDirectoryName(exe);
   if(!IsExternalRunning()&&!File.Exists(Path.Combine(dir,"settings.json")))WriteConfig(dir,layout);
   string cfg=Path.Combine(dir,"settings.json");
   if(File.Exists(cfg))try{Process.Start(new ProcessStartInfo(cfg){UseShellExecute=true});}catch{}
  }

  internal static void OpenInstallFolder(){
   lock(installLock){
    string dir=InstallDirectory();
    RecoverPortableDirectory(dir,Directory.Move);
    Directory.CreateDirectory(dir);
    try{Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}catch{}
   }
  }

  internal static void InstallPortableAsync(Action<string> onProgress,Action<bool,string> onComplete,string localPackage=null){
   if(installing)return;
   installing=true;
   ThreadPool.QueueUserWorkItem(delegate{
    string tempZip=localPackage??Path.Combine(Path.GetTempPath(),"DesktopZones-TTB-"+Guid.NewGuid().ToString("N")+".zip");
    string tempExtract=Path.Combine(Path.GetTempPath(),"DesktopZones-TTB-ext-"+Guid.NewGuid().ToString("N"));
    string targetDir=InstallDirectory();
    string stagedDir=targetDir+".staging-"+Guid.NewGuid().ToString("N");
    try{
     if(localPackage==null){
      ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
      if(onProgress!=null)onProgress(Ui.Text("正在连接下载源…","Connecting to download…"));
      using(var wc=new WebClient()){
      wc.Headers.Add("User-Agent","DesktopZones/2.0");
      int lastPct=-1;
      wc.DownloadProgressChanged+=delegate(object s,DownloadProgressChangedEventArgs e){
       if(e.ProgressPercentage!=lastPct&&(e.ProgressPercentage%5==0||e.ProgressPercentage>=100)){
        lastPct=e.ProgressPercentage;
        if(onProgress!=null)onProgress(Ui.Format("正在下载 TranslucentTB ({0}%)…","Downloading TranslucentTB ({0}%)…",e.ProgressPercentage));
       }
      };
      var doneEvt=new ManualResetEventSlim(false);
      Exception dlErr=null;
      wc.DownloadFileCompleted+=delegate(object s,System.ComponentModel.AsyncCompletedEventArgs e){
       dlErr=e.Error;
       doneEvt.Set();
      };
      wc.DownloadFileAsync(new Uri(PortableDownloadUrl),tempZip);
      doneEvt.Wait();
      if(dlErr!=null)throw dlErr;
      }
     }

     if(onProgress!=null)onProgress(Ui.Text("正在解压并配置组件…","Extracting & configuring…"));
     ZipFile.ExtractToDirectory(tempZip,tempExtract);

     string foundExe=null;
     foreach(var f in Directory.GetFiles(tempExtract,"TranslucentTB.exe",SearchOption.AllDirectories)){
      foundExe=f;break;
     }
     if(foundExe==null)throw new FileNotFoundException(Ui.Text("压缩包内未找到 TranslucentTB.exe","TranslucentTB.exe not found inside archive"));

     lock(installLock){
      CopyDirectoryRecursive(Path.GetDirectoryName(foundExe),stagedDir);
      Shutdown();
      ReplacePortableDirectory(stagedDir,targetDir,Directory.Move);
     }

     installing=false;
     if(onComplete!=null)onComplete(true,Ui.Text("TranslucentTB 安装完成。","TranslucentTB installation complete."));
    }catch(Exception ex){
     installing=false;
     if(onComplete!=null)onComplete(false,Ui.Text("安装失败：","Installation failed: ")+ex.Message+
      (localPackage==null?Ui.Text("。可从本地导入官方便携 ZIP。",". You can import the official portable ZIP locally."):""));
    }finally{
     try{if(localPackage==null&&File.Exists(tempZip))File.Delete(tempZip);}catch{}
     try{if(Directory.Exists(tempExtract))Directory.Delete(tempExtract,true);}catch{}
     try{if(Directory.Exists(stagedDir))Directory.Delete(stagedDir,true);}catch{}
    }
   });
  }

  static void RecoverPortableDirectory(string target,Action<string,string> move){
   string previous=target+".previous";
   if(!Directory.Exists(previous)||File.Exists(Path.Combine(target,"TranslucentTB.exe")))return;
   if(Directory.Exists(target))move(target,target+".incomplete-"+Guid.NewGuid().ToString("N"));
   move(previous,target);
  }

  internal static void ReplacePortableDirectory(string staged,string target,Action<string,string> move){
   string stagedExecutable=Path.Combine(staged,"TranslucentTB.exe");
   if(!File.Exists(stagedExecutable)||new FileInfo(stagedExecutable).Length==0)
    throw new InvalidDataException(Ui.Text("待安装组件缺少有效的可执行文件。","The staged component has no usable executable."));
   RecoverPortableDirectory(target,move);
   string previous=target+".previous";
   // A leftover backup with a live installation can only be from a completed swap.
   if(Directory.Exists(previous))Directory.Delete(previous,true);
   bool hadPrevious=Directory.Exists(target);
   if(hadPrevious)move(target,previous);
   try{move(staged,target);}
   catch{
    // If the restore also fails, leave the complete copy available at .previous.
    if(hadPrevious)move(previous,target);
    throw;
   }
   try{if(hadPrevious)Directory.Delete(previous,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  }

  static void CopyDirectoryRecursive(string srcDir,string dstDir){
   Directory.CreateDirectory(dstDir);
   foreach(var f in Directory.GetFiles(srcDir)){
    File.Copy(f,Path.Combine(dstDir,Path.GetFileName(f)),true);
   }
   foreach(var sub in Directory.GetDirectories(srcDir)){
    CopyDirectoryRecursive(sub,Path.Combine(dstDir,Path.GetFileName(sub)));
   }
  }

  internal static void Shutdown(){
   var owned=ManagedProcess();
   if(owned==null)return;
   try{
    if(owned.CloseMainWindow()&&owned.WaitForExit(500))return;
    if(!owned.HasExited){
     owned.Kill();
     owned.WaitForExit(1500);
    }
   }catch(InvalidOperationException){
    if(!owned.HasExited)throw;
   }finally{
    if(owned.HasExited){owned.Dispose();managedProcess=null;}
   }
  }
 }
}
