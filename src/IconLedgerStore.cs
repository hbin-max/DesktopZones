using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DesktopZones {
 internal sealed class IconRestoreTarget {
  internal string FileName="";
  internal string DisplayName="";
  internal string FullPath="";
  internal int DesktopX;
  internal int DesktopY;
  internal bool MatchedOnce;
  internal int AppliedPasses;
 }

 [DataContract] internal sealed class IconLedgerEntry {
  [DataMember] public string ZoneId="";
  [DataMember] public string DisplayName="";
  [DataMember] public string ParsingName="";
  [DataMember] public string OriginalPath="";
  [DataMember] public string CurrentPath="";
  [DataMember] public int DesktopX;
  [DataMember] public int DesktopY;
  [DataMember] public bool WasMoved;
  [DataMember] public bool SkipDesktopPosition;
  [DataMember] public bool PendingMove;
  [DataMember] public string UpdatedUtc="";
 }

 [DataContract] internal sealed class IconLedgerDocument {
  [DataMember] public int Version=1;
  [DataMember] public string SavedUtc="";
  [DataMember] public List<IconLedgerEntry> Entries=new List<IconLedgerEntry>();
  [OnDeserializing] void Init(StreamingContext ctx){
   if(Entries==null)Entries=new List<IconLedgerEntry>();
   if(SavedUtc==null)SavedUtc="";
  }
 }

 internal sealed class IconLedgerStore {
  internal readonly string FileName;
  internal string Warning;
  internal IconLedgerStore(string path){FileName=path;}

  internal IconLedgerDocument Read(){
   Warning=null;
   if(!File.Exists(FileName)){
    if(!File.Exists(FileName+".bak"))return new IconLedgerDocument();
    Warning=Ui.Text("归档账本缺失，备份仅供核对。","Archive ledger missing. Backup available for review only.");
    try{return ReadFile(FileName+".bak");}catch{return new IconLedgerDocument();}
   }
   try{return ReadFile(FileName);}
   catch(Exception e){
    if(File.Exists(FileName+".bak")){
     try{
      var doc=ReadFile(FileName+".bak");
      Warning=Ui.Text("图标账本读取失败，正在只读查看备份。","Icon ledger could not be read; viewing a read-only backup.");
      return doc;
     }catch{}
    }
    Warning=e.Message;
    return new IconLedgerDocument();
   }
  }

  internal static IconLedgerDocument ReadFile(string path){
   string txt=File.ReadAllText(path,Encoding.UTF8).TrimStart('\uFEFF');
   using(var ms=new MemoryStream(Encoding.UTF8.GetBytes(txt))){
    var doc=(IconLedgerDocument)new DataContractJsonSerializer(typeof(IconLedgerDocument)).ReadObject(ms);
    if(doc==null||doc.Version!=1)throw new InvalidDataException("Unsupported ledger version");
    if(doc.Entries==null)doc.Entries=new List<IconLedgerEntry>();
    return doc;
   }
  }

  internal void Save(IconLedgerDocument doc){
   if(Warning!=null)throw new IOException(Warning);
   if(doc==null)doc=new IconLedgerDocument();
   if(doc.Entries==null)doc.Entries=new List<IconLedgerEntry>();
   doc.Version=1;
   doc.SavedUtc=DateTime.UtcNow.ToString("o");
   string dir=Path.GetDirectoryName(Path.GetFullPath(FileName));
   if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
   string tmp=FileName+".tmp";
   using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
    new DataContractJsonSerializer(typeof(IconLedgerDocument)).WriteObject(f,doc);
    f.Flush(true);
   }
   ReadFile(tmp);
   if(File.Exists(FileName))File.Replace(tmp,FileName,FileName+".bak");
   else File.Move(tmp,FileName);
  }

  internal static string SanitizeFolderName(string name){
   string clean=(name??"Zone").Trim();
   if(clean.Length==0)clean="Zone";
   foreach(char ch in Path.GetInvalidFileNameChars())clean=clean.Replace(ch,'_');
   clean=clean.TrimEnd(' ','.');
   if(clean.Length==0)clean="Zone";
   return clean;
  }

  internal static string DefaultPortalFolderForZone(Zone z){
   string docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
   return DefaultFolder(docs,z);
  }
  internal static string DefaultFolder(string docs,Zone z){
   if(string.IsNullOrWhiteSpace(docs)||!Directory.Exists(docs))return "";
   return Path.Combine(docs,"DesktopZones",SanitizeFolderName(z!=null?z.Name:"Zone"));
  }

  internal static string ResolveUniqueTargetPath(string targetFolder,string fileName,HashSet<string> reserved=null){
   Func<string,bool> taken=delegate(string p){
    return File.Exists(p)||Directory.Exists(p)||(reserved!=null&&reserved.Contains(p));
   };
   string candidate=Path.Combine(targetFolder,fileName);
   if(!taken(candidate)){if(reserved!=null)reserved.Add(candidate);return candidate;}
   string stem=Path.GetFileNameWithoutExtension(fileName);
   string ext=Path.GetExtension(fileName);
   for(int i=2;i<999;i++){
    string next=Path.Combine(targetFolder,stem+" ("+i+")"+ext);
    if(!taken(next)){if(reserved!=null)reserved.Add(next);return next;}
   }
   string fallback=Path.Combine(targetFolder,stem+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+ext);
   if(reserved!=null)reserved.Add(fallback);
   return fallback;
  }

  internal void RecordDesktopSnapshot(IEnumerable<ShellItemInfo> items){
   var doc=Read();
   // Preserve any previously moved archive entries while refreshing current desktop coordinates.
   var movedEntries=doc.Entries.Where(e=>e!=null&&e.WasMoved).ToList();
   var next=new IconLedgerDocument();
   next.Entries.AddRange(movedEntries);
   string now=DateTime.UtcNow.ToString("o");
   foreach(var it in items){
    if(it==null)continue;
    next.Entries.Add(new IconLedgerEntry{
     ZoneId=it.ZoneId??"",
     DisplayName=it.DisplayName??"",
     ParsingName=it.ParsingName??"",
     OriginalPath=it.FilePath??"",
     CurrentPath=it.FilePath??"",
     DesktopX=it.DesktopX,
     DesktopY=it.DesktopY,
     WasMoved=false,
     UpdatedUtc=now
    });
   }
   Save(next);
  }

  internal int ArchiveItemsIntoFolder(Zone zone,IEnumerable<ShellItemInfo> items,string targetFolder,out int skippedCount,out string error){
   return ArchiveItemsIntoFolder(zone,items,targetFolder,IntPtr.Zero,out skippedCount,out error);
  }

  internal int ArchiveItemsIntoFolder(Zone zone,IEnumerable<ShellItemInfo> items,string targetFolder,IntPtr ownerHwnd,out int skippedCount,out string error){
   skippedCount=0;error=null;
   if(zone==null){error="Missing zone";return 0;}
   if(!ArchiveSafety.AllowDestination(targetFolder,out error))return 0;
   try{if(!Directory.Exists(targetFolder))Directory.CreateDirectory(targetFolder);}
   catch(Exception ex){error=ex.Message;return 0;}

   var doc=Read();
   if(Warning!=null){error=Warning;return 0;}
   int moved=0;
   string now=DateTime.UtcNow.ToString("o");
   // Never reuse a temporarily missing archive path for a different file.
   var reserved=new HashSet<string>(doc.Entries.Where(x=>x!=null&&x.WasMoved&&!String.IsNullOrWhiteSpace(x.CurrentPath)).Select(x=>x.CurrentPath),StringComparer.OrdinalIgnoreCase);
   var pairs=new List<DesktopShellCatalog.ShellMovePair>();

   foreach(var it in items){
    if(it==null||!it.CanMoveToPortal){skippedCount++;continue;}
    if(string.IsNullOrWhiteSpace(it.FilePath)||(!File.Exists(it.FilePath)&&!Directory.Exists(it.FilePath))){
     skippedCount++;continue;
    }
    string source=Path.GetFullPath(it.FilePath);
    if(ArchiveSafety.ProtectedPath(source)||ArchiveSafety.Overlaps(StartupGuard.Root,source)||doc.Entries.Any(e=>e!=null&&e.WasMoved&&ArchiveSafety.Overlaps(e.CurrentPath,source))){
     skippedCount++;
     error=Ui.Text("此项目已归档或属于程序目录，请先核对文件安全中心。","Item already archived or in an application directory. Check File safety.");
     continue;
    }
    if(string.Equals(Path.GetDirectoryName(source),Path.GetFullPath(targetFolder).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){skippedCount++;continue;}
    string dest=ResolveUniqueTargetPath(targetFolder,Path.GetFileName(source),reserved);
    var entry=new IconLedgerEntry{
     ZoneId=zone.Id,
     DisplayName=it.DisplayName??Path.GetFileName(it.FilePath),
     ParsingName=it.ParsingName??it.FilePath,
     OriginalPath=source,
     CurrentPath=dest,
     DesktopX=it.DesktopX,
     DesktopY=it.DesktopY,
     WasMoved=true,
     SkipDesktopPosition=it.SkipDesktopPosition,
     PendingMove=true,
     UpdatedUtc=now
    };
    doc.Entries.Add(entry);
    pairs.Add(new DesktopShellCatalog.ShellMovePair{
     SourcePath=it.FilePath,
     DestPath=dest,
     Tag=entry
    });
   }

   if(pairs.Count==0)return 0;
   // Persist candidate ledger BEFORE touching physical files so recovery metadata is guaranteed on disk.
   try{Save(doc);}catch(Exception ex){error=ex.Message;return 0;}
   string moveFailure;
   DesktopShellCatalog.MoveItemsWithShellFallback(pairs,ownerHwnd,out moveFailure);
   if(moveFailure!=null)error=moveFailure;

   foreach(var p in pairs){
    var entry=(IconLedgerEntry)p.Tag;
    if(p.Succeeded){
     entry.PendingMove=false;
     if(!entry.SkipDesktopPosition)DesktopShellCatalog.NotifyDesktopItemChanged(p.IsDirectory,false,p.SourcePath);
     moved++;
    }else{
     // Keep a candidate if Shell left a partial destination for manual recovery.
     if(!File.Exists(p.DestPath)&&!Directory.Exists(p.DestPath))doc.Entries.Remove(entry);
     skippedCount++;
    }
   }
   try{Save(doc);}catch(Exception ex){if(error==null)error=ex.Message;}
   if(moved>0)DesktopShellCatalog.NotifyDesktopUpdated();
   return moved;
  }

  internal int RestoreArchivedItems(string zoneId,out string error){
   List<IconRestoreTarget> pending;
   return RestoreArchivedItems(zoneId,IntPtr.Zero,out pending,out error);
  }

  internal int RestoreArchivedItems(string zoneId,out List<IconRestoreTarget> pendingPositions,out string error){
   return RestoreArchivedItems(zoneId,IntPtr.Zero,out pendingPositions,out error);
  }

  internal int RestoreArchivedItems(string zoneId,IntPtr ownerHwnd,out List<IconRestoreTarget> pendingPositions,out string error,string onlyPath=null){
   error=null;
   pendingPositions=new List<IconRestoreTarget>();
   var doc=Read();
   if(Warning!=null){error=Warning;return 0;}
   var targets=doc.Entries.Where(e=>e!=null&&e.WasMoved&&(zoneId==null||e.ZoneId==zoneId)&&
    (onlyPath==null||string.Equals(e.CurrentPath,onlyPath,StringComparison.OrdinalIgnoreCase))).ToList();
   var reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var pairs=new List<DesktopShellCatalog.ShellMovePair>();
   var conflicts=ArchiveSafety.Conflicts(doc);
   foreach(var e in targets){
    string issue=ArchiveSafety.RestoreProblem(e,doc,conflicts);
    if(issue!=null){if(error==null)error=issue;continue;}
    string origDir=Path.GetDirectoryName(e.OriginalPath);
    if(string.IsNullOrEmpty(origDir))continue;
    string dest=ResolveUniqueTargetPath(origDir,Path.GetFileName(e.OriginalPath),reserved);
    pairs.Add(new DesktopShellCatalog.ShellMovePair{
     SourcePath=e.CurrentPath,
     DestPath=dest,
     Tag=e
    });
   }

   int restored=0;
   if(pairs.Count>0){
    string moveError;
    DesktopShellCatalog.MoveItemsWithShellFallback(pairs,ownerHwnd,out moveError);
    if(error==null)error=moveError;
    foreach(var p in pairs){
     var e=(IconLedgerEntry)p.Tag;
     if(p.Succeeded){
      if(!e.SkipDesktopPosition){
       DesktopShellCatalog.NotifyDesktopItemChanged(p.IsDirectory,true,p.DestPath);
       pendingPositions.Add(new IconRestoreTarget{
        FileName=Path.GetFileName(p.DestPath),
        FullPath=p.DestPath,
        DisplayName=e.DisplayName??Path.GetFileNameWithoutExtension(p.DestPath),
        DesktopX=e.DesktopX,
        DesktopY=e.DesktopY
       });
      }
      doc.Entries.Remove(e);
      restored++;
     }
    }
   }

   if(restored>0){
    try{Save(doc);}catch(Exception ex){if(error==null)error=ex.Message;}
   }
   if(pendingPositions.Count>0){
    DesktopShellCatalog.NotifyDesktopUpdated();
    int matched;
    DesktopShellCatalog.TrySetDesktopIconPositions(pendingPositions,out matched);
   }
   return restored;
  }
 }
}
