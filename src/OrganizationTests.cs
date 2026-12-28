using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace DesktopZones {
 internal static class OrganizationTests {
  internal static void Run(string root,Action<bool,string> check){
   using(var winCtrl=new Controller(Layout.Default()))
   using(var dialog=new Editor(winCtrl)){
    winCtrl.Editor=dialog;
    dialog.Show();
    Application.DoEvents();
    var original=dialog.Bounds;
    var monitor=Screen.FromControl(dialog);
    check((Native.GetWindowLong(dialog.Handle,-16)&0x00CF0000)==0x00CF0000,"native overlapped frame styles active");
    dialog.ToggleMaximize();Application.DoEvents();
    check(dialog.WindowState==FormWindowState.Maximized&&dialog.RectangleToScreen(dialog.ClientRectangle)==monitor.WorkingArea,"maximized client fits work area excluding taskbar");
    Native.SendMessage(dialog.Handle,0x112,new IntPtr(0xF020),IntPtr.Zero);Application.DoEvents();
    check(dialog.WindowState==FormWindowState.Minimized,"system minimize");
    Native.SendMessage(dialog.Handle,0x112,new IntPtr(0xF120),IntPtr.Zero);Application.DoEvents();
    check(dialog.WindowState==FormWindowState.Maximized,"restore preserves maximized state");
    dialog.ToggleMaximize();Application.DoEvents();
    check(dialog.Bounds==original,"restore preserves normal bounds");
    dialog.ToggleFullScreen();Application.DoEvents();
    check(dialog.Bounds==monitor.Bounds,"F11 fills selected monitor");
    dialog.ToggleFullScreen();Application.DoEvents();
    check(dialog.Bounds==original,"F11 restores initial bounds");
    var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
    var stacks=(SmoothScrollPanel[])typeof(Editor).GetField("scrollers",flags).GetValue(dialog);
    var fields=(Control)typeof(Editor).GetField("p0SingleCard",flags).GetValue(dialog);
    check(fields.Visible&&fields.Height>IosTheme.S(100),"properties card has full height on first show");
    for(int i=0;i<stacks.Length;i++){
     dialog.SelectPage(i);
     var sc=stacks[i];
     sc.ScrollY=68;
     int height=sc.Content.Height,scroll=sc.ScrollY;
     winCtrl.CloseEditor();
     winCtrl.OpenEditor();
     check(sc.Visible&&height>IosTheme.S(100)&&sc.Content.Height==height&&sc.ScrollY==scroll,
      "tray reopen preserves content height and scroll on page "+i);
    }
    dialog.SelectPage(0);
    check(fields.Height>IosTheme.S(100)&&fields.Bottom<=stacks[0].Content.Height,"hidden refresh preserves properties when returning to layout");
    dialog.SelectPage(2);
    var profiles=stacks[2];
    profiles.ScrollY=0;
    profiles.HandleWheel(-480);
    int leaving=profiles.ScrollY;
    dialog.SelectPage(1);
    var delay=System.Diagnostics.Stopwatch.StartNew();
    while(delay.ElapsedMilliseconds<120){Application.DoEvents();System.Threading.Thread.Sleep(5);}
    check(profiles.ScrollY==leaving,"switching pages cancels hidden scroll momentum");
    bool aligned=true;
    for(int i=0;i<6;i++){
     dialog.SelectPage(2);
     profiles.ScrollY=i%2==0?profiles.MaxScroll:0;
     aligned&=profiles.Visible&&!stacks[1].Visible&&profiles.Content.Top==-profiles.ScrollY;
     dialog.SelectPage(1);
     aligned&=!profiles.Visible&&stacks[1].Visible;
    }
    check(aligned,"repeated appearance and profiles switches retain one page and matching content offset");
    // Short work areas exercise the two pages that normally fit on one screen.
    var initialMin=dialog.MinimumSize;
    dialog.MinimumSize=new Size(initialMin.Width,1);
    dialog.Height=Math.Min(original.Height,IosTheme.S(430));
    for(int i=0;i<stacks.Length;i++){
     dialog.SelectPage(i);
     var sc=stacks[i];
     sc.ScrollY=0;sc.HandleWheel(-35);
     bool follows=sc.ScrollY>0&&sc.Content.Top==-sc.ScrollY;
     sc.ScrollY=int.MaxValue;
     follows&=sc.ScrollY==sc.MaxScroll&&sc.Content.Top==-sc.ScrollY;
     sc.HandleWheel(480);
     int w=sc.Width,h=sc.Height;
     var small=dialog.Bounds;
     Native.SendMessage(dialog.Handle,0x231,IntPtr.Zero,IntPtr.Zero);
     dialog.Width+=24;dialog.Height+=20;
     bool deferred=sc.Width==w&&sc.Height==h;
     Native.SendMessage(dialog.Handle,0x232,IntPtr.Zero,IntPtr.Zero);
     check(follows&&deferred&&sc.Width==w+24&&sc.Height==h+20&&sc.Content.Top==-sc.ScrollY,
      "scroll alignment and resize commit on page "+i);
     dialog.Bounds=small;
    }
    dialog.MinimumSize=initialMin;dialog.Bounds=original;
    dialog.SelectPage(0);
    int beforeRestore=stacks[0].Content.Height;
    Native.SendMessage(dialog.Handle,0x112,new IntPtr(0xF020),IntPtr.Zero);
    Native.SendMessage(dialog.Handle,0x112,new IntPtr(0xF120),IntPtr.Zero);
    check((Native.GetWindowLong(dialog.Handle,-20)&Editor.CompositedStyle)!=0&&stacks[0].Content.Height==beforeRestore,
     "native restore keeps child composition and layout content");
    dialog.SelectPage(3);var handle=dialog.Handle;
    winCtrl.CloseEditor();winCtrl.OpenEditor();
    check(dialog.Visible&&dialog.Handle==handle&&dialog.ActivePageIndex==3,"rapid reopen keeps live handle and page");
    winCtrl.CloseEditor();
    winCtrl.Editor=null;
   }
   using(var panel=new SmoothScrollPanel()){
    panel.Size=new Size(300,200);panel.Content.Height=1500;
    panel.HandleWheel(-240);
    var sw=System.Diagnostics.Stopwatch.StartNew();
    while(sw.ElapsedMilliseconds<350){Application.DoEvents();System.Threading.Thread.Sleep(8);}
    check(panel.ScrollY==2*IosTheme.S(58),"wheel honors multi-notch distance and settles");
    panel.HandleWheel(-120);panel.ScrollY=12;Application.DoEvents();
    check(panel.ScrollY==12,"direct scrollbar input replaces momentum");
   }
   var layout=Layout.Default();
   check(layout.BackupSchedule=="daily"&&!layout.DoubleClickDesktopHide,"v2.1 default schedule and opt-in desktop clicks");
   foreach(var mode in new[]{"icons","both","zones","pure"}){
    layout.DoubleClickDesktopHideMode=mode;
    var loaded=Store.Deserialize(Store.Serialize(layout));
    check(loaded.DoubleClickDesktopHideMode==mode,"click action round trip: "+mode);
    using(var c=new Controller(loaded)){
     c.ExecuteBlankDesktopHideToggle();
     check(c.Hidden==(mode!="icons")&&c.PureWallpaperActive==(mode=="pure"),"correct zone state: "+mode);
     c.ExecuteBlankDesktopHideToggle();
     check(!c.Hidden&&!c.PureWallpaperActive,"second click restores: "+mode);
    }
   }
   var history=new LayoutHistory(Path.Combine(root,"history"));
   var time=DateTime.UtcNow.Date.AddHours(10);
   history.Periodic(layout,time);
   history.Periodic(layout,time.AddMinutes(5));
   new LayoutHistory(Path.Combine(root,"history")).Periodic(layout,time.AddMinutes(10));
   check(history.Entries().Length==1,"daily snapshot deduplicated on restart");
   history.Periodic(layout,time.AddDays(1));
   layout.BackupSchedule="weekly";
   history.Periodic(layout,time.AddDays(2));
   history.Periodic(layout,time.AddDays(8));
   check(history.Entries().Length==3,"weekly schedule waits seven days");
   history.Periodic(layout,time.AddDays(9));
   check(history.Entries().Length==4,"weekly snapshot due");
   var storage=new Store(Path.Combine(root,"v21.json"));
   storage.Save(layout);
   string before=layout.Zones[0].Name;
   layout.Zones[0].Name="更改后";
   history.BeforeChange(storage.FileName,layout,time);
   history.BeforeChange(storage.FileName,layout,time.AddSeconds(45));
   var old=history.Entries().Single(p=>LayoutHistory.Kind(p)=="edit");
   check(Store.ReadFile(old).Zones[0].Name==before,"pre-edit history stores previous zones and coalesces rapid edits");
   layout.BackupSchedule="off";
   history.BeforeChange(storage.FileName,layout,time.AddHours(10));
   history.Periodic(layout,time.AddDays(18));
   check(history.Entries().Length==5,"disabled schedule suppresses periodic and edit snapshots");
   for(int i=0;i<21;i++)history.Record(layout,"manual");
   check(history.Entries().Length==25,"retention trims only oldest manual entries");
   using(var ctrl=new Controller(layout,storage)){
    ctrl.History=history;
    OrganizationUI.Apply(ctrl,Store.ReadFile(old));
    check(ctrl.Layout.Zones[0].Name==before&&history.Entries().Any(p=>LayoutHistory.Kind(p)=="restore"),"history restore creates safety copy");
    check(ctrl.Undo()&&ctrl.Layout.Zones[0].Name=="更改后","history restore supports undo");
   }
   var step=new Size(100,100);
   var rect=new Rectangle(-600,0,600,500);
   var icons=new[]{new Rectangle(-590,10,80,80),new Rectangle(-490,10,80,80),new Rectangle(-90,310,80,80),new Rectangle(10,10,80,80)};
   var groups=DesktopSketch.Groups(icons,rect,step);
   check(groups.Count==2&&groups[0].Width==200&&groups.All(r=>rect.Contains(r)),"migration respects monitor edges and negative origins");
   check(DesktopSketch.Groups(new Rectangle[0],rect,step).Count==0,"empty desktop never generates replacement frames");
   check(DesktopInbox.Slot(rect,Point.Empty,step,icons)==new Point(-400,0),"grid selects first free slot on secondary display");
   check(!DesktopInbox.Slot(groups[0],Point.Empty,step,icons).HasValue,"full group stays untouched");
   var desk=Directory.CreateDirectory(Path.Combine(root,"watched")).FullName;
   var folder=Directory.CreateDirectory(Path.Combine(root,"inbox-target")).FullName;
   var config=Path.Combine(root,"rules.json");
   var ledger=new IconLedgerStore(Path.Combine(root,"inbox-ledger.json"));
   var z=layout.Zones[1];z.ZoneMode=ZoneModes.Portal;z.FolderPath=folder;
   var settings=new InboxSettings{Enabled=true,Exclude="微信;私人*;*.psd"};
   var pdf=new InboxRule{Types="pdf, docx",ZoneId=z.Id,Folder=folder};
   var other=new InboxRule{Row=5,Types="*",ZoneId=layout.Zones[0].Id};
   settings.Rules.Add(pdf);settings.Rules.Add(other);
   check(settings.Match("资料.PDF",false)==pdf&&settings.Match("book.docx",false)==pdf&&settings.Match("file.zip",false)==other,"extension priority and wildcard");
   check(settings.Match("微信.lnk",false)==null&&settings.Match("私人资料.pdf",false)==null&&settings.Match("test.PSD",false)==null&&settings.Match("test.crdownload",false)==null,"app, prefix, type and temporary exclusions");
   check(settings.Match("Folder.pdf",true)==other,"directories not treated as files");
   check(!DesktopInbox.SafeFolder(desk,desk)&&DesktopInbox.SafeFolder(desk,folder),"reject desktop self-move");
   z.FolderPath=desk;check(pdf.Target(layout)==null,"rebound capsule cannot redirect a move");z.FolderPath=folder;
   var inbox=new DesktopInbox(desk,config,ledger,delegate{});
   string prior=Path.Combine(desk,"prior.pdf");File.WriteAllText(prior,"existing");
   check(!inbox.Running&&inbox.Settings.Match(prior,false)==null,"new installs do not process files");
   try{
    inbox.Configure(settings);
    check(inbox.Running&&inbox.Count==0,"watch does not harvest existing files");
    File.WriteAllText(prior+".tmp","existing");File.Delete(prior);File.Move(prior+".tmp",prior);
    System.Threading.Thread.Sleep(150);
    check(inbox.Count==0,"saving over a pre-existing document is never a new item");
    var reloaded=new DesktopInbox(desk,config,ledger,delegate{});
    check(reloaded.Settings.Match("A.pdf",false).Target(layout)==z&&!Store.Serialize(layout).Contains("私人*"),"consent and rules persist outside layout exports");
    var source=Path.Combine(desk,"new.pdf");
    File.WriteAllText(source+".crdownload","new contents");File.Move(source+".crdownload",source);
    File.WriteAllText(Path.Combine(folder,"new.pdf"),"existing target");
    System.Threading.SpinWait.SpinUntil(()=>inbox.Count>0,2000);
    System.Threading.Thread.Sleep(150);
    check(inbox.Count==1,"real watcher detects completed download rename");
    Func<System.Collections.Generic.List<ShellItemInfo>> capture=()=>new System.Collections.Generic.List<ShellItemInfo>{
     new ShellItemInfo{FilePath=source,DisplayName="new",CanMoveToPortal=true,DesktopX=100,DesktopY=80}
    };
    inbox.ProcessQueue(layout,DateTime.UtcNow.AddSeconds(4),capture,()=>new DesktopMetrics());
    using(File.Open(source,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
     inbox.ProcessQueue(layout,DateTime.UtcNow.AddSeconds(8),capture,()=>new DesktopMetrics());
     check(inbox.Count==1,"busy file deferred");
    }
    inbox.ProcessQueue(layout,DateTime.UtcNow.AddSeconds(12),capture,()=>new DesktopMetrics());
    check(!File.Exists(source)&&File.Exists(prior)&&File.ReadAllText(Path.Combine(folder,"new.pdf"))=="existing target"&&Directory.GetFiles(folder).Length==2,"real file archived without overwrite or processing old desktop files");
    check(LayoutHistory.OrphansArchive(layout,Layout.Default(),ledger),"history blocks removal of linked archive");
    inbox.Stop();
    string error;
    check(ledger.RestoreArchivedItems(z.Id,out error)==1&&error==null&&File.ReadAllText(source)=="new contents","archived file returns from ledger intact");
    using(var preview=new Controller(layout)){
     preview.Inbox=inbox;preview.History=history;
     using(var rules=OrganizationUI.Rules(preview))
     using(var browser=OrganizationUI.Browser(preview,null))
     using(var migration=OrganizationUI.Browser(preview,layout)){
      check(rules.Controls.OfType<ComboBox>().Count()==6&&browser.Controls.OfType<ComboBox>().Any(c=>c.Items.Count>=25)&&migration.Controls.OfType<ComboBox>().Any(c=>!c.Enabled),"rules, history and rebuild dialogs bind to live models");
     }
    }
   }finally{inbox.Stop();}
  }
 }
}
