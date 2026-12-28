using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DesktopZones {
 internal sealed class LayoutHistory {
  readonly string folder;
  DateTime nextCheck, nextEdit;
  internal LayoutHistory(string path){folder=path;}
  internal string[] Entries(){
   if(!Directory.Exists(folder))return new string[0];
   return Directory.GetFiles(folder,"dz-*.json")
    .Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"^dz-\d{8}-\d{13}-(daily|weekly|edit|manual|restore)-[a-f0-9]{8}\.json$"))
    .OrderByDescending(p=>p,StringComparer.Ordinal).ToArray();
  }
  internal static string Kind(string path){return Path.GetFileName(path).Split('-')[3];}
  internal string Record(Layout current,string kind){return Record(current,kind,DateTime.UtcNow);}
  string Record(Layout current,string kind,DateTime now){
   string name="dz-"+now.ToString("yyyyMMdd-HHmmssfffffff",CultureInfo.InvariantCulture)+"-"+kind+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".json";
   var target=Path.Combine(folder,name);
   // Snapshot from a copy so normalization cannot change the active selection.
   new Store(target).Save(Store.Deserialize(Store.Serialize(current)));
   int limit=kind=="manual"?20:kind=="edit"?30:12;
   foreach(string old in Entries().Where(p=>Kind(p)==kind).Skip(limit)){
    try{File.Delete(old);}catch(IOException){}catch(UnauthorizedAccessException){}
   }
   return target;
  }
  internal void BeforeChange(string file,Layout current,DateTime now){
   if(current.BackupSchedule=="off"||now<nextEdit||!File.Exists(file))return;
   Layout saved=Store.ReadFile(file);
   if(Layout.SerializeZones(saved.Zones)==Layout.SerializeZones(current.Zones))return;
   nextEdit=now.AddMinutes(3);
   Record(saved,"edit",now);
  }
  internal void Periodic(Layout current,DateTime now){
   if(now<nextCheck)return;
   nextCheck=now.AddMinutes(1);
   string kind=current.BackupSchedule;
   if(kind!="daily"&&kind!="weekly")return;
   string last=Entries().FirstOrDefault(p=>Kind(p)==kind);
   DateTime when;
   if(last!=null&&DateTime.TryParseExact(Path.GetFileName(last).Substring(3,22),"yyyyMMdd-HHmmssfffffff",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out when)){
    double days=(now.ToLocalTime().Date-when.ToLocalTime().Date).TotalDays;
    if(days>=0&&days<(kind=="daily"?1:7))return;
   }
   Record(current,kind,now);
  }
  internal static bool OrphansArchive(Layout current,Layout next,IconLedgerStore ledger){
   var removed=current.Zones.Where(z=>z.ZoneMode==ZoneModes.Portal&&!next.Zones.Any(n=>
    n.ZoneMode==ZoneModes.Portal&&n.Id==z.Id&&String.Equals(n.FolderPath,z.FolderPath,StringComparison.OrdinalIgnoreCase)))
    .Select(z=>z.Id).ToArray();
   if(removed.Length==0)return false;
   var doc=ledger.Read();
   return ledger.Warning!=null||doc.Entries.Any(e=>e!=null&&e.WasMoved&&removed.Contains(e.ZoneId));
  }
 }

 // Rebuild visual frames from visible Windows icon clusters without touching files or icons.
 internal static class DesktopSketch {
  static void Split(List<Point> points,Size step,List<Rectangle> result){
   double gap=1.55;
   List<Point> order=null;
   int cut=0;
   foreach(bool vertical in new[]{true,false}){
    Func<Point,int> axis=p=>vertical?p.Y:p.X;
    var sorted=points.OrderBy(axis).ToList();
    for(int i=1;i<sorted.Count;i++){
     double d=(axis(sorted[i])-axis(sorted[i-1]))/(double)(vertical?step.Height:step.Width);
     if(d>gap){gap=d;cut=i;order=sorted;}
    }
   }
   if(order!=null){
    Split(order.Take(cut).ToList(),step,result);Split(order.Skip(cut).ToList(),step,result);return;
   }
   result.Add(Rectangle.FromLTRB(points.Min(p=>p.X)-step.Width/2,points.Min(p=>p.Y)-step.Height/2,
    points.Max(p=>p.X)+(step.Width+1)/2,points.Max(p=>p.Y)+(step.Height+1)/2));
  }
  internal static List<Rectangle> Groups(IEnumerable<Rectangle> icons,Rectangle area,Size step){
   var points=icons.Select(r=>new Point(r.Left+r.Width/2,r.Top+r.Height/2)).Where(p=>area.Contains(p)).ToList();
   var result=new List<Rectangle>();
   if(points.Count==0||step.Width<20||step.Height<20)return result;
   Split(points,step,result);
   return result.Select(r=>Rectangle.Intersect(r,area)).OrderBy(r=>r.Top).ThenBy(r=>r.Left).ToList();
  }
  internal static Layout Suggest(Layout current){
   var metrics=DesktopMetrics.Read();
   if(!metrics.GridAvailable)return null;
   var icons=DesktopShellCatalog.CaptureDesktopItems().Select(i=>i.ScreenBounds).ToArray();
   var next=Store.Deserialize(Store.Serialize(current));
   next.Zones.RemoveAll(z=>z.ZoneMode==ZoneModes.Frame);
   int n=0;
   foreach(var screen in Screen.AllScreens){
    foreach(var rect in Groups(icons,screen.WorkingArea,new Size(metrics.StepX,metrics.StepY))){
     var local=rect;local.Offset(-screen.Bounds.X,-screen.Bounds.Y);
     var z=new Zone{Name=Ui.Format("分组 {0}","Group {0}",++n),ScreenName=screen.DeviceName,Style=ZoneStyles.Frosted};
     z.FromPixels(local,screen);next.Zones.Add(z);
    }
   }
   if(n==0)return null;
   if(next.Zones.Count>200)throw new InvalidDataException(Ui.Text("分组过多，请先减少孤立图标。","Too many groups. Reduce isolated icons first."));
   return next;
  }
 }
}
