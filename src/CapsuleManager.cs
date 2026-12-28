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
  internal bool IsAnimating {get{return windows.Values.Any(w=>!w.IsDisposed&&w.IsAnimating);}}
  internal bool IsOutsideClickWatcherRunning {get{return outsideClickTimer.Enabled;}}
  internal bool ContainsScreenPoint(System.Drawing.Point pt){
   foreach(var w in windows.Values){
    if(w!=null&&!w.IsDisposed&&w.Visible&&w.CurrentScreenBounds.Contains(pt))return true;
   }
   return false;
  }

  internal void Rebuild(bool visible){
   if(!visible||app.Layout==null){SetVisible(false);return;}
   var keep=new HashSet<string>();
   var counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
   var screens=Screen.AllScreens;
   foreach(var z in app.Layout.Zones){
    if(z==null||z.Hidden||!z.UsesCapsuleWindow(app.Layout.HostedDesktopMode)||keep.Contains(z.Id))continue;
    var screen=screens.FirstOrDefault(s=>s.DeviceName==z.ScreenName)??Screen.PrimaryScreen;
    int count;counts.TryGetValue(screen.DeviceName,out count);
    if(count>=MaxCapsulesPerScreen)continue;
    counts[screen.DeviceName]=count+1;
    keep.Add(z.Id);
    CapsuleWindow previous;
    windows.TryGetValue(z.Id,out previous);
    if(previous!=null&&!previous.IsDisposed&&previous.Zone==z&&previous.Display.DeviceName==screen.DeviceName){
     previous.Display=screen;
     previous.SyncFromZone();
     if(!previous.Visible){
      previous.Show();
      if(z.Collapsed)previous.PinZOrder();else previous.BringExpandedTop();
     }
     continue;
    }
    // Prepare the replacement before removing the previous visual.
    var next=new CapsuleWindow(app,z,screen);
    try{
     var handle=next.Handle;
     next.RenderSurface();next.Show();
     if(z.Collapsed)next.PinZOrder();else next.BringExpandedTop();
    }catch{next.Dispose();throw;}
    windows[z.Id]=next;
    if(previous!=null)previous.Dispose();
   }
   foreach(string id in windows.Keys.Where(key=>!keep.Contains(key)).ToArray()){
    windows[id].Dispose();windows.Remove(id);
   }
   SyncOutsideClickWatcher();
  }

  internal void RenderAll(){
   if(!app.Hidden&&!app.PureWallpaperActive)Rebuild(true);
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
