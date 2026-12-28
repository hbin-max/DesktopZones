using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

namespace DesktopZones {
 internal static class UpgradeTests {
  static void Snapshot(Form f,string file){
   if(Environment.GetEnvironmentVariable("DZ_PREVIEW_22")!="1")return;
   using(var b=new Bitmap(f.Width,f.Height)){
    f.DrawToBitmap(b,f.ClientRectangle.Size==f.Size?f.ClientRectangle:new Rectangle(Point.Empty,f.Size));
    b.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file+".png"));
   }
  }
  static void Show(Form f){
   f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-25000,-25000);f.Show();Application.DoEvents();
  }
  internal static void Run(string root,Action<bool,string> check){
   string path=Path.Combine(root,"review");Directory.CreateDirectory(path);
   string src=Path.Combine(path,"desktop"),dst=Path.Combine(path,"archive");
   Directory.CreateDirectory(src);Directory.CreateDirectory(dst);
   string msg;int skipped;var layout=Layout.Default();var z=layout.Zones[0];z.ZoneMode=ZoneModes.Portal;z.FolderPath=dst;
   check(IconLedgerStore.DefaultFolder("",z)==""&&IconLedgerStore.DefaultFolder(Path.Combine(path,"missing-docs"),z)=="","no executable-folder fallback for unavailable Documents");
   check(!ArchiveSafety.AllowDestination(StartupGuard.Data("private"),out msg)&&!ArchiveSafety.AllowDestination(Path.Combine(StartupGuard.Root,"folder"),out msg),"application and data folders excluded");
   check(!ArchiveSafety.AllowDestination(@"\\server\temp",out msg)&&!ArchiveSafety.AllowDestination(@"C:\",out msg)&&!ArchiveSafety.AllowDestination("relative",out msg),"untrusted and root destinations blocked");
   var ledger=new IconLedgerStore(Path.Combine(path,"ledger.json"));
   var input=Path.Combine(src,"design.txt");File.WriteAllText(input,"old version");
   var item=new ShellItemInfo{DisplayName="design.txt",FilePath=input,CanMoveToPortal=true,SkipDesktopPosition=true};
   check(ledger.ArchiveItemsIntoFolder(z,new[]{item},Path.Combine(StartupGuard.Root,"folder"),out skipped,out msg)==0&&msg!=null&&File.Exists(input),"blocked archive leaves the source intact");
   check(ledger.ArchiveItemsIntoFolder(z,new[]{item},dst,out skipped,out msg)==1&&!File.Exists(input),"archive tracks the original file");
   File.WriteAllText(input,"new version");
   string current=Path.Combine(dst,"design.txt");
   string offline=dst+".offline";Directory.Move(dst,offline);
   check(ledger.RestoreArchivedItems(null,out msg)==0&&msg!=null&&ledger.Read().Entries.Count==1,"offline archive does not lose its ledger entry");
   Directory.Move(offline,dst);
   using(var ctrl=new Controller(layout)){
    ctrl.Ledger=ledger;
    check(!ctrl.CanReplace(new Zone[0])&&ctrl.CanReplace(layout.Zones),"templates and deletion cannot orphan an archive");
    var other=Layout.CloneZones(layout.Zones,false);other[0].FolderPath=src;
    check(!ctrl.CanReplace(other),"matching zone ID cannot conceal a changed binding");
    using(var dlg=ArchiveSafety.Create(ledger,ctrl)){
     Show(dlg);
     var box=dlg.Controls.OfType<TableLayoutPanel>().First();
     var list=box.Controls.OfType<ListView>().Single();
     check(list.Items.Count==1&&list.Items[0].SubItems[2].Text==current&&list.Items[0].SubItems[3].Text==input,"safety center displays both paths");
     list.Items[0].Selected=true;Application.DoEvents();Snapshot(dlg,"safety-22");
     var search=box.Controls.OfType<TextBox>().First(b=>!b.Multiline);
     search.Text="not-there";check(list.Items.Count==0,"search filters without changing the archive");
     search.Text="DESIGN";check(list.Items.Count==1&&File.Exists(current),"case insensitive archive lookup");
    }
   }
   var second=layout.Zones[1];string otherPath=Path.Combine(src,"other.txt");
   File.WriteAllText(otherPath,"other");
   ledger.ArchiveItemsIntoFolder(second,new[]{new ShellItemInfo{DisplayName="other",FilePath=otherPath,CanMoveToPortal=true,SkipDesktopPosition=true}},dst,out skipped,out msg);
   check(ledger.RestoreArchivedItems(null,out msg)==2&&msg==null&&File.ReadAllText(input)=="new version"&&File.ReadAllText(Path.Combine(src,"design (2).txt"))=="old version"&&File.ReadAllText(otherPath)=="other","return all spans zones without replacing same-name files");
   var pending=ledger.Read();
   File.WriteAllText(current,"interrupted");
   pending.Entries.Add(new IconLedgerEntry{WasMoved=true,PendingMove=true,CurrentPath=current,OriginalPath=input,ZoneId=z.Id});
   ledger.Save(pending);
   check(ledger.RestoreArchivedItems(null,out msg)==0&&msg!=null&&File.ReadAllText(current)=="interrupted"&&File.ReadAllText(input)=="new version","interrupted move requires review");
   var overlap=new IconLedgerDocument();
   foreach(string p in new[]{dst,current,current.ToUpperInvariant(),dst+"2"})
    overlap.Entries.Add(new IconLedgerEntry{WasMoved=true,CurrentPath=p});
   check(ArchiveSafety.Conflicts(overlap).Count==3,"duplicate and nested records are flagged without blocking sibling folders");
   File.WriteAllText(ledger.FileName,"bad");
   check(ledger.ArchiveItemsIntoFolder(z,new[]{item},dst,out skipped,out msg)==0&&msg!=null&&File.ReadAllText(ledger.FileName)=="bad"&&File.Exists(input),"read-only fallback prevents corrupt ledger overwrite");
   check(!TaskbarManager.OtherInstance(4,4,17,17)&&!TaskbarManager.OtherInstance(2,4,18,17)&&TaskbarManager.OtherInstance(4,4,18,17)&&TaskbarManager.OtherInstance(4,4,18,-1),"taskbar distinguishes managed, external and other-session instances");
   var mapping=new IconLedgerStore(Path.Combine(path,"lost.json"));
   string missing=Path.Combine(dst,"design.txt");
   var reservedDoc=new IconLedgerDocument();
   reservedDoc.Entries.Add(new IconLedgerEntry{WasMoved=true,CurrentPath=missing,OriginalPath=input,ZoneId=z.Id});
   mapping.Save(reservedDoc);
   File.Move(current,current+".aside");
   int count=mapping.ArchiveItemsIntoFolder(z,new[]{item},dst,out skipped,out msg);
   check(count==1&&!File.Exists(missing)&&mapping.Read().Entries.Count==2,"pending archive paths cannot be reused by later moves");
   var notes=Path.Combine(path,"notes.json");
   using(var book=new NoteBook(notes,m=>{throw new InvalidOperationException(m);})){
    book.New();book.New();var w=book.Windows[0];w.Body.Text="桌面分区  ·  2.2\r\n核对归档目录\r\n整理本周素材";
    w.Body.SelectionStart=w.Body.Text.IndexOf("核对");w.CheckLine();w.CheckLine();
    check(w.Body.Text.Contains("☑ 核对")&&!w.Body.Text.Contains("☐"),"checklist toggles only the active line");
    var pin=w.Controls.OfType<Panel>().SelectMany(c=>c.Controls.OfType<Button>()).First(b=>b.Text==Ui.Text("置顶","Pin"));
    pin.PerformClick();check(w.Page.Pin&&w.TopMost,"pin sets TopMost on just this note");
    int h=w.Height;Snapshot(w,"note-22");w.SetFold(true);
    check(w.Height<h&&w.Page.H==h,"folded note stores expanded height");
    Snapshot(w,"folded-22");
    book.Windows[1].Body.Text="second independent note";
    book.SetVisible(false);check(book.Windows.All(win=>!win.Visible),"notes hide even when pinned");
    book.SetVisible(true);check(book.Flush()&&File.Exists(notes),"notes saved atomically");
   }
   using(var book=new NoteBook(notes,m=>{throw new InvalidOperationException(m);})){
    book.LoadWindows();var w=book.Windows.First();
    check(book.Pages.Count==2&&w.TopMost&&w.Page.Fold&&w.Body.Text.Contains("☑")&&book.Pages[1].Text.StartsWith("second"),"notes, pin, checklist and fold survive restart");
    w.SetFold(false);check(w.Height==w.Page.H&&w.Height>100,"unfold restores the full note");
    w.Page.X=-99999;w.Page.Y=-99999;book.KeepOnScreen();
    check(Screen.AllScreens.Any(s=>s.WorkingArea.Contains(w.Location)),"notes recover from detached monitors");
    book.Delete(w);check(book.Windows.Count==1,"deleting one note preserves the other");
   }
   bool warned=false;File.WriteAllText(notes,"broken");
   using(var book=new NoteBook(notes,m=>warned=true)){
    book.LoadWindows();book.New();
    check(warned&&book.Pages.Count>0&&book.Windows.All(w=>w.Body.ReadOnly)&&File.ReadAllText(notes)=="broken","broken notes use read-only backup without destroying evidence");
   }
   using(var ctrl=new Controller(Layout.Default())){
    ctrl.Inbox=new DesktopInbox(src,Path.Combine(path,"inbox.json"),ledger,m=>{});
    using(var dialog=OrganizationUI.Rules(ctrl)){
     Show(dialog);
     var choices=dialog.Controls.OfType<ComboBox>().ToArray();
     choices.Last().SelectedIndex=1;
     check(dialog.Controls.OfType<Label>().Any(l=>l.Text.Contains(Ui.Text("仅定位","Icon only"))),"catch-all rule preview works before enabling");
     choices.First().SelectedIndex=1;
     check(dialog.Controls.OfType<Label>().Any(l=>l.Text.StartsWith(Ui.Text("第 1 条","Rule 1")))&&!ctrl.Inbox.Running,"rule preview honors ordering without enabling or moving");
     Snapshot(dialog,"rules-22");
    }
   }
  }
 }
}
