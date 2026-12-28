using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class OrganizationUI {
  static int S(int value){return IosTheme.S(value);}
  static Form Window(string title,int height){
   var form=new Form{Text=title,BackColor=Color.White,ForeColor=IosTheme.TextPrimary,Font=IosTheme.F(13),
    StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,
    FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.None,AutoScroll=true};
   var work=Screen.FromPoint(Cursor.Position).WorkingArea;
   form.ClientSize=new Size(Math.Min(S(660),work.Width-32),Math.Min(S(height),work.Height-80));
   form.AutoScrollMinSize=new Size(S(640),S(height-6));
   form.KeyPreview=true;
   form.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)form.Close();};
   return form;
  }
  static T Put<T>(Form host,T c,int x,int y,int w,int h) where T:Control {
   c.SetBounds(S(x),S(y),S(w),S(h));host.Controls.Add(c);return c;
  }
  static Label Caption(Form host,string text,int y,bool title=false){
   return Put(host,new Label{Text=text,Font=title?IosTheme.F(19,FontStyle.Bold):host.Font,
    ForeColor=title?IosTheme.TextPrimary:IosTheme.TextSecondary,TextAlign=ContentAlignment.MiddleLeft},24,y,606,title?34:42);
  }
  static IosButton Button(Form host,string text,int x,int y,int width,Action run,bool primary=false){
   var b=Put(host,new IosButton{Text=text,Kind=primary?IosButtonKind.Primary:IosButtonKind.Secondary},x,y,width,34);
   b.Click+=delegate{try{run();}catch(Exception ex){MessageBox.Show(host,ex.Message,host.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
   return b;
  }
  internal static Form Rules(Controller app){
   var f=Window(Ui.Text("桌面交互","Desktop interaction"),611);
   var model=app.Inbox.Settings;
   Caption(f,Ui.Text("智能收纳箱","Smart inbox"),12,true);
   var enabled=Put(f,new IosSwitch(),568,15,48,26);enabled.SetQuiet(model.Enabled);
   Caption(f,Ui.Text("仅处理开启后新出现的项目，按从上到下第一条匹配的规则执行。\n常规框只调整图标位置。胶囊会移动文件到绑定目录，不移动文件夹。",
    "New items only. First matching rule wins. Frames reposition icons only.\nCapsules move files into their folders. Directories stay on the desktop."),51);
   Caption(f,Ui.Text("文件类型（逗号分隔，* 代表其余）                      目标分区","Extensions (comma separated, * for others)         Destination"),98);
   string[] examples={"pdf,doc,docx,xlsx,pptx,txt","png,jpg,jpeg,webp,gif","zip,rar,7z","lnk,url","folder","*"};
   var inputs=new List<TextBox>();var targets=new List<ComboBox>();
   var zones=app.Layout.Zones.Where(z=>!z.Hidden&&(z.ZoneMode==ZoneModes.Frame||z.ZoneMode==ZoneModes.Portal)).ToList();
   for(int i=0;i<examples.Length;i++){
    var r=model.Rules.FirstOrDefault(a=>a!=null&&a.Row==i);
    var input=Put(f,new TextBox{Text=r==null?examples[i]:r.Types,MaxLength=256,BorderStyle=BorderStyle.FixedSingle},24,140+i*38,289,29);
    var combo=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=S(316)},325,139+i*38,302,29);
    combo.Items.Add(Ui.Text("不设置","No rule"));
    foreach(var z in zones)combo.Items.Add((z.ZoneMode==ZoneModes.Portal?Ui.Text("移动文件  /  ","Move files  /  "):Ui.Text("图标定位  /  ","Position  /  "))+z.Name);
    combo.SelectedIndex=r==null?0:zones.IndexOf(r.Target(app.Layout))+1;
    inputs.Add(input);targets.Add(combo);
   }
   Caption(f,Ui.Text("排除名称（分号分隔）  例如 微信;私人*;*.psd","Exclude by name, e.g.  WeChat;Private*;*.psd"),361);
   var exclude=Put(f,new TextBox{Text=model.Exclude,BorderStyle=BorderStyle.FixedSingle,MaxLength=1024},24,402,603,30);
   Caption(f,Ui.Text("试算文件名（不移动文件）    最后一行的 * 可作为默认分区","Try a filename without moving it. Use * in the last row as a catch-all."),436);
   var sample=Put(f,new TextBox{Text="example.pdf",MaxLength=255,BorderStyle=BorderStyle.FixedSingle},24,485,206,30);
   var result=Put(f,new Label{AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,ForeColor=IosTheme.TextSecondary,UseMnemonic=false},240,478,386,38);
   Func<bool,InboxSettings> collect=commit=>{
    var next=new InboxSettings{Enabled=commit?enabled.Checked:true,Exclude=exclude.Text};
    for(int i=0;i<inputs.Count;i++){
     int index=targets[i].SelectedIndex-1;
     if(index<0||String.IsNullOrWhiteSpace(inputs[i].Text))continue;
     var z=zones[index];
     var r=new InboxRule{Row=i,Types=inputs[i].Text.Trim(),ZoneId=z.Id,Folder=z.ZoneMode==ZoneModes.Portal?z.FolderPath:""};
     if(commit&&next.Enabled&&(r.Target(app.Layout)==null||r.Folder!=""&&!DesktopInbox.SafeFolder(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),r.Folder)))
      throw new InvalidOperationException(Ui.Text("请选用同盘、已存在的本地胶囊目录，不能绑定桌面本身。","Choose a local, existing capsule folder on the same drive, distinct from the desktop."));
     next.Rules.Add(r);
    }
    return next;
   };
   Action predict=delegate{
    try{
     var test=collect(false);
     string name=sample.Text.Trim();
     var rule=name.Length==0?null:test.Match(name,false);
     var zone=rule==null?null:rule.Target(app.Layout);
     result.Text=zone==null?Ui.Text("保留原位 · 已排除或无匹配","Unchanged · excluded or no match"):
       Ui.Format("第 {0} 条  →  {1}","Rule {0}  →  {1}",rule.Row+1,zone.Name)+(zone.ZoneMode==ZoneModes.Frame?Ui.Text(" · 仅定位"," · Icon only"):Ui.Text(" · 移动文件"," · Move file"));
    }catch(ArgumentException){result.Text=Ui.Text("请输入文件名","Enter a file name");}
   };
   foreach(var input in inputs)input.TextChanged+=delegate{predict();};
   foreach(var target in targets)target.SelectedIndexChanged+=delegate{predict();};
   exclude.TextChanged+=delegate{predict();};sample.TextChanged+=delegate{predict();};predict();
   Button(f,Ui.Text("取消","Cancel"),388,545,102,f.Close);
   Button(f,Ui.Text("保存规则","Save rules"),501,545,126,delegate{
    var next=collect(true);
    if(next.Enabled&&next.Rules.Take(Math.Max(0,next.Rules.Count-1)).Any(r=>r.Matches("")))
     throw new InvalidOperationException(Ui.Text("默认分区 * 会覆盖后面的规则，请将它移到最后。","Move the catch-all * to the last active rule."));
    if(next.Enabled&&next.Rules.Count==0)throw new InvalidOperationException(Ui.Text("请至少选择一个目标分区。","Select at least one destination."));
    string moves=String.Join("\n",next.Rules.Where(r=>r.Folder!="").Select(r=>r.Types+"  →  "+r.Folder));
    if(next.Enabled&&moves.Length>0&&MessageBox.Show(f,Ui.Text("以下规则会改变新文件的实际路径。确认开启？\n\n","These rules move new files to different paths. Enable?\n\n")+moves,f.Text,
      MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    app.Inbox.Configure(next);f.Close();
   },true);
   return f;
  }

  internal static void Apply(Controller app,Layout proposed){
   if(LayoutHistory.OrphansArchive(app.Layout,proposed,app.Ledger))
    throw new InvalidOperationException(Ui.Text("此布局会断开已有归档文件的胶囊。请先放回这些文件。","Restore archived files before disconnecting a capsule."));
   app.ImportConfiguration(proposed);
  }
  internal static void ShowHistory(Form owner,Controller app,bool migration){
   if(app.History==null)return;
   try{
    var proposed=migration?DesktopSketch.Suggest(app.Layout):null;
    if(migration&&proposed==null)throw new InvalidOperationException(Ui.Text("未读到可用图标。请先显示 Windows 桌面图标。","Show Windows desktop icons and retry."));
    using(var f=Browser(app,proposed))f.ShowDialog(owner);
   }catch(Exception e){MessageBox.Show(owner,e.Message,"DesktopZones");}
  }
  static string Describe(string file){
   string kind=LayoutHistory.Kind(file);
   string title=kind=="manual"?Ui.Text("手动备份","Manual"):kind=="restore"?Ui.Text("恢复前","Before restore"):
    kind=="edit"?Ui.Text("编辑前","Before edit"):kind=="daily"?Ui.Text("每日","Daily"):Ui.Text("每周","Weekly");
   return File.GetLastWriteTime(file).ToString("yyyy-MM-dd  HH:mm:ss")+"     "+title;
  }
  internal static Form Browser(Controller app,Layout proposal){
   bool migrate=proposal!=null;
   var f=Window(Ui.Text("布局方案","Layouts"),518);
   Caption(f,migrate?Ui.Text("从桌面重建分区","Rebuild from desktop"):Ui.Text("布局时光机","Layout history"),12,true);
   Caption(f,migrate?Ui.Text("按图标之间的留白推测分组，替换常规框，保留胶囊。不会搬动图标或文件。\n仅识别 Windows 桌面上可见的项目，无法读取其他软件的私有备份。",
    "Gaps between visible Windows icons suggest new frames. Keeps capsules and files.\nThis does not read proprietary backups."):
    Ui.Text("快照仅保存分区和配置，不含文件、便签、图标坐标或收纳规则。\n恢复前自动备份当前布局。","Snapshots exclude files, notes, icon positions and inbox rules.\nThe current layout is saved before a restore."),48);
   var list=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},24,105,420,32);
   var monitor=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},458,105,169,32);
   var screens=Screen.AllScreens;
   foreach(var s in screens)monitor.Items.Add(s.DeviceName);
   monitor.SelectedIndex=Math.Max(0,Array.FindIndex(screens,s=>s.Primary));
   var canvas=Put(f,new Panel{BackColor=Color.FromArgb(241,245,251)},24,148,603,248);
   var info=Caption(f,"",400);
   Layout selected=proposal;
   var apply=Button(f,migrate?Ui.Text("应用分区","Apply"):Ui.Text("恢复此布局","Restore"),499,461,128,delegate{
    if(selected==null)return;
    if(MessageBox.Show(f,Ui.Text("确认替换当前布局？可用 Ctrl+Z 撤销。","Replace current layout? Ctrl+Z can undo it."),f.Text,
     MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    Apply(app,selected);f.Close();
   },true);
   Button(f,Ui.Text("取消","Cancel"),385,461,103,f.Close);
   Action update=delegate{
    bool orphan=selected!=null&&LayoutHistory.OrphansArchive(app.Layout,selected,app.Ledger);
    apply.Enabled=selected!=null&&!orphan;
    if(selected!=null)info.Text=Ui.Format("共 {0} 个分区，本屏 {1} 个。","{0} zones, {1} on this screen.",selected.Zones.Count,selected.Zones.Count(z=>z.ScreenName==screens[monitor.SelectedIndex].DeviceName));
    if(orphan)info.Text=Ui.Text("此快照会断开归档文件，请先去文件安全中心放回。","Return archived items in File safety before restoring this snapshot.");
    canvas.Invalidate();
   };
   canvas.Paint+=(sender,e)=>{
    if(selected==null)return;
    var s=screens[monitor.SelectedIndex];var a=s.WorkingArea;
    double scale=Math.Min((canvas.Width-S(16))/(double)a.Width,(canvas.Height-S(16))/(double)a.Height);
    var surface=new Rectangle((canvas.Width-(int)(a.Width*scale))/2,(canvas.Height-(int)(a.Height*scale))/2,(int)(a.Width*scale),(int)(a.Height*scale));
    e.Graphics.FillRectangle(Brushes.White,surface);
    foreach(var z in selected.Zones.Where(x=>x.ScreenName==s.DeviceName)){
     var r=new Rectangle(surface.X+(int)(surface.Width*z.X),surface.Y+(int)(surface.Height*z.Y),Math.Max(1,(int)(surface.Width*z.W)),Math.Max(1,(int)(surface.Height*z.H)));
     if(z.ZoneMode==ZoneModes.Portal&&z.Collapsed)r=PreviewCanvas.CapsuleRect(z,surface,s);
     using(var brush=new SolidBrush(z.Hidden?Color.Gainsboro:z.ZoneMode==ZoneModes.Portal?Color.FromArgb(189,234,221):Color.FromArgb(199,222,255)))e.Graphics.FillRectangle(brush,r);
     e.Graphics.DrawRectangle(Pens.SteelBlue,r);
     TextRenderer.DrawText(e.Graphics,z.Name,f.Font,r,IosTheme.TextPrimary,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
   };
   monitor.SelectedIndexChanged+=delegate{update();};
   if(migrate){list.Items.Add(Ui.Text("图标位置预览 · 可在编辑器内改名","Detected groups · rename later"));list.SelectedIndex=0;list.Enabled=false;update();}
   else{
    string[] files=null;
    list.SelectedIndexChanged+=delegate{
     int i=list.SelectedIndex;if(i<0)return;
     selected=null;
     try{selected=Store.ReadFile(files[i]);}catch(Exception){info.Text=Ui.Text("无法读取此快照，请选择另一份。","Unreadable snapshot. Choose another.");}
     update();
    };
    Action reload=delegate{
     files=app.History.Entries();list.Items.Clear();
     foreach(var path in files)list.Items.Add(Describe(path));
     if(files.Length>0)list.SelectedIndex=0;
     else{info.Text=Ui.Text("暂无快照，点击「立即备份」开始。","No snapshots yet. Choose Back up now.");update();}
    };
    Button(f,Ui.Text("立即备份","Back up now"),24,461,130,delegate{app.History.Record(app.Layout,"manual");reload();},true);
    Button(f,Ui.Text("导出所选","Export"),166,461,114,delegate{
     if(selected==null)return;
     using(var dialog=new SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="DesktopZones-layout.json"})
      if(dialog.ShowDialog(f)==DialogResult.OK)new Store(dialog.FileName).Save(Store.Deserialize(Store.Serialize(selected)));
    });
    reload();
   }
   return f;
  }
 }
}
