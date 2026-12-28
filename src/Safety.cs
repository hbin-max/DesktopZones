using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;

namespace DesktopZones {
 internal static class ArchiveSafety {
  static string T(string cn,string en){return Ui.Text(cn,en);}
  static string Canon(string p){return Path.GetFullPath(p).TrimEnd('\\','/')+"\\";}
  static bool Under(string child,string root){return Canon(child).StartsWith(Canon(root),StringComparison.OrdinalIgnoreCase);}
  internal static bool Overlaps(string x,string y){
   if(String.IsNullOrWhiteSpace(x)||String.IsNullOrWhiteSpace(y))return false;
   return Under(x,y)||Under(y,x);
  }
  static bool Local(string p){
   return !String.IsNullOrWhiteSpace(p)&&p.Length>3&&Char.IsLetter(p[0])&&p[1]==':'&&(p[2]=='\\'||p[2]=='/')&&p.IndexOf(':',2)<0;
  }
  internal static bool ProtectedPath(string path){
   if(!Local(path))return true;
   string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   return Under(path,StartupGuard.Root)||Under(path,StartupGuard.Data("."))||
    Under(path,Path.Combine(local,"Programs","DesktopZones"))||Under(path,Path.Combine(local,"DesktopZones","portable"));
  }
  internal static bool AllowDestination(string path,out string reason){
   reason=T("请选择程序和数据目录以外的本地文件夹。","Choose a local folder outside the application and its data.");
   try{
    if(ProtectedPath(path)||!DesktopShellCatalog.IsSafePortalFolder(path,out reason))return false;
    for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent){
     if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0){
      reason=T("该路径包含重定向目录。请另选普通本地目录，原有内容仍可查看。","Folder redirects elsewhere. Choose a regular local folder. Existing files remain viewable.");
      return false;
     }
    }
    reason=null;return true;
   }catch(Exception ex){reason=ex.Message;return false;}
  }
  // Check each ancestor once per entry instead of comparing every pair in large archives.
  internal static HashSet<IconLedgerEntry> Conflicts(IconLedgerDocument doc){
   var paths=new Dictionary<string,IconLedgerEntry>(StringComparer.OrdinalIgnoreCase);
   var conflicts=new HashSet<IconLedgerEntry>();
   foreach(var e in Tracked(doc)){
    try{
     if(!Local(e.CurrentPath)){conflicts.Add(e);continue;}
     string key=Canon(e.CurrentPath);
     IconLedgerEntry duplicate;
     if(paths.TryGetValue(key,out duplicate)){conflicts.Add(duplicate);conflicts.Add(e);}
     else paths[key]=e;
    }catch{conflicts.Add(e);}
   }
   foreach(var pair in paths){
    int end=pair.Key.Length-1;
    while((end=pair.Key.LastIndexOf('\\',end-1))>2){
     IconLedgerEntry parent;
     if(paths.TryGetValue(pair.Key.Substring(0,end+1),out parent)){conflicts.Add(parent);conflicts.Add(pair.Value);}
    }
   }
   return conflicts;
  }
  internal static string RestoreProblem(IconLedgerEntry e,IconLedgerDocument doc,HashSet<IconLedgerEntry> conflicts=null){
   try{
    if(!Local(e.CurrentPath)||!Local(e.OriginalPath)||Overlaps(e.OriginalPath,e.CurrentPath))
     return T("路径需核对","Check paths");
    if(!File.Exists(e.CurrentPath)&&!Directory.Exists(e.CurrentPath))return T("未找到或暂时不可用","Missing or unavailable");
    if(e.PendingMove)return T("移动中断，请核对","Interrupted move");
    if((conflicts??Conflicts(doc)).Contains(e))
     return T("记录重叠，请核对","Overlapping records");
    string reason;
    if(!AllowDestination(Path.GetDirectoryName(e.OriginalPath),out reason))return reason;
    if(!Directory.Exists(Path.GetDirectoryName(e.OriginalPath)))return T("原目录不可用","Original folder unavailable");
    return null;
   }catch(Exception ex){return ex.Message;}
  }
  internal static List<IconLedgerEntry> Tracked(IconLedgerDocument d){
   return d.Entries.Where(e=>e!=null&&e.WasMoved).ToList();
  }
  internal static bool ReviewUninstall(){
   var store=new IconLedgerStore(StartupGuard.Data("icon-ledger.json"));
   var files=Tracked(store.Read());
   var dirs=files.Select(e=>{try{return Path.GetDirectoryName(e.CurrentPath??"");}catch{return null;}}).Where(p=>!String.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var title=T("卸载前检查","Before uninstalling");
   string warning=store.Warning;
   if(files.Count>0||warning!=null){
    string msg=(warning==null?"":warning+"\n")+Ui.Format("发现 {0} 项移动记录，涉及 {1} 个目录。","Found {0} archived items in {1} folders.",files.Count,dirs.Length)
     +"\n"+String.Join("\n",dirs.Take(4))+(dirs.Length>4?"\n…":"")+
     T("\n\n是否打开文件安全中心核对或还原？\n选择「否」将保留文件原位，继续确认卸载。","\n\nReview or return items in File safety?\nNo keeps files in place and continues to confirmation.");
    var ans=MessageBox.Show(msg,title,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning);
    if(ans==DialogResult.Cancel)return false;
    if(ans==DialogResult.Yes)Show(null,store,null);
   }
   int left=Tracked(store.Read()).Count;
   var notes=File.Exists(StartupGuard.Data("notes.json"))||File.Exists(StartupGuard.Data("notes.json.bak"));
   return MessageBox.Show(Ui.Format("尚有 {0} 条归档记录。","Remaining archive records: {0}.",left)+(store.Warning==null?"":"\n"+store.Warning)+
    (notes?T("\n本地还有便签，请先备份重要内容。","\nLocal notes detected. Back up important notes."):"")+
    T("\n\n卸载只移除应用，文件不会自动移回。请先备份归档与绑定目录，勿用清理工具删除个人文件和以下数据目录。\n",
      "\n\nOnly the app is removed. Files stay where they are. Back up linked folders. Exclude personal files and this data directory from cleanup.\n")+
      Path.GetDirectoryName(store.FileName)+T("\n\n确认继续卸载？","\n\nContinue uninstalling?"),title,
      MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
  }
  internal static void Show(IWin32Window owner,IconLedgerStore store,Controller app){
   using(var f=Create(store,app))f.ShowDialog(owner);
  }
  internal static Form Create(IconLedgerStore store,Controller app){
   var work=Screen.FromPoint(Cursor.Position).WorkingArea;
   var f=new Form{Text=T("文件安全中心","File safety"),BackColor=Color.White,Font=SystemFonts.MessageBoxFont,
    StartPosition=FormStartPosition.CenterScreen,AutoScaleMode=AutoScaleMode.None,MinimizeBox=false};
   float scale;
   using(var g=f.CreateGraphics())scale=g.DpiX/96f;
   Func<int,int> S=v=>(int)Math.Round(v*scale);
   f.MinimumSize=new Size(Math.Min(work.Width,S(610)),Math.Min(work.Height,S(410)));
   f.Size=new Size(Math.Min(work.Width,S(890)),Math.Min(work.Height,S(565)));
   var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(S(16))};
   panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   foreach(int h in new[]{34,53,36,0,66,46})panel.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,S(h)));
   f.Controls.Add(panel);
   var summary=new Label{Dock=DockStyle.Fill,Font=new Font(f.Font.FontFamily,13,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft};
   f.Disposed+=delegate{summary.Font.Dispose();};
   panel.Controls.Add(summary,0,0);
   var hint=new Label{Dock=DockStyle.Fill,ForeColor=Color.FromArgb(75,89,109),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
   panel.Controls.Add(hint,0,1);
   var search=new TextBox{Dock=DockStyle.Fill,AccessibleName=T("搜索名称或路径","Filter by name or path")};
   panel.Controls.Add(search,0,2);
   var list=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle};
   list.Columns.Add(T("文件或文件夹","Item"),S(160));list.Columns.Add(T("状态","Status"),S(145));
   list.Columns.Add(T("现在的位置","Current path"),S(265));list.Columns.Add(T("原始位置","Original path"),S(265));
   panel.Controls.Add(list,0,3);
   var detail=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(245,247,250),Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
   panel.Controls.Add(detail,0,4);
   var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,AutoScroll=true};
   panel.Controls.Add(bar,0,5);
   Func<string,Button> button=title=>{
    var b=new Button{Text=title,AutoSize=true,MinimumSize=new Size(S(76),S(32)),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(243,245,249)};
    b.FlatAppearance.BorderSize=0;bar.Controls.Add(b);return b;
   };
   var done=button(T("关闭","Close"));var all=button(T("全部放回","Return all"));var one=button(T("放回所选","Return selected"));
   var open=button(T("打开目录","Show folder"));var refresh=button(T("刷新","Refresh"));
   done.BackColor=Color.FromArgb(45,100,232);done.ForeColor=Color.White;done.Click+=delegate{f.Close();};f.CancelButton=done;
   Func<IconLedgerEntry> selected=()=>list.SelectedItems.Count==1?(IconLedgerEntry)list.SelectedItems[0].Tag:null;
   List<IconLedgerEntry> items=null;
   Action update=delegate{
    var e=selected();
    detail.Text=e==null?T("选择一项查看完整路径。仅列出由程序实际移动的项目。","Select an item for full paths. Only moves tracked by DesktopZones are listed."):
     T("现在  ","Current  ")+e.CurrentPath+"\r\n"+T("原来  ","Original  ")+e.OriginalPath;
    one.Enabled=e!=null&&store.Warning==null&&list.SelectedItems[0].ForeColor!=Color.Firebrick;
    open.Enabled=e!=null&&Local(e.CurrentPath);
    all.Enabled=store.Warning==null&&items!=null&&items.Count>0&&search.Text.Trim().Length==0;
   };
   var rows=new List<ListViewItem>();
   Action filter=delegate{
    string query=search.Text.Trim();
    list.BeginUpdate();list.Items.Clear();
    foreach(var row in rows){
     var e=(IconLedgerEntry)row.Tag;
     if((e.CurrentPath+"\n"+e.OriginalPath+"\n"+row.Text).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0)list.Items.Add(row);
    }
    list.EndUpdate();update();
   };
   string viewStamp=null;IconLedgerDocument viewDoc=null;HashSet<IconLedgerEntry> conflicts=null;
   Action reload=delegate{
    var doc=store.Read();viewDoc=doc;conflicts=Conflicts(doc);viewStamp=doc.SavedUtc;items=Tracked(doc);rows.Clear();int problems=0;
    foreach(var e in items){
     string issue=RestoreProblem(e,doc,conflicts);
     string status=issue??((File.Exists(e.OriginalPath)||Directory.Exists(e.OriginalPath))?T("同名将另存","Will rename"):T("可放回","Ready"));
     var row=new ListViewItem(new[]{e.DisplayName??"",status,e.CurrentPath??"",e.OriginalPath??""}){Tag=e};
     if(issue!=null){row.ForeColor=Color.Firebrick;problems++;}
     rows.Add(row);
    }
    summary.Text=Ui.Format("已归档 {0} 项    ·    待核对 {1} 项","{0} archived    ·    {1} to review",items.Count,problems);
    hint.Text=store.Warning??T("这些是实际移动的文件。布局快照不含文件，请单独备份。卸载时请保留归档目录。\n输入名称或路径筛选，无需移动文件即可查看。",
    "These files were moved. Back them up separately from layout snapshots. Keep archive folders during uninstall.\nFilter by name or path below.");
    filter();
   };
   Action<bool> restore=single=>{
    var sel=single?selected():null;if(single&&sel==null)return;
    var doc=store.Read();if(store.Warning!=null||doc.SavedUtc!=viewStamp){reload();MessageBox.Show(f,T("记录已变化，请重新核对。","Records changed. Check the refreshed list."));return;}
    var todo=single?new List<IconLedgerEntry>{sel}:items;
    int ok=todo.Count(e=>RestoreProblem(e,viewDoc,conflicts)==null);
    if(ok==0){MessageBox.Show(f,T("没有可自动放回的文件，请检查红色记录。","Review the flagged records first."));return;}
    string msg=Ui.Format("将 {0} 项移回原目录，跳过 {1} 项。重名时使用新名称，不覆盖现有文件。继续？","Move {0} items back and skip {1}? Name conflicts will be renamed.",ok,todo.Count-ok);
    if(MessageBox.Show(f,msg,f.Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    // The confirmation dialog pumps the UI loop and the inbox may have archived more files.
    if(store.Read().SavedUtc!=viewStamp||store.Warning!=null){
     reload();MessageBox.Show(f,T("归档记录刚刚发生变化，请重新确认。","Archive list changed. Review the new list first."));return;
    }
    bool running=app!=null&&app.Inbox!=null&&app.Inbox.Running;
    if(running)app.Inbox.Stop();
    try{
     string err;List<IconRestoreTarget> pending;
     int moved=store.RestoreArchivedItems(single?sel.ZoneId:null,f.Handle,out pending,out err,single?sel.CurrentPath:null);
     if(app!=null&&pending.Count>0)app.ScheduleIconRestore(pending);
     MessageBox.Show(f,Ui.Format("已放回 {0} 项。","Returned {0} items.",moved)+(err==null?"":"\n"+err),f.Text);
    }catch(Exception ex){MessageBox.Show(f,ex.Message,f.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    finally{if(running)app.Inbox.Start();reload();}
   };
   all.Click+=delegate{restore(false);};one.Click+=delegate{restore(true);};
   open.Click+=delegate{try{var e=selected();if(e!=null){string dir=Path.GetDirectoryName(e.CurrentPath);if(!Directory.Exists(dir))throw new DirectoryNotFoundException(dir);Process.Start("explorer.exe","\""+dir+"\"");}}catch(Exception ex){MessageBox.Show(f,ex.Message);}};
   list.SelectedIndexChanged+=delegate{update();};refresh.Click+=delegate{reload();};
   search.TextChanged+=delegate{filter();};reload();return f;
  }
 }
}
