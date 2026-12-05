using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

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
  int? guideX, guideY;
  readonly Dictionary<string,Rectangle> hitRects=new Dictionary<string,Rectangle>();

  internal Overlay(Controller controller,Screen display){
   app=controller;Display=display;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Bounds=display.Bounds;Text=Ui.Text("桌面分区背景 · ","DesktopZones background · ")+display.DeviceName;AutoScaleMode=AutoScaleMode.None;
   using(var g=CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
  }
  protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000|0x20;return p;}}
  protected override bool ShowWithoutActivation {get{return true;}}

  internal void Attach(IntPtr host){
   Hide();Editing=false;Host=host;guideX=null;guideY=null;Native.SetParent(Handle,IntPtr.Zero);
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
     bool anyWallpaperFx=false;
     foreach(var z in app.Layout.Zones){
      var st=ZoneStyles.Normalize(z.Style);
      if(!z.Hidden&&(z.BlurStrength>0||st==ZoneStyles.Liquid)){anyWallpaperFx=true;break;}
     }
     if(!anyWallpaperFx&&!app.Layout.Zones.Exists(z=>!string.IsNullOrWhiteSpace(z.CustomImage)))Effects.ClearWallpaperCache();
     hitRects.Clear();
     foreach(var z in app.Layout.Zones){
      if(z.ScreenName!=Display.DeviceName)continue;
      if(z.Hidden)continue;
      var st=ZoneStyles.Normalize(z.Style);
      Bitmap blurred=null, sharp=null;
      if(z.BlurStrength>0&&string.IsNullOrWhiteSpace(z.CustomImage)){
       int blurR=st==ZoneStyles.Frosted?Math.Min(16,z.BlurStrength+3):z.BlurStrength;
       blurred=Effects.GetBlurredWallpaper(Display,Host,blurR);
      }
      if(st==ZoneStyles.Liquid){
       sharp=Effects.GetSharpWallpaper(Display,Host);
      }
      var drawnFrame=DrawZone(g,z,z.Pixels(Display),scale,Editing,app.IsSelected(z),z.TitleSize,z.TitleFont,blurred,Display.Bounds.Size,sharp,false);
      hitRects[z.Id]=drawnFrame;
      if(app.FlashZoneId==z.Id){
       float rad=z.Radius*scale;
       using(var fp=Rounded(drawnFrame,rad)){
        using(var glow=new Pen(Color.FromArgb(145,47,111,237),Math.Max(6f,7f*scale)))g.DrawPath(glow,fp);
        using(var core=new Pen(Color.FromArgb(250,255,255,255),Math.Max(2.4f,2.6f*scale)))g.DrawPath(core,fp);
       }
      }
     }
     if(Editing&&app.Layout.ShowGuides){
      using(var gp=new Pen(Color.FromArgb(200,0,122,255),Math.Max(1.5f,1.5f*scale))){
       gp.DashStyle=DashStyle.Dash;
       if(guideX.HasValue)g.DrawLine(gp,guideX.Value,0,guideX.Value,height);
       if(guideY.HasValue)g.DrawLine(gp,0,guideY.Value,width,guideY.Value);
      }
     }
     if(Editing){
      int bw=(int)(136*scale),bh=(int)(38*scale),gap=(int)(10*scale),x=(width-3*bw-2*gap)/2,y=(int)(18*scale);
      done=new Rectangle(x,y,bw,bh);add=new Rectangle(x+bw+gap,y,bw,bh);settings=new Rectangle(x+2*(bw+gap),y,bw,bh);
      DrawButton(g,done,Ui.Text("完成调整","Done"),scale,true);
      DrawButton(g,add,Ui.Text("＋ 新增分区","+ Add zone"),scale,false);
      DrawButton(g,settings,Ui.Text("设置","Settings"),scale,false);
     }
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

  internal static Rectangle HeaderFrame(Graphics g,string text,Rectangle body,float scale,float titlePixels,string fontName,out Rectangle caption,bool bold=true,int headerExtra=0){
   int padding=Math.Max(3,(int)Math.Ceiling(5*scale));int innerWidth=Math.Max(1,body.Width-2*padding);
   using(var font=new Font(fontName,titlePixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.None}){
    var measured=g.MeasureString(text,font,innerWidth,format);int header=(int)Math.Ceiling(measured.Height)+2*padding;
    header=Math.Max(header,(int)Math.Ceiling(26*scale));
    if(headerExtra!=0)header=Math.Max((int)Math.Ceiling(16*scale),header+(int)Math.Round(headerExtra*scale));
    int top=Math.Max(0,body.Top-header);
    var frame=Rectangle.FromLTRB(body.Left,top,body.Right,Math.Max(body.Bottom,top+header));
    caption=new Rectangle(frame.X+padding,frame.Y+padding,innerWidth,header-2*padding);return frame;
   }
  }

  static StringAlignment ToStringAlignment(string align){
   string a=ZoneTitleAligns.Normalize(align);
   if(a==ZoneTitleAligns.Left)return StringAlignment.Near;
   if(a==ZoneTitleAligns.Right)return StringAlignment.Far;
   return StringAlignment.Center;
  }

  internal static Rectangle DrawZone(Graphics g,Zone z,Rectangle r,float scale,bool edit,bool selected,float titlePixels=20,string fontName="SimHei",Bitmap blurredWallpaper=null,Size displaySize=default(Size),Bitmap sharpWallpaper=null,bool nativeBackdrop=false){
   fontName=z.TitleFont;
   Rectangle label=Rectangle.Empty;
   Rectangle frame;
   if(z.ShowTitle){
    frame=HeaderFrame(g,z.Name,r,scale,titlePixels,fontName,out label,z.TitleBold,z.HeaderExtra);
   }else{
    frame=r;
    if(z.HeaderExtra>0){
     int top=Math.Max(0,r.Top-(int)Math.Round(z.HeaderExtra*scale));
     frame=Rectangle.FromLTRB(r.Left,top,r.Right,r.Bottom);
    }
   }
   float rad=z.Radius*scale;
   Effects.DrawZoneSurface(g,z,frame,rad,scale,edit,selected,blurredWallpaper,displaySize,sharpWallpaper,nativeBackdrop);

   if(z.ShowTitle && z.TitleAlpha>0){
    string tStyle=ZoneTitleStyles.Normalize(z.TitleStyle);
    var align=ToStringAlignment(z.TitleAlign);
    int padX=Math.Max(6,(int)Math.Ceiling(10*scale));
    var textBox=new Rectangle(label.X+padX/2,label.Y,Math.Max(1,label.Width-padX),label.Height);
    using(var font=new Font(fontName,titlePixels,z.TitleBold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
    using(var format=new StringFormat{Alignment=align,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.None}){
     if(tStyle==ZoneTitleStyles.Bar){
      int bandH=Math.Max(22,label.Bottom-frame.Top+Math.Max(3,(int)(4*scale)));
      var bandRect=new Rectangle(frame.X,frame.Y,frame.Width,Math.Min(frame.Height,bandH));
      var st=g.Save();
      using(var clipPath=Rounded(frame,rad)){
       g.SetClip(clipPath);
       using(var barBrush=new SolidBrush(Color.FromArgb(Math.Min(90,z.TitleAlpha/3),z.TextR,z.TextG,z.TextB)))g.FillRectangle(barBrush,bandRect);
       using(var sep=new Pen(Color.FromArgb(Math.Min(85,z.TitleAlpha/3),255,255,255),Math.Max(1f,scale)))g.DrawLine(sep,frame.Left,bandRect.Bottom,frame.Right,bandRect.Bottom);
      }
      g.Restore(st);
     }else if(tStyle==ZoneTitleStyles.Pill){
      var measured=g.MeasureString(z.Name,font,textBox.Width,format);
      int pw=Math.Min(textBox.Width,(int)Math.Ceiling(measured.Width+18*scale));
      int ph=Math.Min(textBox.Height+4,(int)Math.Ceiling(measured.Height+6*scale));
      int px=align==StringAlignment.Near?textBox.Left:align==StringAlignment.Far?textBox.Right-pw:textBox.Left+(textBox.Width-pw)/2;
      int py=textBox.Top+(textBox.Height-ph)/2;
      var pillRect=new Rectangle(px,py,Math.Max(16,pw),Math.Max(14,ph));
      using(var pp=Rounded(pillRect,ph/2f)){
       using(var pb=new SolidBrush(Color.FromArgb(Math.Min(95,z.TitleAlpha/3),255,255,255)))g.FillPath(pb,pp);
       using(var ppn=new Pen(Color.FromArgb(Math.Min(120,z.TitleAlpha/2),255,255,255),Math.Max(1f,scale)))g.DrawPath(ppn,pp);
      }
     }
     using(var brush=new SolidBrush(Color.FromArgb(z.TitleAlpha,z.TextR,z.TextG,z.TextB))){
      if(z.TitleShadow){
       using(var shadow=new SolidBrush(Color.FromArgb(150*z.TitleAlpha/255,20,28,40))){
        var shade=textBox;shade.Offset(0,1);
        g.DrawString(z.Name,font,shadow,shade,format);
       }
      }
      g.DrawString(z.Name,font,brush,textBox,format);
     }
    }
   }

   // Subtle corner subtitle note
   if(!string.IsNullOrWhiteSpace(z.Subtitle)&&frame.Height>=Math.Max(46,(int)(50*scale))){
    float subPx=Math.Max(9.5f,titlePixels*0.58f);
    int subA=Math.Max(40,Math.Min(175,z.TitleAlpha>0?(int)(z.TitleAlpha*0.68):135));
    int pad=(int)Math.Ceiling(8*scale);
    int subH=(int)Math.Ceiling(subPx*1.45f);
    var subRect=new Rectangle(frame.X+pad,frame.Bottom-subH-pad/2,Math.Max(10,frame.Width-2*pad),subH);
    using(var sf=new Font("Microsoft YaHei UI",subPx,FontStyle.Regular,GraphicsUnit.Pixel))
    using(var sb=new SolidBrush(Color.FromArgb(subA,z.TextR,z.TextG,z.TextB)))
    using(var fmt=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
     g.DrawString(z.Subtitle,sf,sb,subRect,fmt);
    }
   }

   if(edit){
    if(z.Locked){
     int bx=frame.Right-(int)(24*scale), by=frame.Top+(int)(8*scale), bs=(int)(16*scale);
     using(var bg=new SolidBrush(Color.FromArgb(180,28,28,34)))g.FillEllipse(bg,bx,by,bs,bs);
     using(var pf=new Font("Segoe UI Symbol",Math.Max(8f,9f*scale),FontStyle.Regular,GraphicsUnit.Pixel))
     using(var pb=new SolidBrush(Color.White))
     using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
      g.DrawString("🔒",pf,pb,new Rectangle(bx,by,bs,bs),sf);
    }else{
     int sz=(int)(13*scale);
     using(var pen=new Pen(Color.FromArgb(230,245,251,255),2)){
      g.DrawLine(pen,r.Right-sz,r.Bottom-4,r.Right-4,r.Bottom-sz);
      g.DrawLine(pen,r.Right-sz/2,r.Bottom-4,r.Right-4,r.Bottom-sz/2);
     }
    }
   }
   return frame;
  }

  static void DrawButton(Graphics g,Rectangle r,string text,float scale,bool primary){
   using(var path=Rounded(r,10*scale))
   using(var brush=new SolidBrush(primary?Color.FromArgb(245,0,122,255):Color.FromArgb(242,32,36,46)))g.FillPath(brush,path);
   using(var font=new Font("Microsoft YaHei UI",12*scale,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var brush=new SolidBrush(Color.White))
   using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
    g.DrawString(text,font,brush,r,sf);
  }

  Rectangle ApplyGuides(Rectangle r,Zone active){
   guideX=null;guideY=null;
   if(!app.Layout.ShowGuides)return r;
   int tol=Math.Max(6,(int)Math.Round(10*scale));
   var work=Display.WorkingArea;
   int midX=work.X-Display.Bounds.X+work.Width/2;
   int midY=work.Y-Display.Bounds.Y+work.Height/2;

   if(!resize){
    if(Math.Abs((r.Left+r.Width/2)-midX)<=tol){r.X=midX-r.Width/2;guideX=midX;}
    if(Math.Abs((r.Top+r.Height/2)-midY)<=tol){r.Y=midY-r.Height/2;guideY=midY;}
   }

   foreach(var other in app.Layout.Zones){
    if(other==active||other.Hidden||other.ScreenName!=Display.DeviceName)continue;
    var o=other.Pixels(Display);
    if(!guideX.HasValue){
     if(!resize){
      if(Math.Abs(r.Left-o.Left)<=tol){r.X=o.Left;guideX=o.Left;}
      else if(Math.Abs(r.Right-o.Right)<=tol){r.X=o.Right-r.Width;guideX=o.Right;}
      else if(Math.Abs(r.Left-o.Right)<=tol){r.X=o.Right;guideX=o.Right;}
      else if(Math.Abs(r.Right-o.Left)<=tol){r.X=o.Left-r.Width;guideX=o.Left;}
     }else{
      if(Math.Abs(r.Right-o.Right)<=tol){r.Width=Math.Max((int)(130*scale),o.Right-r.Left);guideX=o.Right;}
     }
    }
    if(!guideY.HasValue){
     if(!resize){
      if(Math.Abs(r.Top-o.Top)<=tol){r.Y=o.Top;guideY=o.Top;}
      else if(Math.Abs(r.Bottom-o.Bottom)<=tol){r.Y=o.Bottom-r.Height;guideY=o.Bottom;}
      else if(Math.Abs(r.Top-o.Bottom)<=tol){r.Y=o.Bottom;guideY=o.Bottom;}
      else if(Math.Abs(r.Bottom-o.Top)<=tol){r.Y=o.Top-r.Height;guideY=o.Top;}
     }else{
      if(Math.Abs(r.Bottom-o.Bottom)<=tol){r.Height=Math.Max((int)(90*scale),o.Bottom-r.Top);guideY=o.Bottom;}
     }
    }
   }
   return r;
  }

  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);if(!Editing)return;
   if(done.Contains(e.Location)){app.FinishEdit();return;}
   if(add.Contains(e.Location)){app.Add(Display);return;}
   if(settings.Contains(e.Location)){app.OpenEditor();return;}
   for(int i=app.Layout.Zones.Count-1;i>=0;i--){
    var z=app.Layout.Zones[i];
    if(z.ScreenName!=Display.DeviceName||z.Hidden)continue;
    var r=z.Pixels(Display);
    Rectangle hit;if(!hitRects.TryGetValue(z.Id,out hit))hit=r;
    if(!hit.Contains(e.Location))continue;
    if((ModifierKeys&Keys.Control)==Keys.Control)app.ToggleSelection(z);
    else app.SelectSingle(z);
    if(e.Button==MouseButtons.Right){ShowZoneContextMenu(z,e.Location);return;}
    if(!z.Locked){
     app.PushUndo();
     dragging=z;initial=r;start=e.Location;
     resize=e.X>r.Right-28*scale && e.Y>r.Bottom-28*scale;
     Capture=true;Cursor=resize?Cursors.SizeNWSE:Cursors.SizeAll;
    }
    Render();break;
   }
  }

  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);if(dragging==null)return;
   int dx=e.X-start.X,dy=e.Y-start.Y;
   var r=initial;
   if(resize){r.Width=Math.Max((int)(130*scale),r.Width+dx);r.Height=Math.Max((int)(90*scale),r.Height+dy);}
   else{r.X+=dx;r.Y+=dy;}
   r=ApplyGuides(r,dragging);
   if(app.Layout.SnapToGrid&&app.Metrics.GridAvailable&&!guideX.HasValue&&!guideY.HasValue)r=app.Metrics.Snap(r,Display,resize);
   dragging.FromPixels(r,Display);Render();
  }

  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);
   if(dragging!=null){
    dragging=null;guideX=null;guideY=null;Capture=false;Cursor=Cursors.Default;
    app.Save();Render();
   }
  }

  void ShowZoneContextMenu(Zone z,Point loc){
   var menu=new ContextMenuStrip();
   var matMenu=new ToolStripMenuItem(Ui.Text("切换材质","Visual Material"));
   foreach(var key in ZoneStyles.All){
    string k=key;
    var mi=new ToolStripMenuItem(ZoneStyles.DisplayName(k)){Checked=(ZoneStyles.Normalize(z.Style)==k)};
    mi.Click+=delegate{app.PushUndo();z.Style=k;z.Normalize();app.Save();Render();};
    matMenu.DropDownItems.Add(mi);
   }
   menu.Items.Add(matMenu);

   var borderless=new ToolStripMenuItem(Ui.Text("无边框模式","Borderless")){Checked=(z.BorderWidth==0)};
   borderless.Click+=delegate{app.PushUndo();z.BorderWidth=z.BorderWidth==0?1:0;app.Save();Render();};
   menu.Items.Add(borderless);

   var shadowItem=new ToolStripMenuItem(Ui.Text("标题文字阴影","Title Shadow")){Checked=z.TitleShadow};
   shadowItem.Click+=delegate{app.PushUndo();z.TitleShadow=!z.TitleShadow;app.Save();Render();};
   menu.Items.Add(shadowItem);

   var lockItem=new ToolStripMenuItem(Ui.Text("锁定位置","Lock Position")){Checked=z.Locked};
   lockItem.Click+=delegate{app.PushUndo();z.Locked=!z.Locked;app.Save();Render();};
   menu.Items.Add(lockItem);

   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add(Ui.Text("复制此分区","Duplicate Zone"),null,delegate{
    app.PushUndo();
    var copy=z.Clone(false);
    copy.Name=z.Name+Ui.Text(" 副本"," Copy");
    copy.X=Math.Min(1-copy.W,copy.X+0.03);copy.Y=Math.Min(1-copy.H,copy.Y+0.03);
    copy.Normalize();app.Layout.Zones.Add(copy);app.SelectSingle(copy);app.Save();Render();
   });
   menu.Items.Add(Ui.Text("打开详细设置","Open Settings"),null,delegate{app.OpenEditor();});

   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add(Ui.Text("删除此分区","Delete Zone"),null,delegate{
    app.PushUndo();app.Layout.Zones.Remove(z);
    app.SelectSingle(app.Layout.Zones.Count>0?app.Layout.Zones[0]:null);
    app.Save();Render();
   });
   menu.Closed+=delegate{BeginInvoke((Action)delegate{menu.Dispose();});};
   menu.Show(this,loc);
  }

  protected override void OnMouseDoubleClick(MouseEventArgs e){
   base.OnMouseDoubleClick(e);
   if(Editing&&app.Layout.DoubleClickOpensSettings&&app.Selected!=null)app.OpenEditor();
  }
 }
}
