using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

namespace DesktopZones {
 internal class Editor:Form {
  readonly Controller app;
  readonly ListBox list=new ListBox();
  readonly TextBox name=new TextBox();
  readonly ComboBox monitor=new ComboBox();
  readonly ComboBox titleFont=new ComboBox();
  readonly NumericUpDown titleTransparency=Number(0,100);
  readonly CheckBox titleBold=new CheckBox();
  readonly NumericUpDown x=Number(0,100),y=Number(0,100),w=Number(6,100),h=Number(6,100),alpha=Number(6,86),radius=Number(0,80);
  readonly Panel preview=new Panel();
  readonly Label status=new Label();
  readonly Button color=new Button(),textColor=new Button();
  readonly CheckBox snap=new CheckBox(),startup=new CheckBox();
  readonly Label startupStatus=new Label();
  readonly ComboBox language=new ComboBox();
  static readonly string[] LanguageValues={Ui.Auto,Ui.Chinese,Ui.English};
  bool loading;
  Zone drag;
  Point start;
  Rectangle initial;
  bool resize;
  Rectangle previewArea;
  readonly Dictionary<string,Rectangle> previewHits=new Dictionary<string,Rectangle>();
  internal Editor(Controller c){
   app=c;Text=Ui.Text("桌面分区 · 设置","DesktopZones Settings");Font=new Font("Microsoft YaHei UI",9.5f);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(960,820);MinimumSize=new Size(960,820);StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(245,247,251);
   var head=new Label{Text=Ui.Text("桌面分区","DesktopZones"),Font=new Font(Font.FontFamily,19,FontStyle.Bold),Location=new Point(24,16),AutoSize=true};Controls.Add(head);
   Controls.Add(new Label{Text=Ui.Text("分区是图标下面的背景框。文件仍由 Windows 桌面管理。","Zones sit behind the icons. Windows continues to manage your files."),Location=new Point(26,58),AutoSize=true,ForeColor=Color.FromArgb(80,90,107)});
   var languageLabel=new Label{
    Text=Ui.Text("界面语言","Language"),TextAlign=ContentAlignment.MiddleRight,
    Bounds=new Rectangle(656,26,84,26),Anchor=AnchorStyles.Top|AnchorStyles.Right
   };
   language.Name="UiLanguage";
   language.AccessibleName=languageLabel.Text;
   language.DropDownStyle=ComboBoxStyle.DropDownList;
   language.Anchor=AnchorStyles.Top|AnchorStyles.Right;
   language.SetBounds(751,26,182,26);
   language.Items.AddRange(new object[]{Ui.Text("跟随 Windows","Follow Windows"),"简体中文","English"});
   language.SelectedIndex=Array.IndexOf(LanguageValues,Ui.Preference);
   language.SelectionChangeCommitted+=delegate{app.ChangeLanguage(LanguageValues[language.SelectedIndex]);};
   Controls.Add(languageLabel);
   Controls.Add(language);
   list.SetBounds(26,98,190,340);list.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom;list.IntegralHeight=false;list.BorderStyle=BorderStyle.FixedSingle;list.SelectedIndexChanged+=delegate{if(!loading){app.Selected=list.SelectedItem as Zone;LoadFields();preview.Invalidate();}};Controls.Add(list);
   ButtonAt(Ui.Text("＋ 新增","+ Add"),26,452,90,delegate{app.Add(CurrentScreen());RefreshList();},AnchorStyles.Left|AnchorStyles.Bottom);
   ButtonAt(Ui.Text("移除分区","Remove zone"),124,452,92,delegate{var z=app.Selected;if(z==null)return;if(MessageBox.Show(this,Ui.Format("只移除背景框，桌面文件不会移动或删除。\n\n移除“{0}”？","Your desktop files stay in place.\n\nRemove “{0}”?",z.Name),Ui.Text("移除分区","Remove zone"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){app.Layout.Zones.Remove(z);app.Selected=app.Layout.Zones.FirstOrDefault();app.Save();app.Render();RefreshList();}},AnchorStyles.Left|AnchorStyles.Bottom);
   preview.SetBounds(238,98,665,330);preview.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;preview.BackColor=Color.FromArgb(21,35,53);preview.Paint+=PaintPreview;preview.MouseDown+=PreviewDown;preview.MouseMove+=PreviewMove;preview.MouseUp+=delegate{if(drag!=null){drag=null;preview.Capture=false;app.Save();LoadFields();}};Controls.Add(preview);
   var hint=new Label{Text=Ui.Text("布局示意：拖动移动；拖右下角缩放。真实效果请点“在桌面上调整”。","Drag to move. Drag a corner to resize. Choose Edit on desktop to see the actual layout."),Location=new Point(238,435),AutoSize=true,ForeColor=Color.FromArgb(86,98,116),Anchor=AnchorStyles.Left|AnchorStyles.Bottom};Controls.Add(hint);
   var props=new FlowLayoutPanel{Location=new Point(238,464),Size=new Size(695,180),Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom,WrapContents=true};Controls.Add(props);
   name.Width=150;name.MaxLength=60;monitor.Width=180;monitor.DropDownStyle=ComboBoxStyle.DropDownList;foreach(var s in Screen.AllScreens)monitor.Items.Add(s.DeviceName);
   AddField(props,Ui.Text("名称","Name"),name);AddField(props,Ui.Text("屏幕","Display"),monitor);AddField(props,Ui.Text("横向 %","X %"),x);AddField(props,Ui.Text("纵向 %","Y %"),y);AddField(props,Ui.Text("宽度 %","Width %"),w);AddField(props,Ui.Text("高度 %","Height %"),h);AddField(props,Ui.Text("底色浓度 %","Fill opacity %"),alpha);AddField(props,Ui.Text("圆角","Corner radius"),radius);
   color.Text=Ui.Text("底色","Fill");color.Width=70;textColor.Text=Ui.Text("文字色","Text color");textColor.Width=75;props.Controls.Add(color);props.Controls.Add(textColor);
   props.SetFlowBreak(textColor,true);titleFont.Width=170;titleFont.DropDownStyle=ComboBoxStyle.DropDownList;foreach(var family in FontFamily.Families.Select(f=>f.Name).Distinct().OrderBy(n=>n))titleFont.Items.Add(family);
   AddField(props,Ui.Text("标题字体","Title font"),titleFont);AddField(props,Ui.Text("标题透明度 %","Title transparency %"),titleTransparency);titleBold.Text=Ui.Text("标题加粗","Bold title");titleBold.AutoSize=true;titleBold.Padding=new Padding(0,4,0,0);props.Controls.Add(titleBold);
   titleFont.SelectedIndexChanged+=delegate{ApplyTitleStyle();};titleTransparency.ValueChanged+=delegate{ApplyTitleStyle();};titleBold.CheckedChanged+=delegate{ApplyTitleStyle();};
   name.TextChanged+=delegate{ApplyFields();};monitor.SelectedIndexChanged+=delegate{ApplyFields();};foreach(var n in new[]{x,y,w,h,alpha,radius})n.ValueChanged+=delegate{ApplyFields();};
   color.Click+=delegate{ChooseColor(false);};textColor.Click+=delegate{ChooseColor(true);};
   snap.Text=Ui.Text("自动对齐桌面网格","Snap to desktop grid");snap.SetBounds(238,662,185,28);snap.Checked=app.Layout.SnapToGrid;snap.CheckedChanged+=delegate{if(loading)return;app.Layout.SnapToGrid=snap.Checked;app.Metrics=DesktopMetrics.Read();app.SnapAll();app.Save();app.Render();RefreshList();};Controls.Add(snap);
   startup.Text=Ui.Text("登录后自动运行","Start at sign-in");startup.SetBounds(435,662,165,28);startup.CheckedChanged+=delegate{if(loading)return;try{app.Editor.Status(StartupGuard.Configure(startup.Checked));RefreshStartup();}catch(Exception e){MessageBox.Show(this,Ui.Text("设置失败：","Could not update startup: ")+e.Message+Ui.Text("\n可以点击“修复开机启动”重试。","\nChoose Repair startup to try again."),Ui.Text("开机启动","Startup"));RefreshStartup();}};Controls.Add(startup);
   ButtonAt(Ui.Text("修复开机启动","Repair startup"),610,658,145,delegate{try{Status(StartupGuard.Configure(true));RefreshStartup();MessageBox.Show(this,Ui.Text("已登记独立的主程序登录任务（10 秒后运行）。\n启动失败将自动重试；60 秒后检查并先自动恢复。","The app is scheduled to start 10 seconds after sign-in.\nWindows retries on failure, and a separate check attempts recovery after 60 seconds."),Ui.Text("开机启动已修复","Startup repaired"));}catch(Exception e){Status(Ui.Text("修复失败：","Repair failed: ")+e.Message);MessageBox.Show(this,e.Message,Ui.Text("修复失败","Repair failed"));}},AnchorStyles.Left|AnchorStyles.Bottom);
   ButtonAt(Ui.Text("预览异常提醒","Preview startup alert"),767,658,145,delegate{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--guard-demo"){UseShellExecute=true});},AnchorStyles.Left|AnchorStyles.Bottom);
   ButtonAt(Ui.Text("检查兜底任务","Run recovery check"),26,658,190,delegate{try{StartupGuard.StartCheckTask();Status(Ui.Text("已调用独立检查任务。程序正常时保持安静；异常时弹出提醒。","Recovery check requested. An alert appears if recovery fails."));}catch(Exception e){Status(Ui.Text("检查任务运行失败：","Could not run the recovery check: ")+e.Message);}},AnchorStyles.Left|AnchorStyles.Bottom);
   startupStatus.SetBounds(238,700,695,40);startupStatus.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;startupStatus.ForeColor=Color.FromArgb(85,103,125);Controls.Add(startupStatus);
   ButtonAt(Ui.Text("在桌面上调整","Edit on desktop"),238,744,150,delegate{app.StartEdit();},AnchorStyles.Left|AnchorStyles.Bottom);
   ButtonAt(Ui.Text("查看桌面","Show desktop"),398,744,105,delegate{app.ViewDesktop(false);},AnchorStyles.Left|AnchorStyles.Bottom);
   ButtonAt(Ui.Text("保存桌面检查图","Capture desktop"),513,744,145,delegate{app.ViewDesktop(true);},AnchorStyles.Left|AnchorStyles.Bottom);
   ButtonAt(Ui.Text("退出程序","Exit"),818,744,115,delegate{app.Exit();},AnchorStyles.Right|AnchorStyles.Bottom);
   status.SetBounds(26,787,910,24);status.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;status.ForeColor=Color.FromArgb(80,100,125);Controls.Add(status);
   FormClosing+=delegate(object sender,FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();app.TrayTip(Ui.Text("分区仍在显示。按 Ctrl+Alt+D 或双击托盘图标打开设置。","Zones remain visible. Press Ctrl+Alt+D or double-click the tray icon for settings."));}};
   AutoScaleDimensions=new SizeF(96,96);RefreshList();
  }
  static NumericUpDown Number(decimal min,decimal max){return new NumericUpDown{Minimum=min,Maximum=max,DecimalPlaces=1,Increment=.5m,Width=66};}
  static void AddField(FlowLayoutPanel panel,string title,Control control){var row=new FlowLayoutPanel{AutoSize=true,Margin=new Padding(0,0,12,7),WrapContents=false};row.Controls.Add(new Label{Text=title,AutoSize=true,Padding=new Padding(0,5,3,0)});row.Controls.Add(control);panel.Controls.Add(row);}
  void ButtonAt(string text,int px,int py,int width,Action action,AnchorStyles anchor){var b=new Button{Text=text,Location=new Point(px,py),Size=new Size(width,34),Anchor=anchor,FlatStyle=FlatStyle.Flat,BackColor=Color.White};b.FlatAppearance.BorderColor=Color.FromArgb(205,216,230);b.Click+=delegate{action();};Controls.Add(b);}
  internal void Status(string text){status.Text=text;}
  internal void ResetLanguageSelection(){language.SelectedIndex=Array.IndexOf(LanguageValues,Ui.Preference);}
  internal void RefreshStartup(){loading=true;startup.Checked=Startup.Enabled;loading=false;startupStatus.Text=(Startup.Enabled?Ui.Text("开机启动：主任务已启用（10 秒）","Startup enabled (10 s)"):Ui.Text("开机启动：未登记","Startup not registered"))+Ui.Text("　 /　独立兜底检查：","  /  Recovery check: ")+(StartupGuard.Enabled?Ui.Text("已启用（60 秒，先自动恢复）","enabled (60 s, automatic recovery)"):Ui.Text("未启用，请修复","disabled. Use Repair startup."))+"\n"+app.Metrics.Status;}
  internal void RefreshList(){loading=true;list.Items.Clear();foreach(var z in app.Layout.Zones)list.Items.Add(z);if(app.Selected==null||!app.Layout.Zones.Contains(app.Selected))app.Selected=app.Layout.Zones.FirstOrDefault();list.SelectedItem=app.Selected;loading=false;LoadFields();preview.Invalidate();}
  internal Screen CurrentScreen(){return Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==(app.Selected==null?null:app.Selected.ScreenName))??Screen.PrimaryScreen;}
  void LoadFields(){loading=true;var z=app.Selected;foreach(Control ctl in new Control[]{name,monitor,x,y,w,h,alpha,radius,color,textColor,titleFont,titleTransparency,titleBold})ctl.Enabled=z!=null;if(z!=null){name.Text=z.Name;monitor.SelectedItem=z.ScreenName;Set(x,z.X*100);Set(y,z.Y*100);Set(w,z.W*100);Set(h,z.H*100);Set(alpha,z.Alpha/255.0*100);Set(radius,z.Radius);color.BackColor=Color.FromArgb(z.R,z.G,z.B);textColor.BackColor=Color.FromArgb(z.TextR,z.TextG,z.TextB);using(var f=new Font(z.TitleFont,10)) {if(!titleFont.Items.Contains(f.Name))titleFont.Items.Add(f.Name);titleFont.SelectedItem=f.Name;}Set(titleTransparency,(255-z.TitleAlpha)*100.0/255);titleBold.Checked=z.TitleBold;}loading=false;}
  void ApplyTitleStyle(){if(loading||app.Selected==null)return;var z=app.Selected;z.TitleFont=titleFont.SelectedItem as string??"黑体";z.TitleAlpha=(int)Math.Round(255*(1-(double)titleTransparency.Value/100));z.TitleBold=titleBold.Checked;z.Normalize();app.Render();app.ScheduleSave();preview.Invalidate();}
  static void Set(NumericUpDown c,double value){c.Value=Math.Max(c.Minimum,Math.Min(c.Maximum,(decimal)value));}
  void ApplyFields(){if(loading||app.Selected==null)return;var z=app.Selected;z.Name=name.Text;z.ScreenName=monitor.SelectedItem as string;z.X=(double)x.Value/100;z.Y=(double)y.Value/100;z.W=(double)w.Value/100;z.H=(double)h.Value/100;z.Alpha=(int)((double)alpha.Value/100*255);z.Radius=(int)radius.Value;z.Normalize();app.SnapZone(z,false);int idx=list.SelectedIndex;loading=true;if(idx>=0)list.Items[idx]=z;loading=false;app.Render();app.ScheduleSave();preview.Invalidate();}
  void ChooseColor(bool text){if(app.Selected==null)return;var z=app.Selected;using(var dialog=new ColorDialog{Color=text?Color.FromArgb(z.TextR,z.TextG,z.TextB):Color.FromArgb(z.R,z.G,z.B),FullOpen=true})if(dialog.ShowDialog(this)==DialogResult.OK){if(text){z.TextR=dialog.Color.R;z.TextG=dialog.Color.G;z.TextB=dialog.Color.B;}else{z.R=dialog.Color.R;z.G=dialog.Color.G;z.B=dialog.Color.B;}app.Save();app.Render();LoadFields();preview.Invalidate();}}
  Rectangle PreviewRect(Zone z){return new Rectangle(previewArea.X+(int)(z.X*previewArea.Width),previewArea.Y+(int)(z.Y*previewArea.Height),(int)(z.W*previewArea.Width),(int)(z.H*previewArea.Height));}
  void PaintPreview(object sender,PaintEventArgs e){var s=CurrentScreen();double factor=Math.Min((preview.ClientSize.Width-24.0)/s.WorkingArea.Width,(preview.ClientSize.Height-24.0)/s.WorkingArea.Height);int pw=(int)(s.WorkingArea.Width*factor),ph=(int)(s.WorkingArea.Height*factor);previewArea=new Rectangle((preview.Width-pw)/2,(preview.Height-ph)/2,pw,ph);
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var pen=new Pen(Color.FromArgb(45,65,88)))e.Graphics.DrawRectangle(pen,previewArea);
   previewHits.Clear();foreach(var z in app.Layout.Zones.Where(z=>z.ScreenName==s.DeviceName))previewHits[z.Id]=Overlay.DrawZone(e.Graphics,z,PreviewRect(z),.8f,true,z==app.Selected,12,app.Metrics.TitleFontName);
  }
  void PreviewDown(object sender,MouseEventArgs e){for(int i=app.Layout.Zones.Count-1;i>=0;i--){var z=app.Layout.Zones[i];if(z.ScreenName!=CurrentScreen().DeviceName)continue;var r=PreviewRect(z);Rectangle hit;if(!previewHits.TryGetValue(z.Id,out hit))hit=r;if(!hit.Contains(e.Location))continue;app.Selected=z;RefreshList();drag=z;initial=r;start=e.Location;resize=e.X>r.Right-20&&e.Y>r.Bottom-20;preview.Capture=true;break;}}
  void PreviewMove(object sender,MouseEventArgs e){if(drag==null||previewArea.Width==0)return;var r=initial;if(resize){r.Width=Math.Max(40,r.Width+e.X-start.X);r.Height=Math.Max(32,r.Height+e.Y-start.Y);}else{r.X+=e.X-start.X;r.Y+=e.Y-start.Y;}drag.X=(r.X-previewArea.X)/(double)previewArea.Width;drag.Y=(r.Y-previewArea.Y)/(double)previewArea.Height;drag.W=r.Width/(double)previewArea.Width;drag.H=r.Height/(double)previewArea.Height;drag.Normalize();app.SnapZone(drag,resize);app.Render();preview.Invalidate();}
 }
}
