using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class WallpaperEngine {
  internal sealed class DisplayIdentity {
   internal readonly string GdiName,DevicePath;
   internal DisplayIdentity(string gdiName,string devicePath){GdiName=gdiName;DevicePath=devicePath;}
  }

  static string lastConfig,lastTopology;
  static DateTime lastWrite;
  static DisplayIdentity[] lastIdentities;
  static Dictionary<string,string> selectedFiles;
  internal static void InvalidateTopology(){lastIdentities=null;}

  internal static string ResolvePreview(Screen display){
   if(display==null)return null;
   try{
    var screens=Screen.AllScreens;
    string topology=string.Join("|",screens.Select(s=>s.DeviceName+":"+s.Bounds).OrderBy(s=>s,StringComparer.Ordinal));
    if(lastIdentities==null||topology!=lastTopology){
     lastIdentities=screens.Select(s=>new DisplayIdentity(s.DeviceName,Effects.WallpaperMonitorIdentity(s.Bounds))).ToArray();
     lastTopology=topology;
     selectedFiles=null;
    }
    string config=ConfigPath();
    if(config==null||!File.Exists(config))return null;
    var stamp=File.GetLastWriteTimeUtc(config);
    if(config!=lastConfig||stamp!=lastWrite||selectedFiles==null){
     selectedFiles=ResolveSelections(File.ReadAllText(config),Environment.UserName,lastIdentities);
     lastConfig=config;
     lastWrite=stamp;
    }
    string path;
    return selectedFiles.TryGetValue(display.DeviceName,out path)?PreviewForFile(path):null;
   }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
   catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
  }

  static string ConfigPath(){
   int session=Process.GetCurrentProcess().SessionId;
   foreach(var name in new[]{"wallpaper64","wallpaper32"}){
    var processes=Process.GetProcessesByName(name);
    try{
     foreach(var process in processes){
      try{
       if(process.SessionId!=session)continue;
       var directory=Path.GetDirectoryName(process.MainModule.FileName);
       if(directory!=null)return Path.Combine(directory,"config.json");
      }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
     }
    }finally{foreach(var process in processes)process.Dispose();}
   }
   return null;
  }

  static IDictionary<string,object> Object(IDictionary<string,object> obj,string key){
   object value;
   return obj!=null&&obj.TryGetValue(key,out value)?value as IDictionary<string,object>:null;
  }

  static string Key(string value){return (value??"").Trim().Replace('/','\\');}

  internal static Dictionary<string,string> ResolveSelections(string json,string user,IList<DisplayIdentity> displays){
   var root=new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.DeserializeObject(json) as IDictionary<string,object>;
   var profile=Object(root,user)??root;
   var general=Object(profile,"general");
   var selected=Object(Object(general,"wallpaperconfig"),"selectedwallpapers");
   var map=Object(Object(general,"user"),"monitormap");
   var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(selected==null)return result;
   var selections=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
   foreach(var pair in selected)selections[Key(pair.Key)]=pair.Value;
   var locations=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(map!=null){
    foreach(var entry in map){
     var value=entry.Value as IDictionary<string,object>;
     object location;
     if(value==null||!value.TryGetValue("location",out location))continue;
     string text=location as string;
     int number;
     if(int.TryParse(Convert.ToString(location,System.Globalization.CultureInfo.InvariantCulture),out number)&&number>=0)
      locations[Key(entry.Key)]="Monitor"+number;
     else if(!string.IsNullOrWhiteSpace(text))locations[Key(entry.Key)]=Key(text);
    }
   }
   var assigned=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var screen in displays){
    string device=Key(screen.DevicePath),gdi=Key(screen.GdiName);
    if(device.Length>0&&(selections.ContainsKey(device)||locations.ContainsKey(device)))
     assigned[screen.GdiName]=selections.ContainsKey(device)?device:locations[device];
    else if(selections.ContainsKey(gdi)||locations.ContainsKey(gdi))
     assigned[screen.GdiName]=selections.ContainsKey(gdi)?gdi:locations[gdi];
    else if(displays.Count==1&&selections.Count==1&&selections.ContainsKey("Monitor0"))
     assigned[screen.GdiName]="Monitor0";
   }
   foreach(var entry in assigned){
    // Historical aliases can point to the same location. Reject collisions between active screens.
    if(assigned.Values.Count(v=>string.Equals(v,entry.Value,StringComparison.OrdinalIgnoreCase))!=1)continue;
    var setting=Object(selections,entry.Value);
    object file;
    if(setting!=null&&setting.TryGetValue("file",out file)&&!string.IsNullOrWhiteSpace(file as string))
     result[entry.Key]=Key((string)file);
   }
   return result;
  }

  internal static string PreviewForFile(string path){
   if(File.Exists(path)&&new[]{".jpg",".jpeg",".png",".bmp",".gif"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))return path;
   string folder=Directory.Exists(path)?path:Path.GetDirectoryName(path);
   if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder))return null;
   string project=Path.Combine(folder,"project.json");
   if(File.Exists(project)){
    var descriptor=new JavaScriptSerializer().DeserializeObject(File.ReadAllText(project)) as IDictionary<string,object>;
    object value;
    if(descriptor!=null&&descriptor.TryGetValue("preview",out value)&&value is string){
     string preview=Path.Combine(folder,Key((string)value));
     if(File.Exists(preview))return preview;
    }
   }
   foreach(var name in new[]{"preview.jpg","preview.png","preview.gif"}){
    string preview=Path.Combine(folder,name);
    if(File.Exists(preview))return preview;
   }
   return null;
  }
 }
}
