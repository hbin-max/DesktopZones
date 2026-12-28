using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DesktopZones {
 internal sealed class CapsuleItemEntry:IDisposable {
  internal ShellItemInfo Info;
  internal Bitmap IconBmp;
  internal Rectangle Bounds;
  internal int OrigDesktopX, OrigDesktopY;
  internal bool HasDesktopPos;
  internal int LayoutCol=-1, LayoutRow=-1;
  public void Dispose(){
   if(IconBmp!=null){IconBmp.Dispose();IconBmp=null;}
  }
 }

 internal sealed class CapsuleWindow:Form {
  internal readonly Controller App;
  internal readonly Zone Zone;
  internal Screen Display;
  internal bool PinnedOpen;
  internal void SetPinnedOpen(bool pinned){
   PinnedOpen=pinned;
   if(App!=null)App.NotifyCapsuleStateChanged(Zone);
   if(IsHandleCreated&&!IsDisposed&&!animTimer.Enabled)RenderSurface();
  }
  internal bool IsExpanded {get{return !Zone.Collapsed;}}
  internal bool IsAnimating {get{return animTimer.Enabled;}}
  internal Rectangle AnchorCollapsedBounds {get{return collapsedBounds;}}
  internal Rectangle TargetExpandedBounds {get{return expandedBounds;}}
  internal Rectangle CurrentScreenBounds {get{return animTimer.Enabled?animCurrentRect:(Zone.Collapsed?collapsedBounds:expandedBounds);}}

  internal sealed class LayeredDibSurface:IDisposable {
   IntPtr screenDc, memDc, dib, oldObj, bits;
   int capW, capH, stride;

   void EnsureCapacity(int w,int h){
    if(dib!=IntPtr.Zero&&w<=capW&&h<=capH)return;
    // Grow in blocks so an expanding drawer doesn't allocate a DIB every frame.
    int nextW=Math.Max(capW,((w+63)/64)*64);
    int nextH=Math.Max(capH,((h+63)/64)*64);
    ReleaseDib();
    capW=nextW;capH=nextH;
    stride=capW*4;
    if(screenDc==IntPtr.Zero)screenDc=Native.GetDC(IntPtr.Zero);
    if(memDc==IntPtr.Zero)memDc=Native.CreateCompatibleDC(screenDc);
    var bi=new Native.BITMAPINFO();
    bi.bmiHeader.biSize=(uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
    bi.bmiHeader.biWidth=capW;
    bi.bmiHeader.biHeight=-capH; // top-down
    bi.bmiHeader.biPlanes=1;
    bi.bmiHeader.biBitCount=32;
    dib=Native.CreateDIBSection(screenDc,ref bi,0,out bits,IntPtr.Zero,0);
    if(dib!=IntPtr.Zero)oldObj=Native.SelectObject(memDc,dib);
   }

   internal bool RenderAndPush(IntPtr hwnd,Rectangle targetBounds,Action<Graphics,Rectangle> draw){
    if(hwnd==IntPtr.Zero||targetBounds.Width<=0||targetBounds.Height<=0||draw==null)return false;
    EnsureCapacity(targetBounds.Width,targetBounds.Height);
    if(dib==IntPtr.Zero||bits==IntPtr.Zero||memDc==IntPtr.Zero)return false;
    Native.ZeroMemory(bits,new UIntPtr((uint)(stride*targetBounds.Height)));
    Bitmap view;
    try{view=new Bitmap(targetBounds.Width,targetBounds.Height,stride,PixelFormat.Format32bppPArgb,bits);}
    catch(ArgumentException error){throw new OutOfMemoryException("Could not create a GDI+ view of the layered surface.",error);}
    using(var bmp=view)
    using(var g=Graphics.FromImage(bmp)){
     draw(g,new Rectangle(0,0,targetBounds.Width,targetBounds.Height));
    }
    var pt=new Native.POINT(targetBounds.X,targetBounds.Y);
    var sz=new Native.SIZE(targetBounds.Width,targetBounds.Height);
    var orig=new Native.POINT(0,0);
    var blend=new Native.BLEND{Op=0,Flags=0,Alpha=255,Format=1};
    return Native.UpdateLayeredWindow(hwnd,screenDc,ref pt,ref sz,memDc,ref orig,0,ref blend,2);
   }

   internal void TrimTo(int maxW,int maxH){
    if(dib!=IntPtr.Zero&&(capW>Math.Max(64,maxW*2)||capH>Math.Max(64,maxH*2)))ReleaseDib();
   }

   void ReleaseDib(){
    if(memDc!=IntPtr.Zero&&oldObj!=IntPtr.Zero){Native.SelectObject(memDc,oldObj);oldObj=IntPtr.Zero;}
    if(dib!=IntPtr.Zero){Native.DeleteObject(dib);dib=IntPtr.Zero;}
    bits=IntPtr.Zero;capW=0;capH=0;stride=0;
   }

   public void Dispose(){
    ReleaseDib();
    if(memDc!=IntPtr.Zero){Native.DeleteDC(memDc);memDc=IntPtr.Zero;}
    if(screenDc!=IntPtr.Zero){Native.ReleaseDC(IntPtr.Zero,screenDc);screenDc=IntPtr.Zero;}
   }
  }

  float scale=1f;
  int inferredStepX, inferredStepY;
  readonly List<CapsuleItemEntry> items=new List<CapsuleItemEntry>();
  bool truncatedItems;
  bool itemsDirty=true;
  string loadedFolderPath="";
  string loadedContentView="";
  volatile int loadGeneration;
  readonly object iconLock=new object();
  int scrollY, maxScroll;
  int hoverIndex=-1, selectedIndex=-1;
  bool headerBtnCollapseHover, headerBtnSearchHover, headerBtnFolderHover, headerBtnPinHover;
  Rectangle hdrBarRect, hdrCollapseRect, hdrSearchRect, hdrFolderRect, hdrPinRect, contentRect, footerRect;
  Rectangle dragItemStartRect;
  int dragItemIndex=-1;

  bool isDraggingWindow;
  bool pressedCollapsed;
  Point dragMouseStart;
  Point dragWindowStart;
  bool movedDuringMouse;
  bool dropHighlight;

  FileSystemWatcher watcher;
  readonly System.Windows.Forms.Timer watcherDebounce=new System.Windows.Forms.Timer{Interval=260};
  readonly System.Windows.Forms.Timer hoverExpandTimer=new System.Windows.Forms.Timer{Interval=320};
  readonly System.Windows.Forms.Timer hoverCollapseTimer=new System.Windows.Forms.Timer{Interval=420};
  readonly System.Windows.Forms.Timer dragHoverExpandTimer=new System.Windows.Forms.Timer{Interval=420};
  readonly System.Windows.Forms.Timer animTimer=new System.Windows.Forms.Timer{Interval=8};

  readonly LayeredDibSurface dibSurface=new LayeredDibSurface();
  Stopwatch animStopwatch;
  double animDurationMs=220.0;
  bool timerPeriodActive;
  bool animExpanding;
  Rectangle animStartRect, animTargetRect, animCurrentRect;
  float animStartRadius, animTargetRadius, animCurrentRadius;
  Rectangle collapsedBounds, expandedBounds;
  Bitmap animCollapsedBgSnap, animCollapsedFgSnap, animExpandedBgSnap, animExpandedFgSnap;
  RectangleF heroCollapsedLocalRect, heroExpandedLocalRect;
  float heroCollapsedPx, heroExpandedPx;
  int heroCollapsedAlpha, heroExpandedAlpha;

  bool searchActive;
  readonly TextBox searchBox=new TextBox{
   BorderStyle=BorderStyle.None,Visible=false,
   BackColor=Color.FromArgb(242,245,250),ForeColor=Color.FromArgb(24,24,27)
  };
  string searchFilter="";

  internal CapsuleWindow(Controller app,Zone zone,Screen display){
   App=app;
   Zone=zone;
   Display=display??Screen.PrimaryScreen;
   FormBorderStyle=FormBorderStyle.None;
   ShowInTaskbar=false;
   StartPosition=FormStartPosition.Manual;
   AutoScaleMode=AutoScaleMode.None;
   AllowDrop=true;
   using(var g=CreateGraphics())scale=Math.Max(1f,g.DpiX/96f);

   searchBox.Font=Ui.CreateFont("Microsoft YaHei UI",Math.Max(10f,12f*scale),FontStyle.Regular,GraphicsUnit.Pixel);
   searchBox.TextChanged+=delegate{searchFilter=(searchBox.Text??"").Trim();scrollY=0;RenderSurface();};
   searchBox.KeyDown+=delegate(object s,KeyEventArgs e){
    if(e.KeyCode==Keys.Escape){ToggleSearch(false);e.Handled=true;e.SuppressKeyPress=true;}
    else if(e.KeyCode==Keys.Enter&&filteredIndices().Count>0){OpenItemAt(filteredIndices()[0]);e.Handled=true;e.SuppressKeyPress=true;}
   };
   Controls.Add(searchBox);

   watcherDebounce.Tick+=delegate{watcherDebounce.Stop();if(!IsDisposed){itemsDirty=true;if(!Zone.Collapsed||animTimer.Enabled)ReloadFolderItems();else EnsureItemsLoaded(false);}};
   hoverExpandTimer.Tick+=delegate{hoverExpandTimer.Stop();if(!IsDisposed&&Zone.Collapsed)Expand();};
   hoverCollapseTimer.Tick+=delegate{
    hoverCollapseTimer.Stop();
    if(!IsDisposed&&!Zone.Collapsed&&!PinnedOpen&&!searchActive){
     Native.POINT pt;
     if(Native.GetCursorPos(out pt)&&!Bounds.Contains(pt.X,pt.Y))Collapse();
    }
   };
   dragHoverExpandTimer.Tick+=delegate{dragHoverExpandTimer.Stop();if(!IsDisposed&&Zone.Collapsed)Expand();};
   animTimer.Tick+=OnAnimTick;

   RecalculateBounds();
   ConfigureWatcher();
   EnsureItemsLoaded(false);
   Bounds=Zone.Collapsed?collapsedBounds:expandedBounds;
  }

  protected override CreateParams CreateParams {
   get{
    var p=base.CreateParams;
    // Layered, ToolWindow (hidden from Alt-Tab), NoActivate (no focus stealing)
    p.ExStyle|=0x80000|0x80|0x08000000;
    p.ExStyle&=~0x20; // Clickable (NOT click-through!)
    return p;
   }
  }
  protected override bool ShowWithoutActivation {get{return true;}}

  protected override void WndProc(ref Message m){
   if(m.Msg==0x0021){ // WM_MOUSEACTIVATE
    if(!searchActive){m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
   }else if(m.Msg==0x0014){ // WM_ERASEBKGND — layered windows manage pixels via UpdateLayeredWindow
    m.Result=new IntPtr(1);
    return;
   }else if(m.Msg==0x0046){ // WM_WINDOWPOSCHANGING
    // Keep collapsed icons pinned at desktop bottom Z-order so they never cover apps
    if(Zone.Collapsed&&!animTimer.Enabled){
     // Let explicit HWND_BOTTOM requests through naturally
    }
   }
   base.WndProc(ref m);
  }

  internal Size CollapsedLogicalSize(){
   string len=CapsuleLengths.Normalize(Zone.CapsuleLength);
   if(CapsuleStyles.Normalize(Zone.CapsuleStyle)==CapsuleStyles.Icon){
    if(len==CapsuleLengths.Short)return new Size(S(64),S(64));
    if(len==CapsuleLengths.Long)return new Size(S(102),S(72));
    return new Size(S(72),S(72));
   }
   int textW=100;
   try{
    using(var bmp=new Bitmap(4,4))
    using(var g=Graphics.FromImage(bmp))
    using(var f=Ui.CreateFont("Microsoft YaHei UI",12.5f*scale,FontStyle.Bold,GraphicsUnit.Pixel)){
     textW=(int)Math.Ceiling(g.MeasureString(Zone.Name,f).Width);
    }
   }catch{}
   int icoExtra=Zone.ShowCapsuleIcon?S(21):0;
   int w;
   if(len==CapsuleLengths.Short)w=Math.Max(S(96),Math.Min(S(148),textW+S(46)+icoExtra));
   else if(len==CapsuleLengths.Long)w=Math.Max(S(216),Math.Min(S(340),textW+S(96)+icoExtra));
   else w=Math.Max(S(148),Math.Min(S(224),textW+S(64)+icoExtra));
   return new Size(w,S(38));
  }

  internal static Rectangle ComputeOriginalZoneFrame(Screen s,Zone z,float dpiScale,out int bodyOffsetY){
   var zPx=z.Pixels(s);
   float tp=z.TitleSize>0?z.TitleSize:20f;
   Rectangle frame=zPx, label;
   try{
    using(var b=new Bitmap(4,4))
    using(var g=Graphics.FromImage(b))
     frame=Overlay.ComputeZoneFrame(g,z,zPx,dpiScale,tp,out label);
   }catch{}
   bodyOffsetY=Math.Max(0,zPx.Y-frame.Y);
   return frame;
  }

  internal static Rectangle ComputeExpandedBounds(Screen s,Zone z,Rectangle collapsedScreenRect,float dpiScale){
   var work=s.WorkingArea;
   var scr=s.Bounds;
   int bodyOffY;
   var frame=ComputeOriginalZoneFrame(s,z,dpiScale,out bodyOffY);
   int minW=(int)Math.Round(140*dpiScale), minH=(int)Math.Round(120*dpiScale);
   int ew=Math.Max(minW,Math.Min(scr.Width,frame.Width));
   int eh=Math.Max(minH,Math.Min(scr.Height,frame.Height));

   if(!z.ExpandFollowsCapsule){
    int fx=scr.X+frame.X;
    int fy=scr.Y+frame.Y;
    fx=Math.Max(scr.Left,Math.Min(scr.Right-ew,fx));
    fy=Math.Max(scr.Top,Math.Min(scr.Bottom-eh,fy));
    return new Rectangle(fx,fy,ew,eh);
   }

   int x=collapsedScreenRect.Left;
   if(x+ew>work.Right)x=collapsedScreenRect.Right-ew;
   x=Math.Max(work.Left,Math.Min(work.Right-ew,x));

   int y=collapsedScreenRect.Top;
   if(y+eh>work.Bottom)y=collapsedScreenRect.Bottom-eh;
   y=Math.Max(work.Top,Math.Min(work.Bottom-eh,y));

   return new Rectangle(x,y,ew,eh);
  }

  internal static Rectangle ComputeExpandedBounds(Screen s,Rectangle collapsedScreenRect,Size targetSize,float dpiScale){
   var work=s.WorkingArea;
   int minW=(int)Math.Round(140*dpiScale), minH=(int)Math.Round(120*dpiScale);
   int ew=Math.Max(minW,Math.Min(work.Width,targetSize.Width));
   int eh=Math.Max(minH,Math.Min(work.Height,targetSize.Height));

   int x=collapsedScreenRect.Left;
   if(x+ew>work.Right)x=collapsedScreenRect.Right-ew;
   x=Math.Max(work.Left,Math.Min(work.Right-ew,x));

   int y=collapsedScreenRect.Top;
   if(y+eh>work.Bottom)y=collapsedScreenRect.Bottom-eh;
   y=Math.Max(work.Top,Math.Min(work.Bottom-eh,y));

   return new Rectangle(x,y,ew,eh);
  }

  internal void RecalculateBounds(){
   var cs=CollapsedLogicalSize();
   var cOrigin=Zone.CapsulePixelOrigin(Display,cs);
   collapsedBounds=new Rectangle(cOrigin,cs);
   expandedBounds=ComputeExpandedBounds(Display,Zone,collapsedBounds,scale);
  }

  internal void SyncFromZone(){
   if(animTimer.Enabled&&animExpanding==!Zone.Collapsed)return;
   if(animTimer.Enabled)StopTransitionTimers();
   using(var g=CreateGraphics())scale=Math.Max(1f,g.DpiX/96f);
   RecalculateBounds();
   ConfigureWatcher();
   string normView=ContentViews.Normalize(Zone.ContentView);
   string normFolder=Zone.FolderPath??"";
   if(!string.Equals(loadedFolderPath,normFolder,StringComparison.OrdinalIgnoreCase)
      ||!string.Equals(loadedContentView,normView,StringComparison.OrdinalIgnoreCase)){
    itemsDirty=true;
   }
   if(Zone.Collapsed){
    ToggleSearch(false,false);
    PinnedOpen=false;
    EnsureItemsLoaded(false);
    RenderSurface();
    PinZOrder();
   }else{
    EnsureItemsLoaded(false);
    RenderSurface();
    BringExpandedTop();
   }
  }

  float CollapsedCornerRadius(Rectangle r){
   if(CapsuleCorners.Normalize(Zone.CapsuleCorner)==CapsuleCorners.Square){
    return S(2);
   }
   return CapsuleStyles.Normalize(Zone.CapsuleStyle)==CapsuleStyles.Pill
    ?r.Height/2f
    :Math.Min(S(16),Zone.Radius*scale);
  }

  static GraphicsPath RoundedF(RectangleF r,float radius){
   var p=new GraphicsPath();
   float d=Math.Min(radius*2f,Math.Min(r.Width,r.Height));
   if(d<1.5f){p.AddRectangle(r);return p;}
   p.AddArc(r.X,r.Y,d,d,180,90);
   p.AddArc(r.Right-d,r.Y,d,d,270,90);
   p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
   p.AddArc(r.X,r.Bottom-d,d,d,90,90);
   p.CloseFigure();
   return p;
  }

  internal static Point SnapCapsuleOrigin(Point rawPos,Size capSize,Screen disp,Zone self,IList<Zone> allZones,DesktopMetrics metrics,int fallbackStepX,int fallbackStepY,float dpiScale){
   var work=disp.WorkingArea;
   int maxX=Math.Max(work.Left,work.Right-capSize.Width);
   int maxY=Math.Max(work.Top,work.Bottom-capSize.Height);
   int bestX=Math.Max(work.Left,Math.Min(maxX,rawPos.X));
   int bestY=Math.Max(work.Top,Math.Min(maxY,rawPos.Y));
   int tol=(int)Math.Round(12*dpiScale);
   int pad=(int)Math.Round(12*dpiScale);

   var candX=new List<int>{work.Left+pad,work.Right-pad-capSize.Width,work.Left+(work.Width-capSize.Width)/2};
   var candY=new List<int>{work.Top+pad,work.Bottom-pad-capSize.Height,work.Top+(work.Height-capSize.Height)/2};

   if(allZones!=null){
    foreach(var oz in allZones){
     if(oz==null||oz==self||oz.Hidden||oz.ScreenName!=disp.DeviceName)continue;
     int bodyOffY;
     var oFrame=ComputeOriginalZoneFrame(disp,oz,dpiScale,out bodyOffY);
     int fx=disp.Bounds.X+oFrame.X, fy=disp.Bounds.Y+oFrame.Y;
     candX.Add(fx);
     candX.Add(fx+oFrame.Width-capSize.Width);
     candX.Add(fx+(oFrame.Width-capSize.Width)/2);
     candY.Add(fy);
     candY.Add(fy+bodyOffY);
     candY.Add(fy+oFrame.Height-capSize.Height);
     if(oz.UsesCapsuleWindow(false)){
      var cp=oz.CapsulePixelOrigin(disp,capSize);
      candX.Add(cp.X);
      candY.Add(cp.Y);
     }
    }
   }

   bool matchedX=false, matchedY=false;
   int minDx=tol+1;
   foreach(int cx in candX){
    int d=Math.Abs(rawPos.X-cx);
    if(d<=tol&&d<minDx){minDx=d;bestX=cx;matchedX=true;}
   }
   int minDy=tol+1;
   foreach(int cy in candY){
    int d=Math.Abs(rawPos.Y-cy);
    if(d<=tol&&d<minDy){minDy=d;bestY=cy;matchedY=true;}
   }

   int sx=(metrics!=null&&metrics.StepX>=48)?metrics.StepX:(fallbackStepX>=48?fallbackStepX:(int)Math.Round(76*dpiScale));
   int sy=(metrics!=null&&metrics.StepY>=48)?metrics.StepY:(fallbackStepY>=48?fallbackStepY:(int)Math.Round(108*dpiScale));
   int ox=work.Left+((metrics!=null&&metrics.GridAvailable)?((metrics.Origin.X%sx+sx)%sx):pad);
   int oy=work.Top+((metrics!=null&&metrics.GridAvailable)?((metrics.Origin.Y%sy+sy)%sy):pad);

   if(!matchedX){
    bool isIcon=self!=null&&CapsuleStyles.Normalize(self.CapsuleStyle)==CapsuleStyles.Icon;
    int colOff=isIcon?Math.Max(0,(sx-capSize.Width)/2):0;
    bestX=ox+(int)Math.Round((rawPos.X-(ox+colOff))/(double)sx)*sx+colOff;
   }
   if(!matchedY){
    double rowStep=Math.Max(28.0,sy/2.0);
    bestY=oy+(int)Math.Round((rawPos.Y-oy)/rowStep)*((int)Math.Round(rowStep));
   }

   return new Point(Math.Max(work.Left,Math.Min(maxX,bestX)),Math.Max(work.Top,Math.Min(maxY,bestY)));
  }

  internal void Expand(){
   if(!Zone.Collapsed)return;
   hoverExpandTimer.Stop();
   hoverCollapseTimer.Stop();
   hoverIndex=-1;selectedIndex=-1;
   bool reversing=animTimer.Enabled&&!animExpanding;
   Rectangle fromRect=reversing?animCurrentRect:collapsedBounds;
   float fromRad=reversing?animCurrentRadius:CollapsedCornerRadius(collapsedBounds);
   RecalculateBounds();
   if(!reversing)fromRect=collapsedBounds;
   Zone.Collapsed=false;
   EnsureItemsLoaded(false);
   BringExpandedTop();
   StartTransition(true,fromRect,expandedBounds,fromRad,Zone.Radius*scale);
   App.NotifyCapsuleStateChanged(Zone);
  }

  internal void Collapse(){
   if(Zone.Collapsed)return;
   hoverExpandTimer.Stop();
   hoverCollapseTimer.Stop();
   hoverIndex=-1;selectedIndex=-1;
   ToggleSearch(false,false);
   PinnedOpen=false;
   bool reversing=animTimer.Enabled&&animExpanding;
   Rectangle fromRect=reversing?animCurrentRect:expandedBounds;
   float fromRad=reversing?animCurrentRadius:(Zone.Radius*scale);
   RecalculateBounds();
   if(!reversing&&fromRect.IsEmpty)fromRect=expandedBounds;
   Zone.Collapsed=true;
   StartTransition(false,fromRect,collapsedBounds,fromRad,CollapsedCornerRadius(collapsedBounds));
   App.NotifyCapsuleStateChanged(Zone);
  }

  void BeginAnimTimerPeriod(){
   if(!timerPeriodActive){
    try{Native.timeBeginPeriod(1);timerPeriodActive=true;}catch{}
   }
  }

  void EndAnimTimerPeriod(){
   if(timerPeriodActive){
    try{Native.timeEndPeriod(1);}catch{}
    timerPeriodActive=false;
   }
  }

  void DisposeTransitionSnapshots(){
   if(animCollapsedBgSnap!=null){animCollapsedBgSnap.Dispose();animCollapsedBgSnap=null;}
   if(animCollapsedFgSnap!=null){animCollapsedFgSnap.Dispose();animCollapsedFgSnap=null;}
   if(animExpandedBgSnap!=null){animExpandedBgSnap.Dispose();animExpandedBgSnap=null;}
   if(animExpandedFgSnap!=null){animExpandedFgSnap.Dispose();animExpandedFgSnap=null;}
  }

  void StopTransitionTimers(){
   animTimer.Stop();
   EndAnimTimerPeriod();
   DisposeTransitionSnapshots();
  }

  void StartTransition(bool expanding,Rectangle fromRect,Rectangle toRect,float fromRadius,float toRadius){
   animTimer.Stop();
   DisposeTransitionSnapshots();
   animExpanding=expanding;
   animStartRect=fromRect;
   animTargetRect=toRect;
   animCurrentRect=fromRect;
   animStartRadius=fromRadius;
   animTargetRadius=toRadius;
   animCurrentRadius=fromRadius;

   double fullDist=Math.Max(1.0,Math.Max(
    Math.Max(Math.Abs(expandedBounds.Width-collapsedBounds.Width),Math.Abs(expandedBounds.Height-collapsedBounds.Height)),
    Math.Max(Math.Abs(expandedBounds.X-collapsedBounds.X),Math.Abs(expandedBounds.Y-collapsedBounds.Y))));
   double remDist=Math.Max(1.0,Math.Max(
    Math.Max(Math.Abs(toRect.Width-fromRect.Width),Math.Abs(toRect.Height-fromRect.Height)),
    Math.Max(Math.Abs(toRect.X-fromRect.X),Math.Abs(toRect.Y-fromRect.Y))));
   double distRatio=Math.Max(0.45,Math.Min(1.0,remDist/fullDist));
   animDurationMs=(expanding?300.0:320.0)*distRatio;

   try{
    PrepareHeroTitleMetrics();
    animCollapsedBgSnap=RenderLayerBitmap(true,collapsedBounds.Size,true,false,true,0f);
    animCollapsedFgSnap=RenderLayerBitmap(true,collapsedBounds.Size,false,true,true,null);
    animExpandedBgSnap=RenderLayerBitmap(false,expandedBounds.Size,true,false,true,0f);
    animExpandedFgSnap=RenderLayerBitmap(false,expandedBounds.Size,false,true,true,null);

    animStopwatch=Stopwatch.StartNew();
    BeginAnimTimerPeriod();
    DrawAndPushTransitionFrame(0.0,0.0,fromRect,fromRadius);
    animTimer.Start();
   }catch(OutOfMemoryException){FinishWithoutAnimation();}
  }

  static double Smoothstep(double t){
   double c=t<0.0?0.0:(t>1.0?1.0:t);
   return c*c*(3.0-2.0*c);
  }

  float ZoneTitlePixels(){
   if(Zone.TitleSize>0)return Zone.TitleSize;
   if(App!=null&&App.Metrics!=null&&App.Metrics.TitleFontPixels>0)return App.Metrics.TitleFontPixels;
   return 20f;
  }

  void ComputeExpandedBodyAndHeader(Graphics g,Rectangle localRect,out Rectangle bodyRect,out Rectangle frameRect,out Rectangle labelRect,out float titlePx){
   titlePx=ZoneTitlePixels();
   int bodyOffY;
   var zPx=Zone.Pixels(Display);
   ComputeOriginalZoneFrame(Display,Zone,scale,out bodyOffY);
   int headerH=Math.Min(Math.Max(0,localRect.Height-40),bodyOffY);
   bodyRect=new Rectangle(localRect.X,localRect.Y+headerH,localRect.Width,Math.Max(40,localRect.Height-headerH));
   frameRect=Overlay.ComputeZoneFrame(g,Zone,bodyRect,scale,titlePx,out labelRect);
  }

  void PrepareHeroTitleMetrics(){
   bool isIcon=CapsuleStyles.Normalize(Zone.CapsuleStyle)==CapsuleStyles.Icon;
   heroCollapsedPx=isIcon?(11f*scale):Math.Max(11f,12.5f*scale);
   heroExpandedPx=Math.Max(11f,ZoneTitlePixels());
   heroCollapsedAlpha=Math.Max(isIcon?220:210,Zone.TitleAlpha);
   heroExpandedAlpha=Zone.ShowTitle?Math.Max(20,Math.Min(255,Zone.TitleAlpha)):0;

   int cw=collapsedBounds.Width, ch=collapsedBounds.Height;
   FontStyle fStyle=Zone.TitleBold?FontStyle.Bold:FontStyle.Regular;

   // Compute collapsed title visual origin
   if(isIcon){
    int iconBox=S(26), iy=S(10);
    var nameR=Zone.ShowCapsuleIcon
     ?new RectangleF(S(4),iy+iconBox+S(4),cw-S(8),S(20))
     :new RectangleF(S(4),S(4),cw-S(8),Math.Max(S(20),ch-S(8)));
    float shiftX=MeasureTextVisualLeftOffset(Zone.Name,Zone.TitleFont,heroCollapsedPx,fStyle,nameR,StringAlignment.Center);
    heroCollapsedLocalRect=new RectangleF(nameR.X+shiftX,nameR.Y,Math.Max(24f,cw-S(8)),nameR.Height);
   }else{
    int padX=S(12), icoS=S(15);
    int textLeft=Zone.ShowCapsuleIcon?(padX+icoS+S(6)):padX;
    int rightArrowW=S(14), badgeW=items.Count>0?S(26):0;
    int textRight=cw-padX-rightArrowW-badgeW;
    heroCollapsedLocalRect=new RectangleF(textLeft,0,Math.Max(24,textRight-textLeft),ch);
   }

   // Compute expanded header visual origin matching Overlay.DrawZoneForeground 1:1
   try{
    using(var b=new Bitmap(4,4))
    using(var g=Graphics.FromImage(b)){
     Rectangle bodyR, frameR, labelR;
     float tp;
     ComputeExpandedBodyAndHeader(g,new Rectangle(0,0,expandedBounds.Width,expandedBounds.Height),out bodyR,out frameR,out labelR,out tp);
     var al=Overlay.ToStringAlignment(Zone.TitleAlign);
     var labelRf=new RectangleF(labelR.X,labelR.Y,labelR.Width,labelR.Height);
     float shiftX=MeasureTextVisualLeftOffset(Zone.Name,Zone.TitleFont,tp,fStyle,labelRf,al);
     heroExpandedLocalRect=new RectangleF(labelR.X+shiftX,labelR.Y,Math.Max(24f,labelR.Width),Math.Max(16f,labelR.Height));
    }
   }catch{
    heroExpandedLocalRect=new RectangleF(S(14),S(6),Math.Max(40f,expandedBounds.Width-S(28)),S(28));
   }
  }

  static float MeasureTextVisualLeftOffset(string text,string fontName,float px,FontStyle style,RectangleF bounds,StringAlignment align){
   if(string.IsNullOrEmpty(text))return 0f;
   try{
    using(var b=new Bitmap(4,4))
    using(var g=Graphics.FromImage(b))
    using(var nf=Ui.CreateFont(fontName,Math.Max(6f,px),style,GraphicsUnit.Pixel))
    using(var sfA=new StringFormat{Alignment=align,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
    using(var sfN=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
     int len=Math.Max(1,text.Length);
     sfA.SetMeasurableCharacterRanges(new[]{new CharacterRange(0,len)});
     sfN.SetMeasurableCharacterRanges(new[]{new CharacterRange(0,len)});
     var rA=g.MeasureCharacterRanges(text,nf,bounds,sfA);
     var rN=g.MeasureCharacterRanges(text,nf,bounds,sfN);
     float off=0f;
     if(rA.Length>0&&rN.Length>0)off=rA[0].GetBounds(g).Left-rN[0].GetBounds(g).Left;
     foreach(var rg in rA)rg.Dispose();
     foreach(var rg in rN)rg.Dispose();
     return off;
    }
   }catch{return 0f;}
  }

  void OnAnimTick(object sender,EventArgs e){
   if(IsDisposed||!IsHandleCreated){StopTransitionTimers();return;}
   double elapsed=animStopwatch!=null?animStopwatch.Elapsed.TotalMilliseconds:animDurationMs;
   double rawT=Math.Max(0.0,Math.Min(1.0,elapsed/Math.Max(16.0,animDurationMs)));
   if(rawT>=1.0){
    animTimer.Stop();
    EndAnimTimerPeriod();
    animCurrentRect=animTargetRect;
    animCurrentRadius=animTargetRadius;
    DisposeTransitionSnapshots();
    RenderSurface();
    if(Zone.Collapsed){
     PinZOrder();
     dibSurface.TrimTo(collapsedBounds.Width,collapsedBounds.Height);
    }else{
     BringExpandedTop();
    }
    return;
   }
   // Immediate responsive launch + decelerating landing in BOTH directions (avoids middle-rush teleport on collapse)
   double shapeEase=animExpanding
    ?(1.0-Math.Pow(1.0-rawT,2.5))
    :(0.22*Smoothstep(rawT)+0.78*(1.0-Math.Pow(1.0-rawT,2.35)));
   var cur=new Rectangle(
    Lerp(animStartRect.X,animTargetRect.X,shapeEase),
    Lerp(animStartRect.Y,animTargetRect.Y,shapeEase),
    Math.Max(S(24),Lerp(animStartRect.Width,animTargetRect.Width,shapeEase)),
    Math.Max(S(24),Lerp(animStartRect.Height,animTargetRect.Height,shapeEase)));
   float curRad=animStartRadius+(float)((animTargetRadius-animStartRadius)*shapeEase);
   animCurrentRect=cur;
   animCurrentRadius=curRad;
   try{DrawAndPushTransitionFrame(rawT,shapeEase,cur,curRad);}
   catch(OutOfMemoryException){FinishWithoutAnimation();}
  }

  static float Clamp01(float v){return v<0f?0f:(v>1f?1f:v);}
  static int Lerp(int a,int b,double t){return a+(int)Math.Round((b-a)*t);}

  internal void PinZOrder(){
   if(!IsHandleCreated||IsDisposed)return;
   Native.SetWindowPos(Handle,Native.HWND_BOTTOM,0,0,0,0,0x0001|0x0002|0x0010);
  }

  internal void BringExpandedTop(){
   if(!IsHandleCreated||IsDisposed)return;
   Native.SetWindowPos(Handle,Native.HWND_TOP,0,0,0,0,0x0001|0x0002|0x0010);
  }

  internal void ConfigureWatcher(){
   if(watcher!=null&&Zone.ZoneMode==ZoneModes.Portal&&
      string.Equals(watcher.Path,Zone.FolderPath,StringComparison.OrdinalIgnoreCase)&&watcher.EnableRaisingEvents)return;
   if(watcher!=null){watcher.EnableRaisingEvents=false;watcher.Dispose();watcher=null;}
   string reason;
   if(Zone.ZoneMode==ZoneModes.Portal
      &&DesktopShellCatalog.IsSafePortalFolder(Zone.FolderPath,out reason)
      &&Directory.Exists(Zone.FolderPath)){
    try{
     watcher=new FileSystemWatcher(Zone.FolderPath){
      NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite,
      IncludeSubdirectories=false,
      EnableRaisingEvents=true
     };
     FileSystemEventHandler onFs=delegate{TriggerWatcherDebounce();};
     RenamedEventHandler onRen=delegate{TriggerWatcherDebounce();};
     watcher.Created+=onFs;watcher.Deleted+=onFs;watcher.Changed+=onFs;watcher.Renamed+=onRen;
    }catch{}
   }
  }

  void TriggerWatcherDebounce(){
   if(IsDisposed||!IsHandleCreated)return;
   try{
    BeginInvoke((Action)delegate{
     if(IsDisposed)return;
     watcherDebounce.Stop();watcherDebounce.Start();
    });
   }catch{}
  }

  void EnsureItemsLoaded(bool renderOnComplete){
   string normView=ContentViews.Normalize(Zone.ContentView);
   string normFolder=Zone.FolderPath??"";
   if(!itemsDirty&&string.Equals(loadedFolderPath,normFolder,StringComparison.OrdinalIgnoreCase)
      &&string.Equals(loadedContentView,normView,StringComparison.OrdinalIgnoreCase)){
    return;
   }
   ReloadFolderItems(renderOnComplete);
  }

  internal void ReloadFolderItems(bool renderImmediately=true){
   loadGeneration++;
   int gen=loadGeneration;
   DisposeItemList();
   truncatedItems=false;
   loadedFolderPath=Zone.FolderPath??"";
   loadedContentView=ContentViews.Normalize(Zone.ContentView);
   itemsDirty=false;
   if(Zone.ZoneMode==ZoneModes.Portal&&!string.IsNullOrWhiteSpace(Zone.FolderPath)){
    bool trunc;
    var found=DesktopShellCatalog.EnumerateFolder(Zone.FolderPath,DesktopShellCatalog.MaxFolderItems,out trunc);
    truncatedItems=trunc;
    var ledgerDocs=App!=null&&App.Ledger!=null?App.Ledger.Read().Entries:new List<IconLedgerEntry>();
    var lx=new List<int>();
    var ly=new List<int>();
    foreach(var le in ledgerDocs){
     if(le!=null&&(le.WasMoved||le.DesktopX!=0||le.DesktopY!=0)){
      lx.Add(le.DesktopX);
      ly.Add(le.DesktopY);
     }
    }
    inferredStepX=InferGridPitch(lx,48,220);
    inferredStepY=InferGridPitch(ly,64,260);
    foreach(var info in found){
     var entry=new CapsuleItemEntry{Info=info};
     IconLedgerEntry match=null;
     string fName=Path.GetFileName(info.FilePath??"");
     foreach(var le in ledgerDocs){
      if(le==null||!string.Equals(le.ZoneId,Zone.Id,StringComparison.OrdinalIgnoreCase))continue;
      if(!string.IsNullOrWhiteSpace(le.CurrentPath)&&string.Equals(le.CurrentPath,info.FilePath,StringComparison.OrdinalIgnoreCase)){match=le;break;}
      if(!string.IsNullOrWhiteSpace(fName)&&!string.IsNullOrWhiteSpace(le.OriginalPath)&&string.Equals(Path.GetFileName(le.OriginalPath),fName,StringComparison.OrdinalIgnoreCase)){match=le;break;}
      if(!string.IsNullOrWhiteSpace(le.DisplayName)&&string.Equals(le.DisplayName,info.DisplayName,StringComparison.OrdinalIgnoreCase)){match=le;break;}
     }
     if(match!=null&&(match.WasMoved||match.DesktopX!=0||match.DesktopY!=0)){
      entry.OrigDesktopX=match.DesktopX;
      entry.OrigDesktopY=match.DesktopY;
      entry.HasDesktopPos=true;
     }
     items.Add(entry);
    }
    int wantIconPx=S(48);
    var snapshot=new List<CapsuleItemEntry>(items);
    bool gridView=ContentViews.Normalize(Zone.ContentView)==ContentViews.Grid;
    var t=new Thread(delegate(){
     foreach(var entry in snapshot){
      if(gen!=loadGeneration||IsDisposed)return;
      var bmp=DesktopShellCatalog.ExtractIconBitmap(entry.Info,gridView,wantIconPx);
      if(bmp==null)continue;
      lock(iconLock){
       if(gen!=loadGeneration||IsDisposed){bmp.Dispose();return;}
       entry.IconBmp=bmp;
      }
     }
     try{
      if(!IsDisposed&&IsHandleCreated){
       BeginInvoke((Action)delegate{
        if(IsDisposed||gen!=loadGeneration)return;
        if(animTimer.Enabled&&animExpandedFgSnap!=null){
         var next=RenderLayerBitmap(false,expandedBounds.Size,false,true,true,null);
         if(animExpandedFgSnap!=null)animExpandedFgSnap.Dispose();
         animExpandedFgSnap=next;
        }else if(!Zone.Collapsed){
         RenderSurface();
        }
       });
      }
     }catch{}
    });
    t.IsBackground=true;
    try{t.SetApartmentState(ApartmentState.STA);}catch{}
    t.Start();
   }
   if(renderImmediately)RenderSurface();
  }

  void DisposeItemBitmaps(){
   foreach(var it in items)it.Dispose();
  }

  void DisposeItemList(){
   lock(iconLock){DisposeItemBitmaps();items.Clear();}
  }

  List<int> filteredIndices(){
   var idxs=new List<int>();
   for(int i=0;i<items.Count;i++){
    if(string.IsNullOrEmpty(searchFilter)
       ||items[i].Info.DisplayName.IndexOf(searchFilter,StringComparison.OrdinalIgnoreCase)>=0){
     idxs.Add(i);
    }
   }
   return idxs;
  }

  internal void RenderSurface(){
   if(IsDisposed||!IsHandleCreated||animTimer.Enabled)return;
   var targetBounds=Zone.Collapsed?collapsedBounds:expandedBounds;
   if(TryRenderSurface(targetBounds,true)||TryRenderSurface(targetBounds,false)){
    if(Bounds!=targetBounds)Bounds=targetBounds;
    return;
   }
   if(!Zone.Collapsed){
    var work=Display.WorkingArea;
    var smaller=Rectangle.Intersect(work,new Rectangle(targetBounds.Location,
     new Size(Math.Min(targetBounds.Width,S(520)),Math.Min(targetBounds.Height,S(380)))));
    if(smaller.Width>=S(160)&&smaller.Height>=S(120)&&TryRenderSurface(smaller,false)){
     expandedBounds=smaller;
     Bounds=smaller;
     return;
    }
    Zone.Collapsed=true;
    searchActive=false;
    searchBox.Visible=false;
    TryRenderSurface(collapsedBounds,false);
    Bounds=collapsedBounds;
    App.NotifyCapsuleStateChanged(Zone);
   }
   App.SetStatus(Ui.Text("内存不足，胶囊已降低显示开销。","Capsule rendering was reduced because memory is low."));
  }

  void FinishWithoutAnimation(){
   StopTransitionTimers();
   Effects.ClearWallpaperCache();
   RenderSurface();
  }

  bool TryRenderSurface(Rectangle targetBounds,bool useWallpaper){
   try{return dibSurface.RenderAndPush(Handle,targetBounds,delegate(Graphics g,Rectangle localRect){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    RenderSceneToGraphics(g,localRect,Zone.Collapsed,true,true,useWallpaper:useWallpaper);
   });}catch(OutOfMemoryException){Effects.ClearWallpaperCache();return false;}
  }

  Bitmap RenderLayerBitmap(bool collapsed,Size size,bool includeBg,bool includeFg,bool omitHeroTitle=false,float? overrideRadius=null){
   int w=Math.Max(20,size.Width), h=Math.Max(20,size.Height);
   Bitmap bmp;
   try{bmp=new Bitmap(w,h,PixelFormat.Format32bppPArgb);}
   catch(ArgumentException error){
    // GDI+ can return InvalidParameter for a valid bitmap allocation under a Windows job memory limit.
    throw new OutOfMemoryException("Could not allocate an animation snapshot.",error);
   }
   try{
    using(var g=Graphics.FromImage(bmp)){
     g.SmoothingMode=SmoothingMode.AntiAlias;
     g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
     RenderSceneToGraphics(g,new Rectangle(0,0,w,h),collapsed,includeBg,includeFg,omitHeroTitle,overrideRadius);
    }
    return bmp;
   }catch{bmp.Dispose();throw;}
  }

  void RenderSceneToGraphics(Graphics g,Rectangle localRect,bool collapsed,bool includeBg,bool includeFg,bool omitHeroTitle=false,float? overrideRadius=null,bool useWallpaper=true){
   float rad=overrideRadius.HasValue?overrideRadius.Value:(collapsed?CollapsedCornerRadius(localRect):(Zone.Radius*scale));
   if(collapsed){
    if(includeBg){
     var st=ZoneStyles.Normalize(Zone.Style);
     Bitmap blurred=null, sharp=null;
     if(useWallpaper&&Zone.BlurStrength>0&&string.IsNullOrWhiteSpace(Zone.CustomImage)){
      int blurR=st==ZoneStyles.Frosted?Math.Min(16,Zone.BlurStrength+3):Zone.BlurStrength;
      blurred=Effects.GetBlurredWallpaper(Display,IntPtr.Zero,blurR);
     }
     if(useWallpaper&&st==ZoneStyles.Liquid)sharp=Effects.GetSharpWallpaper(Display,IntPtr.Zero);

     var screenOrigin=collapsedBounds.Location;
     var surfRect=new Rectangle(screenOrigin.X-Display.Bounds.X,screenOrigin.Y-Display.Bounds.Y,localRect.Width,localRect.Height);
     var tr=g.Save();
     g.TranslateTransform(-surfRect.X,-surfRect.Y);
     Effects.DrawZoneSurface(g,Zone,surfRect,rad,scale,false,dropHighlight,blurred,Display.Bounds.Size,sharp,false,true);
     g.Restore(tr);

     if(!overrideRadius.HasValue&&Zone.BorderWidth>0&&Zone.BorderAlpha>0){
      float strokeW=Math.Max(1f,Zone.BorderWidth*scale);
      float pad=strokeW*0.5f+0.25f;
      var rimRect=new RectangleF(pad,pad,Math.Max(2f,localRect.Width-pad*2f),Math.Max(2f,localRect.Height-pad*2f));
      using(var bp=RoundedF(rimRect,Math.Max(1f,rad-pad)))
      using(var pen=new Pen(Color.FromArgb(Math.Max(0,Math.Min(255,Zone.BorderAlpha)),255,255,255),strokeW))
       g.DrawPath(pen,bp);
     }
     if(dropHighlight){
      var hiRect=new RectangleF(2f,2f,Math.Max(2f,localRect.Width-4f),Math.Max(2f,localRect.Height-4f));
      using(var hp=RoundedF(hiRect,Math.Max(1.5f,rad-2f)))
      using(var pen=new Pen(Color.FromArgb(235,47,111,237),Math.Max(2f,2.4f*scale)))
       g.DrawPath(pen,hp);
     }
    }
    if(includeFg){
     if(CapsuleStyles.Normalize(Zone.CapsuleStyle)==CapsuleStyles.Icon)DrawCollapsedIcon(g,localRect,omitHeroTitle);
     else DrawCollapsedPill(g,localRect,omitHeroTitle);
    }
    return;
   }

   Rectangle bodyR, frameR, labelR;
   float titlePx;
   ComputeExpandedBodyAndHeader(g,localRect,out bodyR,out frameR,out labelR,out titlePx);

   if(includeBg){
    var st=ZoneStyles.Normalize(Zone.Style);
    Bitmap blurred=null, sharp=null;
    if(useWallpaper&&Zone.BlurStrength>0&&string.IsNullOrWhiteSpace(Zone.CustomImage)){
     int blurR=st==ZoneStyles.Frosted?Math.Min(16,Zone.BlurStrength+3):Zone.BlurStrength;
     blurred=Effects.GetBlurredWallpaper(Display,IntPtr.Zero,blurR);
    }
    if(useWallpaper&&st==ZoneStyles.Liquid)sharp=Effects.GetSharpWallpaper(Display,IntPtr.Zero);

    var surfTarget=overrideRadius.HasValue?localRect:frameR;
    var screenOrigin=expandedBounds.Location;
    var surfRect=new Rectangle(screenOrigin.X+surfTarget.X-Display.Bounds.X,screenOrigin.Y+surfTarget.Y-Display.Bounds.Y,surfTarget.Width,surfTarget.Height);
    var tr=g.Save();
    g.TranslateTransform(surfTarget.X-surfRect.X,surfTarget.Y-surfRect.Y);
    Effects.DrawZoneSurface(g,Zone,surfRect,rad,scale,false,dropHighlight,blurred,Display.Bounds.Size,sharp,false,true);
    g.Restore(tr);

    if(!overrideRadius.HasValue&&Zone.BorderWidth>0&&Zone.BorderAlpha>0){
     float strokeW=Math.Max(1f,Zone.BorderWidth*scale);
     float pad=strokeW*0.5f+0.25f;
     var rimRect=new RectangleF(pad,pad,Math.Max(2f,frameR.Width-pad*2f),Math.Max(2f,frameR.Height-pad*2f));
     using(var bp=RoundedF(rimRect,Math.Max(1f,rad-pad)))
     using(var pen=new Pen(Color.FromArgb(Math.Max(0,Math.Min(255,Zone.BorderAlpha)),255,255,255),strokeW))
      g.DrawPath(pen,bp);
    }

    if(dropHighlight){
     using(var hp=Overlay.Rounded(Rectangle.Inflate(bodyR,-2,-2),Math.Max(2f,rad-2f)))
     using(var pen=new Pen(Color.FromArgb(235,47,111,237),Math.Max(2f,2.4f*scale)))
      g.DrawPath(pen,hp);
    }
   }
   if(includeFg){
    var frameClipState=g.Save();
    using(var fc=Overlay.Rounded(frameR,rad)){
     g.SetClip(fc);
     DrawExpandedDrawer(g,localRect,bodyR,labelR);
    }
    g.Restore(frameClipState);
    Overlay.DrawZoneForeground(g,Zone,bodyR,frameR,labelR,rad,scale,false,titlePx,omitHeroTitle||searchActive);
   }
  }

  void DrawCollapsedPill(Graphics g,Rectangle r,bool omitHeroTitle=false){
   int padX=S(12), icoS=S(15);
   if(Zone.ShowCapsuleIcon){
    CapsuleIcons.Draw(g,Zone.CapsuleIcon,new RectangleF(padX,(r.Height-icoS)/2f,icoS,icoS),Color.FromArgb(235,Zone.TextR,Zone.TextG,Zone.TextB),scale);
   }
   string arrow="▾";
   using(var af=Ui.CreateFont("Segoe UI Symbol",11f*scale,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var tf=Ui.CreateFont(Zone.TitleFont,Math.Max(11f,12.5f*scale),Zone.TitleBold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   using(var tb=new SolidBrush(Color.FromArgb(Math.Max(210,Zone.TitleAlpha),Zone.TextR,Zone.TextG,Zone.TextB)))
   using(var mb=new SolidBrush(Color.FromArgb(180,Zone.TextR,Zone.TextG,Zone.TextB))){
    int rightArrowW=S(14);
    int badgeW=items.Count>0?S(26):0;
    int textLeft=Zone.ShowCapsuleIcon?(padX+icoS+S(6)):padX;
    int textRight=r.Right-padX-rightArrowW-badgeW;
    if(!omitHeroTitle){
     var textR=new Rectangle(textLeft,0,Math.Max(24,textRight-textLeft),r.Height);
     using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
      if(Zone.TitleShadow){
       using(var sb=new SolidBrush(Color.FromArgb(120,16,22,34))){var sr=textR;sr.Offset(0,1);g.DrawString(Zone.Name,tf,sb,sr,sf);}
      }
      g.DrawString(Zone.Name,tf,tb,textR,sf);
     }
    }
    if(items.Count>0){
     var cntR=new Rectangle(textRight,0,badgeW,r.Height);
     using(var cf=Ui.CreateFont("Microsoft YaHei UI",10.5f*scale,FontStyle.Bold,GraphicsUnit.Pixel))
     using(var csf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
      g.DrawString(items.Count.ToString(),cf,mb,cntR,csf);
    }
    var arrR=new Rectangle(r.Right-padX-rightArrowW,0,rightArrowW,r.Height);
    using(var asf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     g.DrawString(arrow,af,mb,arrR,asf);
   }
  }

  void DrawCollapsedIcon(Graphics g,Rectangle r,bool omitHeroTitle=false){
   int iconBox=S(26);
   int ix=(r.Width-iconBox)/2, iy=S(10);
   if(Zone.ShowCapsuleIcon){
    CapsuleIcons.Draw(g,Zone.CapsuleIcon,new RectangleF(ix,iy,iconBox,iconBox),Color.FromArgb(238,Zone.TextR,Zone.TextG,Zone.TextB),scale);
   }

   if(items.Count>0){
    string cnt=items.Count>99?"99+":items.Count.ToString();
    int bw=S(cnt.Length>2?24:18), bh=S(16);
    var br=new Rectangle(r.Right-bw-S(6),S(5),bw,bh);
    using(var bp=Overlay.Rounded(br,bh/2f))
    using(var bb=new SolidBrush(Color.FromArgb(215,47,111,237)))g.FillPath(bb,bp);
    using(var bf=Ui.CreateFont("Microsoft YaHei UI",9.5f*scale,FontStyle.Bold,GraphicsUnit.Pixel))
    using(var btb=new SolidBrush(Color.White))
    using(var bsf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     g.DrawString(cnt,bf,btb,br,bsf);
   }

   if(!omitHeroTitle){
    var nameR=Zone.ShowCapsuleIcon
     ?new Rectangle(S(4),iy+iconBox+S(4),r.Width-S(8),S(20))
     :new Rectangle(S(4),S(4),r.Width-S(8),Math.Max(S(20),r.Height-S(8)));
    using(var nf=Ui.CreateFont(Zone.TitleFont,11f*scale,Zone.TitleBold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
    using(var nb=new SolidBrush(Color.FromArgb(Math.Max(220,Zone.TitleAlpha),Zone.TextR,Zone.TextG,Zone.TextB)))
    using(var nsf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
     if(Zone.TitleShadow){
      using(var sb=new SolidBrush(Color.FromArgb(140,16,22,34))){var sr=nameR;sr.Offset(0,1);g.DrawString(Zone.Name,nf,sb,sr,nsf);}
     }
     g.DrawString(Zone.Name,nf,nb,nameR,nsf);
    }
   }
  }

  static Point GetDesktopViewOrigin(){
   Native.FindHost(false);
   var def=Native.FindWindowEx(Native.IconHost,IntPtr.Zero,"SHELLDLL_DefView",null);
   var view=Native.FindWindowEx(def,IntPtr.Zero,"SysListView32",null);
   if(view!=IntPtr.Zero){
    Native.RECT vr;
    if(Native.GetWindowRect(view,out vr))return new Point(vr.L,vr.T);
   }
   return SystemInformation.VirtualScreen.Location;
  }

  internal static Point[] ComputeSpatialCells(IList<Point> screenAnchors,IList<bool> hasAnchors,Rectangle origZoneScreen,int headerClearPx,int cols,int stepX,int stepY){
   int n=screenAnchors==null?0:screenAnchors.Count;
   var result=new Point[n];
   if(n==0)return result;
   cols=Math.Max(1,cols);
   stepX=Math.Max(20,stepX);
   stepY=Math.Max(20,stepY);

   bool anyAnchor=false;
   int minX=int.MaxValue, minY=int.MaxValue;
   for(int i=0;i<n;i++){
    if(hasAnchors!=null&&i<hasAnchors.Count&&hasAnchors[i]){
     anyAnchor=true;
     if(screenAnchors[i].X<minX)minX=screenAnchors[i].X;
     if(screenAnchors[i].Y<minY)minY=screenAnchors[i].Y;
    }
   }

   var occupied=new HashSet<long>();
   if(anyAnchor){
    int relX=minX-origZoneScreen.X;
    int baseX=relX<0?minX:(origZoneScreen.X+(relX%stepX));
    int origContentTop=origZoneScreen.Y+headerClearPx;
    int relY=minY-origContentTop;
    int baseY=relY<0?minY:(origContentTop+(relY%stepY));

    for(int i=0;i<n;i++){
     if(hasAnchors==null||i>=hasAnchors.Count||!hasAnchors[i])continue;
     int col=Math.Max(0,Math.Min(cols-1,(int)Math.Round((screenAnchors[i].X-baseX)/(double)stepX)));
     int row=Math.Max(0,(int)Math.Round((screenAnchors[i].Y-baseY)/(double)stepY));
     while(occupied.Contains(((long)row<<32)|(uint)col)){
      col++;
      if(col>=cols){col=0;row++;}
     }
     occupied.Add(((long)row<<32)|(uint)col);
     result[i]=new Point(col,row);
    }
   }

   int scanCol=0, scanRow=0;
   for(int i=0;i<n;i++){
    if(hasAnchors!=null&&i<hasAnchors.Count&&hasAnchors[i])continue;
    while(occupied.Contains(((long)scanRow<<32)|(uint)scanCol)){
     scanCol++;
     if(scanCol>=cols){scanCol=0;scanRow++;}
    }
    occupied.Add(((long)scanRow<<32)|(uint)scanCol);
    result[i]=new Point(scanCol,scanRow);
    scanCol++;
    if(scanCol>=cols){scanCol=0;scanRow++;}
   }
   return result;
  }

   static int InferGridPitch(List<int> coords,int minPitch,int maxPitch){
    if(coords==null||coords.Count<2)return 0;
    var sorted=coords.Distinct().OrderBy(v=>v).ToArray();
    var counts=new Dictionary<int,int>();
    for(int i=1;i<sorted.Length;i++){
     int d=sorted[i]-sorted[i-1];
     if(d>=minPitch&&d<=maxPitch){
      int c;counts.TryGetValue(d,out c);counts[d]=c+1;
     }
    }
    if(counts.Count==0)return 0;
    return counts.OrderByDescending(kv=>kv.Value).ThenBy(kv=>kv.Key).First().Key;
   }

   void ResolveDesktopGridPitch(out int sx,out int sy){
    if(App!=null&&App.Metrics!=null&&App.Metrics.GridAvailable&&App.Metrics.StepX>=48&&App.Metrics.StepY>=48){
     sx=App.Metrics.StepX;sy=App.Metrics.StepY;return;
    }
    if(inferredStepX>=48&&inferredStepY>=48){
     sx=inferredStepX;sy=inferredStepY;return;
    }
    if(App!=null&&App.Metrics!=null&&App.Metrics.StepX>=48&&App.Metrics.StepY>=48){
     sx=App.Metrics.StepX;sy=App.Metrics.StepY;return;
    }
    sx=S(76);sy=S(108);
   }

   void DrawExpandedDrawer(Graphics g,Rectangle r,Rectangle bodyRect,Rectangle labelRect){
    int btnS=S(22), gap=S(4), padX=S(12);
    int hdrTop=Math.Max(0,labelRect.IsEmpty?S(4):labelRect.Top);
    int hdrH=Math.Max(S(26),labelRect.IsEmpty?S(28):labelRect.Height);
    int btnY=hdrTop+Math.Max(0,(hdrH-btnS)/2);
    hdrBarRect=new Rectangle(r.X,0,r.Width,Math.Max(bodyRect.Top,btnY+btnS+S(4)));

    bool toolsLeft=Overlay.ToStringAlignment(Zone.TitleAlign)==StringAlignment.Far;
    if(toolsLeft){
     hdrCollapseRect=new Rectangle(r.Left+padX,btnY,btnS,btnS);
     hdrSearchRect=new Rectangle(hdrCollapseRect.Right+gap,btnY,btnS,btnS);
     hdrFolderRect=new Rectangle(hdrSearchRect.Right+gap,btnY,btnS,btnS);
     hdrPinRect=new Rectangle(hdrFolderRect.Right+gap,btnY,btnS,btnS);
    }else{
     hdrPinRect=new Rectangle(r.Right-padX-btnS,btnY,btnS,btnS);
     hdrFolderRect=new Rectangle(hdrPinRect.Left-gap-btnS,btnY,btnS,btnS);
     hdrSearchRect=new Rectangle(hdrFolderRect.Left-gap-btnS,btnY,btnS,btnS);
     hdrCollapseRect=new Rectangle(hdrSearchRect.Left-gap-btnS,btnY,btnS,btnS);
    }

    DrawHeaderToolPill(g,hdrCollapseRect,"COLLAPSE",headerBtnCollapseHover,false);
    DrawHeaderToolPill(g,hdrSearchRect,"🔍",headerBtnSearchHover,searchActive);
    DrawHeaderToolPill(g,hdrFolderRect,"📂",headerBtnFolderHover,false);
    DrawHeaderToolPill(g,hdrPinRect,"📌",headerBtnPinHover,PinnedOpen);

    if(searchActive){
     int sx=toolsLeft?(hdrPinRect.Right+S(8)):(r.Left+padX);
     int ex=toolsLeft?(r.Right-padX):(hdrCollapseRect.Left-S(8));
     searchBox.SetBounds(sx,btnY+Math.Max(0,(btnS-searchBox.Height)/2),Math.Max(S(60),ex-sx),searchBox.Height);
     if(!searchBox.Visible)searchBox.Visible=true;
    }else{
     if(searchBox.Visible)searchBox.Visible=false;
    }

    bool isGrid=ContentViews.Normalize(Zone.ContentView)==ContentViews.Grid;
    int footH=truncatedItems?S(26):0;
    int subBottom=string.IsNullOrWhiteSpace(Zone.Subtitle)?0:S(18);
    int contentTop=isGrid?(bodyRect.Top+S(3)):(Math.Max(bodyRect.Top,hdrBarRect.Bottom)+S(4));
    int sidePad=isGrid?0:S(8);
    footerRect=new Rectangle(bodyRect.X,bodyRect.Bottom-footH,bodyRect.Width,footH);
    contentRect=new Rectangle(bodyRect.X+sidePad,contentTop,Math.Max(40,bodyRect.Width-sidePad*2),Math.Max(20,bodyRect.Bottom-contentTop-subBottom-footH));

    foreach(var it in items)it.Bounds=Rectangle.Empty;
    var vis=filteredIndices();
    if(vis.Count==0){
     maxScroll=0;scrollY=0;
     string emptyMsg=string.IsNullOrWhiteSpace(Zone.FolderPath)
      ?Ui.Text("未绑定目录，请右键胶囊或进入设置绑定本地文件夹","No folder bound. Choose a folder in Settings.")
      :!Directory.Exists(Zone.FolderPath)
       ?Ui.Text("绑定的文件夹不存在或已被移动：\n","Bound folder missing:\n")+Zone.FolderPath
       :(!string.IsNullOrEmpty(searchFilter)?Ui.Text("无匹配文件","No matching items"):Ui.Text("文件夹为空，拖入桌面文件即可快速收纳","Empty folder — drop files here to archive"));
     using(var ef=Ui.CreateFont("Microsoft YaHei UI",12f*scale,FontStyle.Regular,GraphicsUnit.Pixel))
     using(var eb=new SolidBrush(Color.FromArgb(190,Zone.TextR,Zone.TextG,Zone.TextB)))
     using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
      g.DrawString(emptyMsg,ef,eb,contentRect,sf);
     return;
    }

    var clipState=g.Save();
    g.SetClip(contentRect);

    if(isGrid){
     int sx, sy;
     ResolveDesktopGridPitch(out sx,out sy);
     int cols=Math.Max(1,(int)Math.Floor((contentRect.Width+sx*0.28)/(double)sx));
     int cellW=(cols*sx<=contentRect.Width+6)?Math.Max(S(64),contentRect.Width/cols):Math.Max(S(64),sx);
     int cellH=Math.Max(S(78),sy);

     var zPx=Zone.Pixels(Display);
     var origBodyScreen=new Rectangle(Display.Bounds.X+zPx.X,Display.Bounds.Y+zPx.Y,zPx.Width,zPx.Height);
     var viewOrigin=GetDesktopViewOrigin();
     var anchors=new Point[vis.Count];
     var hasAnchors=new bool[vis.Count];
     bool useSpatial=string.IsNullOrEmpty(searchFilter);
     if(useSpatial){
      for(int k=0;k<vis.Count;k++){
       var it=items[vis[k]];
       if(it.HasDesktopPos){
        anchors[k]=new Point(viewOrigin.X+it.OrigDesktopX,viewOrigin.Y+it.OrigDesktopY);
        hasAnchors[k]=true;
       }
      }
     }
     var slots=ComputeSpatialCells(anchors,hasAnchors,origBodyScreen,0,cols,sx,sy);
     int maxRow=0;
     for(int k=0;k<vis.Count;k++){
      items[vis[k]].LayoutCol=slots[k].X;
      items[vis[k]].LayoutRow=slots[k].Y;
      if(slots[k].Y>maxRow)maxRow=slots[k].Y;
     }
     int iconS=Math.Min(cellW-S(8),S(48));
     int lastRowVisualH=S(4)+iconS+S(38);
     int totalH=vis.Count==0?0:(maxRow*cellH+Math.Min(cellH,lastRowVisualH));
     maxScroll=Math.Max(0,totalH-contentRect.Height);
     if(maxScroll>0){
      int innerW=Math.Max(S(64),contentRect.Width-S(10));
      cellW=Math.Max(S(64),innerW/cols);
      iconS=Math.Min(cellW-S(8),S(48));
     }
     scrollY=Math.Max(0,Math.Min(maxScroll,scrollY));

     string icoFont=(App!=null&&App.Metrics!=null&&!string.IsNullOrWhiteSpace(App.Metrics.FontName))?App.Metrics.FontName:"Microsoft YaHei UI";
     float icoFontPx=(App!=null&&App.Metrics!=null&&App.Metrics.IconFontPixels>8)?App.Metrics.IconFontPixels:(12f*scale);

     for(int k=0;k<vis.Count;k++){
      int idx=vis[k];
      int col=slots[k].X, row=slots[k].Y;
      int cx=contentRect.X+col*cellW;
      int cy=contentRect.Y+row*cellH-scrollY;
      var cell=new Rectangle(cx,cy,cellW,cellH);
      int hitH=Math.Min(cell.Height-S(2),S(6)+iconS+S(38));
      items[idx].Bounds=new Rectangle(cell.X+S(2),cell.Y,Math.Max(20,cell.Width-S(4)),hitH);
      if(cell.Bottom<contentRect.Top||cell.Top>contentRect.Bottom)continue;

      if(idx==hoverIndex||idx==selectedIndex){
       var hl=new Rectangle(cell.X+S(5),cell.Y+S(1),Math.Max(20,cell.Width-S(10)),Math.Max(iconS+S(24),hitH-S(2)));
       using(var hp=Overlay.Rounded(hl,S(8)))
       using(var hb=new SolidBrush(Color.FromArgb(idx==selectedIndex?64:38,255,255,255)))
        g.FillPath(hb,hp);
      }
      var icoR=new Rectangle(cell.X+(cell.Width-iconS)/2,cell.Y+S(4),iconS,iconS);
      if(items[idx].IconBmp!=null)g.DrawImage(items[idx].IconBmp,icoR);
      else DrawFolderGlyph(g,icoR,Color.FromArgb(210,255,255,255));

      var lblR=new Rectangle(cell.X+S(2),icoR.Bottom+S(4),cell.Width-S(4),Math.Max(S(24),cellH-iconS-S(10)));
      using(var lf=Ui.CreateFont(icoFont,icoFontPx,FontStyle.Regular,GraphicsUnit.Pixel))
      using(var lb=new SolidBrush(Color.FromArgb(245,Zone.TextR,Zone.TextG,Zone.TextB)))
      using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Near,Trimming=StringTrimming.EllipsisCharacter}){
       if(Zone.TitleShadow){
        using(var sb=new SolidBrush(Color.FromArgb(185,0,0,0))){var sr=lblR;sr.Offset(0,1);g.DrawString(items[idx].Info.DisplayName,lf,sb,sr,sf);}
       }
       g.DrawString(items[idx].Info.DisplayName,lf,lb,lblR,sf);
      }
     }
     if(maxScroll>0)DrawScrollbar(g,totalH);
   }else{
    int rowH=S(32), icoS=S(20), railW=S(8);
    int innerW=Math.Max(S(120),contentRect.Width-railW);
    int totalH=vis.Count*rowH;
    maxScroll=Math.Max(0,totalH-contentRect.Height);
    scrollY=Math.Max(0,Math.Min(maxScroll,scrollY));
    for(int k=0;k<vis.Count;k++){
     int idx=vis[k];
     var rr=new Rectangle(contentRect.X,contentRect.Y+k*rowH-scrollY,innerW,rowH);
     items[idx].Bounds=rr;
     if(rr.Bottom<contentRect.Top||rr.Top>contentRect.Bottom)continue;
     if(idx==hoverIndex||idx==selectedIndex){
      using(var hp=Overlay.Rounded(Rectangle.Inflate(rr,-S(2),-S(1)),S(7)))
      using(var hb=new SolidBrush(Color.FromArgb(idx==selectedIndex?88:52,255,255,255)))
       g.FillPath(hb,hp);
     }
     var icoR=new Rectangle(rr.X+S(8),rr.Y+(rowH-icoS)/2,icoS,icoS);
     if(items[idx].IconBmp!=null)g.DrawImage(items[idx].IconBmp,icoR);
     else DrawFolderGlyph(g,icoR,Color.FromArgb(210,255,255,255));
     var lblR=new Rectangle(icoR.Right+S(8),rr.Y,Math.Max(20,rr.Right-icoR.Right-S(12)),rowH);
     using(var lf=Ui.CreateFont("Microsoft YaHei UI",12f*scale,FontStyle.Regular,GraphicsUnit.Pixel))
     using(var lb=new SolidBrush(Color.FromArgb(240,Zone.TextR,Zone.TextG,Zone.TextB)))
     using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
      g.DrawString(items[idx].Info.DisplayName,lf,lb,lblR,sf);
    }
    if(maxScroll>0)DrawScrollbar(g,totalH);
   }
   g.Restore(clipState);

   if(truncatedItems){
    using(var ff=Ui.CreateFont("Microsoft YaHei UI",10.5f*scale,FontStyle.Regular,GraphicsUnit.Pixel))
    using(var fb=new SolidBrush(Color.FromArgb(200,Zone.TextR,Zone.TextG,Zone.TextB)))
    using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     g.DrawString(Ui.Text("已显示前 300 项 · 点击在资源管理器中查看全部","Showing first 300 items · Click to open Explorer"),ff,fb,footerRect,sf);
   }
  }

  void DrawScrollbar(Graphics g,int totalContentH){
   int cornerInset=Math.Max(S(10),(int)Math.Ceiling(Zone.Radius*scale*0.55f));
   int trackTop=contentRect.Top+S(4);
   int trackBottom=Math.Max(trackTop+S(24),contentRect.Bottom-cornerInset);
   float trackH=Math.Max(20f,trackBottom-trackTop);
   float thumbH=Math.Max(S(24),trackH*(contentRect.Height/(float)Math.Max(1,totalContentH)));
   thumbH=Math.Min(trackH,thumbH);
   float travel=Math.Max(0f,trackH-thumbH);
   float top=trackTop+travel*(scrollY/(float)Math.Max(1,maxScroll));
   var tr=new RectangleF(contentRect.Right-S(8),top,S(4),thumbH);
   using(var p=Overlay.Rounded(Rectangle.Round(tr),2f*scale))
   using(var b=new SolidBrush(Color.FromArgb(120,255,255,255)))
    g.FillPath(b,p);
  }

  void DrawHeaderToolPill(Graphics g,Rectangle r,string glyph,bool hover,bool active){
   if(hover||active){
    using(var p=Overlay.Rounded(r,r.Height/2f))
    using(var b=new SolidBrush(Color.FromArgb(active?155:80,active?47:255,active?111:255,active?237:255)))
     g.FillPath(b,p);
   }
   if(glyph=="COLLAPSE"){
    float cx=r.X+r.Width*0.5f, cy=r.Y+r.Height*0.5f;
    float w=r.Width*0.24f, h=r.Height*0.14f;
    using(var pen=new Pen(Color.FromArgb(235,Zone.TextR,Zone.TextG,Zone.TextB),Math.Max(1.4f,1.6f*scale))){
     pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
     g.DrawLines(pen,new[]{new PointF(cx-w,cy+h),new PointF(cx,cy-h),new PointF(cx+w,cy+h)});
    }
    return;
   }
   using(var f=Ui.CreateFont("Segoe UI Emoji",12f*scale,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var b=new SolidBrush(Color.FromArgb(235,Zone.TextR,Zone.TextG,Zone.TextB)))
   using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
    g.DrawString(glyph,f,b,r,sf);
  }

  static void DrawFolderGlyph(Graphics g,Rectangle r,Color col){
   float w=r.Width, h=r.Height;
   var tab=new RectangleF(r.X+w*0.08f,r.Y+h*0.16f,w*0.40f,h*0.24f);
   var body=new RectangleF(r.X+w*0.08f,r.Y+h*0.26f,w*0.84f,h*0.58f);
   using(var tp=IosTheme.RoundedRect(tab,w*0.10f))
   using(var bp=IosTheme.RoundedRect(body,w*0.14f))
   using(var b1=new SolidBrush(Color.FromArgb(215,col)))
   using(var b2=new SolidBrush(col)){
    g.FillPath(b1,tp);
    g.FillPath(b2,bp);
   }
  }

  void ToggleSearch(bool on,bool renderNow=true){
   searchActive=on;
   if(!on){searchBox.Visible=false;searchBox.Text="";searchFilter="";}
   else{searchBox.Visible=true;searchBox.Focus();}
   if(renderNow)RenderSurface();
  }

  void OpenItemAt(int idx){
   if(idx<0||idx>=items.Count)return;
   string err;
   if(!DesktopShellCatalog.OpenItem(items[idx].Info,out err)){
    MessageBox.Show(Ui.Text("无法打开项目：\n","Could not open item:\n")+err,Ui.Text("桌面分区","DesktopZones"));
    return;
   }
   if(Zone.AutoCollapse&&!PinnedOpen&&!Zone.Collapsed)Collapse();
  }

  protected override void OnMouseEnter(EventArgs e){
   base.OnMouseEnter(e);
   hoverCollapseTimer.Stop();
   if(Zone.Collapsed&&ExpandTriggers.Normalize(Zone.ExpandTrigger)==ExpandTriggers.Hover){
    hoverExpandTimer.Stop();
    hoverExpandTimer.Start();
   }
  }

  protected override void OnMouseLeave(EventArgs e){
   base.OnMouseLeave(e);
   hoverExpandTimer.Stop();
   hoverIndex=-1;
   headerBtnCollapseHover=headerBtnSearchHover=headerBtnFolderHover=headerBtnPinHover=false;
   if(!Zone.Collapsed&&!PinnedOpen&&!searchActive&&ExpandTriggers.Normalize(Zone.ExpandTrigger)==ExpandTriggers.Hover){
    hoverCollapseTimer.Stop();
    hoverCollapseTimer.Start();
   }
   if(!animTimer.Enabled)RenderSurface();
  }

  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   movedDuringMouse=false;
   if(e.Button==MouseButtons.Right){
    int hi=HitItemIndex(e.Location);
    if(!Zone.Collapsed&&hi>=0)ShowItemContextMenu(hi,e.Location);
    else ShowCapsuleContextMenu(e.Location);
    return;
   }
   if(e.Button!=MouseButtons.Left)return;
   pressedCollapsed=Zone.Collapsed;
   dragMouseStart=Control.MousePosition;
   dragWindowStart=Location;

   if(Zone.Collapsed){
    if(!Zone.Locked&&!Zone.CapsuleLocked){isDraggingWindow=true;Capture=true;}
    return;
   }

   if(hdrCollapseRect.Contains(e.Location)||hdrSearchRect.Contains(e.Location)||hdrFolderRect.Contains(e.Location)||hdrPinRect.Contains(e.Location)){
    return;
   }
   if(hdrBarRect.Contains(e.Location)&&!Zone.Locked){
    isDraggingWindow=true;Capture=true;return;
   }
   if(truncatedItems&&footerRect.Contains(e.Location)){
    OpenBoundFolderInExplorer();return;
   }
   int itemHit=HitItemIndex(e.Location);
   if(itemHit>=0){
    selectedIndex=itemHit;
    dragItemIndex=itemHit;
    dragItemStartRect=new Rectangle(e.X-S(6),e.Y-S(6),S(12),S(12));
    RenderSurface();
   }else{
    selectedIndex=-1;RenderSurface();
   }
  }

  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(isDraggingWindow){
    var cur=Control.MousePosition;
    int dx=cur.X-dragMouseStart.X, dy=cur.Y-dragMouseStart.Y;
    if(Math.Abs(dx)>=4||Math.Abs(dy)>=4)movedDuringMouse=true;
    if(movedDuringMouse){
     var work=Display.WorkingArea;
     int cw=Zone.Collapsed?collapsedBounds.Width:expandedBounds.Width;
     int ch=Zone.Collapsed?collapsedBounds.Height:expandedBounds.Height;
     int nx=Math.Max(work.Left,Math.Min(work.Right-cw,dragWindowStart.X+dx));
     int ny=Math.Max(work.Top,Math.Min(work.Bottom-ch,dragWindowStart.Y+dy));
     if(Zone.Collapsed&&Zone.CapsuleSnap){
      var snapped=SnapCapsuleOrigin(new Point(nx,ny),new Size(cw,ch),Display,Zone,App!=null&&App.Layout!=null?App.Layout.Zones:null,App!=null?App.Metrics:null,inferredStepX,inferredStepY,scale);
      nx=snapped.X;ny=snapped.Y;
     }
     Location=new Point(nx,ny);
     var movedRect=new Rectangle(nx,ny,cw,ch);
     if(Zone.Collapsed){
      collapsedBounds=movedRect;
      Zone.SetCapsuleFromPixels(collapsedBounds.Location,Display);
     }else{
      expandedBounds=movedRect;
      if(Zone.ExpandFollowsCapsule){
       Zone.SetCapsuleFromPixels(expandedBounds.Location,Display);
      }else{
       int bodyOffY;
       ComputeOriginalZoneFrame(Display,Zone,scale,out bodyOffY);
       var zPx=Zone.Pixels(Display);
       Zone.FromPixels(new Rectangle(expandedBounds.X-Display.Bounds.X,expandedBounds.Y-Display.Bounds.Y+bodyOffY,zPx.Width,zPx.Height),Display);
      }
     }
    }
    return;
   }

   if(!Zone.Collapsed&&dragItemIndex>=0&&(e.Button&MouseButtons.Left)==MouseButtons.Left){
    if(!dragItemStartRect.Contains(e.Location)){
     int idx=dragItemIndex;
     dragItemIndex=-1;
     string p=items[idx].Info.FilePath;
     if(!string.IsNullOrWhiteSpace(p)&&(File.Exists(p)||Directory.Exists(p))){
      var data=new DataObject(DataFormats.FileDrop,new[]{p});
      DoDragDrop(data,DragDropEffects.Copy|DragDropEffects.Move);
     }
     return;
    }
   }

   if(!Zone.Collapsed){
    bool cH=hdrCollapseRect.Contains(e.Location);
    bool sH=hdrSearchRect.Contains(e.Location);
    bool fH=hdrFolderRect.Contains(e.Location);
    bool pH=hdrPinRect.Contains(e.Location);
    int nextHover=HitItemIndex(e.Location);
    if(nextHover!=hoverIndex||cH!=headerBtnCollapseHover||sH!=headerBtnSearchHover||fH!=headerBtnFolderHover||pH!=headerBtnPinHover){
     hoverIndex=nextHover;
     headerBtnCollapseHover=cH;headerBtnSearchHover=sH;headerBtnFolderHover=fH;headerBtnPinHover=pH;
     RenderSurface();
    }
   }
  }

  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);
   dragItemIndex=-1;
   bool wasDrag=movedDuringMouse;
   if(isDraggingWindow){
    isDraggingWindow=false;Capture=false;
    if(wasDrag){
     App.PushUndo();
     RecalculateBounds();
     App.Save();
     RenderSurface();
     if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();
     return;
    }
   }
   if(e.Button!=MouseButtons.Left||wasDrag)return;

   // WinForms dispatches MouseDoubleClick before the final MouseUp.
   // Opening an item or double-clicking the header may already have collapsed
   // the drawer. Do not apply that same release to the new surface.
   if(pressedCollapsed!=Zone.Collapsed)return;
   if(Zone.Collapsed){
    Expand();
    return;
   }
   if(hdrCollapseRect.Contains(e.Location)){Collapse();return;}
   if(hdrSearchRect.Contains(e.Location)){ToggleSearch(!searchActive);return;}
   if(hdrFolderRect.Contains(e.Location)){OpenBoundFolderInExplorer();return;}
   if(hdrPinRect.Contains(e.Location)){
    PinnedOpen=!PinnedOpen;
    App.NotifyCapsuleStateChanged(Zone);
    RenderSurface();
    return;
   }
  }

  protected override void OnMouseDoubleClick(MouseEventArgs e){
   base.OnMouseDoubleClick(e);
   if(e.Button!=MouseButtons.Left||Zone.Collapsed)return;
   int idx=HitItemIndex(e.Location);
   if(idx>=0)OpenItemAt(idx);
   else if(hdrBarRect.Contains(e.Location)&&!hdrCollapseRect.Contains(e.Location)&&!hdrPinRect.Contains(e.Location)&&!hdrSearchRect.Contains(e.Location)&&!hdrFolderRect.Contains(e.Location))Collapse();
  }

  protected override void OnMouseWheel(MouseEventArgs e){
   base.OnMouseWheel(e);
   if(Zone.Collapsed||maxScroll<=0)return;
   scrollY=Math.Max(0,Math.Min(maxScroll,scrollY-(e.Delta>0?S(48):-S(48))));
   RenderSurface();
  }

  protected override void OnDragEnter(DragEventArgs e){
   base.OnDragEnter(e);
   if(e.Data!=null&&e.Data.GetDataPresent(DataFormats.FileDrop)){
    e.Effect=DropEffect(e);
    dropHighlight=true;
    RenderSurface();
    if(Zone.Collapsed){dragHoverExpandTimer.Stop();dragHoverExpandTimer.Start();}
   }
  }

  protected override void OnDragOver(DragEventArgs e){
   base.OnDragOver(e);
   if(e.Data!=null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DropEffect(e);
  }

  static DragDropEffects DropEffect(DragEventArgs e){
   var preferred=(e.KeyState&8)!=0?DragDropEffects.Copy:DragDropEffects.Move;
   return (e.AllowedEffect&preferred)!=0?preferred:DragDropEffects.None;
  }

  protected override void OnDragLeave(EventArgs e){
   base.OnDragLeave(e);
   dragHoverExpandTimer.Stop();
   if(dropHighlight){dropHighlight=false;RenderSurface();}
  }

  protected override void OnDragDrop(DragEventArgs e){
   base.OnDragDrop(e);
   dragHoverExpandTimer.Stop();
   dropHighlight=false;
   if(e.Data==null||!e.Data.GetDataPresent(DataFormats.FileDrop)){RenderSurface();return;}
   var files=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(files==null||files.Length==0){RenderSurface();return;}
   string reason;
   if(!DesktopShellCatalog.IsSafePortalFolder(Zone.FolderPath,out reason)){RenderSurface();return;}
   try{
    var effect=DropEffect(e);
    if(effect==DragDropEffects.None){RenderSurface();return;}
    string error;
    int transferred=TransferFiles(files,effect==DragDropEffects.Copy,out error);
    itemsDirty=true;
    ReloadFolderItems();
    if(error!=null)MessageBox.Show(this,Ui.Format("已处理 {0} 项。\n{1}","Transferred {0} item(s).\n{1}",transferred,error),Ui.Text("桌面分区","DesktopZones"));
   }catch(Exception ex){
    MessageBox.Show(Ui.Text("放入文件夹失败：\n","Could not transfer file(s):\n")+ex.Message,Ui.Text("桌面分区","DesktopZones"));
   }
  }

  internal int TransferFiles(IEnumerable<string> files,bool copy,out string error){
   if(!ArchiveSafety.AllowDestination(Zone.FolderPath,out error))return 0;
   string destination=Path.GetFullPath(Zone.FolderPath).TrimEnd('\\');
   var sources=files.Where(p=>!string.IsNullOrWhiteSpace(p)).Select(Path.GetFullPath)
    .Where(p=>!string.Equals(Path.GetDirectoryName(p),destination,StringComparison.OrdinalIgnoreCase))
    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(!copy){
    int skipped;
    var records=sources.Select(p=>new ShellItemInfo{FilePath=p,DisplayName=Path.GetFileName(p),CanMoveToPortal=true,SkipDesktopPosition=true});
    return App.Ledger.ArchiveItemsIntoFolder(Zone,records,destination,Handle,out skipped,out error);
   }
   var reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var pairs=sources.Select(p=>new DesktopShellCatalog.ShellMovePair{
    SourcePath=p,DestPath=IconLedgerStore.ResolveUniqueTargetPath(destination,Path.GetFileName(p),reserved),Copy=true
   }).ToList();
   return DesktopShellCatalog.MoveItemsWithShellFallback(pairs,Handle,out error);
  }

  int HitItemIndex(Point pt){
   if(!contentRect.Contains(pt))return -1;
   for(int i=0;i<items.Count;i++){
    if(!items[i].Bounds.IsEmpty&&items[i].Bounds.Contains(pt))return i;
   }
   return -1;
  }

  void OpenBoundFolderInExplorer(){
   string reason;
   if(DesktopShellCatalog.IsSafePortalFolder(Zone.FolderPath,out reason)&&Directory.Exists(Zone.FolderPath)){
    try{Process.Start(new ProcessStartInfo(Zone.FolderPath){UseShellExecute=true});}catch{}
   }
  }

  void ShowCapsuleContextMenu(Point loc){
   var menu=new ContextMenuStrip();
   menu.Items.Add(Zone.Collapsed?Ui.Text("展开此分区","Expand Zone"):Ui.Text("收起为小图标 / 胶囊","Collapse Zone"),null,delegate{
    if(Zone.Collapsed)Expand();else Collapse();
   });
   if(!Zone.Collapsed){
    var pinItem=new ToolStripMenuItem(Ui.Text("固定展开（不自动收起）","Pin Open")){Checked=PinnedOpen};
    pinItem.Click+=delegate{PinnedOpen=!PinnedOpen;App.NotifyCapsuleStateChanged(Zone);RenderSurface();};
    menu.Items.Add(pinItem);
   }
   menu.Items.Add(Ui.Text("在资源管理器中打开目录","Open Folder in Explorer"),null,delegate{OpenBoundFolderInExplorer();});
   var styleMenu=new ToolStripMenuItem(Ui.Text("收起形态","Collapsed Style"));
   var pillItem=new ToolStripMenuItem(Ui.Text("标题胶囊条 (38px)","Title Pill (38px)")){Checked=CapsuleStyles.Normalize(Zone.CapsuleStyle)==CapsuleStyles.Pill};
   pillItem.Click+=delegate{App.PushUndo();Zone.CapsuleStyle=CapsuleStyles.Pill;App.Save();SyncFromZone();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   var iconItem=new ToolStripMenuItem(Ui.Text("方形玻璃小图标 (56px)","Square Icon (56px)")){Checked=CapsuleStyles.Normalize(Zone.CapsuleStyle)==CapsuleStyles.Icon};
   iconItem.Click+=delegate{App.PushUndo();Zone.CapsuleStyle=CapsuleStyles.Icon;App.Save();SyncFromZone();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   styleMenu.DropDownItems.AddRange(new ToolStripItem[]{pillItem,iconItem});
   menu.Items.Add(styleMenu);

   var iconMenu=new ToolStripMenuItem(Ui.Text("胶囊图标","Capsule Icon"));
   var showIconItem=new ToolStripMenuItem(Ui.Text("显示图标","Show Icon")){Checked=Zone.ShowCapsuleIcon};
   showIconItem.Click+=delegate{App.PushUndo();Zone.ShowCapsuleIcon=!Zone.ShowCapsuleIcon;App.Save();SyncFromZone();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   iconMenu.DropDownItems.Add(showIconItem);
   iconMenu.DropDownItems.Add(new ToolStripSeparator());
   foreach(var def in CapsuleIcons.All){
    string key=def.Key;
    var icItem=new ToolStripMenuItem(Ui.Text(def.ZhName,def.EnName)){Checked=Zone.ShowCapsuleIcon&&CapsuleIcons.Normalize(Zone.CapsuleIcon)==key};
    icItem.Click+=delegate{App.PushUndo();Zone.ShowCapsuleIcon=true;Zone.CapsuleIcon=key;App.Save();SyncFromZone();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
    iconMenu.DropDownItems.Add(icItem);
   }
   menu.Items.Add(iconMenu);

   var followMenu=new ToolStripMenuItem(Ui.Text("展开位置","Expanded Position"));
   var fixedPosItem=new ToolStripMenuItem(Ui.Text("固定于原分区位置","Keep Original Zone Position")){Checked=!Zone.ExpandFollowsCapsule};
   fixedPosItem.Click+=delegate{App.PushUndo();Zone.ExpandFollowsCapsule=false;App.Save();SyncFromZone();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   var followPosItem=new ToolStripMenuItem(Ui.Text("追随胶囊当前位置","Follow Capsule Position")){Checked=Zone.ExpandFollowsCapsule};
   followPosItem.Click+=delegate{App.PushUndo();Zone.ExpandFollowsCapsule=true;App.Save();SyncFromZone();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   followMenu.DropDownItems.AddRange(new ToolStripItem[]{fixedPosItem,followPosItem});
   menu.Items.Add(followMenu);

   var viewMenu=new ToolStripMenuItem(Ui.Text("内部视图","Content View"));
   var gridItem=new ToolStripMenuItem(Ui.Text("图标网格","Grid")){Checked=ContentViews.Normalize(Zone.ContentView)==ContentViews.Grid};
   gridItem.Click+=delegate{Zone.ContentView=ContentViews.Grid;App.Save();itemsDirty=true;ReloadFolderItems();};
   var listItem=new ToolStripMenuItem(Ui.Text("紧凑列表","List")){Checked=ContentViews.Normalize(Zone.ContentView)==ContentViews.List};
   listItem.Click+=delegate{Zone.ContentView=ContentViews.List;App.Save();itemsDirty=true;ReloadFolderItems();};
   viewMenu.DropDownItems.AddRange(new ToolStripItem[]{gridItem,listItem});
   menu.Items.Add(viewMenu);

   var lockItem=new ToolStripMenuItem(Ui.Text("固定胶囊位置","Pin Capsule Position")){Checked=Zone.CapsuleLocked};
   lockItem.Click+=delegate{App.PushUndo();Zone.CapsuleLocked=!Zone.CapsuleLocked;App.Save();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   menu.Items.Add(lockItem);

   var snapItem=new ToolStripMenuItem(Ui.Text("拖动时对齐吸附","Snap Capsule on Drag")){Checked=Zone.CapsuleSnap};
   snapItem.Click+=delegate{App.PushUndo();Zone.CapsuleSnap=!Zone.CapsuleSnap;App.Save();if(App.Editor!=null&&!App.Editor.IsDisposed)App.Editor.RefreshAll();};
   menu.Items.Add(snapItem);

   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add(Ui.Text("转为常规桌面背景框","Convert to Background Frame"),null,delegate{
    App.RestorePortalToFrameInteractive(Zone,this);
   });
   menu.Items.Add(Ui.Text("打开设置","Open Settings"),null,delegate{App.SelectSingle(Zone);App.OpenEditor();});
   menu.Closed+=delegate{BeginInvoke((Action)delegate{menu.Dispose();});};
   menu.Show(this,loc);
  }

  void ShowItemContextMenu(int idx,Point loc){
   if(idx<0||idx>=items.Count)return;
   var entry=items[idx];
   var menu=new ContextMenuStrip();
   menu.Items.Add(Ui.Text("打开","Open"),null,delegate{OpenItemAt(idx);});
   string path=entry.Info.FilePath;
   if(!string.IsNullOrWhiteSpace(path)){
    string ext=Path.GetExtension(path).ToLowerInvariant();
    if(ext==".exe"||ext==".lnk"||ext==".bat"||ext==".cmd"){
     menu.Items.Add(Ui.Text("以管理员身份运行","Run as Administrator"),null,delegate{
      try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true,Verb="runas"});}catch{}
     });
    }
    menu.Items.Add(Ui.Text("打开所在文件夹位置","Reveal in Explorer"),null,delegate{
     try{Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+path+"\""){UseShellExecute=true});}catch{}
    });
    menu.Items.Add(Ui.Text("复制完整路径","Copy Path"),null,delegate{
     try{Clipboard.SetText(path);}catch{}
    });
    menu.Items.Add(new ToolStripSeparator());
    bool tracked=App.Ledger.Read().Entries.Any(e=>e!=null&&e.WasMoved&&e.ZoneId==Zone.Id&&
     string.Equals(e.CurrentPath,path,StringComparison.OrdinalIgnoreCase));
    menu.Items.Add(tracked?Ui.Text("移回原始目录","Return to Original Folder"):Ui.Text("移动到原生桌面","Move to Desktop"),null,delegate{
     try{
      string error;
      if(tracked)App.RestorePortalFiles(Zone,Handle,out error,path);
      else{
       string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
       var pair=new DesktopShellCatalog.ShellMovePair{SourcePath=path,DestPath=IconLedgerStore.ResolveUniqueTargetPath(desk,Path.GetFileName(path))};
       bool monitoring=App.Inbox!=null&&App.Inbox.Running;
       if(monitoring)App.Inbox.Stop();
       try{DesktopShellCatalog.MoveItemsWithShellFallback(new[]{pair},Handle,out error);}
       finally{if(monitoring)App.Inbox.Start();}
      }
      if(error!=null)throw new IOException(error);
      itemsDirty=true;
      ReloadFolderItems();
     }catch(Exception ex){
      MessageBox.Show(Ui.Text("移动失败：\n","Move failed:\n")+ex.Message,Ui.Text("桌面分区","DesktopZones"));
     }
    });
   }
   menu.Closed+=delegate{BeginInvoke((Action)delegate{menu.Dispose();});};
   menu.Show(this,loc);
  }

  void DrawImageWithOpacityF(Graphics g,Bitmap src,RectangleF destRect,RectangleF srcRect,float opacity){
   if(src==null||opacity<=0.01f||destRect.Width<=0.5f||destRect.Height<=0.5f||srcRect.Width<=0.5f||srcRect.Height<=0.5f)return;
   if(opacity>=0.995f){
    g.DrawImage(src,destRect,srcRect,GraphicsUnit.Pixel);
    return;
   }
   using(var ia=new ImageAttributes()){
    ia.SetColorMatrix(new ColorMatrix{Matrix33=opacity},ColorMatrixFlag.Default,ColorAdjustType.Bitmap);
    var destPts=new[]{
     new PointF(destRect.Left,destRect.Top),
     new PointF(destRect.Right,destRect.Top),
     new PointF(destRect.Left,destRect.Bottom)
    };
    g.DrawImage(src,destPts,srcRect,GraphicsUnit.Pixel,ia);
   }
  }

  void DrawAndPushTransitionFrame(double rawT,double shapeEase,Rectangle curRect,float curRad){
   if(IsDisposed||!IsHandleCreated)return;
   int curW=Math.Max(1,curRect.Width), curH=Math.Max(1,curRect.Height);
   float rad=Math.Max(1f,Math.Min(curRad,Math.Min(curW,curH)/2f));

   // Compute normalized progress toward Expanded (0 = fully collapsed, 1 = fully expanded)
   double expandT=animExpanding?rawT:(1.0-rawT);
   double expandShape=animExpanding?shapeEase:(1.0-shapeEase);

   float cFgAlpha=animExpanding
    ?(1f-(float)Smoothstep(expandT/0.36))
    :(float)Smoothstep((rawT-0.54)/0.42);
   float eFgAlpha=animExpanding
    ?(float)Smoothstep((expandT-0.18)/0.70)
    :(1f-(float)Smoothstep(rawT/0.40));
   float fgZoom=0.88f+0.12f*(float)expandShape;

   dibSurface.RenderAndPush(Handle,curRect,delegate(Graphics g,Rectangle r){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
    g.PixelOffsetMode=PixelOffsetMode.Half;
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

    using(var clipPath=Overlay.Rounded(r,rad)){
     g.SetClip(clipPath);

     // Single clean glass background (eliminates secondary stretched pill arc inside the expanding card)
     if(animExpandedBgSnap!=null){
      if(curW<=animExpandedBgSnap.Width&&curH<=animExpandedBgSnap.Height){
       int maxSrcX=Math.Max(0,animExpandedBgSnap.Width-curW);
       int maxSrcY=Math.Max(0,animExpandedBgSnap.Height-curH);
       int srcX=Math.Max(0,Math.Min(maxSrcX,curRect.X-expandedBounds.X));
       int srcY=Math.Max(0,Math.Min(maxSrcY,curRect.Y-expandedBounds.Y));
       g.DrawImage(animExpandedBgSnap,new RectangleF(0,0,curW,curH),new RectangleF(srcX,srcY,curW,curH),GraphicsUnit.Pixel);
      }else{
       g.DrawImage(animExpandedBgSnap,r,new RectangleF(0,0,animExpandedBgSnap.Width,animExpandedBgSnap.Height),GraphicsUnit.Pixel);
      }
     }else if(animCollapsedBgSnap!=null){
      g.DrawImage(animCollapsedBgSnap,r,new RectangleF(0,0,animCollapsedBgSnap.Width,animCollapsedBgSnap.Height),GraphicsUnit.Pixel);
     }

     if(cFgAlpha>0.01f&&animCollapsedFgSnap!=null){
      int cw=animCollapsedFgSnap.Width, ch=animCollapsedFgSnap.Height;
      float normX=Clamp01((collapsedBounds.X-expandedBounds.X)/(float)Math.Max(1,expandedBounds.Width-cw));
      float normY=Clamp01((collapsedBounds.Y-expandedBounds.Y)/(float)Math.Max(1,expandedBounds.Height-ch));
      float pillX=Math.Max(0f,Math.Min(Math.Max(0f,curW-cw),(curW-cw)*normX));
      float pillY=Math.Max(0f,Math.Min(Math.Max(0f,curH-ch),(curH-ch)*normY));
      DrawImageWithOpacityF(g,animCollapsedFgSnap,new RectangleF(pillX,pillY,cw,ch),new RectangleF(0,0,cw,ch),cFgAlpha);
     }

     if(eFgAlpha>0.01f&&animExpandedFgSnap!=null){
      float ew=animExpandedFgSnap.Width, eh=animExpandedFgSnap.Height;
      float destW=ew*fgZoom, destH=eh*fgZoom;
      float destX=(curW-destW)*0.5f;
      float destY=0f;
      DrawImageWithOpacityF(g,animExpandedFgSnap,new RectangleF(destX,destY,destW,destH),new RectangleF(0,0,ew,eh),eFgAlpha);
     }

     // Continuous Shared Hero Title: interpolates smoothly in position, size, and alpha matching exact zone alignment
     float cWorldX=collapsedBounds.X+heroCollapsedLocalRect.X;
     float cWorldY=collapsedBounds.Y+heroCollapsedLocalRect.Y;
     float eWorldX=expandedBounds.X+heroExpandedLocalRect.X;
     float eWorldY=expandedBounds.Y+heroExpandedLocalRect.Y;
     float hx=cWorldX+(float)((eWorldX-cWorldX)*expandShape)-curRect.X;
     float hy=cWorldY+(float)((eWorldY-cWorldY)*expandShape)-curRect.Y;
     float hw=heroCollapsedLocalRect.Width+(float)((heroExpandedLocalRect.Width-heroCollapsedLocalRect.Width)*expandShape);
     float hh=heroCollapsedLocalRect.Height+(float)((heroExpandedLocalRect.Height-heroCollapsedLocalRect.Height)*expandShape);
     float hPx=heroCollapsedPx+(float)((heroExpandedPx-heroCollapsedPx)*expandShape);
     int hAlpha=Math.Max(0,Math.Min(255,(int)Math.Round(heroCollapsedAlpha+(heroExpandedAlpha-heroCollapsedAlpha)*expandShape)));
     FontStyle fStyle=Zone.TitleBold?FontStyle.Bold:FontStyle.Regular;

     if(hAlpha>2){
      var hRect=new RectangleF(hx,hy,Math.Max(20f,hw),Math.Max(14f,hh));
      using(var hf=Ui.CreateFont(Zone.TitleFont,hPx,fStyle,GraphicsUnit.Pixel))
      using(var hb=new SolidBrush(Color.FromArgb(hAlpha,Zone.TextR,Zone.TextG,Zone.TextB)))
      using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
       if(Zone.TitleShadow){
        int shA=Math.Max(0,Math.Min(255,(int)Math.Round(125*(hAlpha/255.0))));
        using(var sb=new SolidBrush(Color.FromArgb(shA,16,22,34))){
         var sr=hRect;sr.Offset(0,1);
         g.DrawString(Zone.Name,hf,sb,sr,sf);
        }
       }
       g.DrawString(Zone.Name,hf,hb,hRect,sf);
      }
     }

     g.ResetClip();
    }

    if(Zone.BorderWidth>0&&Zone.BorderAlpha>0){
     float bw=Math.Max(1f,Zone.BorderWidth*scale);
     float pad=bw*0.5f+0.25f;
     var rimRect=new RectangleF(pad,pad,Math.Max(2f,curW-pad*2f),Math.Max(2f,curH-pad*2f));
     using(var rp=RoundedF(rimRect,Math.Max(1f,rad-pad)))
     using(var pen=new Pen(Color.FromArgb(Math.Max(0,Math.Min(255,Zone.BorderAlpha)),255,255,255),bw))
      g.DrawPath(pen,rp);
    }
   });
  }

  int S(float px){return Math.Max(1,(int)Math.Round(px*scale));}

  protected override void Dispose(bool disposing){
   if(disposing){
    loadGeneration++;
    StopTransitionTimers();
    animTimer.Dispose();
    watcherDebounce.Stop();watcherDebounce.Dispose();
    hoverExpandTimer.Stop();hoverExpandTimer.Dispose();
    hoverCollapseTimer.Stop();hoverCollapseTimer.Dispose();
    dragHoverExpandTimer.Stop();dragHoverExpandTimer.Dispose();
    if(watcher!=null){watcher.EnableRaisingEvents=false;watcher.Dispose();watcher=null;}
    dibSurface.Dispose();
    DisposeItemList();
   }
   base.Dispose(disposing);
  }
 }
}
