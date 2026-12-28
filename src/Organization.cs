using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace DesktopZones {
 // Consent is local to this installation. Importing a layout must never enable file moves.
 [DataContract] internal sealed class InboxSettings {
  [DataMember] internal bool Enabled;
  [DataMember] internal string Exclude="";
  [DataMember] internal List<InboxRule> Rules=new List<InboxRule>();
  internal InboxRule Match(string path,bool directory){
   if(!Enabled||Rules==null)return null;
   string file=Path.GetFileName(path).ToLowerInvariant();
   if(Temporary(file)||file=="desktop.ini"||file=="thumbs.db")return null;
   foreach(string s in (Exclude??"").Split(';','；')){
    string term=s.Trim().ToLowerInvariant();
    if(term.Length>0&&(file==term||file==term+".lnk"||file.StartsWith(term.TrimEnd('*'))&&term.EndsWith("*")||
     term.StartsWith("*.")&&file.EndsWith(term.Substring(1))))return null;
   }
   string extension=directory?"folder":Path.GetExtension(file).TrimStart('.');
   return Rules.FirstOrDefault(r=>r!=null&&r.Matches(extension));
  }
  internal static bool Temporary(string s){
   var name=Path.GetFileName(s).ToLowerInvariant();
   return name.StartsWith("~")||name.StartsWith(".")||
    new[]{".tmp",".crdownload",".download",".part",".partial",".opdownload",".temp",".filepart",".td",".aria2"}.Contains(Path.GetExtension(name));
  }
 }
 [DataContract] internal sealed class InboxRule {
  [DataMember] internal int Row;
  [DataMember] internal string Types="",ZoneId="",Folder="";
  internal bool Matches(string ext){
   return (Types??"").ToLowerInvariant().Split(',', ';',' ', '，','；').Any(t=>t=="*"||ext.Length>0&&t.TrimStart('*','.')==ext);
  }
  internal Zone Target(Layout layout){
   var matches=layout.Zones.Where(z=>z.Id==ZoneId&&!z.Hidden).ToArray();
   if(matches.Length!=1)return null;
   var item=matches[0];
   if(item.ZoneMode==ZoneModes.Frame&&Folder=="")return item;
   return item.ZoneMode==ZoneModes.Portal&&!String.IsNullOrWhiteSpace(Folder)&&
    String.Equals(item.FolderPath,Folder,StringComparison.OrdinalIgnoreCase)?item:null;
  }
 }
 internal sealed class DesktopInbox {
  readonly string desktop,config;
  readonly IconLedgerStore ledger;
  readonly Action<string> notify;
  sealed class Candidate {internal DateTime Since;internal long Size=-1;internal DateTime Stamp;}
  readonly Dictionary<string,Candidate> pending=new Dictionary<string,Candidate>(StringComparer.OrdinalIgnoreCase);
  // Saving a document can replace it with a renamed temporary file. Protect pre-existing names.
  readonly HashSet<string> protectedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  FileSystemWatcher watcher;
  bool overflow;
  DateTime lastNotice;
  internal InboxSettings Settings=new InboxSettings();
  internal bool Running {get{return watcher!=null;}}
  internal int Count {get{lock(pending)return pending.Count;}}
  internal DesktopInbox(string folder,string path,IconLedgerStore store,Action<string> tip){
   desktop=folder;config=path;ledger=store;notify=tip;
   if(File.Exists(config)){
    try{
     using(var input=File.OpenRead(config)){
      var settings=(InboxSettings)new DataContractJsonSerializer(typeof(InboxSettings)).ReadObject(input);
      if(settings!=null&&settings.Rules!=null)Settings=settings;
     }
    }catch(Exception){overflow=true;}
   }
  }
  internal void Configure(InboxSettings settings){
   string tmp=config+".tmp";
   using(var output=File.Create(tmp))new DataContractJsonSerializer(typeof(InboxSettings)).WriteObject(output,settings);
   if(File.Exists(config))File.Replace(tmp,config,null);else File.Move(tmp,config);
   Stop();lock(pending){pending.Clear();protectedNames.Clear();overflow=false;}
   Settings=settings;Start();
  }
  internal void Start(){
   if(!Settings.Enabled||Running)return;
   try{
    if(string.IsNullOrWhiteSpace(desktop)||!Directory.Exists(desktop))throw new DirectoryNotFoundException();
    lock(pending){
     foreach(string entry in Directory.GetFileSystemEntries(desktop))
      if(!pending.ContainsKey(entry))protectedNames.Add(entry);
    }
    watcher=new FileSystemWatcher(desktop){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};
    watcher.Created+=(s,e)=>Queue(s,e.FullPath);
    watcher.Renamed+=(s,e)=>{
     bool fresh;
     lock(pending){
      if(watcher!=s)return;
      fresh=pending.Remove(e.OldFullPath);
      if(protectedNames.Contains(e.OldFullPath)){protectedNames.Add(e.FullPath);return;}
     }
     if(fresh||InboxSettings.Temporary(e.OldFullPath))Queue(s,e.FullPath);
    };
    watcher.Deleted+=(s,e)=>{lock(pending)if(watcher==s)pending.Remove(e.FullPath);};
    watcher.Error+=(s,e)=>{lock(pending)if(watcher==s)overflow=true;};
    watcher.EnableRaisingEvents=true;
   }catch(Exception){Stop();Notice(Ui.Text("收纳暂停，无法监听桌面。请检查路径后重新启用。","Inbox paused. Check the desktop path and re-enable."));}
  }
  void Queue(object source,string path){
   lock(pending){
    if(source!=watcher||protectedNames.Contains(path))return;
    if(pending.Count>=256){overflow=true;return;}
    pending[path]=new Candidate{Since=DateTime.UtcNow};
   }
  }
  internal void Stop(){
   var old=watcher;watcher=null;
   if(old!=null)old.Dispose();
  }
  void Notice(string message){
   if(DateTime.UtcNow<lastNotice.AddSeconds(30))return;
   lastNotice=DateTime.UtcNow;notify(message);
  }
  internal static bool SafeFolder(string desktop,string target){
   string why;
   if(!ArchiveSafety.AllowDestination(target,out why)||!Directory.Exists(target))return false;
   string source=Path.GetFullPath(desktop).TrimEnd('\\');
   string dest=Path.GetFullPath(target).TrimEnd('\\');
   if(!String.Equals(dest,target.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)||
      !String.Equals(Path.GetPathRoot(source),Path.GetPathRoot(dest),StringComparison.OrdinalIgnoreCase)||
      String.Equals(source,dest,StringComparison.OrdinalIgnoreCase))return false;
   for(var d=new DirectoryInfo(dest);d!=null;d=d.Parent)
    if((d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
   return true;
  }
  internal static bool StableFile(string path){
   if((File.GetAttributes(path)&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return false;
   if(Directory.Exists(path))return true;
   using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))return true;
  }
  internal void Tick(Layout layout){
   ProcessQueue(layout,DateTime.UtcNow,DesktopShellCatalog.CaptureDesktopItems,DesktopMetrics.Read);
  }
  internal void ProcessQueue(Layout layout,DateTime now,Func<List<ShellItemInfo>> capture,Func<DesktopMetrics> metrics){
   var ready=new Dictionary<string,Candidate>(StringComparer.OrdinalIgnoreCase);
   string[] paths;bool warn;
   lock(pending){paths=pending.Keys.ToArray();warn=overflow;overflow=false;}
   if(warn){
    Stop();lock(pending)pending.Clear();
    Notice(Ui.Text("收纳暂停，监听异常或规则读取失败。请检查规则并重新保存。","Inbox paused. Check the rules and save them again."));return;
   }
   if(!Running||paths.Length==0)return;
   foreach(string path in paths){
    Candidate c;
    lock(pending)if(!pending.TryGetValue(path,out c))continue;
    bool dir=Directory.Exists(path);
    var rule=Settings.Match(path,dir);
    if(rule==null||(!dir&&!File.Exists(path))||now-c.Since>TimeSpan.FromMinutes(5)){
     lock(pending)pending.Remove(path);continue;
    }
    try{
     var info=new FileInfo(path);
     long length=dir?0:info.Length;
     if(c.Size!=length||c.Stamp!=info.LastWriteTimeUtc){c.Size=length;c.Stamp=info.LastWriteTimeUtc;continue;}
     if((now-c.Since).TotalSeconds<3||!StableFile(path))continue;
     ready[path]=c;
     if(ready.Count>=12)break;
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   if(ready.Count==0)return;
   var items=capture();
   var grid=metrics();
   foreach(var path in ready.Keys){
    try{
     var item=items.FirstOrDefault(i=>String.Equals(i.FilePath,path,StringComparison.OrdinalIgnoreCase)&&!i.IsPublicDesktop&&!i.IsVirtual);
     if(item==null)continue;
     var rule=Settings.Match(path,item.IsDirectory);
     var z=rule==null?null:rule.Target(layout);
     lock(pending){
      Candidate latest;
      if(!pending.TryGetValue(path,out latest)||latest!=ready[path])continue;
      pending.Remove(path);
      protectedNames.Add(path);
     }
     if(z==null){Notice(Ui.Text("收纳目标已更改或隐藏，请重新选择分区。","Inbox target changed or hidden. Select it again."));continue;}
     if(z.ZoneMode==ZoneModes.Portal){
      if(item.IsDirectory||!item.CanMoveToPortal||!SafeFolder(desktop,z.FolderPath)||!StableFile(path)){
       Notice(Ui.Text("仅向同盘本地胶囊收纳普通文件，已跳过。","Skipped. Capsules accept regular files on the same drive only."));continue;
      }
      var file=new FileInfo(path);
      if(file.Length!=ready[path].Size||file.LastWriteTimeUtc!=ready[path].Stamp)continue;
      ledger.Read();
      if(ledger.Warning!=null){Notice(Ui.Text("归档账本读取异常，已跳过移动。","Archive record unavailable. Move skipped."));continue;}
      int skipped;string error;
      if(ledger.ArchiveItemsIntoFolder(z,new[]{item},z.FolderPath,out skipped,out error)!=1||error!=null)
       Notice(Ui.Text("自动归档未完成，请核对桌面和胶囊目录。","Check both the desktop and the capsule folder."));
      else lock(pending)protectedNames.Remove(path);
     }else{
      var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==z.ScreenName);
      if(screen==null||!grid.GridAvailable)continue;
      var frame=z.Pixels(screen);frame.Offset(screen.Bounds.Location);
      if(frame.Contains(item.ScreenBounds))continue;
      var slot=Slot(frame,grid.Origin,new Size(grid.StepX,grid.StepY),items.Where(i=>i!=item).Select(i=>i.ScreenBounds));
      if(!slot.HasValue){Notice(Ui.Text("分区没有空位，已保留原位置。","Zone full. Item left in place."));continue;}
      var delta=new Point(slot.Value.X+grid.StepX/2-item.ScreenBounds.Left-item.ScreenBounds.Width/2,
                          slot.Value.Y+grid.StepY/2-item.ScreenBounds.Top-item.ScreenBounds.Height/2);
      var t=new IconRestoreTarget{FullPath=path,FileName=Path.GetFileName(path),DisplayName=item.DisplayName,
       DesktopX=item.DesktopX+delta.X,DesktopY=item.DesktopY+delta.Y};
      int matched;bool auto;
      if(DesktopShellCatalog.TrySetDesktopIconPositions(new[]{t},out matched,out auto)==1)item.ScreenBounds=new Rectangle(slot.Value,new Size(grid.StepX,grid.StepY));
      else Notice(auto?Ui.Text("请关闭 Windows「自动排列图标」后再收纳。","Turn off Auto arrange icons first."):
       Ui.Text("Windows 未能定位新图标，已跳过。","Could not place the new icon."));
     }
    }catch(Exception){Notice(Ui.Text("收纳未完成，请检查目标目录与权限。","Check inbox destination and permissions."));}
   }
  }
  internal static Point? Slot(Rectangle frame,Point origin,Size step,IEnumerable<Rectangle> used){
   if(step.Width<20||step.Height<20)return null;
   int x0=origin.X+(int)Math.Ceiling((frame.Left-origin.X)/(double)step.Width)*step.Width;
   int y0=origin.Y+(int)Math.Ceiling((frame.Top-origin.Y)/(double)step.Height)*step.Height;
   for(int y=y0;y+step.Height<=frame.Bottom;y+=step.Height)
    for(int x=x0;x+step.Width<=frame.Right;x+=step.Width){
     var cell=new Rectangle(x,y,step.Width,step.Height);
     if(!used.Any(r=>cell.Contains(r.Left+r.Width/2,r.Top+r.Height/2)))return cell.Location;
    }
   return null;
  }
 }
}
