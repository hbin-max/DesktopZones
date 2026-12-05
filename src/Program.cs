using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DesktopZones {
 internal class Receiver:Form {
  internal Action HotKey;
  internal Action CloseEditorHotKey;
  internal Action ExitAppHotKey;
  internal Action HideHotKey;
  internal Action PureWallpaperHotKey;
  internal Action EditDesktopHotKey;
  internal Action RequestExit;
  internal Func<int> Health;
  internal Receiver(){Text=StartupGuard.ReceiverTitle;ShowInTaskbar=false;}
  protected override void WndProc(ref Message m){
   if((m.Msg==0x0312&&m.WParam.ToInt32()==1||m.Msg==0x8005)&&HotKey!=null)HotKey();
   if(m.Msg==0x0312&&m.WParam.ToInt32()==2&&HideHotKey!=null)HideHotKey();
   if(m.Msg==0x0312&&m.WParam.ToInt32()==3&&PureWallpaperHotKey!=null)PureWallpaperHotKey();
   if(m.Msg==0x0312&&m.WParam.ToInt32()==4&&CloseEditorHotKey!=null)CloseEditorHotKey();
   if(m.Msg==0x0312&&m.WParam.ToInt32()==5&&ExitAppHotKey!=null)ExitAppHotKey();
   if(m.Msg==0x0312&&m.WParam.ToInt32()==6&&EditDesktopHotKey!=null)EditDesktopHotKey();
   if(m.Msg==0x8006&&RequestExit!=null)RequestExit();
   if(m.Msg==0x8007){m.Result=new IntPtr(Health==null?0:Health());return;}
   base.WndProc(ref m);
  }
 }

 internal class Controller:ApplicationContext {
  internal Layout Layout;
  internal Zone Selected;
  internal readonly List<Zone> SelectedZones=new List<Zone>();
  internal DesktopMetrics Metrics;
  internal Editor Editor;
  internal bool Hidden {get{return hidden;}}
  internal readonly Dictionary<int,bool> HotkeyConflicts=new Dictionary<int,bool>();
  bool pureWallpaperActive, iconsHiddenByApp, taskbarHiddenByApp;
  internal string FlashZoneId;
  System.Windows.Forms.Timer flashTimer;
  int flashSteps;

  internal void FlashZone(Zone z){
   if(z==null)return;
   if(hidden){hidden=false;Rebuild();RefreshTray();if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();}
   if(z.Hidden){z.Hidden=false;Save();}
   if(flashTimer!=null){flashTimer.Stop();flashTimer.Dispose();flashTimer=null;}
   flashSteps=6;
   FlashZoneId=z.Id;
   Render();
   flashTimer=new System.Windows.Forms.Timer{Interval=190};
   flashTimer.Tick+=delegate{
    flashSteps--;
    if(flashSteps<=0){
     FlashZoneId=null;
     if(flashTimer!=null){flashTimer.Stop();flashTimer.Dispose();flashTimer=null;}
    }else{
     FlashZoneId=(flashSteps%2==1)?null:z.Id;
    }
    Render();
   };
   flashTimer.Start();
  }

  sealed class HistoryState {
   internal readonly bool FullConfiguration;
   internal readonly string Json;
   internal HistoryState(Layout layout,bool fullConfiguration){
    FullConfiguration=fullConfiguration;
    Json=fullConfiguration?Store.Serialize(layout):Layout.SerializeZones(layout.Zones);
   }
  }
  readonly List<HistoryState> undoStack=new List<HistoryState>();
  readonly List<HistoryState> redoStack=new List<HistoryState>();
  const int MaxUndo=20;

  internal bool CanUndo {get{return undoStack.Count>0;}}
  internal bool CanRedo {get{return redoStack.Count>0;}}

  internal void PushUndo(){
   try{
    var snap=new HistoryState(Layout,false);
    var last=undoStack.LastOrDefault();
    if(last!=null&&!last.FullConfiguration&&last.Json==snap.Json&&redoStack.Count==0)return;
    AppendHistory(undoStack,snap);
    redoStack.Clear();
   }catch{}
  }

  static void AppendHistory(List<HistoryState> stack,HistoryState state){
   stack.Add(state);
   if(stack.Count>MaxUndo)stack.RemoveAt(0);
  }
  internal bool Undo(){return RestoreHistory(undoStack,redoStack);}
  internal bool Redo(){return RestoreHistory(redoStack,undoStack);}
  bool RestoreHistory(List<HistoryState> source,List<HistoryState> destination){
   if(source.Count==0)return false;
   try{
    var target=source[source.Count-1];
    var current=new HistoryState(Layout,target.FullConfiguration);
    if(target.FullConfiguration)ApplyConfiguration(Store.Deserialize(target.Json));
    else RestoreZoneSnapshot(target.Json);
    source.RemoveAt(source.Count-1);
    AppendHistory(destination,current);
    if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
    return true;
   }catch(Exception error){
    Log(error.ToString());
    SetStatus(Ui.Text("无法恢复历史配置：","Could not restore the previous state: ")+error.Message);
    return false;
   }
  }

  void RestoreZoneSnapshot(string json){
   var prevIds=new HashSet<string>(SelectedZones.Select(z=>z.Id));
   Layout.Zones=Layout.DeserializeZones(json);
   Layout.Normalize();
   var kept=Layout.Zones.Where(z=>prevIds.Contains(z.Id)).ToList();
   if(kept.Count>0)SetSelection(kept);
   else SelectSingle(Layout.Zones.FirstOrDefault());
   Save();
   Render();
  }

  internal void ImportConfiguration(Layout imported){
   var previous=new HistoryState(Layout,true);
   ApplyConfiguration(imported);
   AppendHistory(undoStack,previous);
   redoStack.Clear();
   if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
  }

  void ApplyConfiguration(Layout replacement){
   // Persist the validated replacement before changing any live settings.
   var signature=tray==null?screens:ScreenSignature();
   if(signature!=null)replacement.LastMonitorSignature=signature;
   store.Save(replacement);
   Layout=replacement;
   screens=signature;
   SelectSingle(Layout.Zones.FirstOrDefault());
   if(tray==null)return;
   ApplyHotkeys();
   Rebuild();
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.ApplyWindowBackdropTheme();
   SetStatus(Ui.Text("配置已恢复","Configuration restored"));
   SyncTaskbar();
  }

  internal bool IsSelected(Zone z){return z!=null&&(SelectedZones.Contains(z)||(SelectedZones.Count==0&&z==Selected));}

  internal List<Zone> ActiveTargets(){
   var valid=SelectedZones.Where(z=>z!=null&&Layout.Zones.Contains(z)).ToList();
   if(valid.Count>0)return valid;
   if(Selected!=null&&Layout.Zones.Contains(Selected))return new List<Zone>{Selected};
   return new List<Zone>();
  }

  internal void SelectSingle(Zone z){
   SelectedZones.Clear();
   Selected=z;
   if(z!=null&&Layout.Zones.Contains(z))SelectedZones.Add(z);
  }

  internal void SetSelection(IEnumerable<Zone> zones){
   SelectedZones.Clear();
   foreach(var z in zones)if(z!=null&&Layout.Zones.Contains(z)&&!SelectedZones.Contains(z))SelectedZones.Add(z);
   Selected=SelectedZones.FirstOrDefault();
  }

  internal void ToggleSelection(Zone z){
   if(z==null||!Layout.Zones.Contains(z))return;
   if(SelectedZones.Contains(z)){
    if(SelectedZones.Count>1)SelectedZones.Remove(z);
   }else SelectedZones.Add(z);
   Selected=SelectedZones.FirstOrDefault();
  }

  internal readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
  internal readonly List<Overlay> Overlays=new List<Overlay>();
  readonly Store store;
  readonly NotifyIcon tray;
  readonly Receiver receiver=new Receiver();
  readonly System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer{Interval=3000};
  readonly System.Windows.Forms.Timer saveTimer=new System.Windows.Forms.Timer{Interval=700};
  readonly System.Windows.Forms.Timer renderTimer=new System.Windows.Forms.Timer{Interval=120};
  readonly System.Windows.Forms.Timer dpiTimer=new System.Windows.Forms.Timer{Interval=1200};
  readonly System.Windows.Forms.Timer trimTimer=new System.Windows.Forms.Timer{Interval=2200};
  bool editing,exiting,hostMissing,hidden;
  string screens;
  string lastStatus="";

  internal Controller(Layout previewLayout,Store previewStore=null){
   Layout=previewLayout??Layout.Default();
   Layout.Normalize();
   Metrics=new DesktopMetrics();
   SelectSingle(Layout.Zones.FirstOrDefault());
   store=previewStore??new Store(Path.Combine(Path.GetTempPath(),"dz-preview-"+Guid.NewGuid().ToString("N")+".json"));
  }

  internal Controller(bool background){
   Directory.CreateDirectory(Path.Combine(Root,"data"));
   if(File.Exists(StartupGuard.ExitMarker))File.Delete(StartupGuard.ExitMarker);
   store=new Store(Path.Combine(Root,"data","layout.json"));
   Layout=store.Read();
   SelectSingle(Layout.Zones.FirstOrDefault());
   StartupGuard.Trace("controller initializing");
   try{Metrics=DesktopMetrics.Read();}catch(Exception e){Metrics=new DesktopMetrics();StartupGuard.Trace("metrics deferred: "+e.Message);}
   var handle=receiver.Handle;
   receiver.HotKey=OpenEditor;
   receiver.CloseEditorHotKey=CloseEditor;
   receiver.ExitAppHotKey=Exit;
   receiver.HideHotKey=ToggleHidden;
   receiver.PureWallpaperHotKey=TogglePureWallpaper;
   receiver.EditDesktopHotKey=StartEdit;
   receiver.RequestExit=Exit;
   receiver.Health=delegate{return hostMissing?2:1;};
   ApplyHotkeys();

   tray=new NotifyIcon{Icon=SystemIcons.Application};
   RefreshTray();
   tray.DoubleClick+=delegate{OpenEditor();};
   tray.Visible=true;

    Rebuild(true);
   Save();
    SyncTaskbar();

   try{
    StartupGuard.Initialize();
   }catch(Exception e){
    Log("Startup configuration: "+e);
    SetStatus(Ui.Text("开机启动配置失败，请点击修复开机启动。","Could not configure startup. Choose Repair startup."));
    if(background){
     var ed=EnsureEditor();
     ed.Show();
     MessageBox.Show(ed,Ui.Text("开机启动配置失败：\n","Could not configure startup:\n")+e.Message,Ui.Text("桌面分区","DesktopZones"));
    }
   }

   saveTimer.Tick+=delegate{saveTimer.Stop();Save();};
   renderTimer.Tick+=delegate{renderTimer.Stop();if(!exiting)Render();};
   dpiTimer.Tick+=delegate{
    dpiTimer.Stop();
     if(exiting||editing)return;
    try{
     Effects.ClearWallpaperCache();
     Metrics=DesktopMetrics.Read();
      Rebuild(true);
     if(Editor!=null&&!Editor.IsDisposed)Editor.ScheduleDpiRelayout();
    }catch(Exception e){Log(e.ToString());}
   };
   trimTimer.Tick+=delegate{trimTimer.Stop();if(!exiting&&(Editor==null||Editor.IsDisposed||!Editor.Visible))Native.TrimMemory();};

   if(!background){
    var ed=EnsureEditor();
    ed.RefreshAll();
    ed.Show();
   }else{
    ScheduleTrim();
   }

   if(store.Warning!=null){
    var ed=EnsureEditor();
    MessageBox.Show(ed,store.Warning,Ui.Text("布局恢复","Layout Recovery"),MessageBoxButtons.OK,MessageBoxIcon.Information);
   }
   watch.Tick+=delegate{
     if(exiting||editing)return;
    try{
     string signature=ScreenSignature();
     if(signature!=screens){
       Metrics=DesktopMetrics.Read();Rebuild(true);
      if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
      }else if(!hidden){
       var host=Native.FindHost(false);
       if(hostMissing||host==IntPtr.Zero||Overlays.Any(o=>!Native.IsWindow(o.Host)||Native.GetParent(o.Handle)!=host)){
        Metrics=DesktopMetrics.Read();Rebuild(true);
       }
     }
    }catch(Exception e){Log(e.ToString());}
   };
   watch.Start();
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=OnDisplaySettingsChanged;
   Microsoft.Win32.SystemEvents.SessionEnding+=SessionEnding;
   StartupGuard.Trace("controller ready health="+(hostMissing?2:1));
  }

  void OnDisplaySettingsChanged(object sender,EventArgs e){
   if(exiting)return;
   dpiTimer.Stop();
   dpiTimer.Start();
  }

  internal void RecreateEditorForDpi(){
   var previous=Editor;
   if(previous==null||previous.IsDisposed||exiting)return;
   int page=previous.ActivePageIndex;
   bool wasVisible=previous.Visible;
   var loc=previous.Location;
   var next=new Editor(this);
   next.StartPosition=FormStartPosition.Manual;
   next.Location=loc;
   next.Load+=delegate{next.SelectPage(page);};
   Editor=next;
   next.RefreshStartup();
   if(wasVisible)next.Show();
   previous.Dispose();
   if(next.Visible)next.Activate();
  }

  internal void ApplyHotkeys(){
   try{
    HotkeyConflicts.Clear();
    for(int id=1;id<=6;id++)Native.UnregisterHotKey(receiver.Handle,id);
    Func<int,bool,int,int,bool> reg=delegate(int id,bool en,int mod,int vk){
     if(!en||vk<=0||mod<=0){HotkeyConflicts[id]=false;return true;}
     bool ok=Native.RegisterHotKey(receiver.Handle,id,0x4000|(uint)mod,(uint)vk);
     HotkeyConflicts[id]=!ok;
     return ok;
    };
    reg(1,Layout.HotkeySettings,Layout.SettingsModifiers,Layout.SettingsKey);
    reg(2,Layout.HotkeyHide,Layout.HideModifiers,Layout.HideKey);
    if(!reg(3,Layout.HotkeyPureWallpaper,Layout.PureWallpaperModifiers,Layout.PureWallpaperKey)
       &&Layout.PureWallpaperModifiers==3&&Layout.PureWallpaperKey==0x57){
     // Auto-migrate away from Ctrl+Alt+W when occupied by WeChat or another app
     Layout.PureWallpaperKey=0x42; // Ctrl + Alt + B
     if(reg(3,Layout.HotkeyPureWallpaper,Layout.PureWallpaperModifiers,Layout.PureWallpaperKey))Save();
    }
    reg(4,Layout.HotkeyCloseEditor,Layout.CloseEditorModifiers,Layout.CloseEditorKey);
    reg(5,Layout.HotkeyExitApp,Layout.ExitAppModifiers,Layout.ExitAppKey);
    reg(6,Layout.HotkeyEditDesktop,Layout.EditDesktopModifiers,Layout.EditDesktopKey);
   }catch{}
  }

  internal void SyncTaskbar(){
   try{
    var message=TaskbarManager.Sync(Layout);
    if(message!=null)SetStatus(message);
   }catch(Exception error){
    Log(error.ToString());
    SetStatus(Ui.Text("任务栏组件设置失败：","Could not configure the taskbar component: ")+error.Message);
   }
  }

  internal void SetStatus(string text){
   lastStatus=text??"";
   if(Editor!=null&&!Editor.IsDisposed)Editor.Status(lastStatus);
  }

  internal string LastStatus {get{return lastStatus;}}

  internal void ScheduleTrim(){
   trimTimer.Stop();
   trimTimer.Start();
  }

  internal void TrimNow(){
   Effects.ClearWallpaperCache();
   Native.TrimMemory();
   if(!hidden)Render();
  }

  internal double GetWorkingSetMb(){
   try{
    using(var p=Process.GetCurrentProcess())return p.WorkingSet64/(1024.0*1024.0);
   }catch{return 0;}
  }

  internal Editor EnsureEditor(){
   if(Editor==null||Editor.IsDisposed){
    Editor=new Editor(this);
    Editor.RefreshStartup();
    if(!string.IsNullOrEmpty(lastStatus))Editor.Status(lastStatus);
   }
   return Editor;
  }

  internal void CloseEditor(){
   if(Editor==null||Editor.IsDisposed)return;
   Save();
   if(Layout.TrimOnClose){
    var old=Editor;
    Editor=null;
    old.BeginInvoke((Action)delegate{
     if(!old.IsDisposed)old.Dispose();
     ScheduleTrim();
    });
   }else{
    Editor.Hide();
    ScheduleTrim();
   }
  }

  internal void ToggleHidden(){
   hidden=!hidden;
   if(hidden){
    foreach(var overlay in Overlays)overlay.Hide();
   }else{
    pureWallpaperActive=false;
    RestoreDesktopIconsIfNeeded();
    Rebuild();
   }
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();
  }

  internal void RestoreDesktopIconsIfNeeded(){
   if(iconsHiddenByApp){
    Native.SetDesktopIconsVisible(true);
    iconsHiddenByApp=false;
   }
   if(taskbarHiddenByApp){
    Native.SetTaskbarsVisible(true);
    taskbarHiddenByApp=false;
   }
  }

  internal void TogglePureWallpaper(){
   if(editing)FinishEdit();
   pureWallpaperActive=!pureWallpaperActive;
   if(pureWallpaperActive){
    hidden=true;
    foreach(var overlay in Overlays)overlay.Hide();
    if(Native.AreDesktopIconsVisible()){
     Native.SetDesktopIconsVisible(false);
     iconsHiddenByApp=true;
    }
    if(Native.AreTaskbarsVisible()){
     Native.SetTaskbarsVisible(false);
     taskbarHiddenByApp=true;
    }
    SetStatus(Ui.Text("已开启纯净壁纸模式（分区、图标与任务栏已隐藏）","Pure wallpaper mode enabled (zones, icons & taskbar hidden)"));
   }else{
    hidden=false;
    RestoreDesktopIconsIfNeeded();
    Rebuild();
    SetStatus(Ui.Text("已恢复桌面分区、图标与任务栏","Desktop zones, icons & taskbar restored"));
   }
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();
  }

  internal void ApplyProfile(LayoutProfile profile){
   if(profile==null)return;
   PushUndo();
   Layout.Zones=Layout.CloneZones(profile.Zones,false);
   Layout.Normalize();
   SelectSingle(Layout.Zones.FirstOrDefault());
   hidden=false;
   Save();
   Rebuild();
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
  }

  internal void RefreshTray(){
   var previous=tray.ContextMenuStrip;
   var menu=new ContextMenuStrip();
   menu.Items.Add(Ui.Text("打开设置","Open settings"),null,delegate{OpenEditor();});
   menu.Items.Add(Ui.Text("在桌面上调整","Edit on desktop"),null,delegate{StartEdit();});
   menu.Items.Add(hidden?Ui.Text("显示全部分区","Show all zones"):Ui.Text("隐藏全部分区","Hide all zones"),null,delegate{ToggleHidden();});
   menu.Items.Add(pureWallpaperActive?Ui.Text("退出纯净壁纸模式","Exit pure wallpaper"):Ui.Text("一键纯净壁纸（分区+图标+任务栏全隐）","Pure wallpaper (hide zones + icons + taskbar)"),null,delegate{TogglePureWallpaper();});

   if(Layout.Profiles!=null&&Layout.Profiles.Count>0){
    var profMenu=new ToolStripMenuItem(Ui.Text("切换布局方案","Switch profile"));
    foreach(var p in Layout.Profiles){
     var captured=p;
     profMenu.DropDownItems.Add(captured.Name,null,delegate{ApplyProfile(captured);});
    }
    menu.Items.Add(profMenu);
   }

   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add(Ui.Text("立即释放内存","Release memory"),null,delegate{TrimNow();});
   menu.Items.Add(Ui.Text("退出 DesktopZones","Exit DesktopZones"),null,delegate{Exit();});
   tray.ContextMenuStrip=menu;
   tray.Text=Ui.Text("DesktopZones · 双击打开设置","DesktopZones · Double-click for settings");
   if(previous!=null)previous.Dispose();
  }

  internal void ChangeLanguage(string preference){
   if(preference==Ui.Preference)return;
   var previous=Editor;
   if(previous==null||previous.IsDisposed){
    try{Ui.Select(preference);RefreshTray();}catch(Exception e){Log(e.ToString());}
    return;
   }
   previous.BeginInvoke((Action)delegate{
    if(Editor!=previous||exiting)return;
    int page=previous.ActivePageIndex;
    try{Ui.Select(preference);}
    catch(Exception e){
     previous.ResetLanguageSelection();
     previous.Status(Ui.Text("无法保存界面语言：","Could not save language: ")+e.Message);
     Log(e.ToString());
     return;
    }
    var state=previous.WindowState;
    var bounds=state==FormWindowState.Normal?previous.Bounds:previous.RestoreBounds;
    bool wasVisible=previous.Visible;
    var next=new Editor(this);
    next.StartPosition=FormStartPosition.Manual;
    next.Location=bounds.Location;
    next.Load+=delegate{next.Bounds=bounds;next.WindowState=state;next.SelectPage(page);};
    Editor=next;
    next.RefreshStartup();
    RefreshTray();
    if(wasVisible)next.Show();
    previous.Dispose();
    if(next.Visible)next.Activate();
    if(editing)Render();
   });
  }

  string ScreenSignature(){
   float dpi=Native.WindowDpiScale(receiver.Handle);
   return string.Join(";",Screen.AllScreens.Select(s=>s.DeviceName+s.Bounds+s.WorkingArea))+"|dpi="+dpi.ToString("0.00");
  }
  void SessionEnding(object sender,Microsoft.Win32.SessionEndingEventArgs e){Save();}

  internal void Rebuild(bool snap=false){
   foreach(var o in Overlays.ToArray()){o.Dispose();}
   Overlays.Clear();
   var signature=ScreenSignature();
   bool changed=screens!=null&&screens!=signature;
   bool restored=Layout.SwitchMonitorLayout(screens,signature);
   screens=signature;
   Layout.Normalize();
   // Keep each saved monitor arrangement exactly as the user left it.
   if(snap&&!restored)SnapAll();
   if(restored)SelectSingle(Layout.Zones.FirstOrDefault());
   if(changed&&Layout.AutoMonitorProfile){
    undoStack.Clear();
    redoStack.Clear();
    Save();
   }
   if(hidden)return;
   var host=Native.FindHost(true);
   if(host==IntPtr.Zero){
    if(!hostMissing){hostMissing=true;TrayTip(Ui.Text("桌面背景层暂不可用，请稍后重试。","Desktop background layer unavailable. Please try again later."));}
    SetStatus(Ui.Text("桌面背景层暂不可用","Desktop layer unavailable"));
    return;
   }
   try{
    foreach(var s in Screen.AllScreens){var o=new Overlay(this,s);Overlays.Add(o);o.Attach(host);}
    hostMissing=false;
    SetStatus(Ui.Text("就绪","Ready"));
    WriteDiagnostics();
   }catch(Exception e){
    hostMissing=true;
    foreach(var o in Overlays)o.Hide();
    Log(e.ToString());
    SetStatus(Ui.Text("桌面层挂载失败：","Could not attach: ")+e.Message);
   }
  }

  internal void Render(){
   foreach(var o in Overlays){
    try{o.Render();}
    catch(Exception e){hostMissing=true;Log(e.ToString());o.Hide();SetStatus(Ui.Text("绘制失败：","Render failed: ")+e.Message);}
   }
  }

  internal void Save(){
   try{
    if(store==null)return;
    if(Layout.AutoMonitorProfile)Layout.RememberMonitorLayout(screens);
    store.Save(Layout);
    SetStatus(Ui.Text("已保存","Saved"));
   }catch(Exception e){
    Log(e.ToString());
    SetStatus(Ui.Text("保存失败：","Save failed: ")+e.Message);
   }
  }

  internal void ScheduleSave(){saveTimer.Stop();saveTimer.Start();}
  internal void ScheduleRender(){renderTimer.Stop();renderTimer.Start();}
  internal void FlushRender(){if(renderTimer.Enabled){renderTimer.Stop();Render();}}
  internal void SnapZone(Zone z,bool resizing){if(!Layout.SnapToGrid||!Metrics.GridAvailable)return;var s=Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==z.ScreenName)??Screen.PrimaryScreen;z.FromPixels(Metrics.Snap(z.Pixels(s),s,resizing),s);}
  internal void SnapAll(){foreach(var z in Layout.Zones)SnapZone(z,false);}

  internal void Add(Screen s){
   PushUndo();
   var z=new Zone{Name=Ui.Text("新分区 ","New zone ")+(Layout.Zones.Count+1),ScreenName=s.DeviceName,X=.35,Y=.24,W=.25,H=.3,Style=ZoneStyles.Liquid};
   Layout.Zones.Add(z);SelectSingle(z);SnapZone(z,false);Save();Render();
   if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
  }

  internal void OpenEditor(){
   if(exiting)return;
   if(editing)FinishEdit();
   var ed=EnsureEditor();
   ed.RefreshAll();
   if(!ed.Visible)ed.Show();
   if(ed.WindowState==FormWindowState.Minimized)ed.WindowState=FormWindowState.Normal;
   ed.Activate();
   ed.Invalidate(true);
   ed.Update();
  }

  internal void StartEdit(){
   if(editing)return;
   if(Overlays.Count==0&&!hidden){OpenEditor();return;}
   Metrics=DesktopMetrics.Read();
   if(hidden){hidden=false;pureWallpaperActive=false;RestoreDesktopIconsIfNeeded();Rebuild();RefreshTray();}
   if(Editor!=null&&!Editor.IsDisposed)Editor.Hide();
   Native.ShowDesktop();
   var delay=new System.Windows.Forms.Timer{Interval=350};
   delay.Tick+=delegate{delay.Stop();delay.Dispose();editing=true;foreach(var o in Overlays)o.BeginEdit();};
   delay.Start();
  }

  internal void FinishEdit(){editing=false;Rebuild();Save();ScheduleTrim();}

  internal void CaptureLiveWallpaper(Action onDone=null){
   if(editing)FinishEdit();
   bool editorWasVisible=(Editor!=null&&!Editor.IsDisposed&&Editor.Visible);
   if(editorWasVisible)Editor.Hide();
   foreach(var o in Overlays)o.Hide();
   bool hidIcons=false;
   if(Native.AreDesktopIconsVisible()){Native.SetDesktopIconsVisible(false);hidIcons=true;}
   Native.ShowDesktop();
   var timer=new System.Windows.Forms.Timer{Interval=380};
   timer.Tick+=delegate{
    timer.Stop();timer.Dispose();
    try{
     string cacheDir=Path.Combine(Root,"data");
     Directory.CreateDirectory(cacheDir);
     foreach(var scr in Screen.AllScreens){
      var b=scr.Bounds;
      using(var bmp=new Bitmap(b.Width,b.Height,PixelFormat.Format32bppArgb)){
       using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(b.Location,Point.Empty,b.Size);
       string fname=Effects.CapturedWallpaperPath(scr);
       bmp.Save(fname,ImageFormat.Png);
      }
     }
     Effects.ClearWallpaperCache();
     SetStatus(Ui.Text("已采样真实动态壁纸，毛玻璃/亚克力/液态玻璃已生效！","Live wallpaper sampled; Blur/Acrylic/Liquid glass updated!"));
    }catch(Exception ex){
     Log("CaptureLiveWallpaper: "+ex);
     SetStatus(Ui.Text("采样壁纸失败：","Wallpaper capture failed: ")+ex.Message);
    }finally{
     if(hidIcons)Native.SetDesktopIconsVisible(true);
     if(!hidden)Rebuild();
     if(editorWasVisible&&Editor!=null&&!Editor.IsDisposed){
      Editor.Show();Editor.Activate();Editor.Invalidate(true);Editor.Update();
     }
     if(onDone!=null)onDone();
    }
   };
   timer.Start();
  }

  internal void ViewDesktop(bool capture){
   if(editing)FinishEdit();
   Save();
   if(Editor!=null&&!Editor.IsDisposed)Editor.Hide();
   Native.ShowDesktop();
   if(!capture)return;
   var timer=new System.Windows.Forms.Timer{Interval=1500};
   timer.Tick+=delegate{
    timer.Stop();timer.Dispose();
    try{
     var r=SystemInformation.VirtualScreen;
     using(var b=new Bitmap(r.Width,r.Height)){
      using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size);
      b.Save(Path.Combine(Root,"data","desktop-check.png"),ImageFormat.Png);
     }
     WriteDiagnostics();
     TrayTip(Ui.Text("桌面截图已保存到 data 文件夹。","Desktop capture saved to the data folder."));
    }catch(Exception e){
     Log(e.ToString());
     TrayTip(Ui.Text("保存截图失败：","Could not save capture: ")+e.Message);
    }
   };
   timer.Start();
  }

  internal void TrayTip(string text){tray.ShowBalloonTip(3500,Ui.Text("桌面分区","DesktopZones"),text,ToolTipIcon.Info);}
  internal void Log(string text){try{File.AppendAllText(Path.Combine(Root,"data","errors.log"),DateTime.Now.ToString("s")+" "+text+Environment.NewLine,Encoding.UTF8);}catch{}}

  internal void WriteDiagnostics(){
   var b=new StringBuilder();
   b.AppendLine("UTC="+DateTime.UtcNow.ToString("o"));
   b.AppendLine(Metrics.ToString());
   b.AppendLine("Icon host: "+Native.Describe(Native.IconHost));
   foreach(var o in Overlays){
    b.AppendLine("Background host: "+Native.Describe(o.Host));
    b.AppendLine("Overlay: "+Native.Describe(o.Handle));
    b.AppendLine("Editing="+o.Editing+" monitor="+o.Display.DeviceName);
   }
   File.WriteAllText(Path.Combine(Root,"data","diagnostics.txt"),b.ToString(),Encoding.UTF8);
   File.WriteAllText(Path.Combine(Root,"data","grid-calibration.txt"),Metrics.Calibration??"Calibration unavailable",Encoding.UTF8);
  }

  internal void Exit(){
   if(exiting)return;
   exiting=true;
   Save();
   File.WriteAllText(StartupGuard.ExitMarker,DateTime.UtcNow.ToString("o"));
   watch.Stop();saveTimer.Stop();renderTimer.Stop();dpiTimer.Stop();trimTimer.Stop();
   if(flashTimer!=null){flashTimer.Stop();flashTimer.Dispose();flashTimer=null;}
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=OnDisplaySettingsChanged;
   Microsoft.Win32.SystemEvents.SessionEnding-=SessionEnding;
   for(int id=1;id<=6;id++)Native.UnregisterHotKey(receiver.Handle,id);
   RestoreDesktopIconsIfNeeded();
   tray.Visible=false;tray.Dispose();
   foreach(var o in Overlays)o.Dispose();
   if(Editor!=null&&!Editor.IsDisposed)Editor.Dispose();
   Effects.ClearWallpaperCache();
   try{TaskbarManager.Shutdown();}catch(Exception error){Log(error.ToString());}
   receiver.Dispose();watch.Dispose();saveTimer.Dispose();renderTimer.Dispose();dpiTimer.Dispose();trimTimer.Dispose();
   ExitThread();
  }
 }

 internal static class Program {
  [STAThread] static void Main(string[] args){
   try{
    try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{Native.SetProcessDPIAware();}
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    if(args.Contains("--selftest")){SelfTest.Run();return;}
    int capIdx=Array.IndexOf(args,"--capture-ui");
    if(capIdx>=0){SelfTest.CaptureUi(capIdx+1<args.Length?args[capIdx+1]:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui-preview"));return;}
    if(args.Contains("--bench")){SelfTest.BenchMemory();return;}
    Ui.Load();
    if(args.Contains("--configure-startup")){Directory.CreateDirectory(StartupGuard.Data("."));File.WriteAllText(StartupGuard.Data("startup-configured-v3.txt"),StartupGuard.Configure(!args.Contains("--disable")));return;}
    if(args.Contains("--health-check")){File.WriteAllText(StartupGuard.Data("health-check.txt"),StartupGuard.MainStatus().ToString());return;}
    if(args.Contains("--metrics")){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"metrics.txt"),DesktopMetrics.Read().ToString());return;}
    if(args.Contains("--startup-check")||args.Contains("--guard-demo")){StartupGuard.Run(args.Contains("--guard-demo"));return;}
    if(args.Contains("--request-exit")){Native.PostMessage(Native.FindWindow(null,StartupGuard.ReceiverTitle),0x8006,IntPtr.Zero,IntPtr.Zero);return;}
    StartupGuard.Trace("launch background="+args.Contains("--background"));
    bool created;
    using(var mutex=new Mutex(true,"Local\\DesktopZones.Session.v1",out created)){
     if(!created){
      StartupGuard.Trace("existing instance");
      var control=Native.FindWindow(null,StartupGuard.ReceiverTitle);
      if(control!=IntPtr.Zero){if(!args.Contains("--background"))Native.PostMessage(control,0x8005,IntPtr.Zero,IntPtr.Zero);}
      else if(!args.Contains("--background"))MessageBox.Show(Ui.Text("旧版桌面分区仍在运行，请先从托盘退出旧版后再启动。","An older DesktopZones instance is running. Exit it from the tray and try again."),Ui.Text("桌面分区","DesktopZones"));
      return;
     }
     Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
     Application.ThreadException+=delegate(object s,ThreadExceptionEventArgs e){
      File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data","fatal.log"),e.Exception.ToString());
      MessageBox.Show(Ui.Text("发生错误，请重启程序：\n","An error occurred. Please restart the app:\n")+e.Exception.Message,Ui.Text("桌面分区","DesktopZones"));
     };
     Application.Run(new Controller(args.Contains("--background")));
    }
   }catch(Exception e){
    Environment.ExitCode=1;
    StartupGuard.Trace("startup failed: "+e);
    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup-error.txt"),e.ToString());
    if(!args.Contains("--background"))MessageBox.Show(Ui.Text("无法启动桌面分区：\n","Could not start DesktopZones:\n")+e.Message,Ui.Text("桌面分区","DesktopZones"));
   }
  }
 }
}
