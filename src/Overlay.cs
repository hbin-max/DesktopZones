using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

namespace DesktopZones {
 internal class Overlay:Form {
  internal Screen Display;
  readonly Controller app;
  internal bool Editing;
  internal IntPtr Host;
  Zone dragging;
  Point start;
  Rectangle initial;
  bool resize;
  float scale=1;
  Rectangle done,add,settings;
  readonly Dictionary<string,Rectangle> hitRects=new Dictionary<string,Rectangle>();
  internal Overlay(Controller controller,Screen display){
   app=controller;Display=display;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Bounds=display.Bounds;Text=Ui.Text("桌面分区背景 · ","DesktopZones background · ")+display.DeviceName;AutoScaleMode=AutoScaleMode.None;
   using(var g=CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
  }
  protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000|0x20;return p;}}
  protected override bool ShowWithoutActivation {get{return true;}}
  internal void Attach(IntPtr host){
   Hide();Editing=false;Host=host;Native.SetParent(Handle,IntPtr.Zero);
   int style=Native.GetWindowLong(Handle,-16);Native.SetWindowLong(Handle,-16,(style & unchecked((int)~0x80000000))|0x40000000);
   Native.SetWindowLong(Handle,-20,Native.GetWindowLong(Handle,-20)|0x20|0x08000000|0x80000);
   Native.SetParent(Handle,host);if(Native.GetParent(Handle)!=host)throw new InvalidOperationException(Ui.Text("无法挂载分区到桌面背景层。","Could not attach zones to the desktop background."));
   Show();Render();
  }
  internal void BeginEdit(){
   Hide();Native.SetParent(Handle,IntPtr.Zero);int style=Native.GetWindowLong(Handle,-16);Native.SetWindowLong(Handle,-16,(style & ~0x40000000)|unchecked((int)0x80000000));
   Native.SetWindowLong(Handle,-20,(Native.GetWindowLong(Handle,-20)&~0x20)&~0x08000000);Editing=true;
   Native.SetWindowPos(Handle,IntPtr.Zero,Display.Bounds.X,Display.Bounds.Y,Display.Bounds.Width,Display.Bounds.Height,0x0040|0x0020);Show();Render();
  }
  internal void Render(){
   if(IsDisposed||!IsHandleCreated)return;
   int width=Display.Bounds.Width,height=Display.Bounds.Height;
   using(var b=new Bitmap(width,height,PixelFormat.Format32bppArgb)){
    using(var g=Graphics.FromImage(b)){
     g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
     hitRects.Clear();foreach(var z in app.Layout.Zones){if(z.ScreenName!=Display.DeviceName)continue;hitRects[z.Id]=DrawZone(g,z,z.Pixels(Display),scale,Editing,z==app.Selected,app.Metrics.TitleFontPixels,app.Metrics.TitleFontName);}
     if(Editing){int bw=(int)(140*scale),bh=(int)(38*scale),gap=(int)(8*scale),x=(width-3*bw-2*gap)/2,y=(int)(18*scale);done=new Rectangle(x,y,bw,bh);add=new Rectangle(x+bw+gap,y,bw,bh);settings=new Rectangle(x+2*(bw+gap),y,bw,bh);DrawButton(g,done,Ui.Text("✓ 完成调整","✓ Done"),scale);DrawButton(g,add,Ui.Text("＋ 新增分区","+ Add zone"),scale);DrawButton(g,settings,Ui.Text("⚙ 详细设置","⚙ Settings"),scale);}
    }
    IntPtr screen=Native.GetDC(IntPtr.Zero),dc=Native.CreateCompatibleDC(screen),hb=IntPtr.Zero,old=IntPtr.Zero;
    try{
     hb=b.GetHbitmap(Color.FromArgb(0));old=Native.SelectObject(dc,hb);
     var point=new Native.POINT(Display.Bounds.X,Display.Bounds.Y);
     if(!Editing)Native.ScreenToClient(Host,ref point);
     var size=new Native.SIZE(width,height);var origin=new Native.POINT(0,0);var blend=new Native.BLEND{Op=0,Flags=0,Alpha=255,Format=1};
     if(!Native.UpdateLayeredWindow(Handle,screen,ref point,ref size,dc,ref origin,0,ref blend,2))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),Ui.Text("透明分区绘制失败","Could not draw the translucent zones"));
    }finally{if(old!=IntPtr.Zero)Native.SelectObject(dc,old);if(hb!=IntPtr.Zero)Native.DeleteObject(hb);Native.DeleteDC(dc);Native.ReleaseDC(IntPtr.Zero,screen);}
   }
  }
  internal static GraphicsPath Rounded(Rectangle r,float radius){
   var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<2){p.AddRectangle(r);return p;}
   p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
  }
  internal static Rectangle HeaderFrame(Graphics g,string text,Rectangle body,float scale,float titlePixels,string fontName,out Rectangle caption,bool bold=true){
   int padding=Math.Max(3,(int)Math.Ceiling(5*scale));int innerWidth=Math.Max(1,body.Width-2*padding);
   using(var font=new Font(fontName,titlePixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.None}){
    var measured=g.MeasureString(text,font,innerWidth,format);int header=(int)Math.Ceiling(measured.Height)+2*padding;
    header=Math.Max(header,(int)Math.Ceiling(26*scale));int top=Math.Max(0,body.Top-header);
    var frame=Rectangle.FromLTRB(body.Left,top,body.Right,Math.Max(body.Bottom,top+header));
    caption=new Rectangle(frame.X+padding,frame.Y+padding,innerWidth,header-2*padding);return frame;
   }
  }
  internal static Rectangle DrawZone(Graphics g,Zone z,Rectangle r,float scale,bool edit,bool selected,float titlePixels=20,string fontName="SimHei"){
   fontName=z.TitleFont;Rectangle label;var frame=HeaderFrame(g,z.Name,r,scale,titlePixels,fontName,out label,z.TitleBold);
   using(var path=Rounded(frame,z.Radius*scale)){
    using(var brush=new SolidBrush(Color.FromArgb(z.Alpha,z.R,z.G,z.B)))g.FillPath(brush,path);
    using(var pen=new Pen(edit&&selected?Color.FromArgb(255,116,218,255):Color.FromArgb(edit?190:75,240,248,255),Math.Max(1,scale*(edit&&selected?2:1))))g.DrawPath(pen,path);
   }
   // The body retains its grid geometry. Only the visual frame grows upward
   // to provide a complete, padded title band, as requested by the user.
   using(var font=new Font(fontName,titlePixels,z.TitleBold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(Color.FromArgb(z.TitleAlpha,z.TextR,z.TextG,z.TextB)))using(var shadow=new SolidBrush(Color.FromArgb(150*z.TitleAlpha/255,20,28,40)))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.None}){
    var shade=label;shade.Offset(0,1);g.DrawString(z.Name,font,shadow,shade,format);g.DrawString(z.Name,font,brush,label,format);
   }
   if(edit){int sz=(int)(13*scale);using(var pen=new Pen(Color.FromArgb(230,245,251,255),2)){g.DrawLine(pen,r.Right-sz,r.Bottom-4,r.Right-4,r.Bottom-sz);g.DrawLine(pen,r.Right-sz/2,r.Bottom-4,r.Right-4,r.Bottom-sz/2);}}
   return frame;
  }
  static void DrawButton(Graphics g,Rectangle r,string text,float scale){using(var path=Rounded(r,8*scale))using(var brush=new SolidBrush(Color.FromArgb(245,27,39,58)))g.FillPath(brush,path);using(var font=new Font("Microsoft YaHei UI",12*scale,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(Color.White))using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString(text,font,brush,r,sf);}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(!Editing)return;
   if(done.Contains(e.Location)){app.FinishEdit();return;}if(add.Contains(e.Location)){app.Add(Display);return;}if(settings.Contains(e.Location)){app.OpenEditor();return;}
   for(int i=app.Layout.Zones.Count-1;i>=0;i--){var z=app.Layout.Zones[i];if(z.ScreenName!=Display.DeviceName)continue;var r=z.Pixels(Display);Rectangle hit;if(!hitRects.TryGetValue(z.Id,out hit))hit=r;if(!hit.Contains(e.Location))continue;app.Selected=z;
    if(e.Button==MouseButtons.Right){app.OpenEditor();return;}
    dragging=z;initial=r;start=e.Location;resize=e.X>r.Right-28*scale && e.Y>r.Bottom-28*scale;Capture=true;Cursor=resize?Cursors.SizeNWSE:Cursors.SizeAll;Render();break;}
  }
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging==null)return;int dx=e.X-start.X,dy=e.Y-start.Y;var r=initial;if(resize){r.Width=Math.Max((int)(130*scale),r.Width+dx);r.Height=Math.Max((int)(90*scale),r.Height+dy);}else{r.X+=dx;r.Y+=dy;}if(app.Layout.SnapToGrid&&app.Metrics.GridAvailable)r=app.Metrics.Snap(r,Display,resize);dragging.FromPixels(r,Display);Render();}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(dragging!=null){dragging=null;Capture=false;Cursor=Cursors.Default;app.Save();}}
  protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);if(Editing&&app.Selected!=null)app.OpenEditor();}
 }
}
