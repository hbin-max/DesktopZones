using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace DesktopZones {
 [DataContract] internal sealed class NotePage {
  [DataMember] public int X,Y,W,H;
  [DataMember] public bool Pin,Fold;
  [DataMember] public string Text="";
 }
 internal sealed class NoteBook:IDisposable {
  readonly string file;
  readonly Action<string> report;
  readonly Timer save=new Timer{Interval=350};
  internal readonly List<NotePage> Pages=new List<NotePage>();
  internal readonly List<NoteWindow> Windows=new List<NoteWindow>();
  bool dirty,failed,readonlyCopy;
  internal NoteBook(string path,Action<string> notify){
   file=path;report=notify;
   save.Tick+=delegate{Flush();};
   try{
    if(File.Exists(file))Pages.AddRange(Read(file));
    else if(File.Exists(file+".bak"))throw new InvalidDataException();
   }catch{
    readonlyCopy=true;
    try{Pages.AddRange(Read(file+".bak"));}catch{}
    report(Ui.Text("便签存储异常，已暂停写入。请备份并检查 notes.json 和 .bak。","Notes are read-only. Check notes.json and its backup."));
   }
  }
  static List<NotePage> Read(string path){
   using(var s=File.OpenRead(path)){
    var pages=(List<NotePage>)new DataContractJsonSerializer(typeof(List<NotePage>)).ReadObject(s);
    if(pages==null||pages.Exists(p=>p==null))throw new InvalidDataException();
    return pages;
   }
  }
  internal void LoadWindows(){
   foreach(var p in Pages)Windows.Add(new NoteWindow(this,p,readonlyCopy));
   SetVisible(true);
  }
  internal void SetVisible(bool on){
   foreach(var w in Windows)if(w.Visible!=on){if(on)w.Show();else w.Hide();}
  }
  internal void KeepOnScreen(){foreach(var w in Windows)w.Clamp();}
  internal void Translate(){foreach(var w in Windows)w.Labels();}
  internal void New(){
   if(readonlyCopy){report(Ui.Text("便签只读，请检查数据目录。","Notes are read-only. Check the data folder."));return;}
   var r=Screen.FromPoint(Cursor.Position).WorkingArea;
   int offset=24*(Pages.Count%8);
   var p=new NotePage{X=r.Left+r.Width/2-150+offset,Y=r.Top+r.Height/2-130+offset};
   var win=new NoteWindow(this,p,false);
   Pages.Add(p);Windows.Add(win);
   win.Show();win.Activate();win.Body.Focus();Change();Flush();
  }
  internal void Delete(NoteWindow w){
   if(readonlyCopy)return;
   var p=w.Page;
   int i=Pages.IndexOf(p);
   Pages.RemoveAt(i);Change();
   if(!Flush()){Pages.Insert(i,p);return;}
   Windows.Remove(w);w.Dispose();
  }
  internal void Change(){
   if(readonlyCopy)return;
   dirty=true;save.Stop();save.Start();
  }
  internal bool Flush(){
   save.Stop();
   if(!dirty||readonlyCopy)return true;
   string tmp=file+".tmp";
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    using(var s=File.Open(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
     new DataContractJsonSerializer(typeof(List<NotePage>)).WriteObject(s,Pages);s.Flush(true);
    }
    Read(tmp);
    if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
    dirty=false;failed=false;
    foreach(var w in Windows)w.Status(true);
    return true;
   }catch(Exception ex){
    foreach(var w in Windows)w.Status(false);
    if(!failed)report(Ui.Text("便签写入失败，请先复制重要内容。","Notes not saved. Copy important text first. ")+ex.Message);
    failed=true;return false;
   }
  }
  public void Dispose(){Flush();save.Dispose();foreach(var w in Windows)w.Dispose();Windows.Clear();}
 }

 internal sealed class NoteWindow:Form {
  readonly NoteBook book;
  internal readonly NotePage Page;
  internal readonly TextBox Body;
  readonly Label title=new Label(),state=new Label();
  readonly Button pin=new Button(),fold=new Button(),todo=new Button(),remove=new Button();
  readonly ToolTip tip=new ToolTip();
  readonly bool readOnly;
  readonly int bar;
  float scale=1;
  bool loading=true;
  int S(int v){return (int)Math.Round(v*scale);}
  protected override bool ShowWithoutActivation {get{return true;}}
  internal NoteWindow(NoteBook owner,NotePage page,bool locked){
   book=owner;Page=page;readOnly=locked;
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;DoubleBuffered=true;
   AutoScaleMode=AutoScaleMode.None;BackColor=Color.FromArgb(255,249,219);ForeColor=Color.FromArgb(68,53,26);
   Location=new Point(page.X,page.Y);
   using(var g=CreateGraphics())scale=g.DpiX/96f;
   bar=S(38);
   Font=Ui.CreateFont("Microsoft YaHei UI",S(13),FontStyle.Regular,GraphicsUnit.Pixel);
   var head=new Panel{Dock=DockStyle.Top,Height=bar,BackColor=Color.FromArgb(255,229,148)};
   var foot=new Panel{Dock=DockStyle.Bottom,Height=S(36),Padding=new Padding(S(5),0,S(11),0)};
   title.TextAlign=ContentAlignment.MiddleLeft;title.Dock=DockStyle.Fill;title.Padding=new Padding(S(12),0,0,0);
   title.AutoEllipsis=true;title.UseMnemonic=false;title.Cursor=Cursors.SizeAll;
   title.MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){Native.ReleaseCapture();Native.SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}};
   foreach(var b in new[]{pin,fold,todo,remove}){
    b.Dock=DockStyle.Right;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Width=S(56);
    b.Cursor=Cursors.Hand;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,218,116);
   }
   fold.Width=S(51);head.Controls.AddRange(new Control[]{title,pin,fold});
   state.Dock=DockStyle.Fill;state.TextAlign=ContentAlignment.MiddleCenter;
   todo.Dock=DockStyle.Left;todo.Width=S(86);remove.Width=S(65);
   foot.Controls.AddRange(new Control[]{state,todo,remove});
   var mid=new Panel{Dock=DockStyle.Fill,Padding=new Padding(S(14),S(11),S(9),0)};
   Body=new TextBox{BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=ForeColor,Multiline=true,
    AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,MaxLength=1000000,
    Font=Ui.CreateFont("Microsoft YaHei UI",S(15),FontStyle.Regular,GraphicsUnit.Pixel),ReadOnly=locked,Text=page.Text??""};
   var grip=new Label{Text="◢",ForeColor=Color.FromArgb(171,142,72),TextAlign=ContentAlignment.BottomRight,Cursor=Cursors.SizeNWSE,Dock=DockStyle.Right,Width=S(16)};
   foot.Padding=new Padding(S(5),0,S(4),S(2));
   grip.MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){Native.ReleaseCapture();Native.SendMessage(Handle,0xA1,new IntPtr(17),IntPtr.Zero);}};
   foot.Controls.Add(grip);
   mid.Controls.Add(Body);Controls.AddRange(new Control[]{mid,foot,head});
   SizeChanged+=delegate{RecordBounds();};LocationChanged+=delegate{RecordBounds();};
   pin.Click+=delegate{Page.Pin=!Page.Pin;TopMost=Page.Pin;Labels();book.Change();};
   fold.Click+=delegate{SetFold(!Page.Fold);};
   remove.Enabled=todo.Enabled=!locked;
   remove.Click+=delegate{
    if(MessageBox.Show(this,Ui.Text("确认删除这张便签？","Delete this note?"),Text,MessageBoxButtons.YesNo,
     MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)book.Delete(this);
   };
   todo.Click+=delegate{CheckLine();};
   Body.KeyDown+=delegate(object s,KeyEventArgs e){if(e.Control&&e.KeyCode==Keys.Enter&&!locked){e.SuppressKeyPress=true;CheckLine();}};
   Body.TextChanged+=delegate{Page.Text=Body.Text;Labels();state.Text=Ui.Text("保存中…","Saving…");book.Change();};
   Deactivate+=delegate{book.Flush();};
   FormClosing+=delegate(object s,FormClosingEventArgs e){
    if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;SetFold(true);}book.Flush();
   };
   if(page.W<=0)page.W=S(311);if(page.H<=0)page.H=S(251);
   Native.ApplyRoundedWindow(Handle);TopMost=page.Pin;SetFold(page.Fold);loading=false;Status(true);
  }
  internal void Status(bool ok){state.Text=readOnly?Ui.Text("只读","Read only"):(ok?Ui.Text("已保存","Saved"):Ui.Text("未保存","Unsaved"));}
  internal void Labels(){
   Text=Ui.Text("桌面便签","Sticky note");
   string first=(Page.Text??"").TrimStart();
   int end=first.IndexOfAny(new[]{'\r','\n'});
   title.Text=first.Length==0?Text:first.Substring(0,Math.Min(end<0?first.Length:end,90));
   pin.Text=Page.Pin?Ui.Text("已置顶","Pinned"):Ui.Text("置顶","Pin");
   pin.BackColor=Page.Pin?Color.FromArgb(255,202,78):Color.Transparent;
   fold.Text=Page.Fold?Ui.Text("展开","Open"):Ui.Text("收起","Fold");
   todo.Text=Ui.Text("☑  待办","☑  Task");remove.Text=Ui.Text("删除","Delete");
   tip.SetToolTip(todo,Ui.Text("当前行添加待办或勾选完成  Ctrl+Enter","Toggle a task on this line   Ctrl+Enter"));
   tip.SetToolTip(title,Ui.Text("按住拖动便签","Drag to move"));
  }
  internal void CheckLine(){
   if(readOnly)return;
   int index=Body.SelectionStart;
   int start=index==0?0:Body.Text.LastIndexOf('\n',index-1)+1;
   string line=Body.Text.Substring(start);
   int len=line.StartsWith("☐ ")||line.StartsWith("☑ ")?2:0;
   Body.Select(start,len);Body.SelectedText=line.StartsWith("☐ ")?"☑ ":"☐ ";
   Body.SelectionStart=Math.Min(Body.TextLength,Math.Max(start+2,index+2-len));Body.Focus();
  }
  internal void SetFold(bool on){
   bool prev=loading;loading=true;Page.Fold=on;
   MinimumSize=new Size(S(237),on?bar:S(150));
   Clamp();Labels();loading=prev;
   if(!prev){book.Change();if(!on)Body.Focus();}
  }
  internal void Clamp(){
   Rectangle r=Screen.FromPoint(new Point(Page.X,Page.Y)).WorkingArea;
   int w=Math.Min(r.Width,Math.Max(S(237),Page.W)),h=Page.Fold?bar:Math.Min(r.Height,Math.Max(S(150),Page.H));
   Bounds=new Rectangle(Math.Min(Math.Max(Page.X,r.Left),r.Right-w),Math.Min(Math.Max(Page.Y,r.Top),r.Bottom-h),w,h);
  }
  void RecordBounds(){
   if(loading||WindowState!=FormWindowState.Normal)return;
   Page.X=Left;Page.Y=Top;Page.W=Width;if(!Page.Fold)Page.H=Height;book.Change();
  }
  protected override void WndProc(ref Message m){
   base.WndProc(ref m);
   if(m.Msg==0x84&&Page!=null&&!Page.Fold){
    var p=PointToClient(Cursor.Position);
    if(p.X>=Width-S(15)&&p.Y>=Height-S(15))m.Result=new IntPtr(17);
   }
  }
  protected override void Dispose(bool disposing){if(disposing)tip.Dispose();base.Dispose(disposing);}
 }
}
