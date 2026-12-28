using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopZones {
 // Dedicated 12px right-edge scrollbar rail (physically separate from Content so it NEVER overpaints children)
 internal class SlimScrollRail:Control {
  readonly SmoothScrollPanel owner;
  bool dragging;
  int dragStartY, dragStartScroll;
  internal SlimScrollRail(SmoothScrollPanel scrollPanel){
   owner=scrollPanel;
   Width=IosTheme.S(12);
   BackColor=IosTheme.CanvasBg;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
  }
  RectangleF ThumbRect(){
   int max=owner.MaxScroll;
   if(max<=0||owner.Content.Height<=0)return RectangleF.Empty;
   float trackH=Math.Max(20f,Height-IosTheme.Sf(16f));
   float ratio=(float)owner.ViewportHeight/owner.Content.Height;
   float thumbH=Math.Max(IosTheme.Sf(34f),trackH*ratio);
   float travel=Math.Max(1f,trackH-thumbH);
   float top=IosTheme.Sf(8f)+travel*((float)owner.ScrollY/max);
   float w=IosTheme.Sf(5f);
   return new RectangleF((Width-w)/2f,top,w,thumbH);
  }
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   var thumb=ThumbRect();
   if(!thumb.IsEmpty&&RectangleF.Inflate(thumb,6,6).Contains(e.Location)){
    dragging=true;dragStartY=e.Y;dragStartScroll=owner.ScrollY;Capture=true;Invalidate();
   }
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(!dragging)return;
   var thumb=ThumbRect();
   float trackH=Math.Max(20f,Height-IosTheme.Sf(16f));
   float travel=Math.Max(1f,trackH-thumb.Height);
   owner.ScrollY=dragStartScroll+(int)Math.Round((e.Y-dragStartY)*(owner.MaxScroll/travel));
  }
  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);
   if(dragging){dragging=false;Capture=false;Invalidate();}
  }
  protected override void OnPaint(PaintEventArgs e){
   using(var bg=new SolidBrush(IosTheme.CanvasBg))e.Graphics.FillRectangle(bg,ClientRectangle);
   var thumb=ThumbRect();
   if(thumb.IsEmpty)return;
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   using(var p=IosTheme.RoundedRect(thumb,thumb.Width/2f))
   using(var b=new SolidBrush(Color.FromArgb(dragging?130:70,24,24,27)))e.Graphics.FillPath(b,p);
  }
 }

 // Clip parent painting to the space outside child windows.
 internal class ClipPanel:Panel {
  protected override CreateParams CreateParams {
   get{
    var p=base.CreateParams;
    p.Style|=0x02000000; // WS_CLIPCHILDREN
    return p;
   }
  }
 }

 // Only move content inside the viewport, leaving the scroll rail fixed.
 internal class SmoothScrollPanel:ClipPanel {
  // During a scroll burst present a single clipped image of the live controls.
  // The real controls track the same offset underneath for focus and hit testing.
  sealed class ScrollLayer:Control {
   Bitmap image;
   Graphics canvas;
   IntPtr source;
   bool failed;
   int offset;
   internal ScrollLayer(){
    Visible=false;Dock=DockStyle.Fill;TabStop=false;
    SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
   }
   internal bool Present(Control content,int y){
    if(failed)return false;
    if(image!=null&&image.Size!=content.Size)ClearFrame();
    if(image==null){
     // Bound transient memory. Very large pages can use native scrolling.
     if(content.Width<=0||content.Height<=0||(long)content.Width*content.Height>8000000)return false;
     try{
      image=new Bitmap(content.Width,content.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
      canvas=Graphics.FromImage(image);
      source=canvas.GetHdc();
      // WM_PRINT paints even the clipped children. Keep the compatible DC
      // only for this gesture so each frame is one viewport-sized blit.
      Native.SendMessage(content.Handle,0x0317,source,new IntPtr(0x1e));
     }catch(ArgumentException){return Fallback();}
     catch(OutOfMemoryException){return Fallback();}
     catch(ExternalException){return Fallback();}
    }
    offset=y;
    if(!Visible)Show();
    // Finish moving the underlying HWND before presenting the completed frame.
    const uint moveOnly=0x1|0x4|0x8|0x10|0x100; // NOSIZE | NOZORDER | NOREDRAW | NOACTIVATE | NOCOPYBITS
    if(!Native.SetWindowPos(content.Handle,IntPtr.Zero,content.Left,-y,0,0,moveOnly))return Fallback();
    // Let WM_PAINT coalesce successive wheel messages before a single BitBlt.
    Invalidate();
    if(failed)return Fallback();
    return true;
   }
   bool Fallback(){ClearFrame();failed=true;return false;}
   internal void ClearFrame(){
    failed=false;
    if(image==null)return;
    Hide();FreeImage();
   }
   void FreeImage(){
    if(source!=IntPtr.Zero){canvas.ReleaseHdc(source);source=IntPtr.Zero;}
    if(canvas!=null){canvas.Dispose();canvas=null;}
    if(image!=null){image.Dispose();image=null;}
   }
   protected override void OnPaint(PaintEventArgs e){
    if(source==IntPtr.Zero)return;
    var dc=e.Graphics.GetHdc();
    try{failed=!Native.BitBlt(dc,0,0,Width,Height,source,0,offset,0xCC0020);}
    finally{e.Graphics.ReleaseHdc(dc);}
   }
   protected override void WndProc(ref Message m){
    if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
    base.WndProc(ref m);
   }
   protected override void Dispose(bool disposing){
    if(disposing)FreeImage();
    base.Dispose(disposing);
   }
  }
  readonly ScrollLayer layer=new ScrollLayer();
  internal void ReleaseFrame(){
   if(layer.Visible&&Content.Visible&&!Content.IsDisposed&&Content.IsHandleCreated){
    // The snapshot moved the children with SWP_NOREDRAW. Repaint only the
    // newly visible strip of real controls before handing off the frame.
    Content.Invalidate(new Rectangle(0,scrollY,ViewportWidth,ViewportHeight),true);
   }
   layer.ClearFrame();
  }
  internal readonly ClipPanel Viewport;
  internal readonly ClipPanel Content;
  readonly SlimScrollRail rail;
  int scrollY;
  readonly Timer wheelTimer=new Timer{Interval=15};
  double targetY;
  long wheelTime;

  internal SmoothScrollPanel(){
   DoubleBuffered=true;
   wheelTimer.Tick+=delegate{
    long now=Stopwatch.GetTimestamp();
    double elapsed=(now-wheelTime)/(double)Stopwatch.Frequency;
    wheelTime=now;
    double remaining=targetY-scrollY;
    int next=(int)Math.Round(targetY-remaining*Math.Exp(-elapsed*26));
    if(next==scrollY||Math.Abs(next-targetY)<1.5){next=(int)Math.Round(targetY);wheelTimer.Stop();}
    MoveContent(next);
   };
   BackColor=IosTheme.CanvasBg;
   Viewport=new ClipPanel{Dock=DockStyle.Fill,BackColor=IosTheme.CanvasBg};
   Content=new ClipPanel{BackColor=IosTheme.CanvasBg,Location=new Point(0,0)};
   rail=new SlimScrollRail(this){Dock=DockStyle.Right};
   Viewport.Controls.Add(Content);
   Viewport.Controls.Add(layer);
   layer.BringToFront();
   Controls.Add(Viewport);
   Controls.Add(rail);
   Resize+=delegate{ClampScroll();rail.Invalidate();};
  }

  internal int ViewportWidth {get{return Math.Max(100,Viewport.Width);}}
  internal int ViewportHeight {get{return Math.Max(100,Viewport.Height);}}

  internal int ScrollY {
   get{return scrollY;}
   set{wheelTimer.Stop();MoveContent(value);targetY=scrollY;}
  }
  void MoveContent(int value){
    int max=MaxScroll;
    int next=Math.Max(0,Math.Min(max,value));
    if(next==scrollY)return;
    scrollY=next;
    var editor=Visible&&IsHandleCreated?FindForm() as Editor:null;
    if(editor==null||!editor.BeginScrollFrame()||!layer.Present(Content,next))
     Content.Top=-next;
    rail.Invalidate();
  }

  internal int MaxScroll {get{return Math.Max(0,Content.Height-ViewportHeight);}}

  internal void ClampScroll(){
   ReleaseFrame();
   int max=MaxScroll;
   targetY=Math.Min(max,targetY);
   if(scrollY>max)scrollY=max;
   if(scrollY<0)scrollY=0;
   Content.Top=-scrollY;
   rail.Invalidate();
  }

  internal void StopScrolling(){
   wheelTimer.Stop();
   targetY=scrollY;
  }
  internal void HandleWheel(int delta){
   if(MaxScroll<=0||delta==0)return;
   if(!wheelTimer.Enabled){targetY=scrollY;wheelTime=Stopwatch.GetTimestamp();}
   else if((targetY-scrollY)*delta>0)targetY=scrollY; // cancel inertia when changing direction
   targetY=Math.Max(0,Math.Min(MaxScroll,targetY-IosTheme.S(58)*(delta/120.0)));
   if(!SystemInformation.IsMenuAnimationEnabled||SystemInformation.TerminalServerSession||Math.Abs(delta)<120)
    ScrollY=(int)Math.Round(targetY);
   else wheelTimer.Start();
  }
  protected override void Dispose(bool disposing){
   if(disposing)wheelTimer.Dispose();
   base.Dispose(disposing);
  }
 }

 internal class PreviewCanvas:Control {
  readonly Controller app;
  readonly Action onSelectionChanged;
  readonly Action onGeometryChanged;
  Zone dragging;
  Point start;
  Rectangle initial;
  bool resize;
  int? guideX, guideY;

  internal PreviewCanvas(Controller controller,Action selectionChanged,Action geometryChanged){
   app=controller;onSelectionChanged=selectionChanged;onGeometryChanged=geometryChanged;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
  }

  Screen ActiveScreen(){
   var t=app.ActiveTargets().FirstOrDefault();
   if(t!=null){
    var match=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==t.ScreenName);
    if(match!=null)return match;
   }
   return Screen.PrimaryScreen;
  }

  internal static void DrawSimulatedWallpaper(Graphics g,Rectangle canvas){
   // Bright, airy macOS-inspired daylight sky & soft horizon gradient (no dark gray!)
   using(var wp=new LinearGradientBrush(canvas,Color.FromArgb(148,196,245),Color.FromArgb(238,224,218),128f)){
    var cb=new ColorBlend(3){
     Colors=new[]{Color.FromArgb(132,188,244),Color.FromArgb(196,220,246),Color.FromArgb(242,226,216)},
     Positions=new[]{0f,0.58f,1f}
    };
    wp.InterpolationColors=cb;
    g.FillRectangle(wp,canvas);
   }
   var glowRect=new Rectangle(canvas.X+canvas.Width/5,canvas.Y-canvas.Height/3,canvas.Width*2/3,canvas.Height);
   using(var gp=new GraphicsPath()){
    gp.AddEllipse(glowRect);
    using(var gb=new PathGradientBrush(gp)){
     gb.CenterColor=Color.FromArgb(95,255,252,244);
     gb.SurroundColors=new[]{Color.FromArgb(0,255,252,244)};
     g.FillPath(gb,gp);
    }
   }
   int tbH=Math.Max(6,canvas.Height/15);
   using(var tb=new SolidBrush(Color.FromArgb(52,255,255,255)))g.FillRectangle(tb,canvas.X,canvas.Bottom-tbH,canvas.Width,tbH);
  }

  internal static void DrawSimulatedScreen(Graphics g,Controller app,Screen screen,Rectangle canvas,bool interactiveHandles,int? guideX=null,int? guideY=null){
   using(var cp=IosTheme.RoundedRect(canvas,IosTheme.Sf(8f))){
    var st=g.Save();
    g.SetClip(cp);
    DrawSimulatedWallpaper(g,canvas);

    float previewScale=Math.Max(0.08f,(float)canvas.Width/Math.Max(1,screen.Bounds.Width));
    for(int pass=0;pass<2;pass++){
     foreach(var z in app.Layout.Zones){
      if(z.ScreenName!=screen.DeviceName)continue;
      bool isCollapsedCap=!z.Hidden&&z.UsesCapsuleWindow(app.Layout.HostedDesktopMode)&&z.Collapsed;
      if((pass==0&&isCollapsedCap)||(pass==1&&!isCollapsedCap))continue;
      var r=new Rectangle(
       canvas.X+(int)Math.Round(z.X*canvas.Width),
       canvas.Y+(int)Math.Round(z.Y*canvas.Height),
       Math.Max(10,(int)Math.Round(z.W*canvas.Width)),
       Math.Max(8,(int)Math.Round(z.H*canvas.Height)));
      float zTitlePx=Math.Max(4.5f*IosTheme.DpiScale,z.TitleSize*previewScale);
      Rectangle dummyLbl;
      var frameR=Overlay.ComputeZoneFrame(g,z,r,previewScale,zTitlePx,out dummyLbl);
      bool sel=app.IsSelected(z);
      if(z.Hidden){
       using(var hp=Overlay.Rounded(frameR,Math.Max(2f,z.Radius*previewScale)))
       using(var pen=new Pen(sel?IosTheme.Accent:Color.FromArgb(145,80,95,120),sel?1.5f:1f)){
        pen.DashStyle=DashStyle.Dash;g.DrawPath(pen,hp);
       }
       using(var f=IosTheme.F(8.5f))
       using(var b=new SolidBrush(Color.FromArgb(180,60,70,90)))
       using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})
        g.DrawString(z.Name,f,b,frameR,sf);
       continue;
      }
      if(isCollapsedCap){
       using(var hp=Overlay.Rounded(frameR,Math.Max(2f,z.Radius*previewScale)))
       using(var pen=new Pen(sel?IosTheme.Accent:Color.FromArgb(125,47,111,237),sel?1.3f:1f)){
        pen.DashStyle=DashStyle.Dash;g.DrawPath(pen,hp);
       }
       bool isIcon=CapsuleStyles.Normalize(z.CapsuleStyle)==CapsuleStyles.Icon;
       var cr=CapsuleRect(z,canvas,screen);
       int ch=cr.Height;
       float cRad=(CapsuleCorners.Normalize(z.CapsuleCorner)==CapsuleCorners.Square)
        ?Math.Max(1.5f,2f*previewScale)
        :(isIcon?Math.Min(16f*previewScale,z.Radius*previewScale):(ch/2f));
       Effects.DrawZoneSurface(g,z,cr,cRad,previewScale,interactiveHandles,sel,null,canvas.Size,null,false,true);
       if(sel||(z.BorderWidth>0&&z.BorderAlpha>0)){
        var bCol=sel?IosTheme.Accent:Color.FromArgb(Math.Max(0,Math.Min(255,z.BorderAlpha)),255,255,255);
        float bW=sel?Math.Max(1.4f,1.6f*IosTheme.DpiScale):Math.Max(0.8f,z.BorderWidth*previewScale);
        using(var bp=Overlay.Rounded(cr,Math.Max(1f,cRad)))
        using(var bPen=new Pen(bCol,bW))
         g.DrawPath(bPen,bp);
       }
       float capFontPt=Math.Max(5.5f,Math.Min(8.5f,ch*0.42f/IosTheme.DpiScale));
       Color fgC=Color.FromArgb(245,z.TextR,z.TextG,z.TextB);
       if(isIcon){
        if(z.ShowCapsuleIcon){
         float icoS=Math.Max(6f,ch*0.36f);
         CapsuleIcons.Draw(g,z.CapsuleIcon,new RectangleF(cr.X+(cr.Width-icoS)*0.5f,cr.Y+Math.Max(2f,ch*0.14f),icoS,icoS),fgC,previewScale);
        }
        using(var pf=IosTheme.F(capFontPt,FontStyle.Bold))
        using(var pb=new SolidBrush(fgC))
        using(var psf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
         int yTop=z.ShowCapsuleIcon?(cr.Y+(int)Math.Round(ch*0.52)):cr.Y;
         var tr=new Rectangle(cr.X+2,yTop,Math.Max(8,cr.Width-4),Math.Max(8,cr.Bottom-yTop-1));
         g.DrawString(z.Name,pf,pb,tr,psf);
        }
       }else{
        int padT=Math.Max(3,ch/4);
        int textLeft=cr.X+padT;
        if(z.ShowCapsuleIcon){
         float icoS=Math.Max(6f,ch*0.44f);
         CapsuleIcons.Draw(g,z.CapsuleIcon,new RectangleF(cr.X+padT,cr.Y+(cr.Height-icoS)*0.5f,icoS,icoS),fgC,previewScale);
         textLeft+=(int)Math.Ceiling(icoS)+Math.Max(2,padT/2);
        }
        using(var pf=IosTheme.F(capFontPt,FontStyle.Bold))
        using(var pb=new SolidBrush(fgC))
        using(var psf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
         var tr=new Rectangle(textLeft,cr.Y,Math.Max(8,cr.Right-padT-textLeft),cr.Height);
         g.DrawString(z.Name,pf,pb,tr,psf);
        }
       }
       continue;
      }
      Overlay.DrawZone(g,z,r,previewScale,interactiveHandles,sel,zTitlePx,z.TitleFont,null,canvas.Size);
     }
    }

    if(interactiveHandles&&app.Layout.ShowGuides){
     using(var gp=new Pen(Color.FromArgb(220,47,111,237),1.2f)){
      gp.DashStyle=DashStyle.Dash;
      if(guideX.HasValue)g.DrawLine(gp,guideX.Value,canvas.Top,guideX.Value,canvas.Bottom);
      if(guideY.HasValue)g.DrawLine(gp,canvas.Left,guideY.Value,canvas.Right,guideY.Value);
     }
    }
    g.Restore(st);
    using(var border=new Pen(Color.FromArgb(34,0,0,0),1f))g.DrawPath(border,cp);
   }
  }

  internal static Rectangle CapsuleRect(Zone z,Rectangle canvas,Screen screen){
   float previewScale=Math.Max(0.08f,(float)canvas.Width/Math.Max(1,screen.Bounds.Width));
   double cxRatio=z.CapsuleX>=0?z.CapsuleX:z.X, cyRatio=z.CapsuleY>=0?z.CapsuleY:z.Y;
   bool isIcon=CapsuleStyles.Normalize(z.CapsuleStyle)==CapsuleStyles.Icon;
   string cLen=CapsuleLengths.Normalize(z.CapsuleLength);
   int baseW, baseH;
   if(isIcon){
    baseW=(cLen==CapsuleLengths.Short)?64:(cLen==CapsuleLengths.Long?102:72);
    baseH=72;
   }else{
    baseW=(cLen==CapsuleLengths.Short)?118:(cLen==CapsuleLengths.Long?246:172);
    baseH=38;
   }
   int cw=Math.Max(isIcon?16:28,(int)Math.Round(baseW*previewScale));
   int ch=Math.Max(isIcon?16:12,(int)Math.Round(baseH*previewScale));
   int px=canvas.X+(int)Math.Round(cxRatio*canvas.Width);
   int py=canvas.Y+(int)Math.Round(cyRatio*canvas.Height);
   px=Math.Max(canvas.Left,Math.Min(canvas.Right-cw,px));
   py=Math.Max(canvas.Top,Math.Min(canvas.Bottom-ch,py));
   return new Rectangle(px,py,cw,ch);
  }

  internal static Zone HitTestSimulatedZone(Controller app,Screen screen,Rectangle canvas,Point pt,out bool hitFrame){
   hitFrame=false;
   if(app==null||app.Layout==null||screen==null||!canvas.Contains(pt))return null;
   for(int i=app.Layout.Zones.Count-1;i>=0;i--){
    var z=app.Layout.Zones[i];
    if(z.ScreenName!=screen.DeviceName||z.Hidden)continue;
    if(z.UsesCapsuleWindow(app.Layout.HostedDesktopMode)&&z.Collapsed){
     var cr=CapsuleRect(z,canvas,screen);
     if(Rectangle.Inflate(cr,3,3).Contains(pt)){hitFrame=false;return z;}
    }
   }
   for(int i=app.Layout.Zones.Count-1;i>=0;i--){
    var z=app.Layout.Zones[i];
    if(z.ScreenName!=screen.DeviceName)continue;
    var r=new Rectangle(
     canvas.X+(int)Math.Round(z.X*canvas.Width),
     canvas.Y+(int)Math.Round(z.Y*canvas.Height),
     Math.Max(16,(int)Math.Round(z.W*canvas.Width)),
     Math.Max(14,(int)Math.Round(z.H*canvas.Height)));
    if(Rectangle.Inflate(r,3,8).Contains(pt)){hitFrame=true;return z;}
   }
   return null;
  }

  Rectangle CanvasRect(){
   var s=ActiveScreen();
   int pad=0;
   int availW=Math.Max(60,Width-2*pad);
   int availH=Math.Max(40,Height-2*pad);
   double aspect=(double)s.WorkingArea.Width/Math.Max(1,s.WorkingArea.Height);
   int w=availW, h=(int)Math.Round(w/aspect);
   if(h>availH){h=availH;w=(int)Math.Round(h*aspect);}
   return new Rectangle((Width-w)/2,(Height-h)/2,Math.Max(40,w),Math.Max(30,h));
  }

  Rectangle ZoneRect(Zone z,Rectangle canvas){
   return new Rectangle(
    canvas.X+(int)Math.Round(z.X*canvas.Width),
    canvas.Y+(int)Math.Round(z.Y*canvas.Height),
    Math.Max(16,(int)Math.Round(z.W*canvas.Width)),
    Math.Max(14,(int)Math.Round(z.H*canvas.Height)));
  }

  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   using(var bg=new SolidBrush(IosTheme.CardBg))g.FillRectangle(bg,ClientRectangle);
   try{DrawSimulatedScreen(g,app,ActiveScreen(),CanvasRect(),true,guideX,guideY);}catch{}
  }

  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
   var canvas=CanvasRect();var screen=ActiveScreen();
   bool hitFrame;
   var z=HitTestSimulatedZone(app,screen,canvas,e.Location,out hitFrame);
   if(z==null)return;
   var r=ZoneRect(z,canvas);
   if((ModifierKeys&Keys.Control)==Keys.Control){app.ToggleSelection(z);Invalidate();if(onSelectionChanged!=null)onSelectionChanged();return;}
   if(!app.IsSelected(z)||app.ActiveTargets().Count>1){app.SelectSingle(z);if(onSelectionChanged!=null)onSelectionChanged();}
   if(hitFrame&&!z.Locked){app.PushUndo();dragging=z;start=e.Location;initial=r;resize=e.X>=r.Right-IosTheme.S(12)&&e.Y>=r.Bottom-IosTheme.S(12);Capture=true;Cursor=resize?Cursors.SizeNWSE:Cursors.SizeAll;}
   Invalidate();
  }

  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);if(dragging==null)return;
   var canvas=CanvasRect();int dx=e.X-start.X,dy=e.Y-start.Y;var r=initial;
   if(resize){r.Width=Math.Max(20,Math.Min(canvas.Right-r.X,r.Width+dx));r.Height=Math.Max(16,Math.Min(canvas.Bottom-r.Y,r.Height+dy));}
   else{r.X=Math.Max(canvas.Left,Math.Min(canvas.Right-r.Width,r.X+dx));r.Y=Math.Max(canvas.Top,Math.Min(canvas.Bottom-r.Height,r.Y+dy));}
   guideX=null;guideY=null;
   if(app.Layout.ShowGuides){
    int tol=IosTheme.S(5);int midX=canvas.Left+canvas.Width/2,midY=canvas.Top+canvas.Height/2;
    if(!resize){if(Math.Abs((r.Left+r.Width/2)-midX)<=tol){r.X=midX-r.Width/2;guideX=midX;}if(Math.Abs((r.Top+r.Height/2)-midY)<=tol){r.Y=midY-r.Height/2;guideY=midY;}}
    var screen=ActiveScreen();
    foreach(var other in app.Layout.Zones){
     if(other==dragging||other.ScreenName!=screen.DeviceName)continue;var o=ZoneRect(other,canvas);
     if(!guideX.HasValue){if(!resize){if(Math.Abs(r.Left-o.Left)<=tol){r.X=o.Left;guideX=o.Left;}else if(Math.Abs(r.Right-o.Right)<=tol){r.X=o.Right-r.Width;guideX=o.Right;}else if(Math.Abs(r.Left-o.Right)<=tol){r.X=o.Right;guideX=o.Right;}else if(Math.Abs(r.Right-o.Left)<=tol){r.X=o.Left-r.Width;guideX=o.Left;}}else if(Math.Abs(r.Right-o.Right)<=tol){r.Width=Math.Max(20,o.Right-r.Left);guideX=o.Right;}}
     if(!guideY.HasValue){if(!resize){if(Math.Abs(r.Top-o.Top)<=tol){r.Y=o.Top;guideY=o.Top;}else if(Math.Abs(r.Bottom-o.Bottom)<=tol){r.Y=o.Bottom-r.Height;guideY=o.Bottom;}else if(Math.Abs(r.Top-o.Bottom)<=tol){r.Y=o.Bottom;guideY=o.Bottom;}else if(Math.Abs(r.Bottom-o.Top)<=tol){r.Y=o.Top-r.Height;guideY=o.Top;}}else if(Math.Abs(r.Bottom-o.Bottom)<=tol){r.Height=Math.Max(16,o.Bottom-r.Top);guideY=o.Bottom;}}
    }
   }
   dragging.X=(r.X-canvas.X)/(double)canvas.Width;dragging.Y=(r.Y-canvas.Y)/(double)canvas.Height;
   dragging.W=r.Width/(double)canvas.Width;dragging.H=r.Height/(double)canvas.Height;
   dragging.Normalize();app.ScheduleRender();Invalidate();
  }

  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);
   if(dragging!=null){dragging=null;guideX=null;guideY=null;Capture=false;Cursor=Cursors.Default;app.FlushRender();app.Save();Invalidate();if(onGeometryChanged!=null)onGeometryChanged();}
  }
 }

 internal class AppearanceMiniPreview:Control {
  readonly Controller app;
  readonly Action onSelectionChanged;
  internal AppearanceMiniPreview(Controller controller,Action selectionChanged=null){
   app=controller;onSelectionChanged=selectionChanged;DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
  }
  Screen ActiveScreen(){
   var t=app.ActiveTargets().FirstOrDefault();
   if(t!=null){
    var match=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==t.ScreenName);
    if(match!=null)return match;
   }
   return Screen.PrimaryScreen;
  }
  internal Rectangle CanvasRect(){
   var screen=ActiveScreen();
   double aspect=(double)screen.WorkingArea.Width/Math.Max(1,screen.WorkingArea.Height);
   int w=Math.Max(40,Width-1), h=(int)Math.Round(w/aspect);
   if(h>Height-1){h=Math.Max(30,Height-1);w=(int)Math.Round(h*aspect);}
   return new Rectangle((Width-w)/2,(Height-h)/2,w,h);
  }
  internal bool SelectAt(Point pt,bool toggleMulti){
   bool hitFrame;
   var z=PreviewCanvas.HitTestSimulatedZone(app,ActiveScreen(),CanvasRect(),pt,out hitFrame);
   if(z==null)return false;
   if(toggleMulti)app.ToggleSelection(z);
   else if(!app.IsSelected(z)||app.ActiveTargets().Count>1)app.SelectSingle(z);
   else return true;
   Invalidate();
   if(onSelectionChanged!=null)onSelectionChanged();
   return true;
  }
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(e.Button!=MouseButtons.Left)return;
   SelectAt(e.Location,(ModifierKeys&Keys.Control)==Keys.Control);
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   bool hitFrame;
   var hit=PreviewCanvas.HitTestSimulatedZone(app,ActiveScreen(),CanvasRect(),e.Location,out hitFrame);
   var target=hit!=null?Cursors.Hand:Cursors.Default;
   if(Cursor!=target)Cursor=target;
  }
  protected override void OnMouseLeave(EventArgs e){
   base.OnMouseLeave(e);
   if(Cursor!=Cursors.Default)Cursor=Cursors.Default;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   using(var bg=new SolidBrush(IosTheme.CardBg))g.FillRectangle(bg,ClientRectangle);
   try{PreviewCanvas.DrawSimulatedScreen(g,app,ActiveScreen(),CanvasRect(),true);}catch{}
  }
 }

 internal class Editor:Form, IMessageFilter {
  readonly Controller app;
  bool loading, wpSampled, undoPushedForDrag, wheelHooked;
  int activePage=0, lastClickedZoneIndex=-1;
  readonly System.Windows.Forms.Timer dpiRelayoutTimer=new System.Windows.Forms.Timer{Interval=1000};
  readonly Timer scrollSettled=new Timer{Interval=300};
  readonly Timer resizeSettled=new Timer{Interval=215};
  internal bool InMotion {get{return scrolling||interactiveResize;}}
  bool scrolling,interactiveResize,layoutDeferred;

  Panel sidebar, mainPane, topDragBar;
  SidebarSearchBox searchBox;
  Label statusLabel, headerTitle, headerSubtitle, headerBadge;
  IosButton undoBtn, redoBtn;
  readonly List<IosSidebarItem> navItems=new List<IosSidebarItem>();
  readonly Panel[] pages=new Panel[6];
  readonly SmoothScrollPanel[] scrollers=new SmoothScrollPanel[6];

  // Page 0: Zones & Layout
  PreviewCanvas preview;
  Action layoutZonePreview;
  IosButton p0ToggleHiddenBtn, p0DupBtn, p0SelAllBtn, p0RemoveBtn;
  Panel zoneListHost;
  IosCard p0SingleCard, p0MultiCard;
  CleanTextBox nameBox, subtitleBox;
  CleanDropdown screenBox, batchScreenBox;
  StableNumeric xBox, yBox, wBox, hBox;
  sealed class CapsuleIconBtn:Control {
   internal readonly string Key;
   bool selected, hover;
   internal bool Selected {get{return selected;}set{if(selected!=value){selected=value;Invalidate();}}}
   internal CapsuleIconBtn(string key,string tip,ToolTip tt){
    Key=key;
    Size=new Size(IosTheme.S(28),IosTheme.S(28));
    Cursor=Cursors.Hand;
    DoubleBuffered=true;
    SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
    BackColor=Color.Transparent;
    if(tt!=null)tt.SetToolTip(this,tip);
   }
   protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
   protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    var r=new RectangleF(1f,1f,Width-2.5f,Height-2.5f);
    using(var p=IosTheme.RoundedRect(r,IosTheme.Sf(7f))){
     Color fill=selected?Color.FromArgb(26,47,111,237):(hover?Color.FromArgb(14,0,0,0):Color.FromArgb(250,251,253));
     using(var b=new SolidBrush(fill))g.FillPath(b,p);
     Color border=selected?IosTheme.Accent:(hover?Color.FromArgb(90,0,0,0):IosTheme.Border);
     using(var pen=new Pen(border,selected?1.5f:1f))g.DrawPath(pen,p);
    }
    float inset=IosTheme.Sf(6f);
    var ir=new RectangleF(inset,inset,Width-inset*2f,Height-inset*2f);
    CapsuleIcons.Draw(g,Key,ir,selected?IosTheme.Accent:IosTheme.TextPrimary,IosTheme.DpiScale,0.95f);
   }
  }

  IosSwitch lockSwitch, hideZoneSwitch, collapsedSwitch, showCapsuleIconSwitch, capsuleLockSwitch, autoCollapseSwitch;
  IosSegment zoneModeSeg, capsuleStyleSeg, capsuleCornerSeg, capsuleLengthSeg, capsuleSnapSeg, expandFollowSeg, expandTriggerSeg, contentViewSeg;
  readonly List<CapsuleIconBtn> capsuleIconBtns=new List<CapsuleIconBtn>();
  readonly ToolTip iconToolTip=new ToolTip{InitialDelay=220,ReshowDelay=100};
  Panel portalGroupPanel, portalFolderRow, portalStyleRow, portalShapeRow, portalShowIconRow, portalIconPickerRow, portalCollapseRow, portalFollowRow, portalDragRow, portalCapsuleLockRow, portalInteractRow, portalAutoCollapseRow;
  Label portalPathSubLabel;
  Label multiBadgeLabel;

  // Page 1: Appearance & Glass
  Panel p1StickyHost;
  IosCard p1StickyCard;
  FlowLayoutPanel p1PillBar;
  AppearanceMiniPreview miniPreview;
  Panel p1PresetGrid, p1WpGrid, p1StyleGrid;
  Label wpHintLabel;
  readonly Dictionary<string,SelectableOptionCard> styleCards=new Dictionary<string,SelectableOptionCard>();
  readonly List<SelectableOptionCard> presetCards=new List<SelectableOptionCard>();
  readonly List<SelectableOptionCard> wpCards=new List<SelectableOptionCard>();
  IosColorSwatch fillSwatch, textSwatch;
  IosSlider alphaSlider, blurSlider, radiusSlider, borderAlphaSlider, titleSizeSlider, headerExtraSlider, titleAlphaSlider;
  StableNumeric alphaBox, blurBox, radiusBox, borderAlphaBox, titleSizeBox, headerExtraBox, titleAlphaBox;
  IosButton customImgPickBtn, customImgClearBtn;
  IosSegment borderWidthSeg, titleStyleSeg, titleAlignSeg, taskbarModeSeg;
  IosSwitch shadowSwitch, showTitleSwitch, boldSwitch, titleShadowSwitch, taskbarSwitch, taskbarStateEnSwitch, taskbarLineSwitch, taskbarPeekSwitch;
  IosButton tbInstallBtn, tbEditCfgBtn, tbResetBtn, tbReloadBtn, tbOpenDirBtn;
  Label tbInstallStatusLbl;
  IosColorSwatch tbColorSwatch;
  IosSlider tbAlphaSlider, tbBlurSlider;
  StableNumeric tbAlphaBox, tbBlurBox;
  readonly Dictionary<string,IosButton> tbStateBtns=new Dictionary<string,IosButton>();
  string activeTaskbarStateKey="desktop";
  CleanDropdown fontBox;

  // Page 2: Profiles & Templates
  CleanTextBox profileNameBox;
  Panel profileListHost, tplGridHost;
  readonly List<SelectableOptionCard> tplCards=new List<SelectableOptionCard>();
  IosSwitch autoMonitorSwitch;
  IosSegment schedule;
  IosButton inboxButton;

  // Page 3: Desktop Interaction
  IosSwitch snapSwitch, guidesSwitch, dblClickSwitch, dblBlankHideSwitch;
  IosSegment dblBlankHideModeSeg;

  // Page 4: Global Shortcuts (6 customizable actions)
  readonly List<Action> hotkeySyncActions=new List<Action>();
  string activeHotkeyId;

  // Page 5: General & Performance
  IosSegment langSeg, backdropSeg;
  IosSwitch startupSwitch, trimOnCloseSwitch;
  Label memMetricLabel;
  Control maxBtn;
  bool isFullScreen,restoreMaximized;
  bool isMaximized {get{return WindowState==FormWindowState.Maximized;}}
  bool? rounded;
  Rectangle restoreBounds;
  [StructLayout(LayoutKind.Sequential)]
  struct WindowLimits {public Native.POINT reserved,maxSize,maxPosition,minTrack,maxTrack;}

  // Leave managed sizing borderless. AdjustWindowRect would otherwise add a
  // second caption and frame to the saved bounds after every restore.
  void EnableNativeFrame(){
   int style=Native.GetWindowLong(Handle,-16);
   if((style&0x00CF0000)==0x00CF0000)return;
   Native.SetWindowLong(Handle,-16,style|0x00CF0000);
   Native.SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x37);
  }

  internal int ActivePageIndex {get{return activePage;}}

  // Publish parent and child HWNDs as a single frame during native restore.
  // DoubleBuffered alone only covers the form's own client area.
  internal const int CompositedStyle=0x02000000;
  protected override CreateParams CreateParams {
   get{
    var p=base.CreateParams;
    p.ExStyle|=CompositedStyle; // WS_EX_COMPOSITED
    return p;
   }
  }

  internal Editor(Controller controller){
   app=controller;
   FormBorderStyle=FormBorderStyle.None;
   DoubleBuffered=true;
   Text=Ui.Text("DesktopZones · 设置","DesktopZones · Settings");
   StartPosition=FormStartPosition.CenterScreen;
   AutoScaleMode=AutoScaleMode.None;
   using(var g=CreateGraphics())IosTheme.DpiScale=Math.Max(1f,g.DpiX/96f);

   var work=Screen.PrimaryScreen.WorkingArea;
   MinimumSize=MinimumForWorkArea(work,IosTheme.DpiScale);
   Size=new Size(Math.Max(MinimumSize.Width,Math.Min(work.Width-48,IosTheme.S(920))),
    Math.Max(MinimumSize.Height,Math.Min(work.Height-48,IosTheme.S(660))));

   Font=IosTheme.F(13f);
   BackColor=IosTheme.CanvasBg;
   ForeColor=IosTheme.TextPrimary;
   KeyPreview=true;

   BuildShell();
   BuildPage0Zones();
   BuildPage1Appearance();
   BuildPage2Profiles();
   BuildPage3Interaction();
   BuildPage4Shortcuts();
   BuildPage5General();
   scrollSettled.Tick+=delegate{EndScrollFrame();};
   resizeSettled.Tick+=delegate{CommitResize();};

   dpiRelayoutTimer.Tick+=delegate{
    dpiRelayoutTimer.Stop();
    if(IsDisposed)return;
    float currentDpi=Native.WindowDpiScale(Handle);
    if(Math.Abs(currentDpi-IosTheme.DpiScale)>0.02f)app.RecreateEditorForDpi();
   };

   SelectPage(0);
   RefreshAll();
  }

  internal void ScheduleDpiRelayout(){
   dpiRelayoutTimer.Stop();
   dpiRelayoutTimer.Start();
  }

  internal static Size MinimumForWorkArea(Rectangle work,float dpiScale){
   return new Size(Math.Max(1,Math.Min(work.Width,(int)Math.Round(780*dpiScale))),
    Math.Max(1,Math.Min(work.Height,(int)Math.Round(540*dpiScale))));
  }

  Screen ScreenForSelection(){
   var zone=app.ActiveTargets().FirstOrDefault();
   return (zone==null?null:Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==zone.ScreenName))??Screen.PrimaryScreen;
  }

  void FitSettingsWindow(){
   if(isMaximized||isFullScreen||WindowState!=FormWindowState.Normal)return;
   var work=Screen.FromControl(this).WorkingArea;
   MinimumSize=MinimumForWorkArea(work,IosTheme.DpiScale);
   int width=Math.Min(work.Width,Width),height=Math.Min(work.Height,Height);
   Bounds=new Rectangle(Math.Max(work.Left,Math.Min(Left,work.Right-width)),
    Math.Max(work.Top,Math.Min(Top,work.Bottom-height)),width,height);
  }

  protected override void OnHandleCreated(EventArgs e){
   base.OnHandleCreated(e);
   rounded=null;
   SyncWindowChromeState();
   ApplyWindowBackdropTheme();
   if(!wheelHooked){Application.AddMessageFilter(this);wheelHooked=true;}
  }

  internal void ApplyWindowBackdropTheme(){
   string mode=app.Layout!=null?app.Layout.WindowBackdrop:"solid";
   if(IsHandleCreated)Native.ApplyWindowBackdrop(Handle,mode);
   if(mode=="acrylic")Opacity=0.91;
   else if(mode=="mica")Opacity=0.96;
   else Opacity=1.0;
   if(IsHandleCreated)EnableNativeFrame();
  }

  protected override void OnShown(EventArgs e){
   base.OnShown(e);
   if(Screen.AllScreens.Any(s=>s.Bounds.IntersectsWith(Bounds)))FitSettingsWindow();
  }

  protected override void OnVisibleChanged(EventArgs e){
   if(!Visible&&!Disposing&&scrollers[activePage]!=null){FinishMotion();EndResizeGesture();}
   base.OnVisibleChanged(e);
   if(!Visible||!IsHandleCreated)return;
   EnableNativeFrame();
   PerformLayout();
   LayoutPageStack(activePage);
  }

  internal bool BeginScrollFrame(){
   if(!IsHandleCreated||interactiveResize||WindowState==FormWindowState.Minimized)return false;
   scrolling=true;
   scrollSettled.Stop();scrollSettled.Start();
   return true;
  }

  void EndScrollFrame(){
   if(!scrolling)return;
   scrollSettled.Stop();scrolling=false;
   scrollers[activePage].ReleaseFrame();
  }

  void FinishMotion(){
   scrollers[activePage].StopScrolling();
   EndScrollFrame();
  }

  // Keep the native frame tracking the pointer. Reflow the controls once
  // when dragging pauses or ends instead of on every WM_SIZE.
  void CommitResize(){
   resizeSettled.Stop();
   if(!layoutDeferred)return;
   layoutDeferred=false;
   EndScrollFrame();
   ResumeLayout(true);
   if(!Disposing&&Visible)Invalidate(true);
  }

  void EndResizeGesture(){
   interactiveResize=false;
   CommitResize();EndScrollFrame();
  }

  protected override void Dispose(bool disposing){
   if(wheelHooked){Application.RemoveMessageFilter(this);wheelHooked=false;}
   if(disposing){scrollSettled.Dispose();resizeSettled.Dispose();dpiRelayoutTimer.Dispose();}
   base.Dispose(disposing);
  }

  int HitTestResizeEdge(Point pt){
   if(WindowState!=FormWindowState.Normal||isMaximized||isFullScreen)return 0;
   int grip=IosTheme.S(8);
   if(pt.X<0||pt.Y<0||pt.X>Width||pt.Y>Height)return 0;
   bool left=pt.X<=grip, right=pt.X>=Width-grip, top=pt.Y<=grip, bot=pt.Y>=Height-grip;
   if(left&&top)return 13;  // HTTOPLEFT
   if(right&&top)return 14; // HTTOPRIGHT
   if(left&&bot)return 16;  // HTBOTTOMLEFT
   if(right&&bot)return 17; // HTBOTTOMRIGHT
   if(left)return 10;       // HTLEFT
   if(right)return 11;      // HTRIGHT
   if(top)return 12;        // HTTOP
   if(bot)return 15;        // HTBOTTOM
   return 0;
  }

  static Cursor CursorForHitTest(int ht){
   if(ht==13||ht==17)return Cursors.SizeNWSE;
   if(ht==14||ht==16)return Cursors.SizeNESW;
   if(ht==10||ht==11)return Cursors.SizeWE;
   if(ht==12||ht==15)return Cursors.SizeNS;
   return null;
  }

  internal void ToggleMaximize(){
   if(isFullScreen){ToggleFullScreen();return;}
   Native.SendMessage(Handle,0x0112,new IntPtr(isMaximized?0xF120:0xF030),IntPtr.Zero);
  }

  internal void ToggleFullScreen(){
   if(!isFullScreen){
    var screen=Screen.FromControl(this);
    restoreMaximized=isMaximized;
    restoreBounds=isMaximized?RestoreBounds:Bounds;
    isFullScreen=true;
    if(isMaximized)WindowState=FormWindowState.Normal;
    Bounds=screen.Bounds;
   }else{
    isFullScreen=false;
    if(!restoreBounds.IsEmpty)Bounds=restoreBounds;
    if(restoreMaximized)WindowState=FormWindowState.Maximized;
    else FitSettingsWindow();
   }
   SyncWindowChromeState();
  }

  void SyncWindowChromeState(){
   if(!IsHandleCreated||WindowState==FormWindowState.Minimized)return;
   bool normal=!isMaximized&&!isFullScreen;
   if(rounded==normal)return;
   rounded=normal;
   Native.ApplyRoundedWindow(Handle,normal);
   if(maxBtn!=null)maxBtn.Invalidate();
  }

  protected override void OnResize(EventArgs e){
   base.OnResize(e);
   SyncWindowChromeState();
  }

  public bool PreFilterMessage(ref Message m){
   if(!Visible||IsDisposed||!Enabled||WindowState==FormWindowState.Minimized)return false;
   if(scrolling&&(m.Msg==0x201||m.Msg==0x204||m.Msg==0x100))FinishMotion();
   if(m.Msg==0x020A){ // WM_MOUSEWHEEL
    var sc=scrollers[activePage];
    if(sc!=null&&sc.Visible){
     var pt=sc.PointToClient(Cursor.Position);
     if(sc.ClientRectangle.Contains(pt)){
      int delta=(short)((m.WParam.ToInt64()>>16)&0xFFFF);
      sc.HandleWheel(delta);
      return true;
     }
    }
   }else if((m.Msg==0x0200||m.Msg==0x0201)&&WindowState==FormWindowState.Normal&&!isMaximized&&!isFullScreen){
    var ctrl=Control.FromHandle(m.HWnd);
    if(ctrl!=null&&ctrl.FindForm()==this){
     int ht=HitTestResizeEdge(PointToClient(Cursor.Position));
     if(ht!=0){
      var cur=CursorForHitTest(ht);
      if(cur!=null)Cursor.Current=cur;
      if(m.Msg==0x0201){
       var pt=Cursor.Position;
       Native.ReleaseCapture();
       Native.SendMessage(Handle,0x00A1,new IntPtr(ht),new IntPtr(unchecked((pt.Y<<16)|(pt.X&0xffff))));
      }
      return true;
     }
    }
   }
   return false;
  }

  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   if(WindowState==FormWindowState.Normal&&!isMaximized&&!isFullScreen){
    using(var pen=new Pen(IosTheme.WindowBorder,1f))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
   }
  }

  protected override void WndProc(ref Message m){
   if(m.Msg==0x0231&&scrollers[activePage]!=null){ // WM_ENTERSIZEMOVE
    interactiveResize=true;
    // Freeze the current viewport for the initial drag. Reflow releases it
    // once the pointer pauses, avoiding a full repaint at first movement.
    scrollers[activePage].StopScrolling();
    scrollSettled.Stop();
   }
   if(m.Msg==0x0005){
    if(m.WParam!=IntPtr.Zero&&scrollers[activePage]!=null){FinishMotion();EndResizeGesture();}
    else if(interactiveResize&&m.WParam==IntPtr.Zero){
     if(!layoutDeferred){SuspendLayout();layoutDeferred=true;}
     resizeSettled.Stop();resizeSettled.Start();
    }
   }
   if(m.Msg==0x0232||m.Msg==0x001F)EndResizeGesture(); // WM_EXITSIZEMOVE or WM_CANCELMODE
   if(m.Msg==0x0317)m.LParam=new IntPtr(m.LParam.ToInt64()&~2L); // WM_PRINT: exclude system caption
   if(m.Msg==0x0085){m.Result=IntPtr.Zero;return;} // No standard title bar paint.
   if(m.Msg==0x0083){ // WM_NCCALCSIZE: keep native sizing margins outside the maximized client.
    if(m.LParam!=IntPtr.Zero&&(Native.GetWindowLong(m.HWnd,-16)&0x01000000)!=0){
     var frame=(Native.RECT)Marshal.PtrToStructure(m.LParam,typeof(Native.RECT));
     var screen=Screen.FromRectangle(frame.Rect);
     var area=isFullScreen?screen.Bounds:screen.WorkingArea;
     if(frame.Rect.Contains(area)){
      frame.L=area.Left;frame.R=area.Right;frame.T=area.Top;frame.B=area.Bottom;
      Marshal.StructureToPtr(frame,m.LParam,false);
     }
    }
    m.Result=IntPtr.Zero;return;
   }
   if(m.Msg==0x0086){m.Result=new IntPtr(1);return;}
   if(m.Msg==0x0024&&m.LParam!=IntPtr.Zero){ // WM_GETMINMAXINFO
    base.WndProc(ref m);
    var limits=(WindowLimits)Marshal.PtrToStructure(m.LParam,typeof(WindowLimits));
    var screen=Screen.FromHandle(m.HWnd);
    var area=isFullScreen?screen.Bounds:screen.WorkingArea;
    limits.maxPosition=new Native.POINT(area.Left-screen.Bounds.Left,area.Top-screen.Bounds.Top);
    limits.maxSize=new Native.POINT(area.Width,area.Height);
    Marshal.StructureToPtr(limits,m.LParam,false);
    return;
   }
   if(m.Msg==0x001D){cachedFontNames=null;fontsLoaded=false; fontRequest++;if(activePage==1)PopulateFonts();}
   if(m.Msg==0x02E0)ScheduleDpiRelayout();
   base.WndProc(ref m);
  }

  protected override void OnMouseWheel(MouseEventArgs e){
   base.OnMouseWheel(e);
   var sc=scrollers[activePage];
   if(sc!=null)sc.HandleWheel(e.Delta);
  }

  Func<Keys,bool> activeHotkeyHandler;
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
   if(activeHotkeyHandler!=null&&activeHotkeyHandler(keyData))return true;
   if(keyData==Keys.F11){ToggleFullScreen();return true;}
   if(keyData==Keys.Escape){
    if(isFullScreen){ToggleFullScreen();return true;}
    app.CloseEditor();return true;
   }
   if(keyData==(Keys.Control|Keys.Z)){if(app.Undo()){UpdateUndoButtons();return true;}}
   if(keyData==(Keys.Control|Keys.Y)||keyData==(Keys.Control|Keys.Shift|Keys.Z)){if(app.Redo()){UpdateUndoButtons();return true;}}
   return base.ProcessCmdKey(ref msg,keyData);
  }

  protected override void OnFormClosing(FormClosingEventArgs e){
   if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;app.CloseEditor();return;}
   base.OnFormClosing(e);
  }

  void EnableDragMove(Control c){
   c.MouseDown+=delegate(object s,MouseEventArgs e){
    if(e.Button==MouseButtons.Left){
     if(e.Clicks==2){ToggleMaximize();return;}
     if(isFullScreen)return;
     var p=Cursor.Position;
     Native.ReleaseCapture();
     Native.SendMessage(Handle,0x00A1,new IntPtr(2),new IntPtr(unchecked((p.Y<<16)|(p.X&0xffff))));
     FitSettingsWindow();
    }
   };
  }

  static int FitPillWidth(string text,int minLogical){
   using(var f=IosTheme.F(12.2f))
    return Math.Max(IosTheme.S(minLogical),TextRenderer.MeasureText(text??"",f).Width+IosTheme.S(24));
  }

  Control MakeWindowIconBtn(string kind,Action onClick){
   var btn=new Panel{Size=new Size(IosTheme.S(28),IosTheme.S(28)),Cursor=Cursors.Hand,BackColor=Color.Transparent};
   bool hov=false;
   btn.MouseEnter+=delegate{hov=true;btn.Invalidate();};
   btn.MouseLeave+=delegate{hov=false;btn.Invalidate();};
   btn.Click+=delegate{onClick();};
   btn.Paint+=delegate(object s,PaintEventArgs e){
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    if(hov){
     using(var p=IosTheme.RoundedRect(new RectangleF(1,1,btn.Width-2,btn.Height-2),IosTheme.Sf(6f)))
     using(var b=new SolidBrush(IosTheme.PillBg))g.FillPath(b,p);
    }
    float cx=btn.Width/2f, cy=btn.Height/2f, r=IosTheme.Sf(4.5f);
    using(var pen=new Pen(hov?IosTheme.TextPrimary:IosTheme.TextSecondary,1.35f)){
     pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
     if(kind=="close"){
      g.DrawLine(pen,cx-r,cy-r,cx+r,cy+r);g.DrawLine(pen,cx+r,cy-r,cx-r,cy+r);
     }else if(kind=="max"){
      bool expanded=(isMaximized||isFullScreen);
      if(expanded){
       float sz=IosTheme.Sf(7.5f), off=IosTheme.Sf(2.2f);
       float x0=cx-sz/2f-off/2f, y0=cy-sz/2f+off/2f;
       g.DrawRectangle(pen,x0,y0,sz,sz);
       g.DrawLine(pen,x0+off,y0-off,x0+off+sz,y0-off);
       g.DrawLine(pen,x0+off+sz,y0-off,x0+off+sz,y0-off+sz);
       g.DrawLine(pen,x0+off,y0-off,x0+off,y0);
       g.DrawLine(pen,x0+sz,y0-off+sz,x0+off+sz,y0-off+sz);
      }else{
       float sz=IosTheme.Sf(8.5f);
       g.DrawRectangle(pen,cx-sz/2f,cy-sz/2f,sz,sz);
      }
     }else{
      g.DrawLine(pen,cx-r,cy+IosTheme.Sf(1f),cx+r,cy+IosTheme.Sf(1f));
     }
    }
   };
   return btn;
  }

  void BuildShell(){
   // Left sidebar (#F4F4F6) — mirrors the reference Antigravity Settings sidebar 1:1
   sidebar=new ClipPanel{Dock=DockStyle.Left,Width=IosTheme.S(212),BackColor=IosTheme.SidebarBg,Padding=new Padding(IosTheme.S(12),IosTheme.S(14),IosTheme.S(12),IosTheme.S(12))};
   sidebar.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Border,1f))e.Graphics.DrawLine(pen,sidebar.Width-1,0,sidebar.Width-1,sidebar.Height);
    using(var wpen=new Pen(IosTheme.WindowBorder,1f)){
     e.Graphics.DrawLine(wpen,0,0,0,sidebar.Height);
     e.Graphics.DrawLine(wpen,0,0,sidebar.Width,0);
     e.Graphics.DrawLine(wpen,0,sidebar.Height-1,sidebar.Width,sidebar.Height-1);
    }
   };
   EnableDragMove(sidebar);

   searchBox=new SidebarSearchBox(Ui.Text("搜索设置","Search settings")){Dock=DockStyle.Top};
   searchBox.QueryChanged+=delegate{HandleSearchQuery(searchBox.Query);};

   var grpSpacer=new Panel{Dock=DockStyle.Top,Height=IosTheme.S(14),BackColor=Color.Transparent};
   EnableDragMove(grpSpacer);

   var navGroupLbl=new Label{
    Text=Ui.Text("设置","Settings"),Dock=DockStyle.Top,Height=IosTheme.S(22),
    Font=IosTheme.F(11f),ForeColor=IosTheme.TextMuted,BackColor=Color.Transparent,
    Padding=new Padding(IosTheme.S(10),0,0,IosTheme.S(2)),TextAlign=ContentAlignment.BottomLeft
   };
   EnableDragMove(navGroupLbl);

   var navPanel=new Panel{Dock=DockStyle.Top,Height=IosTheme.S(218),BackColor=Color.Transparent,Padding=new Padding(0,IosTheme.S(3),0,0)};
   string[] labels={
    Ui.Text("分区与布局","Zones & Layout"),
    Ui.Text("外观与玻璃","Appearance & Glass"),
    Ui.Text("布局方案","Profiles & Backup"),
    Ui.Text("桌面交互","Interaction"),
    Ui.Text("全局快捷键","Shortcuts"),
    Ui.Text("通用与性能","General")
   };
   int ny=IosTheme.S(2);
   for(int i=0;i<labels.Length;i++){
    int captured=i;
    var item=new IosSidebarItem{Text=labels[i],Location=new Point(0,ny),Size=new Size(IosTheme.S(188),IosTheme.S(32)),Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
    item.Click+=delegate{SelectPage(captured);};
    navItems.Add(item);
    navPanel.Controls.Add(item);
    ny+=IosTheme.S(34);
   }

   // Sidebar bottom footer (subtle Undo/Redo + brand identity, matching reference footer)
   var footer=new Panel{Dock=DockStyle.Bottom,Height=IosTheme.S(86),BackColor=Color.Transparent};
   footer.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Border,1f))e.Graphics.DrawLine(pen,IosTheme.S(2),IosTheme.S(38),footer.Width-IosTheme.S(2),IosTheme.S(38));
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    float bs=IosTheme.Sf(26f), bx=IosTheme.Sf(4f), by=IosTheme.Sf(49f);
    using(var bp=IosTheme.RoundedRect(new RectangleF(bx,by,bs,bs),IosTheme.Sf(7f)))
    using(var bb=new SolidBrush(IosTheme.TextPrimary))g.FillPath(bb,bp);
    using(var wb=new SolidBrush(Color.White)){
     float s2=IosTheme.Sf(4.5f), gap=IosTheme.Sf(2f), cx=bx+bs/2f, cy=by+bs/2f;
     g.FillRectangle(wb,cx-s2-gap/2f,cy-s2-gap/2f,s2,s2);g.FillRectangle(wb,cx+gap/2f,cy-s2-gap/2f,s2,s2);
     g.FillRectangle(wb,cx-s2-gap/2f,cy+gap/2f,s2,s2);g.FillRectangle(wb,cx+gap/2f,cy+gap/2f,s2,s2);
    }
    using(var tf=IosTheme.F(12f,FontStyle.Bold))using(var tb=new SolidBrush(IosTheme.TextPrimary))
     g.DrawString("DesktopZones",tf,tb,bx+bs+IosTheme.Sf(9f),by-IosTheme.Sf(1f));
   };
   undoBtn=new IosButton{Text=Ui.Text("撤销","Undo"),Size=new Size(IosTheme.S(90),IosTheme.S(26)),Location=new Point(0,IosTheme.S(4)),Kind=IosButtonKind.Secondary};
   redoBtn=new IosButton{Text=Ui.Text("重做","Redo"),Size=new Size(IosTheme.S(90),IosTheme.S(26)),Location=new Point(IosTheme.S(96),IosTheme.S(4)),Kind=IosButtonKind.Secondary};
   undoBtn.Click+=delegate{if(app.Undo())UpdateUndoButtons();};
   redoBtn.Click+=delegate{if(app.Redo())UpdateUndoButtons();};
   statusLabel=new Label{Text=Ui.Text("就绪","Ready"),ForeColor=IosTheme.TextMuted,Font=IosTheme.F(10.8f),Location=new Point(IosTheme.S(39),IosTheme.S(63)),Size=new Size(IosTheme.S(148),IosTheme.S(16)),AutoEllipsis=true,BackColor=Color.Transparent};
   footer.Controls.AddRange(new Control[]{undoBtn,redoBtn,statusLabel});

   sidebar.Controls.Add(navPanel);
   sidebar.Controls.Add(navGroupLbl);
   sidebar.Controls.Add(grpSpacer);
   sidebar.Controls.Add(searchBox);
   sidebar.Controls.Add(footer);

   // Right main pane (#FFFFFF pure white)
   mainPane=new ClipPanel{Dock=DockStyle.Fill,BackColor=IosTheme.CanvasBg,Padding=new Padding(0,1,1,1)};
   mainPane.Paint+=delegate(object s,PaintEventArgs e){
    using(var wpen=new Pen(IosTheme.WindowBorder,1f)){
     e.Graphics.DrawLine(wpen,0,0,mainPane.Width,0);
     e.Graphics.DrawLine(wpen,mainPane.Width-1,0,mainPane.Width-1,mainPane.Height);
     e.Graphics.DrawLine(wpen,0,mainPane.Height-1,mainPane.Width,mainPane.Height-1);
    }
   };

   // Top drag strip with calm minimal —, □ (maximize/fullscreen), and × window buttons
   topDragBar=new ClipPanel{Dock=DockStyle.Top,Height=IosTheme.S(84),BackColor=IosTheme.CanvasBg};
   EnableDragMove(topDragBar);
   var minBtn=MakeWindowIconBtn("min",delegate{Native.PostMessage(Handle,0x0112,new IntPtr(0xF020),IntPtr.Zero);});
   maxBtn=MakeWindowIconBtn("max",delegate{ToggleMaximize();});
   var closeBtn=MakeWindowIconBtn("close",delegate{app.CloseEditor();});
   var chromeTip=new ToolTip();
   chromeTip.SetToolTip(minBtn,Ui.Text("最小化","Minimize"));
   chromeTip.SetToolTip(maxBtn,Ui.Text("最大化 / 还原（F11 全屏）","Maximize / Restore (F11 Fullscreen)"));
   chromeTip.SetToolTip(closeBtn,Ui.Text("关闭到托盘","Close to tray"));
   headerTitle=new Label{Text="",Font=IosTheme.F(20f),ForeColor=IosTheme.TextPrimary,AutoSize=true,BackColor=Color.Transparent};
   headerSubtitle=new Label{Text="",Font=IosTheme.F(12.2f),ForeColor=IosTheme.TextSecondary,AutoSize=true,BackColor=Color.Transparent};
   headerBadge=new Label{Text="",Font=IosTheme.F(11.5f),ForeColor=IosTheme.Accent,AutoSize=true,BackColor=IosTheme.SelectTint,Padding=new Padding(IosTheme.S(8),IosTheme.S(3),IosTheme.S(8),IosTheme.S(3)),Visible=false};
   EnableDragMove(headerTitle);EnableDragMove(headerSubtitle);

   topDragBar.Resize+=delegate{
    closeBtn.Location=new Point(topDragBar.Width-closeBtn.Width-IosTheme.S(16),IosTheme.S(14));
    maxBtn.Location=new Point(closeBtn.Left-maxBtn.Width-IosTheme.S(4),IosTheme.S(14));
    minBtn.Location=new Point(maxBtn.Left-minBtn.Width-IosTheme.S(4),IosTheme.S(14));
    int left=ContentLeftX(topDragBar.Width);
    headerTitle.Location=new Point(left,IosTheme.S(24));
    headerSubtitle.Location=new Point(left,IosTheme.S(54));
    PositionHeaderBadge();
   };
   topDragBar.Controls.AddRange(new Control[]{minBtn,maxBtn,closeBtn,headerTitle,headerSubtitle,headerBadge});

   for(int i=0;i<6;i++){
    pages[i]=new ClipPanel{Dock=DockStyle.Fill,BackColor=IosTheme.CanvasBg,Visible=false};
    scrollers[i]=new SmoothScrollPanel{Dock=DockStyle.Fill};
    int idx=i;
    scrollers[i].Resize+=delegate{LayoutPageStack(idx);};
    pages[i].Controls.Add(scrollers[i]);
    mainPane.Controls.Add(pages[i]);
   }
   mainPane.Controls.Add(topDragBar);

   Controls.Add(mainPane);
   Controls.Add(sidebar);
  }

  int ContentWidth(int hostWidth){return Math.Min(IosTheme.S(960),Math.Max(IosTheme.S(360),hostWidth-IosTheme.S(76)));}
  int ContentLeftX(int hostWidth){return Math.Max(IosTheme.S(32),(hostWidth-ContentWidth(hostWidth))/2);}

  void PositionHeaderBadge(){
   if(headerBadge==null||headerTitle==null)return;
   headerBadge.Location=new Point(headerTitle.Right+IosTheme.S(12),headerTitle.Top+IosTheme.S(3));
  }

  void HandleSearchQuery(string q){
   if(string.IsNullOrEmpty(q))return;
   string low=q.ToLowerInvariant();
   if(ContainsAny(low,"外观","玻璃","毛玻璃","液态","圆角","颜色","底色","字体","标题","阴影","边框","壁纸","取色","任务栏","透明","亚克力","glass","blur","liquid","font","color","radius","border","shadow","taskbar","translucent"))SelectPage(1);
   else if(ContainsAny(low,"方案","模板","多屏","导出","导入","备份","恢复","默认","历史","时光机","迁移","重建","history","migrate","profile","template","backup","export","import","reset"))SelectPage(2);
   else if(ContainsAny(low,"网格","参考线","双击","交互","收纳","分类","规则","便签","安全","归档","待办","safety","sticky","note","inbox","grid","guide","double","interact"))SelectPage(3);
   else if(ContainsAny(low,"快捷","热键","退出","关闭","打开","壁纸","隐藏","shortcut","hotkey","quit","exit","close","open","wallpaper","hide"))SelectPage(4);
   else if(ContainsAny(low,"语言","开机","自启","内存","性能","释放","截图","language","startup","memory","ram","trim"))SelectPage(5);
   else if(ContainsAny(low,"分区","布局","位置","对齐","锁定","多选","折叠","胶囊","传送门","文件夹","收起","展开","zone","layout","align","lock","capsule","portal","collapse","fold","folder"))SelectPage(0);
  }

  static bool ContainsAny(string text,params string[] keys){
   foreach(var k in keys)if(text.Contains(k))return true;
   return false;
  }

  internal void SelectPage(int index){
   // Freeze the outgoing offset before hiding its child windows.
   FinishMotion();
   activePage=Math.Max(0,Math.Min(5,index));
   string[] titles={
    Ui.Text("分区与布局","Zones & Layout"),
    Ui.Text("外观与玻璃","Appearance & Glass"),
    Ui.Text("布局方案","Profiles & Backup"),
    Ui.Text("桌面交互","Interaction"),
    Ui.Text("全局快捷键","Global Shortcuts"),
    Ui.Text("通用与性能","General & Performance")
   };
   string[] subs={
    Ui.Text("调整桌面分区位置与尺寸，支持多选并批量对齐。","Arrange desktop zones, adjust dimensions, or align multiple zones at once."),
    Ui.Text("自定义玻璃材质、配色、边框与标题排版，支持多选统一修改。","Customize glass materials, palette, borders, and titles across selected zones."),
    Ui.Text("切换布局方案、查看历史快照，或按现有图标重建分区。","Switch layouts, restore snapshots or group existing icons."),
    Ui.Text("设置新文件收纳规则、网格吸附与双击隐藏。","Set up inbox rules, grid snapping and double-click actions."),
    Ui.Text("为打开/关闭设置、退出应用、桌面显隐与纯净壁纸自定义全局热键。","Customize global hotkeys for opening/closing settings, exiting, toggling zones, and pure wallpaper."),
    Ui.Text("设置界面语言、开机自启动与后台轻量内存释放。","Manage language, startup launch, and background memory optimization.")
   };
   headerTitle.Text=titles[activePage];
   headerSubtitle.Text=subs[activePage];
   pages[activePage].Visible=true;
   for(int i=0;i<6;i++){
    navItems[i].Selected=(i==activePage);
    if(i!=activePage)pages[i].Visible=false;
   }
   if(activePage==1){
    PopulateFonts();
    RebuildAppearancePills();
    if(!wpSampled){wpSampled=true;SampleWallpaperPalettes();}
    miniPreview.Invalidate();
    LayoutStickyAppearanceBar();
   }
   if(activePage==5){RefreshMemoryMetric();RefreshStartup();}
   LayoutPageStack(activePage);
   UpdateHeaderBadge();
   if(mainPane.Visible){
    mainPane.Invalidate(true);
    Invalidate();
   }
  }

   bool layingOut;
   void LayoutPageStack(int pageIdx){
    if(layingOut)return;
    var sc=scrollers[pageIdx];
    // Visible includes all ancestors. RefreshAll also runs while hidden,
    // when measuring would collapse the stack and reset its scroll offset.
    if(sc==null||!sc.Visible||WindowState==FormWindowState.Minimized)return;
    layingOut=true;
    try{
     if(pageIdx==0)MeasureZoneCard();
     if(pageIdx==1)LayoutStickyAppearanceBar();
     int vw=sc.ViewportWidth;
     int cw=ContentWidth(vw);
     int cx=ContentLeftX(vw);
     sc.Content.SuspendLayout();
     int y=IosTheme.S(4);
     foreach(Control c in sc.Content.Controls){
      if(!c.Visible)continue;
      int topGap=(c.Tag is int)?IosTheme.S((int)c.Tag):IosTheme.S(10);
      y+=topGap;
      c.SetBounds(cx,y,cw,c.Height);
      y+=c.Height;
     }
     sc.Content.Size=new Size(vw,y+IosTheme.S(28));
     sc.Content.ResumeLayout();
     sc.ClampScroll();
    }finally{layingOut=false;}
   }

  static Label MakeSectionTitle(string text,int topGapLogical=18){
   return new Label{
    Text=text,Tag=topGapLogical,Height=IosTheme.S(24),
    Font=IosTheme.F(13.2f,FontStyle.Bold),ForeColor=IosTheme.TextPrimary,
    BackColor=Color.Transparent,TextAlign=ContentAlignment.BottomLeft
   };
  }

  // Calm two-line row matching the reference screenshot ("This computer / Controls the actions...")
  static Panel MakeSettingRow(string title,string subtitle,Control rightCtrl,bool bottomDivider){
   bool hasSub=!string.IsNullOrEmpty(subtitle);
   var row=new Panel{Height=IosTheme.S(hasSub?60:46),Dock=DockStyle.Top,BackColor=Color.Transparent};
   var tLbl=new Label{Text=title,AutoSize=true,Font=IosTheme.F(13f),ForeColor=IosTheme.TextPrimary,BackColor=Color.Transparent};
   Label sLbl=hasSub?new Label{Text=subtitle,AutoSize=true,Font=IosTheme.F(11.3f),ForeColor=IosTheme.TextSecondary,BackColor=Color.Transparent}:null;
   row.Controls.Add(tLbl);
   if(sLbl!=null)row.Controls.Add(sLbl);
   if(rightCtrl!=null)row.Controls.Add(rightCtrl);
   row.Resize+=delegate{
    int padX=IosTheme.S(16);
    if(sLbl!=null){
     int topY=(row.Height-tLbl.Height-sLbl.Height-IosTheme.S(3))/2;
     tLbl.Location=new Point(padX,topY);
     sLbl.Location=new Point(padX,topY+tLbl.Height+IosTheme.S(3));
    }else{
     tLbl.Location=new Point(padX,(row.Height-tLbl.Height)/2);
    }
    if(rightCtrl!=null)rightCtrl.Location=new Point(row.Width-rightCtrl.Width-padX,(row.Height-rightCtrl.Height)/2);
   };
   if(bottomDivider){
    row.Paint+=delegate(object s,PaintEventArgs e){
     using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),row.Height-1,row.Width-IosTheme.S(16),row.Height-1);
    };
   }
   return row;
  }

  static Panel MakeSliderRow(string title,IosSlider slider,StableNumeric numeric,string unit,bool bottomDivider){
   var row=new Panel{Height=IosTheme.S(48),Dock=DockStyle.Top,BackColor=Color.Transparent};
   var lbl=new Label{Text=title,AutoSize=true,ForeColor=IosTheme.TextPrimary,Font=IosTheme.F(13f),BackColor=Color.Transparent};
   var unitLbl=new Label{Text=unit,AutoSize=true,ForeColor=IosTheme.TextSecondary,Font=IosTheme.F(11.5f),BackColor=Color.Transparent};
   row.Controls.AddRange(new Control[]{lbl,slider,numeric,unitLbl});
   row.Resize+=delegate{
    int padX=IosTheme.S(16);
    lbl.Location=new Point(padX,(row.Height-lbl.Height)/2);
    unitLbl.Location=new Point(row.Width-unitLbl.Width-padX,(row.Height-unitLbl.Height)/2);
    numeric.Location=new Point(unitLbl.Left-numeric.Width-IosTheme.S(6),(row.Height-numeric.Height)/2);
    int sliderLeft=Math.Max(IosTheme.S(140),lbl.Right+IosTheme.S(18));
    int sliderW=Math.Max(IosTheme.S(80),numeric.Left-sliderLeft-IosTheme.S(14));
    slider.Location=new Point(sliderLeft,(row.Height-slider.Height)/2);
    slider.Width=sliderW;
   };
   if(bottomDivider){
    row.Paint+=delegate(object s,PaintEventArgs e){
     using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),row.Height-1,row.Width-IosTheme.S(16),row.Height-1);
    };
   }
   return row;
  }

  static void FinishCard(IosCard card,params Control[] rowsTopToBottom){
   int totalH=4;
   for(int i=rowsTopToBottom.Length-1;i>=0;i--){
    card.Controls.Add(rowsTopToBottom[i]);
    totalH+=rowsTopToBottom[i].Height;
   }
   card.Height=totalH;
  }

  static void LayoutCardGrid(Panel host,List<SelectableOptionCard> cards,int cols,int itemLogicalH,int gapLogical){
   if(host==null||cards.Count==0)return;
   int gap=IosTheme.S(gapLogical), h=IosTheme.S(itemLogicalH);
   int cw=Math.Max(IosTheme.S(100),(host.Width-gap*(cols-1))/cols);
   for(int i=0;i<cards.Count;i++){
    int r=i/cols, c=i%cols;
    cards[i].SetBounds(c*(cw+gap),r*(h+gap),cw,h);
   }
   int rows=(cards.Count+cols-1)/cols;
   host.Height=rows*h+Math.Max(0,rows-1)*gap;
  }

  // =========================================================================
  // PAGE 0: ZONES & LAYOUT
  // =========================================================================
  void BuildPage0Zones(){
   var host=scrollers[0].Content;

   var previewCard=new IosCard{Tag=2,Height=IosTheme.S(410)};
   preview=new PreviewCanvas(app,delegate{SyncSelectionUi();},delegate{LoadFields();});
   preview.Location=new Point(IosTheme.S(14),IosTheme.S(14));

   var actionBar=new FlowLayoutPanel{Height=IosTheme.S(32),FlowDirection=FlowDirection.LeftToRight,WrapContents=false,BackColor=Color.Transparent};
   var editDeskBtn=new IosButton{Text=Ui.Text("在桌面上调整","Edit on Desktop"),Height=IosTheme.S(30),Kind=IosButtonKind.Primary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   editDeskBtn.Width=FitPillWidth(editDeskBtn.Text,108);
   editDeskBtn.Click+=delegate{app.StartEdit();};
   var viewDeskBtn=new IosButton{Text=Ui.Text("查看桌面","Show Desktop"),Height=IosTheme.S(30),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   viewDeskBtn.Width=FitPillWidth(viewDeskBtn.Text,92);
   viewDeskBtn.Click+=delegate{app.ViewDesktop(false);};
   p0ToggleHiddenBtn=new IosButton{Text=Ui.Text("隐藏全部分区","Hide All Zones"),Height=IosTheme.S(30),Kind=IosButtonKind.Secondary,Margin=new Padding(0)};
   p0ToggleHiddenBtn.Width=FitPillWidth(p0ToggleHiddenBtn.Text,108);
   p0ToggleHiddenBtn.Click+=delegate{app.ToggleHidden();};
   actionBar.Controls.AddRange(new Control[]{editDeskBtn,viewDeskBtn,p0ToggleHiddenBtn});

   layoutZonePreview=delegate{
    int pad=IosTheme.S(14);
    int pw=Math.Max(IosTheme.S(240),previewCard.Width-pad*2);
    var scr=ScreenForSelection();
    double aspect=(double)scr.WorkingArea.Width/Math.Max(1,scr.WorkingArea.Height);
    int ph=(int)Math.Round(pw/aspect);
    preview.SetBounds(pad,pad,pw,ph);
    actionBar.SetBounds(pad,preview.Bottom+IosTheme.S(12),pw,IosTheme.S(32));
    int neededH=actionBar.Bottom+pad;
    if(previewCard.Height!=neededH){previewCard.Height=neededH;if(!layingOut)LayoutPageStack(0);}
   };
   previewCard.Resize+=delegate{layoutZonePreview();};
   previewCard.Controls.AddRange(new Control[]{preview,actionBar});

   var listTitle=MakeSectionTitle(Ui.Text("桌面分区","Desktop Zones"),18);
   var listCard=new IosCard{Tag=6,Height=IosTheme.S(180)};
   var toolbar=new Panel{Dock=DockStyle.Top,Height=IosTheme.S(46),BackColor=Color.Transparent,Padding=new Padding(IosTheme.S(14),IosTheme.S(8),IosTheme.S(14),IosTheme.S(8))};
   toolbar.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(14),toolbar.Height-1,toolbar.Width-IosTheme.S(14),toolbar.Height-1);
   };
   var tbFlow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,BackColor=Color.Transparent};
   var addBtn=new IosButton{Text=Ui.Text("＋ 新增","+ Add"),Height=IosTheme.S(28),Kind=IosButtonKind.Primary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   addBtn.Width=FitPillWidth(addBtn.Text,74);
   addBtn.Click+=delegate{
    var sc=Screen.PrimaryScreen;var first=app.ActiveTargets().FirstOrDefault();
    if(first!=null)sc=Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==first.ScreenName)??sc;
    app.Add(sc);
   };
   p0DupBtn=new IosButton{Text=Ui.Text("复制","Duplicate"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   p0DupBtn.Width=FitPillWidth(p0DupBtn.Text,68);
   p0DupBtn.Click+=delegate{DuplicateSelected();};
   p0SelAllBtn=new IosButton{Text=Ui.Text("全选","Select All"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   p0SelAllBtn.Width=FitPillWidth(p0SelAllBtn.Text,68);
   p0SelAllBtn.Click+=delegate{ToggleSelectAll();};
   p0RemoveBtn=new IosButton{Text=Ui.Text("移除","Remove"),Height=IosTheme.S(28),Kind=IosButtonKind.Danger,Margin=new Padding(0)};
   p0RemoveBtn.Width=FitPillWidth(p0RemoveBtn.Text,68);
   p0RemoveBtn.Click+=delegate{RemoveSelected();};
   tbFlow.Controls.AddRange(new Control[]{addBtn,p0DupBtn,p0SelAllBtn,p0RemoveBtn});
   toolbar.Controls.Add(tbFlow);

   zoneListHost=new ClipPanel{Dock=DockStyle.Fill,BackColor=Color.Transparent};
   listCard.Controls.Add(zoneListHost);
   listCard.Controls.Add(toolbar);

   var propTitle=MakeSectionTitle(Ui.Text("位置与属性","Position & Properties"),18);
   p0SingleCard=new IosCard{Tag=6};
   nameBox=new CleanTextBox(220);nameBox.InputChanged+=delegate{ApplySingleIdentity();};
   subtitleBox=new CleanTextBox(220);subtitleBox.InputChanged+=delegate{ApplySingleIdentity();};
   screenBox=new CleanDropdown(200);
   var scrNames=new List<string>();
   for(int i=0;i<Screen.AllScreens.Length;i++){
    var sc=Screen.AllScreens[i];
    scrNames.Add(Ui.Format("屏幕 {0} ({1}×{2})","Display {0} ({1}×{2})",i+1,sc.Bounds.Width,sc.Bounds.Height));
   }
   screenBox.SetItems(scrNames);
   screenBox.SelectedIndexChanged+=delegate{
    if(loading)return;
    var z=app.ActiveTargets().FirstOrDefault();
    if(z==null||screenBox.SelectedIndex<0||screenBox.SelectedIndex>=Screen.AllScreens.Length)return;
    app.PushUndo();z.ScreenName=Screen.AllScreens[screenBox.SelectedIndex].DeviceName;
    app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
   };

   // Clean 2x2 Geometry Grid with modern stepper pills
   var geomRow=new Panel{Height=IosTheme.S(88),Dock=DockStyle.Top,BackColor=Color.Transparent};
   geomRow.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),geomRow.Height-1,geomRow.Width-IosTheme.S(16),geomRow.Height-1);
   };
   xBox=new StableNumeric(0,100,1,1m);yBox=new StableNumeric(0,100,1,1m);
   wBox=new StableNumeric(6,100,1,1m);hBox=new StableNumeric(6,100,1,1m);
   EventHandler commitGeom=delegate{ApplySingleGeometry();};
   xBox.Committed+=commitGeom;yBox.Committed+=commitGeom;wBox.Committed+=commitGeom;hBox.Committed+=commitGeom;
   var xl=new Label{Text=Ui.Text("左边距 X (%)","Left X (%)"),AutoSize=true,Font=IosTheme.F(12.2f),ForeColor=IosTheme.TextSecondary};
   var yl=new Label{Text=Ui.Text("上边距 Y (%)","Top Y (%)"),AutoSize=true,Font=IosTheme.F(12.2f),ForeColor=IosTheme.TextSecondary};
   var wl=new Label{Text=Ui.Text("宽度 W (%)","Width W (%)"),AutoSize=true,Font=IosTheme.F(12.2f),ForeColor=IosTheme.TextSecondary};
   var hl=new Label{Text=Ui.Text("高度 H (%)","Height H (%)"),AutoSize=true,Font=IosTheme.F(12.2f),ForeColor=IosTheme.TextSecondary};
   geomRow.Controls.AddRange(new Control[]{xl,xBox,yl,yBox,wl,wBox,hl,hBox});
   geomRow.Resize+=delegate{
    int pad=IosTheme.S(16), half=geomRow.Width/2, r1=IosTheme.S(12), r2=IosTheme.S(50);
    xl.Location=new Point(pad,r1+IosTheme.S(5)); xBox.Location=new Point(half-xBox.Width-pad,r1);
    yl.Location=new Point(half+pad,r1+IosTheme.S(5)); yBox.Location=new Point(geomRow.Width-yBox.Width-pad,r1);
    wl.Location=new Point(pad,r2+IosTheme.S(5)); wBox.Location=new Point(half-wBox.Width-pad,r2);
    hl.Location=new Point(half+pad,r2+IosTheme.S(5)); hBox.Location=new Point(geomRow.Width-hBox.Width-pad,r2);
   };

   lockSwitch=new IosSwitch();
   lockSwitch.CheckedChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.Locked=lockSwitch.Checked;app.Save();app.Render();RebuildZoneRows();preview.Invalidate();UpdateUndoButtons();
   };
   hideZoneSwitch=new IosSwitch();
   hideZoneSwitch.CheckedChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.Hidden=hideZoneSwitch.Checked;app.Save();app.Render();RebuildZoneRows();preview.Invalidate();UpdateUndoButtons();
   };

   // Batch 1 (Route A): Folder Portal Capsule Controls on Page 0
   zoneModeSeg=new IosSegment(new[]{Ui.Text("常规框","Frame"),Ui.Text("文件夹胶囊","Folder Capsule")},new[]{ZoneModes.Frame,ZoneModes.Portal});
   zoneModeSeg.SelectedIndexChanged+=delegate{
    if(loading)return;
    var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    string want=zoneModeSeg.SelectedValue;
    if(want==ZoneModes.Portal&&z.ZoneMode!=ZoneModes.Portal){
     if(!app.ConvertZoneToPortalInteractive(z,this)){LoadFields();}
    }else if(want==ZoneModes.Frame&&z.ZoneMode==ZoneModes.Portal){
     if(!app.RestorePortalToFrameInteractive(z,this)){LoadFields();}
    }
   };

   var browseFolderBtn=new IosButton{Text=Ui.Text("选择目录…","Browse…"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary};
   browseFolderBtn.Width=FitPillWidth(browseFolderBtn.Text,82);
   browseFolderBtn.Click+=delegate{PickPortalFolder();};
   var archiveNowBtn=new IosButton{Text=Ui.Text("收编框内图标","Archive Icons"),Height=IosTheme.S(28),Kind=IosButtonKind.Primary};
   archiveNowBtn.Width=FitPillWidth(archiveNowBtn.Text,96);
   archiveNowBtn.Click+=delegate{var z=app.ActiveTargets().FirstOrDefault();if(z!=null)app.ConvertZoneToPortalInteractive(z,this);};
   var folderBtns=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   browseFolderBtn.Location=new Point(0,1);
   archiveNowBtn.Location=new Point(browseFolderBtn.Right+IosTheme.S(6),1);
   folderBtns.Width=archiveNowBtn.Right+2;
   folderBtns.Controls.AddRange(new Control[]{browseFolderBtn,archiveNowBtn});
   portalFolderRow=MakeSettingRow(Ui.Text("绑定文件夹目录","Bound Folder"),Ui.Text("点击胶囊时展开浏览此目录","Opens this folder inside the drawer"),folderBtns,true);
   foreach(Control c in portalFolderRow.Controls){
    var lbl=c as Label;
    if(lbl!=null&&lbl.Text==Ui.Text("点击胶囊时展开浏览此目录","Opens this folder inside the drawer")){portalPathSubLabel=lbl;break;}
   }

   capsuleStyleSeg=new IosSegment(new[]{Ui.Text("标题胶囊 (38px)","Title Pill"),Ui.Text("方形小图标 (56px)","Square Icon")},new[]{CapsuleStyles.Pill,CapsuleStyles.Icon});
   capsuleStyleSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.CapsuleStyle=capsuleStyleSeg.SelectedValue;app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
   };
   portalStyleRow=MakeSettingRow(Ui.Text("收起态外观","Collapsed Shape"),Ui.Text("切换 38px 紧凑标题胶囊条或方形玻璃框","Choose compact 38px title bar or square glass box"),capsuleStyleSeg,true);

   capsuleCornerSeg=new IosSegment(new[]{Ui.Text("圆角","Round"),Ui.Text("方框","Square")},new[]{CapsuleCorners.Round,CapsuleCorners.Square});
   capsuleCornerSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.CapsuleCorner=capsuleCornerSeg.SelectedValue;app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
   };
   capsuleLengthSeg=new IosSegment(new[]{Ui.Text("短","Short"),Ui.Text("中","Med"),Ui.Text("长","Long")},new[]{CapsuleLengths.Short,CapsuleLengths.Medium,CapsuleLengths.Long});
   capsuleLengthSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.CapsuleLength=capsuleLengthSeg.SelectedValue;app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
   };
   var shapeWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   capsuleCornerSeg.Location=new Point(0,0);
   capsuleLengthSeg.Location=new Point(capsuleCornerSeg.Right+IosTheme.S(8),0);
   shapeWrap.Width=capsuleLengthSeg.Right+2;
   shapeWrap.Controls.AddRange(new Control[]{capsuleCornerSeg,capsuleLengthSeg});
   portalShapeRow=MakeSettingRow(Ui.Text("胶囊形状与长度","Shape & Length"),Ui.Text("切换圆角或方角正方形框，并按标题调节短/中/长","Round or square corners, plus short/medium/long width"),shapeWrap,true);

   showCapsuleIconSwitch=new IosSwitch();
   showCapsuleIconSwitch.CheckedChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.ShowCapsuleIcon=showCapsuleIconSwitch.Checked;app.Save();app.Render();
    portalIconPickerRow.Visible=z.ShowCapsuleIcon;
    LayoutPageStack(0);preview.Invalidate();UpdateUndoButtons();
   };
   portalShowIconRow=MakeSettingRow(Ui.Text("显示胶囊图标","Show Capsule Icon"),Ui.Text("关闭后保持纯文字胶囊；开启后可自选统一极简图标","Off for pure text; on to choose a unified minimal icon"),showCapsuleIconSwitch,true);

   var iconStrip=new Panel{Height=IosTheme.S(28),BackColor=Color.Transparent};
   capsuleIconBtns.Clear();
   int ix=0, iconGap=IosTheme.S(4);
   foreach(var def in CapsuleIcons.All){
    string key=def.Key;
    var btn=new CapsuleIconBtn(key,Ui.Text(def.ZhName,def.EnName),iconToolTip);
    btn.Location=new Point(ix,0);
    btn.Click+=delegate{
     if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
     app.PushUndo();z.ShowCapsuleIcon=true;z.CapsuleIcon=key;app.Save();app.Render();
     foreach(var ob in capsuleIconBtns)ob.Selected=(ob.Key==key);
     preview.Invalidate();UpdateUndoButtons();
    };
    capsuleIconBtns.Add(btn);
    iconStrip.Controls.Add(btn);
    ix+=btn.Width+iconGap;
   }
   iconStrip.Width=Math.Max(40,ix-iconGap+2);
   portalIconPickerRow=MakeSettingRow(Ui.Text("胶囊图标样式","Icon Style"),Ui.Text("风格统一的极简线框图标","Unified minimalist stroke icons"),iconStrip,true);

   collapsedSwitch=new IosSwitch();
   collapsedSwitch.CheckedChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    if(z.ZoneMode==ZoneModes.Portal){
     if(app.Capsules!=null)app.Capsules.ToggleZoneCollapse(z);
     else{app.PushUndo();z.Collapsed=collapsedSwitch.Checked;app.Save();}
    }
    RebuildZoneRows();preview.Invalidate();UpdateUndoButtons();
   };
   portalCollapseRow=MakeSettingRow(Ui.Text("当前已折叠收起","Collapsed Now"),Ui.Text("切换桌面上的折叠与展开状态（不影响文件夹内容）","Toggle collapsed vs expanded drawer on desktop"),collapsedSwitch,true);

   expandFollowSeg=new IosSegment(new[]{Ui.Text("固定于原分区位","Original Zone"),Ui.Text("追随胶囊位置","Follow Capsule")},new[]{"fixed","follow"});
   expandFollowSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.ExpandFollowsCapsule=(expandFollowSeg.SelectedValue=="follow");app.Save();app.Render();UpdateUndoButtons();
   };
   portalFollowRow=MakeSettingRow(Ui.Text("展开位置策略","Expand Anchor"),Ui.Text("固定于原位时，移动胶囊不影响展开位置与大小","Keep original zone geometry even when capsule moves"),expandFollowSeg,true);

   capsuleSnapSeg=new IosSegment(new[]{Ui.Text("自由移动","Free Move"),Ui.Text("对齐吸附","Snap Align")},new[]{"free","snap"});
   capsuleSnapSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.CapsuleSnap=(capsuleSnapSeg.SelectedValue=="snap");app.Save();app.Render();UpdateUndoButtons();
   };
   portalDragRow=MakeSettingRow(Ui.Text("移动胶囊方式","Capsule Drag"),Ui.Text("拖动收起态胶囊时自由停放或对齐网格吸附","Free drag or snap align to desktop grid and zones"),capsuleSnapSeg,true);

   capsuleLockSwitch=new IosSwitch();
   capsuleLockSwitch.CheckedChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.CapsuleLocked=capsuleLockSwitch.Checked;app.Save();app.Render();UpdateUndoButtons();
   };
   portalCapsuleLockRow=MakeSettingRow(Ui.Text("固定胶囊位置","Lock Capsule Position"),Ui.Text("开启后锁定桌面胶囊坐标，防止误拖移动","Prevent dragging the collapsed capsule on desktop"),capsuleLockSwitch,true);

   expandTriggerSeg=new IosSegment(new[]{Ui.Text("点击展开","Click"),Ui.Text("悬停展开","Hover")},new[]{ExpandTriggers.Click,ExpandTriggers.Hover});
   expandTriggerSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.ExpandTrigger=expandTriggerSeg.SelectedValue;app.Save();app.Render();UpdateUndoButtons();
   };
   contentViewSeg=new IosSegment(new[]{Ui.Text("图标网格","Grid"),Ui.Text("紧凑列表","List")},new[]{ContentViews.Grid,ContentViews.List});
   contentViewSeg.SelectedIndexChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.ContentView=contentViewSeg.SelectedValue;app.Save();app.Render();UpdateUndoButtons();
   };
   var interactWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   expandTriggerSeg.Location=new Point(0,0);
   contentViewSeg.Location=new Point(expandTriggerSeg.Right+IosTheme.S(8),0);
   interactWrap.Width=contentViewSeg.Right+2;
   interactWrap.Controls.AddRange(new Control[]{expandTriggerSeg,contentViewSeg});
   portalInteractRow=MakeSettingRow(Ui.Text("触发与内容视图","Trigger & View"),Ui.Text("展开方式与抽屉内文件排列样式","Trigger behavior and drawer layout"),interactWrap,true);

   autoCollapseSwitch=new IosSwitch();
   autoCollapseSwitch.CheckedChanged+=delegate{
    if(loading)return;var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
    app.PushUndo();z.AutoCollapse=autoCollapseSwitch.Checked;app.Save();app.Render();UpdateUndoButtons();
   };
   portalAutoCollapseRow=MakeSettingRow(Ui.Text("失焦自动收起","Auto-Collapse Outside Click"),Ui.Text("打开文件或点击桌面其他区域后自动缩回胶囊","Collapse back automatically after launching an item or clicking outside"),autoCollapseSwitch,true);

   portalGroupPanel=new ClipPanel{Dock=DockStyle.Top,BackColor=Color.Transparent};
   Panel[] pRows={portalFolderRow,portalStyleRow,portalShapeRow,portalShowIconRow,portalIconPickerRow,portalCollapseRow,portalFollowRow,portalDragRow,portalCapsuleLockRow,portalInteractRow,portalAutoCollapseRow};
   int pgH=0;
   for(int i=pRows.Length-1;i>=0;i--){
    portalGroupPanel.Controls.Add(pRows[i]);
    if(pRows[i].Visible)pgH+=pRows[i].Height;
   }
   portalGroupPanel.Height=pgH;

   FinishCard(p0SingleCard,
    MakeSettingRow(Ui.Text("名称","Name"),null,nameBox,true),
    MakeSettingRow(Ui.Text("极简副标题","Subtitle"),Ui.Text("显示在分区底角的淡色备注（留空隐藏）","Subtle corner note inside the zone"),subtitleBox,true),
    MakeSettingRow(Ui.Text("所属屏幕","Display"),null,screenBox,true),
    geomRow,
    MakeSettingRow(Ui.Text("分区交互形态","Zone Behavior"),Ui.Text("常规框保留原生桌面图标；文件夹胶囊支持缩成小图标点击展开","Frame sits below native icons; Folder Capsule folds to a compact launcher"),zoneModeSeg,true),
    portalGroupPanel,
    MakeSettingRow(Ui.Text("锁定位置","Lock Position"),Ui.Text("开启后在桌面调整模式中防止误拖","Prevent accidental dragging in edit mode"),lockSwitch,true),
    MakeSettingRow(Ui.Text("暂时隐藏此分区","Temporarily Hide"),Ui.Text("保留配置，暂时不显示在桌面上","Keep zone settings while hiding it on desktop"),hideZoneSwitch,false)
   );

   // Multi-select Card
   p0MultiCard=new IosCard{Tag=6,Visible=false};
   var multiBanner=new Panel{Height=IosTheme.S(42),Dock=DockStyle.Top,BackColor=Color.Transparent};
   multiBanner.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),multiBanner.Height-1,multiBanner.Width-IosTheme.S(16),multiBanner.Height-1);};
   multiBadgeLabel=new Label{Text="",ForeColor=IosTheme.Accent,Font=IosTheme.F(12.5f,FontStyle.Bold),AutoSize=true,Location=new Point(IosTheme.S(16),IosTheme.S(12))};
   multiBanner.Controls.Add(multiBadgeLabel);

   var alignRow=new Panel{Height=IosTheme.S(82),Dock=DockStyle.Top,BackColor=Color.Transparent,Padding=new Padding(IosTheme.S(16),IosTheme.S(10),IosTheme.S(16),IosTheme.S(8))};
   alignRow.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),alignRow.Height-1,alignRow.Width-IosTheme.S(16),alignRow.Height-1);};
   var alignFlow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,BackColor=Color.Transparent};
   alignFlow.Controls.Add(MakePillAction(Ui.Text("等宽","Same Width"),delegate{BatchAlign("same_w");}));
   alignFlow.Controls.Add(MakePillAction(Ui.Text("等高","Same Height"),delegate{BatchAlign("same_h");}));
   alignFlow.Controls.Add(MakePillAction(Ui.Text("左对齐","Align Left"),delegate{BatchAlign("left");}));
   alignFlow.Controls.Add(MakePillAction(Ui.Text("顶对齐","Align Top"),delegate{BatchAlign("top");}));
   alignFlow.Controls.Add(MakePillAction(Ui.Text("水平等距","Distribute H"),delegate{BatchAlign("dist_h");}));
   alignFlow.Controls.Add(MakePillAction(Ui.Text("垂直等距","Distribute V"),delegate{BatchAlign("dist_v");}));
   alignRow.Controls.Add(alignFlow);

   var batchScreenWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   batchScreenBox=new CleanDropdown(124);
   var shortScr=new List<string>();for(int i=0;i<Screen.AllScreens.Length;i++)shortScr.Add(Ui.Format("屏幕 {0}","Display {0}",i+1));
   batchScreenBox.SetItems(shortScr);if(shortScr.Count>0)batchScreenBox.SetQuietIndex(0);
   var moveScrBtn=new IosButton{Text=Ui.Text("统一移至此屏","Move All"),Height=IosTheme.S(30),Location=new Point(batchScreenBox.Right+IosTheme.S(8),0),Kind=IosButtonKind.Secondary};
   moveScrBtn.Width=FitPillWidth(moveScrBtn.Text,96);
   moveScrBtn.Click+=delegate{
    if(batchScreenBox.SelectedIndex<0||batchScreenBox.SelectedIndex>=Screen.AllScreens.Length)return;
    var targets=app.ActiveTargets();if(targets.Count==0)return;
    app.PushUndo();string dev=Screen.AllScreens[batchScreenBox.SelectedIndex].DeviceName;
    foreach(var z in targets)z.ScreenName=dev;
    app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
   };
   batchScreenWrap.Width=moveScrBtn.Right+2;
   batchScreenWrap.Controls.AddRange(new Control[]{batchScreenBox,moveScrBtn});

   var stateRow=new Panel{Height=IosTheme.S(48),Dock=DockStyle.Top,BackColor=Color.Transparent,Padding=new Padding(IosTheme.S(16),IosTheme.S(9),IosTheme.S(16),IosTheme.S(9))};
   var stateFlow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,BackColor=Color.Transparent};
   stateFlow.Controls.Add(MakePillAction(Ui.Text("统一锁定","Lock All"),delegate{BatchSetFlag(true,null);}));
   stateFlow.Controls.Add(MakePillAction(Ui.Text("统一解锁","Unlock All"),delegate{BatchSetFlag(false,null);}));
   stateFlow.Controls.Add(MakePillAction(Ui.Text("统一显示","Show All"),delegate{BatchSetFlag(null,false);}));
   stateFlow.Controls.Add(MakePillAction(Ui.Text("统一隐藏","Hide All"),delegate{BatchSetFlag(null,true);}));
   stateRow.Controls.Add(stateFlow);

   FinishCard(p0MultiCard,multiBanner,alignRow,MakeSettingRow(Ui.Text("批量切换屏幕","Move to Display"),null,batchScreenWrap,true),stateRow);
   host.Controls.AddRange(new Control[]{previewCard,listTitle,listCard,propTitle,p0SingleCard,p0MultiCard});
  }

  IosButton MakePillAction(string text,Action onClick){
   var b=new IosButton{Text=text,Height=IosTheme.S(28),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),IosTheme.S(6))};
   b.Width=FitPillWidth(text,72);
   b.Click+=delegate{onClick();};
   return b;
  }

  void RebuildZoneRows(){
   if(app.Layout.Zones.Count>0&&zoneListHost.Controls.Count==app.Layout.Zones.Count&&
      zoneListHost.Controls.OfType<IosZoneRow>().Select(r=>r.ZoneRef).SequenceEqual(app.Layout.Zones)){
    foreach(IosZoneRow row in zoneListHost.Controls){row.Selected=app.IsSelected(row.ZoneRef);row.Invalidate();}
    return;
   }
   var listCard=zoneListHost.Parent as IosCard;
   zoneListHost.SuspendLayout();
   while(zoneListHost.Controls.Count>0)zoneListHost.Controls[zoneListHost.Controls.Count-1].Dispose();
   int y=0;
   for(int i=0;i<app.Layout.Zones.Count;i++){
    int idx=i;var z=app.Layout.Zones[i];
    var row=new IosZoneRow(z){Selected=app.IsSelected(z),ShowBottomDivider=(i<app.Layout.Zones.Count-1),Location=new Point(0,y),Width=Math.Max(200,zoneListHost.Width),Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
    row.LocateClicked+=delegate{app.FlashZone(z);};
    row.CollapseClicked+=delegate{if(app.Capsules!=null)app.Capsules.ToggleZoneCollapse(z);RebuildZoneRows();preview.Invalidate();};
    row.MouseDown+=delegate(object s,MouseEventArgs e){
     if(e.Button!=MouseButtons.Left)return;
     if((ModifierKeys&Keys.Control)==Keys.Control){app.ToggleSelection(z);lastClickedZoneIndex=idx;}
     else if((ModifierKeys&Keys.Shift)==Keys.Shift&&lastClickedZoneIndex>=0&&lastClickedZoneIndex<app.Layout.Zones.Count){
      int lo=Math.Min(lastClickedZoneIndex,idx),hi=Math.Max(lastClickedZoneIndex,idx);
      var range=new List<Zone>();for(int k=lo;k<=hi;k++)range.Add(app.Layout.Zones[k]);
      app.SetSelection(range);
     }else{app.SelectSingle(z);lastClickedZoneIndex=idx;}
     SyncSelectionUi();
    };
    zoneListHost.Controls.Add(row);
    y+=row.Height;
   }
   if(app.Layout.Zones.Count==0){
    var empty=new Label{Text=Ui.Text("暂无分区，点击上方「＋ 新增」创建","No zones yet. Click + Add above."),ForeColor=IosTheme.TextMuted,Font=IosTheme.F(12.2f),TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill};
    zoneListHost.Controls.Add(empty);y=IosTheme.S(54);
   }
   zoneListHost.ResumeLayout();
   if(listCard!=null){listCard.Height=IosTheme.S(46)+y+4;LayoutPageStack(0);}
  }

  void DuplicateSelected(){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   app.PushUndo();var created=new List<Zone>();
   foreach(var src in targets){
    var copy=src.Clone(false);copy.Name=src.Name+Ui.Text(" 副本"," Copy");
    copy.X=Math.Min(1-copy.W,copy.X+0.03);copy.Y=Math.Min(1-copy.H,copy.Y+0.03);copy.Normalize();
    app.Layout.Zones.Add(copy);created.Add(copy);
   }
   app.SetSelection(created);app.Save();app.Render();RefreshAll();
  }

  void ToggleSelectAll(){
   if(app.Layout.Zones.Count==0)return;
   if(app.ActiveTargets().Count>=app.Layout.Zones.Count)app.SelectSingle(app.Layout.Zones[0]);
   else app.SetSelection(app.Layout.Zones);
   SyncSelectionUi();
  }

  void RemoveSelected(){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   if(!app.CanReplace(app.Layout.Zones.Except(targets)))return;
   app.PushUndo();foreach(var z in targets)app.Layout.Zones.Remove(z);
   app.SelectSingle(app.Layout.Zones.FirstOrDefault());app.Save();app.Render();RefreshAll();
  }

  void BatchAlign(string mode){
   var targets=app.ActiveTargets();if(targets.Count<2)return;
   app.PushUndo();var anchor=targets[0];
   if(mode=="same_w"){foreach(var z in targets){z.W=anchor.W;z.Normalize();}}
   else if(mode=="same_h"){foreach(var z in targets){z.H=anchor.H;z.Normalize();}}
   else if(mode=="left"){foreach(var z in targets){z.X=anchor.X;z.Normalize();}}
   else if(mode=="top"){foreach(var z in targets){z.Y=anchor.Y;z.Normalize();}}
   else if(mode=="dist_h"&&targets.Count>=3){
    var ordered=targets.OrderBy(z=>z.X).ToList();
    double firstX=ordered[0].X, lastR=ordered[ordered.Count-1].X+ordered[ordered.Count-1].W, sumW=ordered.Sum(z=>z.W);
    double gap=(lastR-firstX-sumW)/(ordered.Count-1), cur=firstX;
    foreach(var z in ordered){z.X=cur;z.Normalize();cur+=z.W+gap;}
   }else if(mode=="dist_v"&&targets.Count>=3){
    var ordered=targets.OrderBy(z=>z.Y).ToList();
    double firstY=ordered[0].Y, lastB=ordered[ordered.Count-1].Y+ordered[ordered.Count-1].H, sumH=ordered.Sum(z=>z.H);
    double gap=(lastB-firstY-sumH)/(ordered.Count-1), cur=firstY;
    foreach(var z in ordered){z.Y=cur;z.Normalize();cur+=z.H+gap;}
   }
   app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
  }

  void BatchSetFlag(bool? locked,bool? hidden){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   app.PushUndo();
   foreach(var z in targets){if(locked.HasValue)z.Locked=locked.Value;if(hidden.HasValue)z.Hidden=hidden.Value;}
   app.Save();app.Render();RebuildZoneRows();preview.Invalidate();UpdateUndoButtons();
  }

  void ApplySingleIdentity(){
   if(loading)return;var targets=app.ActiveTargets();if(targets.Count!=1)return;
   var z=targets[0];
   string trimmedName=nameBox.InputText.Trim();if(!string.IsNullOrEmpty(trimmedName))z.Name=trimmedName;
   z.Subtitle=(subtitleBox.InputText??"").Trim();z.Normalize();
   app.ScheduleSave();app.ScheduleRender();preview.Invalidate();
   foreach(Control c in zoneListHost.Controls)c.Invalidate();
  }

  void ApplySingleGeometry(){
   if(loading)return;var targets=app.ActiveTargets();if(targets.Count!=1)return;
   var z=targets[0];app.PushUndo();
   z.X=(double)xBox.Value/100.0;z.Y=(double)yBox.Value/100.0;z.W=(double)wBox.Value/100.0;z.H=(double)hBox.Value/100.0;
   z.Normalize();
   xBox.SetQuiet((decimal)Math.Round(z.X*100.0,1,MidpointRounding.AwayFromZero));
   yBox.SetQuiet((decimal)Math.Round(z.Y*100.0,1,MidpointRounding.AwayFromZero));
   wBox.SetQuiet((decimal)Math.Round(z.W*100.0,1,MidpointRounding.AwayFromZero));
   hBox.SetQuiet((decimal)Math.Round(z.H*100.0,1,MidpointRounding.AwayFromZero));
   app.Save();app.Render();preview.Invalidate();UpdateUndoButtons();
  }

  // =========================================================================
  // PAGE 1: APPEARANCE & GLASS (STICKY MULTI-SELECT BAR + REFERENCE CARD GRIDS)
  // =========================================================================
  void BuildPage1Appearance(){
   // Sticky top bar pinned cleanly inside page 1 above the scroller:
   // Left: multi-select zone pills; Right: 16:10 simulated computer screen aligned cleanly on all 4 sides
   p1StickyHost=new ClipPanel{Dock=DockStyle.Top,Height=IosTheme.S(236),BackColor=IosTheme.CanvasBg};
   p1StickyHost.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,ContentLeftX(p1StickyHost.Width),p1StickyHost.Height-1,ContentLeftX(p1StickyHost.Width)+ContentWidth(p1StickyHost.Width),p1StickyHost.Height-1);
   };
   p1StickyCard=new IosCard{BackColor=IosTheme.CanvasBg};
   p1PillBar=new FlowLayoutPanel{FlowDirection=FlowDirection.LeftToRight,WrapContents=true,BackColor=Color.Transparent};
   miniPreview=new AppearanceMiniPreview(app,delegate{SyncSelectionUi();});
   p1StickyCard.Controls.AddRange(new Control[]{p1PillBar,miniPreview});
   p1StickyHost.Controls.Add(p1StickyCard);
   p1StickyHost.Resize+=delegate{LayoutStickyAppearanceBar();};
   pages[1].Controls.Add(p1StickyHost); // Dock.Top sits above Dock.Fill scroller

   var host=scrollers[1].Content;

   // Section 1: Visual Material (3x2 Compact Selectable Cards)
   var styleTitle=MakeSectionTitle(Ui.Text("视觉材质","Visual Material"),10);
   p1StyleGrid=new Panel{Tag=8,Height=IosTheme.S(102),BackColor=Color.Transparent};
   var styleDefs=new[]{
    new{Key=ZoneStyles.Classic,Fill=Color.FromArgb(225,239,250)},
    new{Key=ZoneStyles.Frosted,Fill=Color.FromArgb(240,244,248)},
    new{Key=ZoneStyles.Liquid,Fill=Color.FromArgb(220,238,255)},
    new{Key=ZoneStyles.Blur,Fill=Color.FromArgb(210,224,242)},
    new{Key=ZoneStyles.Outline,Fill=Color.FromArgb(148,205,255)},
    new{Key=ZoneStyles.Card,Fill=Color.FromArgb(36,44,64)}
   };
   var styleCardList=new List<SelectableOptionCard>();
   styleCards.Clear();
   foreach(var sd in styleDefs){
    string key=sd.Key;
    var card=new SelectableOptionCard{Text=ZoneStyles.DisplayName(key),SwatchFill=sd.Fill};
    card.Click+=delegate{BatchEditAppearance(true,delegate(Zone z){z.Style=key;});LoadAppearanceFields();};
    styleCards[key]=card;styleCardList.Add(card);p1StyleGrid.Controls.Add(card);
   }
   p1StyleGrid.Resize+=delegate{LayoutCardGrid(p1StyleGrid,styleCardList,3,46,10);};

   // Section 2: Style Presets & Wallpaper Smart Palette
   var presetTitle=MakeSectionTitle(Ui.Text("一键预设与壁纸取色","Style Presets & Wallpaper Palette"),16);
   p1PresetGrid=new Panel{Tag=8,Height=IosTheme.S(46),BackColor=Color.Transparent};
   presetCards.Clear();
   foreach(var preset in Effects.BuiltInPresets()){
    var captured=preset;
    var card=new SelectableOptionCard{Text=captured.Label,SwatchFill=captured.Fill};
    card.Click+=delegate{ApplyPreset(captured);};
    presetCards.Add(card);p1PresetGrid.Controls.Add(card);
   }
   p1PresetGrid.Resize+=delegate{LayoutCardGrid(p1PresetGrid,presetCards,4,46,8);};

   var wpHeaderBar=new Panel{Tag=10,Height=IosTheme.S(32),BackColor=Color.Transparent};
   wpHintLabel=new Label{Text=Ui.Text("从当前壁纸自动提取 3 组和谐配色","3 harmonious palettes extracted from your wallpaper"),ForeColor=IosTheme.TextSecondary,Font=IosTheme.F(12f),AutoSize=true,Location=new Point(0,IosTheme.S(7))};
   var sampleBtn=new IosButton{Text=Ui.Text("重新取色","Resample"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary};
   sampleBtn.Width=FitPillWidth(sampleBtn.Text,78);
   sampleBtn.Click+=delegate{SampleWallpaperPalettes();};
   wpHeaderBar.Resize+=delegate{sampleBtn.Location=new Point(wpHeaderBar.Width-sampleBtn.Width,IosTheme.S(2));};
   wpHeaderBar.Controls.AddRange(new Control[]{wpHintLabel,sampleBtn});

   p1WpGrid=new Panel{Tag=6,Height=IosTheme.S(46),BackColor=Color.Transparent};
   p1WpGrid.Resize+=delegate{LayoutCardGrid(p1WpGrid,wpCards,3,46,10);};

   // Section 3: Color & Border Card
   var matTitle=MakeSectionTitle(Ui.Text("色彩与边框","Color & Border"),18);
   var matCard=new IosCard{Tag=8};
   var colorWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   fillSwatch=new IosColorSwatch{Text=Ui.Text("底色","Fill"),Location=new Point(0,0)};
   textSwatch=new IosColorSwatch{Text=Ui.Text("文字色","Text"),Location=new Point(fillSwatch.Right+IosTheme.S(8),0)};
   fillSwatch.Click+=delegate{PickBatchColor(true);};
   textSwatch.Click+=delegate{PickBatchColor(false);};
   colorWrap.Width=textSwatch.Right+2;
   colorWrap.Controls.AddRange(new Control[]{fillSwatch,textSwatch});

   alphaSlider=new IosSlider{Minimum=6,Maximum=86};alphaBox=new StableNumeric(6,86,0,1m);
   BindSliderAndBox(alphaSlider,alphaBox,delegate(int v){int b=Zone.PercentToByte(v);BatchEditAppearance(false,delegate(Zone z){z.Alpha=b;});});

   blurSlider=new IosSlider{Minimum=0,Maximum=12};blurBox=new StableNumeric(0,12,0,1m);
   BindSliderAndBox(blurSlider,blurBox,delegate(int v){BatchEditAppearance(false,delegate(Zone z){z.BlurStrength=v;});});

   var liveWpBtn=new IosButton{Text=Ui.Text("采样动态壁纸","Sample Live Wallpaper"),Height=IosTheme.S(28),Kind=IosButtonKind.Primary};
   liveWpBtn.Width=FitPillWidth(liveWpBtn.Text,106);
   liveWpBtn.Click+=delegate{
    liveWpBtn.Enabled=false;
    liveWpBtn.Text=Ui.Text("采样中…","Sampling…");
    liveWpBtn.Width=FitPillWidth(liveWpBtn.Text,88);
    app.CaptureLiveWallpaper(delegate{
     if(IsDisposed)return;
     liveWpBtn.Enabled=true;
     liveWpBtn.Text=Ui.Text("采样动态壁纸","Sample Live Wallpaper");
     liveWpBtn.Width=FitPillWidth(liveWpBtn.Text,106);
     SampleWallpaperPalettes();
     miniPreview.Invalidate();
    });
   };

   radiusSlider=new IosSlider{Minimum=0,Maximum=80};radiusBox=new StableNumeric(0,80,0,1m);
   BindSliderAndBox(radiusSlider,radiusBox,delegate(int v){BatchEditAppearance(false,delegate(Zone z){z.Radius=v;});});

   var imgWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   customImgPickBtn=new IosButton{Text=Ui.Text("选择图片","Choose Image"),Height=IosTheme.S(28),Location=new Point(0,1),Kind=IosButtonKind.Secondary};
   customImgPickBtn.Width=FitPillWidth(customImgPickBtn.Text,88);
   customImgClearBtn=new IosButton{Text=Ui.Text("清除","Clear"),Height=IosTheme.S(28),Location=new Point(customImgPickBtn.Right+IosTheme.S(6),1),Kind=IosButtonKind.Ghost};
   customImgClearBtn.Width=FitPillWidth(customImgClearBtn.Text,56);
   customImgPickBtn.Click+=delegate{PickCustomZoneImage();};
   customImgClearBtn.Click+=delegate{BatchEditAppearance(true,delegate(Zone z){z.CustomImage="";});LoadAppearanceFields();};
   imgWrap.Width=customImgClearBtn.Right+2;
   imgWrap.Controls.AddRange(new Control[]{customImgPickBtn,customImgClearBtn});

   borderWidthSeg=new IosSegment(new[]{Ui.Text("无","0"),"1px","2px","3px","4px"},new[]{"0","1","2","3","4"});
   borderWidthSeg.SelectedIndexChanged+=delegate{if(loading)return;int bw=borderWidthSeg.SelectedIndex;BatchEditAppearance(true,delegate(Zone z){z.BorderWidth=bw;});};

   borderAlphaSlider=new IosSlider{Minimum=0,Maximum=100};borderAlphaBox=new StableNumeric(0,100,0,1m);
   BindSliderAndBox(borderAlphaSlider,borderAlphaBox,delegate(int v){int ba=Zone.PercentToByte(v);BatchEditAppearance(false,delegate(Zone z){z.BorderAlpha=ba;});});

   shadowSwitch=new IosSwitch();
   shadowSwitch.CheckedChanged+=delegate{if(loading)return;bool on=shadowSwitch.Checked;BatchEditAppearance(true,delegate(Zone z){z.SoftShadow=on;});};

   FinishCard(matCard,
    MakeSettingRow(Ui.Text("底色与文字色","Fill & Text Color"),Ui.Text("对当前选中的全部桌面分区生效","Applies to all currently selected zones"),colorWrap,true),
    MakeSliderRow(Ui.Text("整体浓度","Overall Opacity"),alphaSlider,alphaBox,"%",true),
    MakeSliderRow(Ui.Text("背景模糊度","Background Blur"),blurSlider,blurBox,"",true),
    MakeSettingRow(Ui.Text("动态壁纸实时采样","Live Wallpaper Sampling"),Ui.Text("Wallpaper Engine 等动态壁纸点此采样，解锁真实毛玻璃与亚克力","Sample live Wallpaper Engine frames for true Blur & Acrylic"),liveWpBtn,true),
    MakeSliderRow(Ui.Text("圆角半径","Corner Radius"),radiusSlider,radiusBox,"px",true),
    MakeSettingRow(Ui.Text("自定义分区底图","Custom Background"),Ui.Text("可选用本地图片作为分区专属背景","Use a local image as a custom zone backdrop"),imgWrap,true),
    MakeSettingRow(Ui.Text("边框粗细","Border Width"),null,borderWidthSeg,true),
    MakeSliderRow(Ui.Text("边框透明度","Border Opacity"),borderAlphaSlider,borderAlphaBox,"%",true),
    MakeSettingRow(Ui.Text("柔和外阴影","Soft Drop Shadow"),Ui.Text("在分区边缘添加细腻的浮起层次","Adds subtle ambient elevation around zones"),shadowSwitch,false)
   );

   // Section 4: Title & Typography Card
   var typTitle=MakeSectionTitle(Ui.Text("标题与排版","Title & Typography"),18);
   var typCard=new IosCard{Tag=8};
   showTitleSwitch=new IosSwitch();
   showTitleSwitch.CheckedChanged+=delegate{if(loading)return;bool on=showTitleSwitch.Checked;BatchEditAppearance(true,delegate(Zone z){z.ShowTitle=on;});};

   titleStyleSeg=new IosSegment(new[]{Ui.Text("纯文字","Plain"),Ui.Text("顶部色条","Top Bar"),Ui.Text("悬浮胶囊","Capsule")},new[]{ZoneTitleStyles.Plain,ZoneTitleStyles.Bar,ZoneTitleStyles.Pill});
   titleStyleSeg.SelectedIndexChanged+=delegate{if(loading)return;string ts=titleStyleSeg.SelectedValue;BatchEditAppearance(true,delegate(Zone z){z.TitleStyle=ts;});};

   titleAlignSeg=new IosSegment(new[]{Ui.Text("左","Left"),Ui.Text("中","Center"),Ui.Text("右","Right")},new[]{ZoneTitleAligns.Left,ZoneTitleAligns.Center,ZoneTitleAligns.Right});
   titleAlignSeg.SelectedIndexChanged+=delegate{if(loading)return;string ta=titleAlignSeg.SelectedValue;BatchEditAppearance(true,delegate(Zone z){z.TitleAlign=ta;});};

   fontBox=new CleanDropdown(180);
   fontBox.SetItems(new[]{"黑体","Microsoft YaHei UI","Segoe UI"});
   fontBox.SelectedIndexChanged+=delegate{if(loading||string.IsNullOrEmpty(fontBox.SelectedItem))return;string fn=fontBox.SelectedItem;BatchEditAppearance(true,delegate(Zone z){z.TitleFont=fn;});};

   titleSizeSlider=new IosSlider{Minimum=10,Maximum=48};titleSizeBox=new StableNumeric(10,48,0,1m);
   BindSliderAndBox(titleSizeSlider,titleSizeBox,delegate(int v){BatchEditAppearance(false,delegate(Zone z){z.TitleSize=v;});});

   headerExtraSlider=new IosSlider{Minimum=-10,Maximum=60};headerExtraBox=new StableNumeric(-10,60,0,1m);
   BindSliderAndBox(headerExtraSlider,headerExtraBox,delegate(int v){BatchEditAppearance(false,delegate(Zone z){z.HeaderExtra=v;});});

   titleAlphaSlider=new IosSlider{Minimum=0,Maximum=100};titleAlphaBox=new StableNumeric(0,100,0,1m);
   BindSliderAndBox(titleAlphaSlider,titleAlphaBox,delegate(int v){int ta=Zone.TransparencyToAlpha(v);BatchEditAppearance(false,delegate(Zone z){z.TitleAlpha=ta;});});

   boldSwitch=new IosSwitch();
   boldSwitch.CheckedChanged+=delegate{if(loading)return;bool b=boldSwitch.Checked;BatchEditAppearance(true,delegate(Zone z){z.TitleBold=b;});};

   titleShadowSwitch=new IosSwitch();
   titleShadowSwitch.CheckedChanged+=delegate{if(loading)return;bool sOn=titleShadowSwitch.Checked;BatchEditAppearance(true,delegate(Zone z){z.TitleShadow=sOn;});};

   FinishCard(typCard,
    MakeSettingRow(Ui.Text("显示标题","Show Title"),null,showTitleSwitch,true),
    MakeSettingRow(Ui.Text("标题样式","Title Style"),null,titleStyleSeg,true),
    MakeSettingRow(Ui.Text("标题对齐","Title Alignment"),null,titleAlignSeg,true),
    MakeSettingRow(Ui.Text("标题字体","Title Font"),null,fontBox,true),
    MakeSliderRow(Ui.Text("标题字号","Title Font Size"),titleSizeSlider,titleSizeBox,"px",true),
    MakeSliderRow(Ui.Text("卡片上方延伸","Header Extension"),headerExtraSlider,headerExtraBox,"px",true),
    MakeSliderRow(Ui.Text("标题透明度","Title Transparency"),titleAlphaSlider,titleAlphaBox,"%",true),
    MakeSettingRow(Ui.Text("标题加粗","Bold Title"),null,boldSwitch,true),
    MakeSettingRow(Ui.Text("标题文字阴影","Title Shadow"),Ui.Text("浅色或透明背景时可关闭以获得极简字效","Disable for a flatter look on bright backdrops"),titleShadowSwitch,false)
   );

   var tbTitle=MakeSectionTitle(Ui.Text("任务栏高级美化（内置 TranslucentTB 完整控制）","Taskbar Appearance (Full TranslucentTB Control)"),18);
   var tbCard=new IosCard{Tag=8};

   tbInstallBtn=new IosButton{
    Text=TaskbarManager.IsAvailable?Ui.Text("更新 / 重装组件","Update / Reinstall"):Ui.Text("一键自动安装并运行","One-Click Install & Run"),
    Kind=TaskbarManager.IsAvailable?IosButtonKind.Secondary:IosButtonKind.Primary,
    Height=IosTheme.S(30)
   };
   tbInstallBtn.Width=FitPillWidth(tbInstallBtn.Text,136);
   tbInstallStatusLbl=new Label{
    Text=TaskbarManager.IsAvailable?Ui.Text("已就绪：便携版组件已安装，可直接在下方配置 7 大场景状态","Ready: Portable component installed; configure all 7 states below"):Ui.Text("点击右侧按钮自动下载、解压并启动 TranslucentTB（无需手动打开网页）","Click to automatically download, extract & start TranslucentTB"),
    AutoSize=true,Font=IosTheme.F(11.3f),ForeColor=IosTheme.TextSecondary,BackColor=Color.Transparent
   };
   var tbImportBtn=new IosButton{Text=Ui.Text("导入便携 ZIP","Import Portable ZIP"),Kind=IosButtonKind.Secondary,Height=IosTheme.S(30)};
   tbImportBtn.Width=FitPillWidth(tbImportBtn.Text,100);
   Action<string> installComponent=delegate(string localPackage){
    if(TaskbarManager.IsInstalling)return;
    tbInstallBtn.Enabled=false;
    tbImportBtn.Enabled=false;
    tbInstallBtn.Text=Ui.Text("正在安装…","Installing…");
    TaskbarManager.InstallPortableAsync(
     delegate(string msg){
      if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)delegate{
       if(IsDisposed)return;
       tbInstallStatusLbl.Text=msg;
       app.SetStatus(msg);
      });
     },
     delegate(bool ok,string msg){
      if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)delegate{
       if(IsDisposed)return;
       tbInstallBtn.Enabled=true;
       tbImportBtn.Enabled=true;
       tbInstallBtn.Text=TaskbarManager.IsAvailable?Ui.Text("更新 / 重装组件","Update / Reinstall"):Ui.Text("一键自动安装并运行","One-Click Install & Run");
       tbInstallBtn.Kind=TaskbarManager.IsAvailable?IosButtonKind.Secondary:IosButtonKind.Primary;
       tbInstallBtn.Width=FitPillWidth(tbInstallBtn.Text,136);
       tbInstallStatusLbl.Text=msg;
       app.SetStatus(msg);
       if(ok){
        app.Layout.TaskbarEnabled=true;
        app.Save();
        app.SyncTaskbar();
        SyncSettingsToggles();
       }else{
        app.SyncTaskbar();
        app.SetStatus(msg);
        UpdateTaskbarControlsEnabled();
       }
      });
     },localPackage);
   };
   tbInstallBtn.Click+=delegate{installComponent(null);};
   tbImportBtn.Click+=delegate{
    using(var dialog=new OpenFileDialog{Filter=Ui.Text("官方 TranslucentTB 便携 ZIP (*.zip)|*.zip","Official TranslucentTB portable ZIP (*.zip)|*.zip"),CheckFileExists=true}){
     if(dialog.ShowDialog(this)==DialogResult.OK)installComponent(dialog.FileName);
    }
   };
   var installRow=new Panel{Height=IosTheme.S(108),Dock=DockStyle.Top,BackColor=Color.Transparent};
   var instTitle=new Label{Text=Ui.Text("TranslucentTB 组件（自动化安装）","TranslucentTB Component (Automated)"),AutoSize=true,Font=IosTheme.F(13f),ForeColor=IosTheme.TextPrimary,BackColor=Color.Transparent};
   installRow.Controls.AddRange(new Control[]{instTitle,tbInstallStatusLbl,tbInstallBtn,tbImportBtn});
   installRow.Resize+=delegate{
    int padX=IosTheme.S(16);
    int topY=IosTheme.S(8);
    instTitle.Location=new Point(padX,topY);
    tbInstallStatusLbl.Location=new Point(padX,topY+instTitle.Height+IosTheme.S(3));
    tbInstallStatusLbl.AutoSize=false;
    tbInstallStatusLbl.Size=new Size(Math.Max(1,installRow.Width-2*padX),IosTheme.S(36));
    int buttonsY=installRow.Height-tbInstallBtn.Height-IosTheme.S(8);
    tbInstallBtn.Location=new Point(padX,buttonsY);
    tbImportBtn.Location=new Point(tbInstallBtn.Right+IosTheme.S(10),buttonsY);
   };
   installRow.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),installRow.Height-1,installRow.Width-IosTheme.S(16),installRow.Height-1);
   };

   taskbarSwitch=new IosSwitch();
   taskbarSwitch.CheckedChanged+=delegate{
    if(loading)return;
    app.Layout.TaskbarEnabled=taskbarSwitch.Checked;
    UpdateTaskbarControlsEnabled();
    app.Save();
    app.SyncTaskbar();
   };

   // 7 Dynamic Taskbar States selector bar (1:1 parity with TranslucentTB)
   var stateTabsRow=new Panel{Height=IosTheme.S(78),Dock=DockStyle.Top,BackColor=Color.Transparent,Padding=new Padding(IosTheme.S(14),IosTheme.S(8),IosTheme.S(14),IosTheme.S(8))};
   var stateTabsFlow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,BackColor=Color.Transparent};
   var stateDefs=new[]{
    Tuple.Create("desktop",  Ui.Text("在桌面时","Desktop")),
    Tuple.Create("visible",  Ui.Text("打开任何窗口时","Visible Window")),
    Tuple.Create("maximized",Ui.Text("窗口最大化时","Maximized")),
    Tuple.Create("start",    Ui.Text("开始菜单","Start Menu")),
    Tuple.Create("search",   Ui.Text("搜索菜单","Search")),
    Tuple.Create("task_view",Ui.Text("任务视图","Task View")),
    Tuple.Create("battery",  Ui.Text("节电模式","Battery Saver"))
   };
   tbStateBtns.Clear();
   foreach(var sd in stateDefs){
    string key=sd.Item1;
    var sb=new IosButton{Text=sd.Item2,Height=IosTheme.S(26),Kind=(key==activeTaskbarStateKey)?IosButtonKind.Primary:IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(6),IosTheme.S(6))};
    sb.Width=FitPillWidth(sb.Text,68);
    sb.Click+=delegate{
     activeTaskbarStateKey=key;
     LoadActiveTaskbarStateUi();
    };
    tbStateBtns[key]=sb;
    stateTabsFlow.Controls.Add(sb);
   }
   stateTabsRow.Controls.Add(stateTabsFlow);
   stateTabsRow.Paint+=delegate(object s,PaintEventArgs e){
    using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),stateTabsRow.Height-1,stateTabsRow.Width-IosTheme.S(16),stateTabsRow.Height-1);
   };

   Action commitTaskbarState=delegate{
    if(loading)return;
    var st=app.Layout.GetTaskbarState(activeTaskbarStateKey);
    if(activeTaskbarStateKey=="desktop"){
     app.Layout.TaskbarMode=st.Accent;
     app.Layout.TaskbarHideLine=!st.ShowLine;
    }else if(activeTaskbarStateKey=="maximized"){
     app.Layout.TaskbarMaximizedNormal=(st.Enabled&&st.Accent=="normal");
    }
    app.ScheduleSave();
    app.ScheduleTaskbar();
   };

   taskbarStateEnSwitch=new IosSwitch();
   taskbarStateEnSwitch.CheckedChanged+=delegate{
    if(loading)return;
    var st=app.Layout.GetTaskbarState(activeTaskbarStateKey);
    st.Enabled=activeTaskbarStateKey=="desktop"||taskbarStateEnSwitch.Checked;
    commitTaskbarState();
   };

   taskbarModeSeg=new IosSegment(
    new[]{Ui.Text("正常","Normal"),Ui.Text("不透明","Opaque"),Ui.Text("透明","Clear"),Ui.Text("模糊","Blur"),Ui.Text("亚克力","Acrylic")},
    new[]{"normal","opaque","clear","blur","acrylic"});
   taskbarModeSeg.SelectedIndexChanged+=delegate{
    if(loading)return;
    var st=app.Layout.GetTaskbarState(activeTaskbarStateKey);
    st.Accent=taskbarModeSeg.SelectedValue;
    if(st.ColorHex=="#00000000"&&(st.Accent=="acrylic"||st.Accent=="opaque"||st.Accent=="blur")){
     st.ColorHex=TaskbarStateConfig.DefaultColorFor(st.Accent);
     LoadActiveTaskbarStateUi();
    }
    commitTaskbarState();
   };

   tbColorSwatch=new IosColorSwatch{Text=Ui.Text("主题色","Accent Color"),SwatchColor=Color.FromArgb(20,24,32),Width=IosTheme.S(118),Height=IosTheme.S(30)};
   tbColorSwatch.Click+=delegate{
    var st=app.Layout.GetTaskbarState(activeTaskbarStateKey);
    int curA;var curC=TaskbarStateConfig.ParseColor(st.ColorHex,out curA);
    using(var dlg=new ColorDialog{FullOpen=true,Color=curC}){
     if(dlg.ShowDialog(this)==DialogResult.OK){
      int useA=curA<16?128:curA;
      st.ColorHex=TaskbarStateConfig.FormatHex(dlg.Color,useA);
      LoadActiveTaskbarStateUi();
      commitTaskbarState();
     }
    }
   };

   tbAlphaSlider=new IosSlider{Minimum=0,Maximum=100};
   tbAlphaBox=new StableNumeric(0,100,0,1m);
   BindSliderAndBox(tbAlphaSlider,tbAlphaBox,delegate(int v){
    var st=app.Layout.GetTaskbarState(activeTaskbarStateKey);
    int tmpA;var c=TaskbarStateConfig.ParseColor(st.ColorHex,out tmpA);
    st.ColorHex=TaskbarStateConfig.FormatHex(c,(int)Math.Round(v*2.55));
    commitTaskbarState();
   });

   tbBlurSlider=new IosSlider{Minimum=0,Maximum=40};
   tbBlurBox=new StableNumeric(0,40,0,1m);
   BindSliderAndBox(tbBlurSlider,tbBlurBox,delegate(int v){
    app.Layout.GetTaskbarState(activeTaskbarStateKey).BlurRadius=v;
    commitTaskbarState();
   });

   taskbarLineSwitch=new IosSwitch();
   taskbarLineSwitch.CheckedChanged+=delegate{
    if(loading)return;
    app.Layout.GetTaskbarState(activeTaskbarStateKey).ShowLine=taskbarLineSwitch.Checked;
    commitTaskbarState();
   };

   taskbarPeekSwitch=new IosSwitch();
   taskbarPeekSwitch.CheckedChanged+=delegate{
    if(loading)return;
    app.Layout.GetTaskbarState(activeTaskbarStateKey).ShowPeek=taskbarPeekSwitch.Checked;
    commitTaskbarState();
   };

   // Advanced actions bar (mirrors TranslucentTB Advanced menu + one-click apply to all states)
   var advRow=new Panel{Height=IosTheme.S(48),Dock=DockStyle.Top,BackColor=Color.Transparent,Padding=new Padding(IosTheme.S(14),IosTheme.S(9),IosTheme.S(14),IosTheme.S(9))};
   var advFlow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,BackColor=Color.Transparent};
   var tbApplyAllBtn=new IosButton{Text=Ui.Text("应用到全部场景","Apply to All"),Height=IosTheme.S(28),Kind=IosButtonKind.Primary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   tbApplyAllBtn.Width=FitPillWidth(tbApplyAllBtn.Text,106);
   tbApplyAllBtn.Click+=delegate{
    TaskbarManager.ApplyStateToAll(app.Layout,activeTaskbarStateKey);
    app.Save();
    app.SyncTaskbar();
    LoadActiveTaskbarStateUi();
    app.SetStatus(Ui.Text("已将当前材质与配色同步到全部任务栏场景","Applied current style to all taskbar states"));
   };
   tbReloadBtn=new IosButton{Text=Ui.Text("重置状态","Reload"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   tbReloadBtn.Width=FitPillWidth(tbReloadBtn.Text,74);
   tbReloadBtn.Click+=delegate{var msg=TaskbarManager.Reload(app.Layout);ShowTaskbarOwner();app.SetStatus(msg??Ui.Text("已重置任务栏动态状态","Taskbar state reloaded"));};
   tbEditCfgBtn=new IosButton{Text=Ui.Text("编辑 JSON","Edit JSON"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   tbEditCfgBtn.Width=FitPillWidth(tbEditCfgBtn.Text,82);
   tbEditCfgBtn.Click+=delegate{TaskbarManager.OpenConfigFile(app.Layout);};
   tbResetBtn=new IosButton{Text=Ui.Text("恢复默认","Reset"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary,Margin=new Padding(0,0,IosTheme.S(8),0)};
   tbResetBtn.Width=FitPillWidth(tbResetBtn.Text,74);
   tbResetBtn.Click+=delegate{app.Layout.ResetTaskbarStates();app.Save();app.SyncTaskbar();LoadActiveTaskbarStateUi();app.SetStatus(Ui.Text("任务栏设置已恢复默认","Taskbar settings reset"));};
   tbOpenDirBtn=new IosButton{Text=Ui.Text("插件目录","Folder"),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary};
   tbOpenDirBtn.Width=FitPillWidth(tbOpenDirBtn.Text,74);
   tbOpenDirBtn.Click+=delegate{TaskbarManager.OpenInstallFolder();};
   advFlow.Controls.AddRange(new Control[]{tbApplyAllBtn,tbReloadBtn,tbEditCfgBtn,tbResetBtn,tbOpenDirBtn});
   advRow.Controls.Add(advFlow);

   FinishCard(tbCard,
    installRow,
    MakeSettingRow(Ui.Text("启用任务栏透明集成","Enable Taskbar Integration"),Ui.Text("自动接管并托管任务栏美化，退出本软件时自动清理","Automatically manages taskbar appearance while DesktopZones runs"),taskbarSwitch,true),
    stateTabsRow,
    MakeSettingRow(Ui.Text("启用当前场景规则","Enable This State"),Ui.Text("「在桌面时」始终作为基础状态生效，其余 6 种场景可独立开关","Desktop state is always active; other 6 states can be toggled individually"),taskbarStateEnSwitch,true),
    MakeSettingRow(Ui.Text("场景外观材质","Appearance Accent"),null,taskbarModeSeg,true),
    MakeSettingRow(Ui.Text("场景主题色","Accent Color"),Ui.Text("搭配模糊 / 亚克力 / 不透明材质调节染色","Custom tint for Blur, Acrylic, or Opaque states"),tbColorSwatch,true),
    MakeSliderRow(Ui.Text("主题色不透明度","Tint Opacity"),tbAlphaSlider,tbAlphaBox,"%",true),
    MakeSliderRow(Ui.Text("毛玻璃模糊半径","Blur Radius (Win11 22H2+)"),tbBlurSlider,tbBlurBox,"px",true),
    MakeSettingRow(Ui.Text("显示任务栏细线","Show Taskbar Border Line"),null,taskbarLineSwitch,true),
    MakeSettingRow(Ui.Text("显示桌面透视按钮","Show Desktop Peek Button"),null,taskbarPeekSwitch,true),
    advRow
   );

   host.Controls.AddRange(new Control[]{styleTitle,p1StyleGrid,presetTitle,p1PresetGrid,wpHeaderBar,p1WpGrid,matTitle,matCard,typTitle,typCard,tbTitle,tbCard});
  }

  void LayoutStickyAppearanceBar(){
   if(p1StickyHost==null||p1StickyCard==null)return;
   int cw=ContentWidth(p1StickyHost.Width), cx=ContentLeftX(p1StickyHost.Width);
   int cardH=IosTheme.S(222);
   p1StickyCard.SetBounds(cx,IosTheme.S(2),cw,cardH);
   int pad=IosTheme.S(12), gap=IosTheme.S(14);
   int availH=cardH-pad*2;
   var scr=ScreenForSelection();
   double aspect=(double)scr.WorkingArea.Width/Math.Max(1,scr.WorkingArea.Height);
   int scrW=Math.Min((int)Math.Round(availH*aspect),(int)Math.Round(cw*0.54));
   int scrH=Math.Min(availH,(int)Math.Round(scrW/aspect));
   miniPreview.SetBounds(cw-pad-scrW,pad+(availH-scrH)/2,scrW,scrH);
   p1PillBar.SetBounds(pad,pad,Math.Max(IosTheme.S(140),miniPreview.Left-pad-gap),availH);
  }

  bool fontsLoaded;
  int fontRequest;
  static string[] cachedFontNames;
  static DateTime fontCacheUntil;
  void PopulateFonts(){
   if(fontsLoaded)return;
   fontsLoaded=true;
   if(cachedFontNames!=null&&DateTime.UtcNow<fontCacheUntil){
    fontBox.SetItems(cachedFontNames);
    fontBox.Enabled=app.ActiveTargets().Count>0;
    if(app.Selected!=null)fontBox.SetQuietText(app.Selected.TitleFont);
    return;
   }
   int request=++fontRequest;
   fontBox.Enabled=false;
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    string[] names;
    try{names=ReadFontNames();}catch(Exception){names=new[]{"黑体","Microsoft YaHei UI","Segoe UI"};}
    try{
     BeginInvoke((Action)delegate{
      if(IsDisposed||request!=fontRequest)return;
      cachedFontNames=names;fontCacheUntil=DateTime.UtcNow.AddMinutes(5);
      fontBox.SetItems(names);
      if(app.Selected!=null)fontBox.SetQuietText(app.Selected.TitleFont);
      fontBox.Enabled=app.ActiveTargets().Count>0;
     });
    }catch(InvalidOperationException){}
   });
  }

  static string[] ReadFontNames(){
   var preferred=new[]{"黑体","微软雅黑","Microsoft YaHei UI","等线","宋体","楷体","Segoe UI","Arial"};
   var installed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   try{
    foreach(var f in FontFamily.Families){
     using(f){
      if(!string.IsNullOrWhiteSpace(f.Name)&&(f.IsStyleAvailable(FontStyle.Regular)||f.IsStyleAvailable(FontStyle.Bold)))installed.Add(f.Name);
     }
    }
   }catch(ArgumentException){}
   var list=new List<string>();
   foreach(var p in preferred)if(installed.Contains(p))list.Add(p);
   foreach(var name in installed.OrderBy(n=>n))if(!preferred.Contains(name))list.Add(name);
   if(list.Count==0)list.Add("黑体");
   return list.ToArray();
  }

  void BindSliderAndBox(IosSlider slider,StableNumeric num,Action<int> apply){
   slider.DragStarted+=delegate{if(!undoPushedForDrag){app.PushUndo();undoPushedForDrag=true;UpdateUndoButtons();}};
   slider.DragEnded+=delegate{undoPushedForDrag=false;app.FlushRender();app.Save();};
   slider.ValueChanged+=delegate{if(loading)return;num.SetQuiet(slider.Value);apply(slider.Value);};
   num.Committed+=delegate{if(loading)return;app.PushUndo();int v=(int)Math.Round(num.Value,MidpointRounding.AwayFromZero);slider.SetQuiet(v);apply(v);app.FlushRender();app.Save();UpdateUndoButtons();};
  }

  void BatchEditAppearance(bool pushUndoAndSave,Action<Zone> mutate){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   if(pushUndoAndSave)app.PushUndo();
   foreach(var z in targets){mutate(z);z.Normalize();}
   if(pushUndoAndSave){
    app.Save();UpdateUndoButtons();
    app.Render();
    foreach(Control c in zoneListHost.Controls)c.Invalidate();
   }else{
    app.ScheduleSave();
    app.ScheduleRender();
   }
   miniPreview.Invalidate();
   if(activePage==0)preview.Invalidate();
  }

  void ApplyPreset(StylePreset preset){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   app.PushUndo();foreach(var z in targets)preset.ApplyTo(z);
   app.Save();app.Render();LoadAppearanceFields();
   miniPreview.Invalidate();preview.Invalidate();RebuildZoneRows();RebuildAppearancePills();UpdateUndoButtons();
  }

  void SampleWallpaperPalettes(){
   bool fromWp;
   IntPtr host=app.Overlays.Count>0?app.Overlays[0].Host:IntPtr.Zero;
   var palettes=Effects.ExtractWallpaperPalettes(out fromWp,host);
   wpHintLabel.Text=fromWp
    ?Ui.Text("已从当前壁纸提取 3 组和谐方案，点击即套用","Sampled 3 palettes from your current wallpaper")
    :Ui.Text("已生成 3 组均衡方案，点击即套用","Generated 3 balanced palettes");
   p1WpGrid.SuspendLayout();
   while(p1WpGrid.Controls.Count>0)p1WpGrid.Controls[p1WpGrid.Controls.Count-1].Dispose();
   wpCards.Clear();
   foreach(var p in palettes){
    var captured=p;
    var card=new SelectableOptionCard{Text=captured.Label,SwatchFill=captured.Fill};
    card.Click+=delegate{ApplyPreset(captured);};
    wpCards.Add(card);p1WpGrid.Controls.Add(card);
   }
   p1WpGrid.ResumeLayout();
   LayoutCardGrid(p1WpGrid,wpCards,3,46,10);
   LayoutPageStack(1);
  }

  void PickCustomZoneImage(){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   using(var dlg=new OpenFileDialog{Filter=Ui.Text("图片文件 (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp","Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp")}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    string path=dlg.FileName;
    BatchEditAppearance(true,delegate(Zone z){z.CustomImage=path;});
    LoadAppearanceFields();
   }
  }

  void PickBatchColor(bool isFill){
   var targets=app.ActiveTargets();if(targets.Count==0)return;
   var first=targets[0];
   using(var dlg=new ColorDialog{FullOpen=true,Color=isFill?Color.FromArgb(first.R,first.G,first.B):Color.FromArgb(first.TextR,first.TextG,first.TextB)}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    var c=dlg.Color;
    BatchEditAppearance(true,delegate(Zone z){if(isFill){z.R=c.R;z.G=c.G;z.B=c.B;}else{z.TextR=c.R;z.TextG=c.G;z.TextB=c.B;}});
    RebuildAppearancePills();
    LoadAppearanceFields();
   }
  }

  void RebuildAppearancePills(){
   if(p1PillBar==null)return;
   p1PillBar.SuspendLayout();
   while(p1PillBar.Controls.Count>0)p1PillBar.Controls[p1PillBar.Controls.Count-1].Dispose();
   bool allSelected=app.Layout.Zones.Count>0&&app.ActiveTargets().Count>=app.Layout.Zones.Count;
   var allChip=new IosChip{Text=Ui.Text("全部","All"),Selected=allSelected,Width=IosTheme.S(52),Margin=new Padding(0,0,IosTheme.S(6),IosTheme.S(6))};
   allChip.Click+=delegate{
    if(app.Layout.Zones.Count==0)return;
    if(app.ActiveTargets().Count>=app.Layout.Zones.Count)app.SelectSingle(app.Layout.Zones[0]);
    else app.SetSelection(app.Layout.Zones);
    SyncSelectionUi();
   };
   p1PillBar.Controls.Add(allChip);
   using(var mf=IosTheme.F(12f)){
    foreach(var z in app.Layout.Zones){
     var captured=z;
     int w=Math.Max(IosTheme.S(72),Math.Min(IosTheme.S(142),TextRenderer.MeasureText(captured.Name,mf).Width+IosTheme.S(34)));
     var chip=new IosChip{Text=captured.Name,DotColor=Color.FromArgb(255,captured.R,captured.G,captured.B),Selected=app.IsSelected(captured),Width=w,Margin=new Padding(0,0,IosTheme.S(6),IosTheme.S(6))};
     chip.Click+=delegate{app.ToggleSelection(captured);SyncSelectionUi();};
     p1PillBar.Controls.Add(chip);
    }
   }
   p1PillBar.ResumeLayout();
  }

  // =========================================================================
  // PAGE 2: PROFILES & TEMPLATES
  // =========================================================================
  void BuildPage2Profiles(){
   var host=scrollers[2].Content;

   var profTitle=MakeSectionTitle(Ui.Text("我的布局方案","My Layout Profiles"),6);
   var profCard=new IosCard{Tag=8,Height=IosTheme.S(140)};
   var addProfRow=new Panel{Dock=DockStyle.Top,Height=IosTheme.S(54),BackColor=Color.Transparent};
   addProfRow.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),addProfRow.Height-1,addProfRow.Width-IosTheme.S(16),addProfRow.Height-1);};
   profileNameBox=new CleanTextBox(260){Location=new Point(IosTheme.S(16),IosTheme.S(11))};
   var saveProfBtn=new IosButton{Text=Ui.Text("保存当前方案","Save Profile"),Height=IosTheme.S(32),Kind=IosButtonKind.Primary};
   saveProfBtn.Width=FitPillWidth(saveProfBtn.Text,106);
   saveProfBtn.Click+=delegate{SaveCurrentAsProfile();};
   addProfRow.Resize+=delegate{
    saveProfBtn.Location=new Point(addProfRow.Width-saveProfBtn.Width-IosTheme.S(16),IosTheme.S(11));
    profileNameBox.Width=Math.Max(IosTheme.S(140),saveProfBtn.Left-IosTheme.S(28));
   };
   addProfRow.Controls.AddRange(new Control[]{profileNameBox,saveProfBtn});

   profileListHost=new Panel{Dock=DockStyle.Fill,BackColor=Color.Transparent};
   profCard.Controls.Add(profileListHost);
   profCard.Controls.Add(addProfRow);

   var tplTitle=MakeSectionTitle(Ui.Text("一键网格模板","Quick Grid Templates"),18);
   tplGridHost=new Panel{Tag=8,Height=IosTheme.S(146),BackColor=Color.Transparent};
   var tDefs=new[]{
    new{Key="quad",Zh="经典四宫格",En="2×2 Quad",DZ="均衡四分区工作台",DE="Balanced 4-zone desktop"},
    new{Key="left_focus",Zh="左大右二",En="Left Focus",DZ="左侧大主区配右侧两栏",DE="Wide main panel + 2 stacked"},
    new{Key="three_col",Zh="三栏专注",En="3 Columns",DZ="高频 / 进行中 / 归档",DE="Daily, active, and archive"},
    new{Key="dock",Zh="底部停靠栏",En="Bottom Dock",DZ="上方双区 + 底部宽停靠栏",DE="Two upper zones + wide dock"},
    new{Key="ultrawide",Zh="21:9 带鱼屏",En="Ultrawide 5",DZ="适配宽屏的五分区编排",DE="5 zones tuned for ultrawide"}
   };
   tplCards.Clear();
   foreach(var t in tDefs){
    string key=t.Key;
    var card=new SelectableOptionCard{Text=Ui.Text(t.Zh,t.En),Subtitle=Ui.Text(t.DZ,t.DE)};
    card.Click+=delegate{
     if(!app.CanReplace(new Zone[0]))return;
     app.PushUndo();string sc=Screen.PrimaryScreen.DeviceName;
     var cur=app.ActiveTargets().FirstOrDefault();if(cur!=null)sc=cur.ScreenName;
     var screenObj=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==sc)??Screen.PrimaryScreen;
     app.Layout.Zones=DesktopZones.Layout.BuildTemplate(key,sc);
     app.SelectSingle(app.Layout.Zones.FirstOrDefault());
     app.SnapAll();
     DesktopZones.Layout.SeparateOverlaps(app.Layout.Zones,screenObj,(int)Math.Ceiling(52*IosTheme.DpiScale),(int)Math.Ceiling(18*IosTheme.DpiScale));
     app.Save();app.Render();RefreshAll();
    };
    tplCards.Add(card);tplGridHost.Controls.Add(card);
   }
   tplGridHost.Resize+=delegate{LayoutCardGrid(tplGridHost,tplCards,3,62,10);};

   var backupTitle=MakeSectionTitle(Ui.Text("多屏记忆与配置备份","Multi-Display & Backup"),18);
   var backupCard=new IosCard{Tag=8};
   autoMonitorSwitch=new IosSwitch();
   autoMonitorSwitch.CheckedChanged+=delegate{
    if(loading)return;app.Layout.AutoMonitorProfile=autoMonitorSwitch.Checked;
    app.Save();
   };

   var ioWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   var exportBtn=new IosButton{Text=Ui.Text("导出","Export"),Height=IosTheme.S(30),Location=new Point(0,0),Kind=IosButtonKind.Secondary};
   exportBtn.Width=FitPillWidth(exportBtn.Text,68);
   var importBtn=new IosButton{Text=Ui.Text("导入","Import"),Height=IosTheme.S(30),Location=new Point(exportBtn.Right+IosTheme.S(8),0),Kind=IosButtonKind.Secondary};
   importBtn.Width=FitPillWidth(importBtn.Text,68);
   exportBtn.Click+=delegate{ExportLayout();};importBtn.Click+=delegate{ImportLayout();};
   ioWrap.Width=importBtn.Right+2;ioWrap.Controls.AddRange(new Control[]{exportBtn,importBtn});

   var resetBtn=new IosButton{Text=Ui.Text("恢复默认","Reset"),Height=IosTheme.S(30),Kind=IosButtonKind.Danger};
   resetBtn.Width=FitPillWidth(resetBtn.Text,82);
   resetBtn.Click+=delegate{
    if(MessageBox.Show(this,Ui.Text("确定恢复默认 4 个分区布局吗？（可使用撤销恢复）","Reset to the default 4-zone layout? (You can undo this.)"),Ui.Text("恢复默认","Reset Layout"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
    if(!app.CanReplace(new Zone[0]))return;
    app.PushUndo();app.Layout.Zones=DesktopZones.Layout.Default().Zones;
    app.SelectSingle(app.Layout.Zones.FirstOrDefault());app.SnapAll();app.Save();app.Render();RefreshAll();
   };

   schedule=new IosSegment(new[]{Ui.Text("关闭","Off"),Ui.Text("每日","Daily"),Ui.Text("每周","Weekly")},new[]{"off","daily","weekly"});
   schedule.SelectedIndexChanged+=delegate{if(!loading){app.Layout.BackupSchedule=schedule.SelectedValue;app.Save();}};
   var browseHistory=new IosButton{Text=Ui.Text("查看历史","History"),Width=IosTheme.S(110)};
   browseHistory.Click+=delegate{OrganizationUI.ShowHistory(this,app,false);};
   var migrate=new IosButton{Text=Ui.Text("生成预览","Preview"),Width=IosTheme.S(110)};
   migrate.Click+=delegate{OrganizationUI.ShowHistory(this,app,true);};
   FinishCard(backupCard,
    MakeSettingRow(Ui.Text("布局时光机","Layout history"),Ui.Text("预览、备份或恢复历史布局","Preview, save or restore layouts"),browseHistory,true),
    MakeSettingRow(Ui.Text("自动备份","Scheduled backup"),Ui.Text("开启后也会在编辑前留档","Also saves before edits"),schedule,true),
    MakeSettingRow(Ui.Text("从桌面重建分区","Rebuild from desktop"),Ui.Text("按已有图标的位置分组，不移动文件","Group visible icons without moving files"),migrate,true),
    MakeSettingRow(Ui.Text("按显示器组合自动切换布局","Auto-Switch per Display Setup"),Ui.Text("插拔外接屏时自动恢复对应布局","Remembers layouts for each monitor setup"),autoMonitorSwitch,true),
    MakeSettingRow(Ui.Text("配置文件 (.json)","Configuration File (.json)"),Ui.Text("备份或恢复分区、方案及应用设置。导入支持撤销。","Back up or restore zones, profiles, and settings. Import can be undone."),ioWrap,true),
    MakeSettingRow(Ui.Text("恢复默认布局","Reset Layout"),Ui.Text("将分区还原为初始 4 区布局","Restore the default 4-zone arrangement"),resetBtn,false)
   );

   host.Controls.AddRange(new Control[]{profTitle,profCard,tplTitle,tplGridHost,backupTitle,backupCard});
  }

  void SaveCurrentAsProfile(){
   string name=(profileNameBox.InputText??"").Trim();
   if(string.IsNullOrEmpty(name))name=Ui.Format("方案 {0}","Profile {0}",app.Layout.Profiles.Count+1);
   var existing=app.Layout.Profiles.FirstOrDefault(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
   if(existing!=null)existing.Zones=DesktopZones.Layout.CloneZones(app.Layout.Zones,false);
   else app.Layout.Profiles.Add(new LayoutProfile{Name=name,Zones=DesktopZones.Layout.CloneZones(app.Layout.Zones,false)});
   profileNameBox.InputText="";app.Save();app.RefreshTray();RebuildProfileRows();
  }

  void RebuildProfileRows(){
   var card=profileListHost.Parent as IosCard;
   profileListHost.SuspendLayout();
   while(profileListHost.Controls.Count>0)profileListHost.Controls[profileListHost.Controls.Count-1].Dispose();
   int y=0, rowW=Math.Max(IosTheme.S(420),profileListHost.Width);
   for(int i=0;i<app.Layout.Profiles.Count;i++){
    var prof=app.Layout.Profiles[i];bool hasDiv=(i<app.Layout.Profiles.Count-1);
    var row=new Panel{Height=IosTheme.S(48),Location=new Point(0,y),Width=rowW,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right,BackColor=Color.Transparent};
    if(hasDiv)row.Paint+=delegate(object s,PaintEventArgs e){using(var pen=new Pen(IosTheme.Separator,1f))e.Graphics.DrawLine(pen,IosTheme.S(16),row.Height-1,row.Width-IosTheme.S(16),row.Height-1);};
    var title=new Label{Text=prof.Name,AutoSize=true,Font=IosTheme.F(13f),ForeColor=IosTheme.TextPrimary,Location=new Point(IosTheme.S(16),IosTheme.S(14))};
    var countLbl=new Label{Text=Ui.Format("{0} 个分区","{0} zones",prof.Zones.Count),AutoSize=true,Font=IosTheme.F(11.5f),ForeColor=IosTheme.TextMuted};
    var applyB=new IosButton{Text=Ui.Text("应用","Apply"),Height=IosTheme.S(26),Kind=IosButtonKind.Primary};applyB.Width=FitPillWidth(applyB.Text,58);
    var updateB=new IosButton{Text=Ui.Text("覆盖","Update"),Height=IosTheme.S(26),Kind=IosButtonKind.Secondary};updateB.Width=FitPillWidth(updateB.Text,58);
    var delB=new IosButton{Text=Ui.Text("删除","Delete"),Height=IosTheme.S(26),Kind=IosButtonKind.Danger};delB.Width=FitPillWidth(delB.Text,58);
    applyB.Click+=delegate{app.ApplyProfile(prof);};
    updateB.Click+=delegate{prof.Zones=DesktopZones.Layout.CloneZones(app.Layout.Zones,false);app.Save();RebuildProfileRows();};
    delB.Click+=delegate{app.Layout.Profiles.Remove(prof);app.Save();app.RefreshTray();RebuildProfileRows();};
    Action place=delegate{
     int pad=IosTheme.S(16), gap=IosTheme.S(6), by=(row.Height-delB.Height)/2;
     delB.Location=new Point(row.Width-delB.Width-pad,by);
     updateB.Location=new Point(delB.Left-updateB.Width-gap,by);
     applyB.Location=new Point(updateB.Left-applyB.Width-gap,by);
     title.Location=new Point(pad,(row.Height-title.Height)/2);
     countLbl.Location=new Point(title.Right+IosTheme.S(8),(row.Height-countLbl.Height)/2+1);
    };
    row.Resize+=delegate{place();};
    row.Controls.AddRange(new Control[]{title,countLbl,applyB,updateB,delB});
    place();profileListHost.Controls.Add(row);y+=row.Height;
   }
   if(app.Layout.Profiles.Count==0){
    var empty=new Label{Text=Ui.Text("尚未保存方案，输入名称后点击「保存当前方案」","No saved profiles yet."),ForeColor=IosTheme.TextMuted,Font=IosTheme.F(12f),TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill};
    profileListHost.Controls.Add(empty);y=IosTheme.S(50);
   }
   profileListHost.ResumeLayout();
   if(card!=null){card.Height=IosTheme.S(54)+y+4;LayoutPageStack(2);}
  }

  void ExportLayout(){
   using(var dlg=new SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="DesktopZones-layout.json"}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    try{new Store(dlg.FileName).Save(Store.Deserialize(Store.Serialize(app.Layout)));app.SetStatus(Ui.Text("配置已导出","Configuration exported"));}
    catch(Exception e){MessageBox.Show(this,e.Message,Ui.Text("导出失败","Export Failed"));}
   }
  }

  void ImportLayout(){
   using(var dlg=new OpenFileDialog{Filter="JSON (*.json)|*.json"}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    try{
     OrganizationUI.Apply(app,Store.ReadFile(dlg.FileName));
    }catch(Exception e){MessageBox.Show(this,e.Message,Ui.Text("导入失败","Import Failed"));}
   }
  }

  // =========================================================================
  // PAGE 3: DESKTOP INTERACTION
  // =========================================================================
  void BuildPage3Interaction(){
   var host=scrollers[3].Content;

   var interTitle=MakeSectionTitle(Ui.Text("桌面交互","Desktop Interaction"),6);
   var interCard=new IosCard{Tag=8};
   snapSwitch=new IosSwitch();
   snapSwitch.CheckedChanged+=delegate{if(loading)return;app.Layout.SnapToGrid=snapSwitch.Checked;if(app.Layout.SnapToGrid)app.SnapAll();app.Save();app.Render();preview.Invalidate();LoadFields();};
   guidesSwitch=new IosSwitch();
   guidesSwitch.CheckedChanged+=delegate{if(loading)return;app.Layout.ShowGuides=guidesSwitch.Checked;app.Save();};
   dblClickSwitch=new IosSwitch();
   dblClickSwitch.CheckedChanged+=delegate{if(loading)return;app.Layout.DoubleClickOpensSettings=dblClickSwitch.Checked;app.Save();};
   dblBlankHideSwitch=new IosSwitch();
   dblBlankHideSwitch.CheckedChanged+=delegate{
    if(loading)return;
    app.Layout.DoubleClickDesktopHide=dblBlankHideSwitch.Checked;
    app.SyncBlankDesktopHook();
    UpdateBlankHideModeEnabled();
    app.Save();
   };
   dblBlankHideModeSeg=new IosSegment(
    new[]{Ui.Text("分区","Zones"),Ui.Text("图标","Icons"),Ui.Text("两者","Both"),Ui.Text("全隐","All")},
    new[]{"zones","icons","both","pure"}
   );
   dblBlankHideModeSeg.SelectedIndexChanged+=delegate{
    if(loading)return;
    app.Layout.DoubleClickDesktopHideMode=dblBlankHideModeSeg.SelectedValue;
    app.Save();
   };

   inboxButton=new IosButton{Width=IosTheme.S(146)};
   inboxButton.Click+=delegate{if(app.Inbox!=null){using(var dialog=OrganizationUI.Rules(app))dialog.ShowDialog(this);UpdateInboxText();}};
   var safety=new IosButton{Width=IosTheme.S(138),Text=Ui.Text("查看文件","Review files")};
   safety.Click+=delegate{ArchiveSafety.Show(this,app.Ledger,app);};
   var notes=new IosButton{Width=IosTheme.S(138),Text=Ui.Text("新建便签","New note")};
   notes.Click+=delegate{app.NewNote();};
   FinishCard(interCard,
    MakeSettingRow(Ui.Text("文件安全中心","File safety"),Ui.Text("查找已移动的文件，放回原始目录","Find archived items and return them to their original folders"),safety,true),
    MakeSettingRow(Ui.Text("桌面便签","Sticky notes"),Ui.Text("本地自动保存，支持置顶、折叠与待办","Local autosave, pinning, folding and checklists"),notes,true),
    MakeSettingRow(Ui.Text("智能收纳箱","Smart inbox"),Ui.Text("按类型收纳，支持默认分区、排除项和规则试算","Route new items by type with exclusions"),inboxButton,true),
    MakeSettingRow(Ui.Text("自动对齐桌面网格","Snap to Desktop Grid"),Ui.Text("拖拽分区时自动贴合系统图标网格","Align zones cleanly to the Windows desktop icon grid"),snapSwitch,true),
    MakeSettingRow(Ui.Text("拖拽时显示对齐参考线","Show Alignment Guides"),Ui.Text("靠近其他分区边缘或屏幕中线时显示磁吸参考线","Display smart snap lines against edges and screen center"),guidesSwitch,true),
    MakeSettingRow(Ui.Text("双击分区打开设置","Double-Click Zone for Settings"),Ui.Text("在桌面调整模式中双击任意分区快速返回设置","Quickly return to settings by double-clicking a zone"),dblClickSwitch,true),
    MakeSettingRow(Ui.Text("双击桌面空白处隐藏","Double-Click Blank Desktop to Hide"),Ui.Text("在无图标的桌面空白处双击自动隐身，再次双击还原","Double-click empty desktop space to hide or restore"),dblBlankHideSwitch,true),
    MakeSettingRow(Ui.Text("双击隐藏范围","Hide on double-click"),Ui.Text("全隐会同时隐藏任务栏","All also hides taskbars"),dblBlankHideModeSeg,false)
   );

   host.Controls.AddRange(new Control[]{interTitle,interCard});
  }

  void UpdateInboxText(){
   inboxButton.Text=app.Inbox!=null&&app.Inbox.Running?Ui.Text("已开启 · 编辑规则","On · Edit rules"):Ui.Text("已关闭 · 设置规则","Off · Set rules");
  }

  void UpdateBlankHideModeEnabled(){
   if(dblBlankHideModeSeg!=null)dblBlankHideModeSeg.Enabled=dblBlankHideSwitch!=null&&dblBlankHideSwitch.Checked;
  }

  // =========================================================================
  // PAGE 4: GLOBAL SHORTCUTS (CUSTOMIZABLE LIST)
  // =========================================================================
  Panel MakeHotkeyRow(string id,string title,string sub,Func<bool> getEn,Action<bool> setEn,Func<int> getMod,Action<int> setMod,Func<int> getVk,Action<int> setVk,bool divider){
   var sw=new IosSwitch();
   sw.CheckedChanged+=delegate{if(loading)return;setEn(sw.Checked);app.ApplyHotkeys();app.Save();};
   var btn=new IosButton{Text=FormatHotkey(getMod(),getVk()),Height=IosTheme.S(28),Kind=IosButtonKind.Secondary};
   btn.Width=FitPillWidth(btn.Text,124);

   Action syncBtn=delegate{
    bool rec=(activeHotkeyId==id);
    int regId=id=="open"?1:id=="hide"?2:id=="pure"?3:id=="close"?4:id=="exit"?5:6;
    bool conflict=false;
    app.HotkeyConflicts.TryGetValue(regId,out conflict);
    btn.Kind=(!rec&&conflict)?IosButtonKind.Danger:IosButtonKind.Secondary;
    btn.Text=rec?Ui.Text("请按下组合键…","Press keys…"):(FormatHotkey(getMod(),getVk())+(conflict?Ui.Text("（已被占用）"," (Conflict)"):""));
    btn.Width=FitPillWidth(btn.Text,124);
   };

   btn.Click+=delegate{
    if(activeHotkeyId==id){
     activeHotkeyId=null;
     activeHotkeyHandler=null;
     syncBtn();
     return;
    }
    activeHotkeyId=id;
    foreach(var act in hotkeySyncActions)act();
    activeHotkeyHandler=delegate(Keys keyData){
     Keys code=keyData&Keys.KeyCode;
     if(code==Keys.Escape){
      activeHotkeyId=null;activeHotkeyHandler=null;syncBtn();return true;
     }
     if(code!=Keys.ControlKey&&code!=Keys.ShiftKey&&code!=Keys.Menu&&code!=Keys.LWin&&code!=Keys.RWin&&code!=Keys.None){
      int mods=0;
      if((keyData&Keys.Alt)==Keys.Alt)mods|=0x1;
      if((keyData&Keys.Control)==Keys.Control)mods|=0x2;
      if((keyData&Keys.Shift)==Keys.Shift)mods|=0x4;
      if(mods==0)mods=0x2|0x1;
      setMod(mods);setVk((int)code);
      activeHotkeyId=null;activeHotkeyHandler=null;
      app.ApplyHotkeys();app.Save();
      syncBtn();
      return true;
     }
     return true;
    };
   };

   hotkeySyncActions.Add(delegate{sw.SetQuiet(getEn());syncBtn();});

   var right=new FlowLayoutPanel{Height=IosTheme.S(30),AutoSize=true,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,BackColor=Color.Transparent};
   btn.Margin=new Padding(0,IosTheme.S(1),IosTheme.S(10),0);
   sw.Margin=new Padding(0,IosTheme.S(3),0,0);
   right.Controls.AddRange(new Control[]{btn,sw});
   return MakeSettingRow(title,sub,right,divider);
  }

  void BuildPage4Shortcuts(){
   var host=scrollers[4].Content;
   hotkeySyncActions.Clear();

   var hkHead=new Panel{Tag=6,Height=IosTheme.S(32),BackColor=Color.Transparent};
   var hkTitle=new Label{Text=Ui.Text("自定义快捷键列表","Customizable Shortcuts"),AutoSize=true,Font=IosTheme.F(13.2f,FontStyle.Bold),ForeColor=IosTheme.TextPrimary,BackColor=Color.Transparent,Location=new Point(0,IosTheme.S(6))};
   var resetBtn=new IosButton{Text=Ui.Text("恢复默认","Reset Defaults"),Height=IosTheme.S(26),Kind=IosButtonKind.Secondary};
   resetBtn.Width=FitPillWidth(resetBtn.Text,88);
   resetBtn.Click+=delegate{
    activeHotkeyId=null;activeHotkeyHandler=null;
    app.Layout.HotkeySettings=true;app.Layout.SettingsModifiers=3;app.Layout.SettingsKey=0x44;
    app.Layout.HotkeyCloseEditor=true;app.Layout.CloseEditorModifiers=3;app.Layout.CloseEditorKey=0x51;
    app.Layout.HotkeyExitApp=true;app.Layout.ExitAppModifiers=3;app.Layout.ExitAppKey=0x58;
    app.Layout.HotkeyHide=true;app.Layout.HideModifiers=3;app.Layout.HideKey=0x48;
    app.Layout.HotkeyPureWallpaper=true;app.Layout.PureWallpaperModifiers=3;app.Layout.PureWallpaperKey=0x42;
    app.Layout.HotkeyEditDesktop=true;app.Layout.EditDesktopModifiers=3;app.Layout.EditDesktopKey=0x45;
    app.ApplyHotkeys();app.Save();
    loading=true;try{foreach(var act in hotkeySyncActions)act();}finally{loading=false;}
    app.SetStatus(Ui.Text("已恢复默认快捷键","Default shortcuts restored"));
   };
   hkHead.Resize+=delegate{resetBtn.Location=new Point(hkHead.Width-resetBtn.Width,IosTheme.S(2));};
   hkHead.Controls.AddRange(new Control[]{hkTitle,resetBtn});

   var hkCard=new IosCard{Tag=8};
   FinishCard(hkCard,
    MakeHotkeyRow("open",Ui.Text("打开 / 聚焦应用设置","Open / Focus Settings"),Ui.Text("从任意窗口快速唤出 DesktopZones 设置面板","Open or focus Settings from anywhere"),
     ()=>app.Layout.HotkeySettings,v=>app.Layout.HotkeySettings=v,()=>app.Layout.SettingsModifiers,v=>app.Layout.SettingsModifiers=v,()=>app.Layout.SettingsKey,v=>app.Layout.SettingsKey=v,true),
    MakeHotkeyRow("close",Ui.Text("关闭设置窗口（最小化到托盘）","Close Settings Window"),Ui.Text("关闭当前设置界面并保留后台桌面分区运行","Close Settings window while keeping desktop zones active"),
     ()=>app.Layout.HotkeyCloseEditor,v=>app.Layout.HotkeyCloseEditor=v,()=>app.Layout.CloseEditorModifiers,v=>app.Layout.CloseEditorModifiers=v,()=>app.Layout.CloseEditorKey,v=>app.Layout.CloseEditorKey=v,true),
    MakeHotkeyRow("exit",Ui.Text("直接退出整个应用","Quit Application"),Ui.Text("安全恢复桌面状态并彻底退出 DesktopZones","Restore desktop state and completely exit DesktopZones"),
     ()=>app.Layout.HotkeyExitApp,v=>app.Layout.HotkeyExitApp=v,()=>app.Layout.ExitAppModifiers,v=>app.Layout.ExitAppModifiers=v,()=>app.Layout.ExitAppKey,v=>app.Layout.ExitAppKey=v,true),
    MakeHotkeyRow("hide",Ui.Text("显隐全部桌面分区框","Toggle Desktop Zones"),Ui.Text("一键隐藏或显示所有玻璃分区框（保留桌面图标）","Show or hide all glass zone frames while keeping desktop icons"),
     ()=>app.Layout.HotkeyHide,v=>app.Layout.HotkeyHide=v,()=>app.Layout.HideModifiers,v=>app.Layout.HideModifiers=v,()=>app.Layout.HideKey,v=>app.Layout.HideKey=v,true),
    MakeHotkeyRow("pure",Ui.Text("一键纯净壁纸（全隐壁纸模式）","Pure Wallpaper (Hide All)"),Ui.Text("同时隐藏全部分区、桌面应用图标与底部任务栏，随时欣赏完整壁纸","Hide zones, desktop icons, and taskbar to enjoy pure wallpaper"),
     ()=>app.Layout.HotkeyPureWallpaper,v=>app.Layout.HotkeyPureWallpaper=v,()=>app.Layout.PureWallpaperModifiers,v=>app.Layout.PureWallpaperModifiers=v,()=>app.Layout.PureWallpaperKey,v=>app.Layout.PureWallpaperKey=v,true),
    MakeHotkeyRow("edit",Ui.Text("进入桌面调整模式","Enter Desktop Edit Mode"),Ui.Text("直接在真实桌面上拖拽、缩放与微调分区位置","Enter live desktop drag-and-resize editing mode"),
     ()=>app.Layout.HotkeyEditDesktop,v=>app.Layout.HotkeyEditDesktop=v,()=>app.Layout.EditDesktopModifiers,v=>app.Layout.EditDesktopModifiers=v,()=>app.Layout.EditDesktopKey,v=>app.Layout.EditDesktopKey=v,false)
   );

   host.Controls.AddRange(new Control[]{hkHead,hkCard});
  }

  // =========================================================================
  // PAGE 5: GENERAL & PERFORMANCE
  // =========================================================================
  void BuildPage5General(){
   var host=scrollers[5].Content;

   var genTitle=MakeSectionTitle(Ui.Text("语言与开机启动","Language & Startup"),6);
   var genCard=new IosCard{Tag=8};
   langSeg=new IosSegment(new[]{Ui.Text("跟随系统","System"),"简体中文","English"},new[]{Ui.Auto,Ui.Chinese,Ui.English});
   langSeg.SetQuietValue(Ui.Preference);
   langSeg.SelectedIndexChanged+=delegate{if(loading)return;app.ChangeLanguage(langSeg.SelectedValue);};

   backdropSeg=new IosSegment(new[]{Ui.Text("纯净浅白","Solid"),Ui.Text("轻透云母","Mica"),Ui.Text("半透亚克力","Acrylic")},new[]{"solid","mica","acrylic"});
   backdropSeg.SetQuietValue(app.Layout.WindowBackdrop);
   backdropSeg.SelectedIndexChanged+=delegate{
    if(loading)return;
    app.Layout.WindowBackdrop=backdropSeg.SelectedValue;
    ApplyWindowBackdropTheme();
    app.Save();
   };

   startupSwitch=new IosSwitch();
   startupSwitch.CheckedChanged+=delegate{
    if(loading)return;
    try{StartupGuard.Configure(startupSwitch.Checked);app.SetStatus(startupSwitch.Checked?Ui.Text("已开启自启动","Auto-start enabled"):Ui.Text("已关闭自启动","Auto-start disabled"));}
    catch(Exception e){MessageBox.Show(this,e.Message,Ui.Text("开机启动","Startup"));RefreshStartup();}
   };

   var startWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   var repairBtn=new IosButton{Text=Ui.Text("修复开机启动","Repair"),Height=IosTheme.S(28),Location=new Point(0,1),Kind=IosButtonKind.Secondary};
   repairBtn.Width=FitPillWidth(repairBtn.Text,82);
   repairBtn.Click+=delegate{try{StartupGuard.Configure(true);RefreshStartup();app.SetStatus(Ui.Text("开机启动已修复","Startup repaired"));}catch(Exception e){MessageBox.Show(this,e.Message,Ui.Text("修复失败","Repair Failed"));}};
   var checkBtn=new IosButton{Text=Ui.Text("启动检查","Check"),Height=IosTheme.S(28),Location=new Point(repairBtn.Right+IosTheme.S(6),1),Kind=IosButtonKind.Secondary};
   checkBtn.Width=FitPillWidth(checkBtn.Text,74);
   checkBtn.Click+=delegate{try{StartupGuard.Run(false);app.SetStatus(Ui.Text("检查完成","Check complete"));}catch(Exception e){MessageBox.Show(this,e.Message,Ui.Text("检查失败","Check Failed"));}};
   var demoBtn=new IosButton{Text=Ui.Text("预览提醒","Preview"),Height=IosTheme.S(28),Location=new Point(checkBtn.Right+IosTheme.S(6),1),Kind=IosButtonKind.Secondary};
   demoBtn.Width=FitPillWidth(demoBtn.Text,74);
   demoBtn.Click+=delegate{try{StartupGuard.Run(true);}catch{}};
   startWrap.Width=demoBtn.Right+2;
   startWrap.Controls.AddRange(new Control[]{repairBtn,checkBtn,demoBtn});

   FinishCard(genCard,
    MakeSettingRow(Ui.Text("界面语言","Interface Language"),Ui.Text("切换显示语言，立即生效","Choose display language"),langSeg,true),
    MakeSettingRow(Ui.Text("设置窗口材质","Settings Window Backdrop"),Ui.Text("切换纯净浅白、Win11 轻透云母或半透亚克力","Switch between clean solid, Win11 Mica, or translucent Acrylic"),backdropSeg,true),
    MakeSettingRow(Ui.Text("登录后自动运行","Launch at Sign-in"),Ui.Text("开机静默后台运行，不弹出设置窗口","Start silently in background at Windows logon"),startupSwitch,true),
    MakeSettingRow(Ui.Text("启动维护","Startup Diagnostics"),Ui.Text("修复计划任务或预览异常恢复提示","Repair scheduled task or preview alert"),startWrap,false)
   );

   var perfTitle=MakeSectionTitle(Ui.Text("轻量与内存管理","Performance & Memory"),18);
   var perfCard=new IosCard{Tag=8};
   memMetricLabel=new Label{Text="",AutoSize=true,ForeColor=IosTheme.TextPrimary,Font=IosTheme.F(12.2f,FontStyle.Bold)};
   trimOnCloseSwitch=new IosSwitch();
   trimOnCloseSwitch.CheckedChanged+=delegate{if(loading)return;app.Layout.TrimOnClose=trimOnCloseSwitch.Checked;app.Save();};

   var memWrap=new Panel{Height=IosTheme.S(30),BackColor=Color.Transparent};
   var trimBtn=new IosButton{Text=Ui.Text("释放内存","Trim RAM"),Height=IosTheme.S(28),Location=new Point(0,1),Kind=IosButtonKind.Primary};
   trimBtn.Width=FitPillWidth(trimBtn.Text,78);
   trimBtn.Click+=delegate{app.TrimNow();RefreshMemoryMetric();app.SetStatus(Ui.Text("内存已释放","Memory trimmed"));};
   var wpBtn=new IosButton{Text=Ui.Text("刷新壁纸","Refresh"),Height=IosTheme.S(28),Location=new Point(trimBtn.Right+IosTheme.S(6),1),Kind=IosButtonKind.Secondary};
   wpBtn.Width=FitPillWidth(wpBtn.Text,74);
   wpBtn.Click+=delegate{Effects.ClearWallpaperCache();app.Render();app.SetStatus(Ui.Text("壁纸缓存已刷新","Wallpaper refreshed"));};
   var capBtn=new IosButton{Text=Ui.Text("桌面截图","Capture"),Height=IosTheme.S(28),Location=new Point(wpBtn.Right+IosTheme.S(6),1),Kind=IosButtonKind.Secondary};
   capBtn.Width=FitPillWidth(capBtn.Text,74);
   capBtn.Click+=delegate{app.ViewDesktop(true);};
   memWrap.Width=capBtn.Right+2;
   memWrap.Controls.AddRange(new Control[]{trimBtn,wpBtn,capBtn});

   FinishCard(perfCard,
    MakeSettingRow(Ui.Text("当前内存工作集","Memory Footprint"),Ui.Text("关闭设置窗口后将自动回落至极低占用","Drops to minimal footprint after closing settings"),memMetricLabel,true),
    MakeSettingRow(Ui.Text("关闭设置后自动释放内存","Auto-Release on Close"),Ui.Text("保留窗口 12 秒以便快速重开，随后释放","Keep the window for 12 seconds for fast reopening"),trimOnCloseSwitch,true),
    MakeSettingRow(Ui.Text("快捷维护","Maintenance"),Ui.Text("手动清理内存、壁纸缓存或保存桌面截图","Trim memory, refresh blur cache, or capture desktop"),memWrap,false)
   );

   var exitCard=new IosCard{Tag=16};
   var exitBtn=new IosButton{Text=Ui.Text("退出应用","Quit"),Height=IosTheme.S(30),Kind=IosButtonKind.Danger};
   exitBtn.Width=FitPillWidth(exitBtn.Text,82);
   exitBtn.Click+=delegate{app.Exit();};
   FinishCard(exitCard,MakeSettingRow(Ui.Text("退出 DesktopZones","Quit DesktopZones"),Ui.Text("保存当前布局并完全关闭后台程序","Save current layout and exit completely"),exitBtn,false));

   host.Controls.AddRange(new Control[]{genTitle,genCard,perfTitle,perfCard,exitCard});
  }

  // =========================================================================
  // SYNC & STATE
  // =========================================================================
  internal void RefreshList(){RefreshAll();}

  internal void RefreshAll(){
   RebuildZoneRows();RebuildProfileRows();
   SyncSelectionUi();SyncSettingsToggles();SyncHiddenState();
   RefreshMemoryMetric();UpdateUndoButtons();
  }

  void SyncSelectionUi(){
   foreach(Control c in zoneListHost.Controls){var r=c as IosZoneRow;if(r!=null)r.Selected=app.IsSelected(r.ZoneRef);}
   LoadFields();LoadAppearanceFields();if(activePage==1)RebuildAppearancePills();
   if(layoutZonePreview!=null)layoutZonePreview();
   LayoutStickyAppearanceBar();
   UpdateHeaderBadge();preview.Invalidate();miniPreview.Invalidate();
  }

  void UpdateHeaderBadge(){
   var targets=app.ActiveTargets();
   if(targets.Count>=2&&(activePage==0||activePage==1)){
    headerBadge.Text=Ui.Format("已多选 {0} 个分区","{0} zones selected",targets.Count);
    headerBadge.Visible=true;PositionHeaderBadge();
   }else headerBadge.Visible=false;
  }

  void MeasureZoneCard(){
   if(portalGroupPanel==null||p0SingleCard==null||!p0SingleCard.Visible)return;
   int pgH=0;
   foreach(Control row in portalGroupPanel.Controls)if(row.Visible)pgH+=row.Height;
   portalGroupPanel.Height=pgH;
   int cardH=4;
   foreach(Control rc in p0SingleCard.Controls)if(rc.Visible)cardH+=rc.Height;
   p0SingleCard.Height=cardH;
  }

  void LoadFields(){
   loading=true;
   try{
    var targets=app.ActiveTargets();
    bool single=(targets.Count==1), multi=(targets.Count>=2);
    p0SingleCard.Visible=!multi;p0MultiCard.Visible=multi;
    p0DupBtn.Enabled=targets.Count>0;p0RemoveBtn.Enabled=targets.Count>0;
    p0SelAllBtn.Text=(app.Layout.Zones.Count>0&&targets.Count>=app.Layout.Zones.Count)?Ui.Text("取消全选","Deselect"):Ui.Text("全选","Select All");
    p0SelAllBtn.Width=FitPillWidth(p0SelAllBtn.Text,68);
    if(single){
     var z=targets[0];p0SingleCard.Enabled=true;
     nameBox.InputText=z.Name;subtitleBox.InputText=z.Subtitle;
     int sIdx=Array.FindIndex(Screen.AllScreens,s=>s.DeviceName==z.ScreenName);
     screenBox.SetQuietIndex(Math.Max(0,sIdx));
     xBox.SetQuiet((decimal)Math.Round(z.X*100.0,1,MidpointRounding.AwayFromZero));
     yBox.SetQuiet((decimal)Math.Round(z.Y*100.0,1,MidpointRounding.AwayFromZero));
     wBox.SetQuiet((decimal)Math.Round(z.W*100.0,1,MidpointRounding.AwayFromZero));
     hBox.SetQuiet((decimal)Math.Round(z.H*100.0,1,MidpointRounding.AwayFromZero));
     zoneModeSeg.SetQuietValue(ZoneModes.Normalize(z.ZoneMode));
     bool isPortal=(ZoneModes.Normalize(z.ZoneMode)==ZoneModes.Portal);
     portalGroupPanel.Visible=isPortal;
     if(portalPathSubLabel!=null){
      string rawP=(z.FolderPath??"").Trim();
      if(string.IsNullOrEmpty(rawP))portalPathSubLabel.Text=Ui.Text("点击「选择目录…」绑定本地文件夹","Click Browse… to bind a local folder");
      else if(rawP.Length>42)portalPathSubLabel.Text="..."+rawP.Substring(rawP.Length-39);
      else portalPathSubLabel.Text=rawP;
     }
     capsuleStyleSeg.SetQuietValue(CapsuleStyles.Normalize(z.CapsuleStyle));
     capsuleCornerSeg.SetQuietValue(CapsuleCorners.Normalize(z.CapsuleCorner));
     capsuleLengthSeg.SetQuietValue(CapsuleLengths.Normalize(z.CapsuleLength));
     showCapsuleIconSwitch.SetQuiet(z.ShowCapsuleIcon);
     portalIconPickerRow.Visible=z.ShowCapsuleIcon;
     string normIcon=CapsuleIcons.Normalize(z.CapsuleIcon);
     foreach(var ob in capsuleIconBtns)ob.Selected=(ob.Key==normIcon);
     collapsedSwitch.SetQuiet(z.Collapsed);
     expandFollowSeg.SetQuietValue(z.ExpandFollowsCapsule?"follow":"fixed");
     capsuleSnapSeg.SetQuietValue(z.CapsuleSnap?"snap":"free");
     capsuleLockSwitch.SetQuiet(z.CapsuleLocked);
     expandTriggerSeg.SetQuietValue(ExpandTriggers.Normalize(z.ExpandTrigger));
     contentViewSeg.SetQuietValue(ContentViews.Normalize(z.ContentView));
     autoCollapseSwitch.SetQuiet(z.AutoCollapse);
     lockSwitch.SetQuiet(z.Locked);hideZoneSwitch.SetQuiet(z.Hidden);
    }else if(multi){
     multiBadgeLabel.Text=Ui.Format("已选中 {0} 个分区 — 批量对齐与状态","{0} zones selected — batch layout & status",targets.Count);
    }else{
     p0SingleCard.Enabled=false;nameBox.InputText="";subtitleBox.InputText="";
     portalGroupPanel.Visible=false;
    }
    LayoutPageStack(0);
   }finally{loading=false;}
  }

  void PickPortalFolder(){
   var z=app.ActiveTargets().FirstOrDefault();if(z==null)return;
   using(var dlg=new FolderBrowserDialog{
    Description=Ui.Text("选择要绑定到此折叠胶囊的本地文件夹","Select a local folder to bind to this capsule"),
    SelectedPath=string.IsNullOrWhiteSpace(z.FolderPath)?IconLedgerStore.DefaultPortalFolderForZone(z):z.FolderPath
   }){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    string reason;
    if(!ArchiveSafety.AllowDestination(dlg.SelectedPath,out reason)){
     MessageBox.Show(this,reason,Ui.Text("目录安全校验","Folder Safety Check"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
     return;
    }
    var old=app.Ledger.Read();
    if(app.Ledger.Warning!=null||(!String.Equals(z.FolderPath,dlg.SelectedPath,StringComparison.OrdinalIgnoreCase)&&old.Entries.Any(e=>e!=null&&e.WasMoved&&e.ZoneId==z.Id))){
     MessageBox.Show(this,app.Ledger.Warning??Ui.Text("请先在文件安全中心放回该胶囊中的归档项目。","Return this capsule's archived items in File safety first."));return;
    }
    app.PushUndo();
    z.FolderPath=dlg.SelectedPath;
    z.ZoneMode=ZoneModes.Portal;
    z.Normalize();
    app.Save();app.Render();LoadFields();preview.Invalidate();UpdateUndoButtons();
   }
  }

  void LoadAppearanceFields(){
   loading=true;
   try{
    var targets=app.ActiveTargets();var z=targets.FirstOrDefault();bool has=(z!=null);
    foreach(var kv in styleCards){kv.Value.Enabled=has;kv.Value.Selected=has&&ZoneStyles.Normalize(z.Style)==kv.Key;}
    fillSwatch.Enabled=has;textSwatch.Enabled=has;
    alphaSlider.Enabled=has;alphaBox.Enabled=has;blurSlider.Enabled=has;blurBox.Enabled=has;
    radiusSlider.Enabled=has;radiusBox.Enabled=has;
    customImgPickBtn.Enabled=has;customImgClearBtn.Enabled=has&&!string.IsNullOrWhiteSpace(z.CustomImage);
    borderWidthSeg.Enabled=has;borderAlphaSlider.Enabled=has;borderAlphaBox.Enabled=has;shadowSwitch.Enabled=has;
    showTitleSwitch.Enabled=has;titleStyleSeg.Enabled=has;titleAlignSeg.Enabled=has;
    fontBox.Enabled=has&&(!fontsLoaded||cachedFontNames!=null);titleSizeSlider.Enabled=has;titleSizeBox.Enabled=has;headerExtraSlider.Enabled=has;headerExtraBox.Enabled=has;
    titleAlphaSlider.Enabled=has;titleAlphaBox.Enabled=has;boldSwitch.Enabled=has;titleShadowSwitch.Enabled=has;
    if(!has)return;
    fillSwatch.SwatchColor=Color.FromArgb(255,z.R,z.G,z.B);
    textSwatch.SwatchColor=Color.FromArgb(255,z.TextR,z.TextG,z.TextB);
    int pct=Zone.ByteToPercent(z.Alpha);alphaSlider.SetQuiet(pct);alphaBox.SetQuiet(pct);
    blurSlider.SetQuiet(z.BlurStrength);blurBox.SetQuiet(z.BlurStrength);
    radiusSlider.SetQuiet(z.Radius);radiusBox.SetQuiet(z.Radius);
    borderWidthSeg.SetQuietIndex(z.BorderWidth);
    int bPct=Zone.ByteToPercent(z.BorderAlpha);borderAlphaSlider.SetQuiet(bPct);borderAlphaBox.SetQuiet(bPct);
    shadowSwitch.SetQuiet(z.SoftShadow);
    showTitleSwitch.SetQuiet(z.ShowTitle);titleStyleSeg.SetQuietValue(z.TitleStyle);titleAlignSeg.SetQuietValue(z.TitleAlign);
    fontBox.SetQuietText(z.TitleFont);
    titleSizeSlider.SetQuiet(z.TitleSize);titleSizeBox.SetQuiet(z.TitleSize);
    headerExtraSlider.SetQuiet(z.HeaderExtra);headerExtraBox.SetQuiet(z.HeaderExtra);
    int tTrans=Zone.AlphaToTransparency(z.TitleAlpha);titleAlphaSlider.SetQuiet(tTrans);titleAlphaBox.SetQuiet(tTrans);
    boldSwitch.SetQuiet(z.TitleBold);titleShadowSwitch.SetQuiet(z.TitleShadow);
   }finally{loading=false;}
  }

  static string FormatHotkey(int mods,int vk){
   var parts=new List<string>();
   if((mods&0x2)!=0)parts.Add("Ctrl");
   if((mods&0x1)!=0)parts.Add("Alt");
   if((mods&0x4)!=0)parts.Add("Shift");
   string keyName=((Keys)vk).ToString();
   if(keyName.Length==2&&keyName[0]=='D'&&char.IsDigit(keyName[1]))keyName=keyName.Substring(1);
   parts.Add(keyName);
   return string.Join(" + ",parts);
  }
  void SyncSettingsToggles(){
   loading=true;
   try{
    autoMonitorSwitch.SetQuiet(app.Layout.AutoMonitorProfile);
    snapSwitch.SetQuiet(app.Layout.SnapToGrid);
    guidesSwitch.SetQuiet(app.Layout.ShowGuides);
    dblClickSwitch.SetQuiet(app.Layout.DoubleClickOpensSettings);
    schedule.SetQuietValue(app.Layout.BackupSchedule);
    UpdateInboxText();
    dblBlankHideSwitch.SetQuiet(app.Layout.DoubleClickDesktopHide);
    dblBlankHideModeSeg.SetQuietValue(app.Layout.DoubleClickDesktopHideMode);
    UpdateBlankHideModeEnabled();
    foreach(var act in hotkeySyncActions)act();
    trimOnCloseSwitch.SetQuiet(app.Layout.TrimOnClose);
    langSeg.SetQuietValue(Ui.Preference);
    backdropSeg.SetQuietValue(app.Layout.WindowBackdrop);
    taskbarSwitch.SetQuiet(app.Layout.TaskbarEnabled);
    LoadActiveTaskbarStateUi();
    UpdateTaskbarControlsEnabled();
   }finally{loading=false;}
  }

  void LoadActiveTaskbarStateUi(){
   if(taskbarModeSeg==null)return;
   bool prevLoad=loading;
   loading=true;
   try{
    foreach(var kv in tbStateBtns){
     kv.Value.Kind=(kv.Key==activeTaskbarStateKey)?IosButtonKind.Primary:IosButtonKind.Secondary;
    }
    var st=app.Layout.GetTaskbarState(activeTaskbarStateKey);
    bool isDesk=(activeTaskbarStateKey=="desktop");
    taskbarStateEnSwitch.SetQuiet(isDesk||st.Enabled);
    taskbarStateEnSwitch.Enabled=!isDesk&&TaskbarManager.IsAvailable&&app.Layout.TaskbarEnabled;
    taskbarModeSeg.SetQuietValue(st.Accent);
    int a;var col=TaskbarStateConfig.ParseColor(st.ColorHex,out a);
    tbColorSwatch.SwatchColor=col;
    int pct=(int)Math.Round(a/2.55);
    tbAlphaSlider.SetQuiet(pct);
    tbAlphaBox.SetQuiet(pct);
    int br=Math.Max(0,Math.Min(40,(int)Math.Round(st.BlurRadius)));
    tbBlurSlider.SetQuiet(br);
    tbBlurBox.SetQuiet(br);
    taskbarLineSwitch.SetQuiet(st.ShowLine);
    taskbarPeekSwitch.SetQuiet(st.ShowPeek);
   }finally{loading=prevLoad;}
  }

  internal void ShowTaskbarOwner(){
   if(tbInstallStatusLbl==null||TaskbarManager.IsInstalling||!TaskbarManager.IsAvailable)return;
   string line=!app.Layout.TaskbarEnabled?Ui.Text("内置组件已关闭，任务栏由系统或其他应用管理。","Integration off. Windows or another app manages the taskbar."):
    TaskbarManager.PausedForExternal?TaskbarManager.ConflictMessage:
    TaskbarManager.IsManaged?Ui.Text("内置版运行中。请勿同时启用独立版 TranslucentTB 的开机启动。","Built-in mode active. Keep external TranslucentTB startup disabled."):
    Ui.Text("内置组件未运行。可点击重新加载，或检查独立版是否正在运行。","Not running. Reload or check for a standalone instance.");
   if(tbInstallStatusLbl.Text!=line)tbInstallStatusLbl.Text=line;
  }

  void UpdateTaskbarControlsEnabled(){
   ShowTaskbarOwner();
   bool available=TaskbarManager.IsAvailable;
   if(taskbarSwitch!=null)taskbarSwitch.Enabled=available||app.Layout.TaskbarEnabled;
   bool sub=available&&app.Layout.TaskbarEnabled;
   foreach(var kv in tbStateBtns)kv.Value.Enabled=sub;
   if(taskbarStateEnSwitch!=null)taskbarStateEnSwitch.Enabled=sub&&activeTaskbarStateKey!="desktop";
   if(taskbarModeSeg!=null)taskbarModeSeg.Enabled=sub;
   if(tbColorSwatch!=null)tbColorSwatch.Enabled=sub;
   if(tbAlphaSlider!=null)tbAlphaSlider.Enabled=sub;
   if(tbAlphaBox!=null)tbAlphaBox.Enabled=sub;
   if(tbBlurSlider!=null)tbBlurSlider.Enabled=sub;
   if(tbBlurBox!=null)tbBlurBox.Enabled=sub;
   if(taskbarLineSwitch!=null)taskbarLineSwitch.Enabled=sub;
   if(taskbarPeekSwitch!=null)taskbarPeekSwitch.Enabled=sub;
   if(tbReloadBtn!=null)tbReloadBtn.Enabled=sub;
   if(tbEditCfgBtn!=null)tbEditCfgBtn.Enabled=available;
   if(tbResetBtn!=null)tbResetBtn.Enabled=available;
  }

  internal void SyncHiddenState(){
   if(p0ToggleHiddenBtn!=null){
    p0ToggleHiddenBtn.Text=app.Hidden?Ui.Text("显示全部分区","Show All Zones"):Ui.Text("隐藏全部分区","Hide All Zones");
    p0ToggleHiddenBtn.Width=FitPillWidth(p0ToggleHiddenBtn.Text,108);
   }
  }

  int startupRequest;
  internal void RefreshStartup(){
   int request=++startupRequest;
   startupSwitch.Enabled=false;
   System.Threading.ThreadPool.QueueUserWorkItem(delegate{
    bool enabled=StartupGuard.MainEnabled||StartupGuard.Enabled;
    try{
     BeginInvoke((Action)delegate{
      if(IsDisposed||request!=startupRequest)return;
      startupSwitch.SetQuiet(enabled);startupSwitch.Enabled=true;
     });
    }catch(InvalidOperationException){}
   });
  }

  void RefreshMemoryMetric(){
   if(memMetricLabel==null)return;
   double mb=app.GetWorkingSetMb();
   int active=app.Layout.Zones.Count(z=>!z.Hidden);
   memMetricLabel.Text=Ui.Format("{0:0.0} MB · {1} 个活跃分区","{0:0.0} MB · {1} active zones",mb,active);
  }

  void UpdateUndoButtons(){if(undoBtn!=null)undoBtn.Enabled=app.CanUndo;if(redoBtn!=null)redoBtn.Enabled=app.CanRedo;}
  internal void ResetLanguageSelection(){loading=true;try{langSeg.SetQuietValue(Ui.Preference);}finally{loading=false;}}
  internal void Status(string text){if(statusLabel!=null)statusLabel.Text=text??"";}
  internal void ScrollActiveTo(int logicalY){var sc=scrollers[activePage];if(sc!=null)sc.ScrollY=IosTheme.S(logicalY);}
 }
}
