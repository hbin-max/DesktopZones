using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace DesktopZones {
 internal sealed class CapsuleManager:IDisposable {
  const int MaxCapsulesPerScreen=32;
  readonly Controller app;
  readonly Dictionary<string,CapsuleWindow> windows=new Dictionary<string,CapsuleWindow>();
  readonly System.Windows.Forms.Timer outsideClickTimer=new System.Windows.Forms.Timer{Interval=80};
  bool wasLeftDown;

  internal CapsuleManager(Controller controller){
   app=controller;
   outsideClickTimer.Tick+=OnOutsideClickTick;
  }

  internal int ActiveCount {get{return windows.Count;}}
  internal bool IsOutsideClickWatcherRunning {get{return outsideClickTimer.Enabled;}}

  internal void Rebuild(bool visible){
   DisposeAll();
   if(!visible||app.Layout==null)return;
   var countPerScreen=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
   foreach(var z in app.Layout.Zones){
    if(z==null||z.Hidden||!z.UsesCapsuleWindow(app.Layout.HostedDesktopMode))continue;
    int cur=0;
    countPerScreen.TryGetValue(z.ScreenName??"",out cur);
    if(cur>=MaxCapsulesPerScreen)continue;
    countPerScreen[z.ScreenName??""]=cur+1;

    var scr=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==z.ScreenName)??Screen.PrimaryScreen;
    var win=new CapsuleWindow(app,z,scr);
    windows[z.Id]=win;
    var ensureHandle=win.Handle;
    win.RenderSurface();
    win.Show();
    if(z.Collapsed)win.PinZOrder();
    else win.BringExpandedTop();
   }
   SyncOutsideClickWatcher();
  }

  internal void RenderAll(){
   if(app.Layout==null)return;
   var desiredIds=new HashSet<string>(app.Layout.Zones.Where(z=>z!=null&&!z.Hidden&&z.UsesCapsuleWindow(app.Layout.HostedDesktopMode)).Select(z=>z.Id));
   if(desiredIds.Count!=windows.Count||desiredIds.Any(id=>!windows.ContainsKey(id))){
    Rebuild(!app.Hidden&&!app.PureWallpaperActive);
    return;
   }
   foreach(var win in windows.Values){
    if(!win.IsDisposed)win.SyncFromZone();
   }
   SyncOutsideClickWatcher();
  }

  internal void SetVisible(bool visible){
   foreach(var win in windows.Values){
    if(win.IsDisposed)continue;
    if(visible){
     if(!win.Visible)win.Show();
     if(win.Zone.Collapsed)win.PinZOrder();
     else win.BringExpandedTop();
     win.RenderSurface();
    }else{
     if(win.Visible)win.Hide();
    }
   }
   SyncOutsideClickWatcher(visible);
  }

  internal void CollapseAll(){
   foreach(var win in windows.Values){
    if(!win.IsDisposed&&win.IsExpanded)win.Collapse();
   }
   SyncOutsideClickWatcher();
  }

  internal void ToggleZoneCollapse(Zone z){
   if(z==null)return;
   CapsuleWindow win;
   if(windows.TryGetValue(z.Id,out win)&&!win.IsDisposed){
    if(z.Collapsed)win.Expand();
    else win.Collapse();
   }else{
    z.Collapsed=!z.Collapsed;
    app.Save();
    app.Rebuild();
   }
   SyncOutsideClickWatcher();
  }

  internal void NotifyStateChanged(Zone z){
   SyncOutsideClickWatcher();
  }

  void SyncOutsideClickWatcher(bool? forceActive=null){
   bool needWatch=(forceActive??true)&&windows.Values.Any(w=>!w.IsDisposed&&w.Visible&&w.IsExpanded&&!w.PinnedOpen&&w.Zone.AutoCollapse);
   if(needWatch){
    wasLeftDown=(Native.GetAsyncKeyState(0x01)&0x8000)!=0;
    if(!outsideClickTimer.Enabled)outsideClickTimer.Start();
   }else{
    if(outsideClickTimer.Enabled)outsideClickTimer.Stop();
   }
  }

  void OnOutsideClickTick(object sender,EventArgs e){
   bool leftDown=(Native.GetAsyncKeyState(0x01)&0x8000)!=0;
   bool justPressed=leftDown&&!wasLeftDown;
   wasLeftDown=leftDown;
   if(!justPressed)return;

   Native.POINT pt;
   if(!Native.GetCursorPos(out pt))return;
   // Do not auto-collapse if clicking inside any open CapsuleWindow or Editor Settings window
   foreach(var w in windows.Values){
    if(!w.IsDisposed&&w.Visible&&w.CurrentScreenBounds.Contains(pt.X,pt.Y))return;
   }
   if(app.Editor!=null&&!app.Editor.IsDisposed&&app.Editor.Visible&&app.Editor.Bounds.Contains(pt.X,pt.Y))return;

   foreach(var w in windows.Values.ToArray()){
    if(!w.IsDisposed&&w.Visible&&w.IsExpanded&&!w.PinnedOpen&&w.Zone.AutoCollapse){
     w.Collapse();
    }
   }
   SyncOutsideClickWatcher();
  }

  internal void DisposeAll(){
   outsideClickTimer.Stop();
   foreach(var w in windows.Values){
    if(w!=null&&!w.IsDisposed)w.Dispose();
   }
   windows.Clear();
  }

  public void Dispose(){
   DisposeAll();
   outsideClickTimer.Dispose();
  }
 }
}
