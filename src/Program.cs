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

[assembly: System.Reflection.AssemblyVersion("2.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("2.2.0")]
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
  internal bool PureWallpaperActive {get{return pureWallpaperActive;}}
  internal LayoutHistory History;
  internal DesktopInbox Inbox;
  internal NoteBook Notes;
  internal void NewNote(){
   if(Notes==null)return;
   if(hidden)ShowDesktopAgain();
   Notes.New();
  }
  string partialHide;
  internal sealed class BlankDesktopClickDetector {
   bool hasDown, hasPrevClick;
   Point downPt, prevClickPt;
   uint prevClickTick;

   internal void Reset(){
    hasDown=false;
    hasPrevClick=false;
   }

   internal bool FeedLeftButton(int msg,Point pt,uint tickMs,int dblTimeMs,Size dblSize){
    int dragW=Math.Max(6,dblSize.Width);
    int dragH=Math.Max(6,dblSize.Height);
    if(msg==0x0201){ // WM_LBUTTONDOWN
     hasDown=true;
     downPt=pt;
     return false;
    }
    if(msg==0x0202){ // WM_LBUTTONUP
     if(!hasDown)return false;
     hasDown=false;
     // Reject click-drag gestures (e.g. marquee selection on desktop)
     if(Math.Abs(pt.X-downPt.X)>dragW||Math.Abs(pt.Y-downPt.Y)>dragH){
      hasPrevClick=false;
      return false;
     }
     if(hasPrevClick && (uint)(tickMs-prevClickTick)<=(uint)Math.Max(150,dblTimeMs)
        && Math.Abs(pt.X-prevClickPt.X)<=dragW && Math.Abs(pt.Y-prevClickPt.Y)<=dragH){
      hasPrevClick=false;
      return true;
     }
     hasPrevClick=true;
     prevClickTick=tickMs;
     prevClickPt=pt;
     return false;
    }
    return false;
   }
  }

  internal readonly Dictionary<int,bool> HotkeyConflicts=new Dictionary<int,bool>();
  bool pureWallpaperActive;
  IntPtr blankMouseHook=IntPtr.Zero;
  Native.LowLevelMouseProc blankMouseProc;
  readonly BlankDesktopClickDetector blankClickDetector=new BlankDesktopClickDetector();
  internal string FlashZoneId;
  System.Windows.Forms.Timer flashTimer;
  int flashSteps;

  internal void FlashZone(Zone z){
   if(z==null)return;
   if(hidden||partialHide!=null)ShowDesktopAgain();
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
    var replacement=target.FullConfiguration?Store.Deserialize(target.Json):null;
    var nextZones=replacement!=null?replacement.Zones:Layout.DeserializeZones(target.Json);
    if(LayoutHistory.OrphansArchive(Layout,new Layout{Zones=nextZones},Ledger)){
     var message=Ui.Text("该胶囊仍有归档文件。请使用「还原为常规桌面框」放回文件。撤销与重做只处理布局。",
      "This capsule still contains archived files. Use Restore to Background Frame to return the files. Undo and redo apply to the layout only.");
     SetStatus(message);
     if(Editor!=null&&!Editor.IsDisposed)MessageBox.Show(Editor,message,Ui.Text("文件还原","Restore Files"));
     return false;
    }
    if(target.FullConfiguration)ApplyConfiguration(replacement);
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
   if(History!=null)History.Record(Layout,"restore");
   store.Save(replacement);
   Layout=replacement;
   screens=signature;
   SelectSingle(Layout.Zones.FirstOrDefault());
   if(tray==null)return;
   ApplyHotkeys();
   SyncBlankDesktopHook();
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

  internal readonly List<Overlay> Overlays=new List<Overlay>();
  internal CapsuleManager Capsules;
  internal IconLedgerStore Ledger;
  readonly Store store;
  readonly NotifyIcon tray;
  readonly Receiver receiver=new Receiver();
  readonly System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer{Interval=3000};
  readonly System.Windows.Forms.Timer saveTimer=new System.Windows.Forms.Timer{Interval=700};
  readonly System.Windows.Forms.Timer renderTimer=new System.Windows.Forms.Timer{Interval=24};
  readonly System.Windows.Forms.Timer dpiTimer=new System.Windows.Forms.Timer{Interval=1200};
  readonly System.Windows.Forms.Timer trimTimer=new System.Windows.Forms.Timer{Interval=12000};
  readonly System.Windows.Forms.Timer iconRestoreTimer=new System.Windows.Forms.Timer{Interval=140};
  readonly List<IconRestoreTarget> pendingIconRestores=new List<IconRestoreTarget>();
  int iconRestoreAttempts;
  bool editing,exiting,hostMissing,hidden;
  string screens;
  string lastStatus="";

  internal Controller(Layout previewLayout,Store previewStore=null){
   Layout=previewLayout??Layout.Default();
   Layout.Normalize();
   Metrics=new DesktopMetrics();
   Ledger=new IconLedgerStore(Path.Combine(Path.GetTempPath(),"dz-ledger-"+Guid.NewGuid().ToString("N")+".json"));
   SelectSingle(Layout.Zones.FirstOrDefault());
   store=previewStore??new Store(Path.Combine(Path.GetTempPath(),"dz-preview-"+Guid.NewGuid().ToString("N")+".json"));
  }

  internal Controller(bool background){
   Directory.CreateDirectory(StartupGuard.Data("."));
   StartupGuard.RestorePureWallpaper();
   if(File.Exists(StartupGuard.ExitMarker))File.Delete(StartupGuard.ExitMarker);
   Ledger=new IconLedgerStore(StartupGuard.Data("icon-ledger.json"));
   if(File.Exists(StartupGuard.Data("hosted-active.flag"))){
    try{Native.SetDesktopIconsVisible(true);File.Delete(StartupGuard.Data("hosted-active.flag"));}catch{}
   }
   Capsules=new CapsuleManager(this);
   store=new Store(StartupGuard.Data("layout.json"));
   bool existingLayout=File.Exists(store.FileName);
   Layout=store.Read();
   History=new LayoutHistory(Path.Combine(Path.GetDirectoryName(store.FileName),"history"));
   Inbox=new DesktopInbox(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),StartupGuard.Data("inbox.json"),Ledger,TrayTip);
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
   Notes=new NoteBook(StartupGuard.Data("notes.json"),TrayTip);
   RefreshTray();
   tray.DoubleClick+=delegate{OpenEditor();};
   tray.Visible=true;
   Notes.LoadWindows();
   SyncBlankDesktopHook();
   Inbox.Start();

    Rebuild(!existingLayout);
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
     WallpaperEngine.InvalidateTopology();
     Effects.ClearWallpaperCache();
     Metrics=DesktopMetrics.Read();
      Rebuild(true);
     if(Editor!=null&&!Editor.IsDisposed)Editor.ScheduleDpiRelayout();
    }catch(Exception e){Log(e.ToString());}
   };
   trimTimer.Tick+=delegate{
    trimTimer.Stop();
    if(exiting||editing||Editor!=null&&Editor.Visible)return;
    if(Editor!=null&&Layout.TrimOnClose){Editor.Dispose();Editor=null;}
    if(Layout.TrimOnClose&&!Overlays.Any(o=>o.Editing)&&!(Capsules!=null&&Capsules.IsAnimating))Native.TrimMemory();
   };
   iconRestoreTimer.Tick+=OnIconRestoreTick;

   if(!background){
    var ed=EnsureEditor();
    ed.Show();
   }else{
    ScheduleTrim();
   }

   if(store.Warning!=null){
    var ed=EnsureEditor();
    MessageBox.Show(ed,store.Warning,Ui.Text("布局恢复","Layout Recovery"),MessageBoxButtons.OK,MessageBoxIcon.Information);
   }
   taskbarDebounce.Tick+=delegate{SyncTaskbar();};
   watch.Tick+=delegate{
     if(exiting||editing)return;
     if(Editor!=null&&!Editor.IsDisposed&&Editor.InMotion)return;
     CheckTaskbarOwner();
     try{History.Periodic(Layout,DateTime.UtcNow);}catch(Exception e){Log(e.Message);}
     if(!hidden&&partialHide==null&&!hostMissing&&!iconRestoreTimer.Enabled&&!Capsules.IsAnimating)
      try{Inbox.Tick(Layout);}catch(Exception e){Log(e.Message);}
    try{
     string signature=ScreenSignature();
     if(signature!=screens){
       if(Notes!=null)Notes.KeepOnScreen();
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

  readonly System.Windows.Forms.Timer taskbarDebounce=new System.Windows.Forms.Timer{Interval=180};
  int taskbarPoll;
  internal void ScheduleTaskbar(){if(tray!=null&&!exiting){taskbarDebounce.Stop();taskbarDebounce.Start();}}
  void CheckTaskbarOwner(){
   if(!Layout.TaskbarEnabled||TaskbarManager.IsInstalling||++taskbarPoll%2!=0)return;
   try{
    if(TaskbarManager.PausedForExternal!=TaskbarManager.IsExternalRunning())SyncTaskbar();
    else if(Editor!=null&&!Editor.IsDisposed&&Editor.Visible)Editor.ShowTaskbarOwner();
   }catch(Exception e){Log(e.Message);}
  }
  internal void SyncTaskbar(){
   taskbarDebounce.Stop();
   try{
    bool paused=TaskbarManager.PausedForExternal;
    var message=TaskbarManager.Sync(Layout);
    if(message!=null)SetStatus(message);
    if(paused!=TaskbarManager.PausedForExternal&&Layout.TaskbarEnabled)
     TrayTip(message??Ui.Text("任务栏已由内置组件接管。","Built-in taskbar integration resumed."));
    if(Editor!=null&&!Editor.IsDisposed)Editor.ShowTaskbarOwner();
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
   if(tray==null)return;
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
    if(!string.IsNullOrEmpty(lastStatus))Editor.Status(lastStatus);
   }
   return Editor;
  }

  internal void CloseEditor(){
   if(Editor==null||Editor.IsDisposed)return;
   Editor.Hide();
   FlushRender();
   if(saveTimer.Enabled)Save();
   ScheduleTrim();
  }

  internal void ToggleHidden(){
   if(partialHide!=null){ShowDesktopAgain();return;}
   hidden=!hidden;
   if(hidden){
    foreach(var overlay in Overlays)overlay.Hide();
    if(Capsules!=null)Capsules.SetVisible(false);
   }else{
    pureWallpaperActive=false;
    if(tray!=null){RestoreDesktopIconsIfNeeded();Rebuild();}
   }
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();
  }

  internal void RestoreDesktopIconsIfNeeded(){
   StartupGuard.RestorePureWallpaper();
   try{
    string flag=StartupGuard.Data("hosted-active.flag");
    if(File.Exists(flag))File.Delete(flag);
   }catch{}
  }

  internal void TogglePureWallpaper(){
   if(partialHide!=null){ShowDesktopAgain();return;}
   if(editing)FinishEdit();
   pureWallpaperActive=!pureWallpaperActive;
   if(pureWallpaperActive){
    try{if(tray!=null)StartupGuard.HideShellForPureWallpaper();}
    catch(Exception error){
     pureWallpaperActive=false;
     Log(error.ToString());
     SetStatus(Ui.Text("无法记录桌面状态，纯净壁纸未开启。","Pure wallpaper could not start because desktop visibility could not be saved."));
     return;
    }
    hidden=true;
    foreach(var overlay in Overlays)overlay.Hide();
    if(Capsules!=null)Capsules.SetVisible(false);
    SetStatus(Ui.Text("已开启纯净壁纸模式（分区、图标与任务栏已隐藏）","Pure wallpaper mode enabled (zones, icons & taskbar hidden)"));
   }else{
    hidden=false;
    if(tray!=null){RestoreDesktopIconsIfNeeded();Rebuild();}
    SetStatus(Ui.Text("已恢复桌面分区、图标与任务栏","Desktop zones, icons & taskbar restored"));
   }
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();
  }

  internal void SyncBlankDesktopHook(){
   if(tray==null||exiting)return;
   bool want=Layout!=null&&Layout.DoubleClickDesktopHide;
   if(!want&&partialHide!=null)ShowDesktopAgain();
   if(want&&blankMouseHook==IntPtr.Zero){
    blankClickDetector.Reset();
    blankMouseProc=BlankMouseHookCallback;
    blankMouseHook=Native.SetWindowsHookEx(14,blankMouseProc,Native.GetModuleHandle(null),0); // WH_MOUSE_LL
    if(blankMouseHook==IntPtr.Zero)TrayTip(Ui.Text("双击监听未启动，请重新开启开关。","Desktop click detection failed. Toggle it on again."));
   }else if(!want&&blankMouseHook!=IntPtr.Zero){
    Native.UnhookWindowsHookEx(blankMouseHook);
    blankMouseHook=IntPtr.Zero;
    blankClickDetector.Reset();
   }
  }

  IntPtr BlankMouseHookCallback(int nCode,IntPtr wParam,IntPtr lParam){
   if(nCode>=0&&!exiting&&!editing&&Layout!=null&&Layout.DoubleClickDesktopHide){
    int msg=wParam.ToInt32();
    if(msg==0x0201||msg==0x0202){
     var info=(Native.MSLLHOOKSTRUCT)System.Runtime.InteropServices.Marshal.PtrToStructure(lParam,typeof(Native.MSLLHOOKSTRUCT));
     var pt=new Point(info.pt.X,info.pt.Y);
     uint tick=unchecked((uint)Environment.TickCount);
     if(blankClickDetector.FeedLeftButton(msg,pt,tick,SystemInformation.DoubleClickTime,SystemInformation.DoubleClickSize)){
      try{
       if(!receiver.IsDisposed&&receiver.IsHandleCreated){
        receiver.BeginInvoke((Action)delegate{HandleBlankDesktopDoubleClick(pt);});
       }
      }catch{}
     }
    }
   }
   return Native.CallNextHookEx(blankMouseHook,nCode,wParam,lParam);
  }

  void HandleBlankDesktopDoubleClick(Point screenPt){
   if(exiting||editing||Layout==null||!Layout.DoubleClickDesktopHide)return;
   if(Capsules!=null&&Capsules.ContainsScreenPoint(screenPt))return;
   if(Editor!=null&&!Editor.IsDisposed&&Editor.Visible&&Editor.Bounds.Contains(screenPt))return;
   IntPtr hit=Native.WindowFromPoint(new Native.POINT(screenPt.X,screenPt.Y));
   IntPtr listView;bool iconsVisible;
   if(!Native.TryClassifyDesktopWindow(hit,out listView,out iconsVisible))return;
   if(iconsVisible&&!DesktopMetrics.IsDesktopBlankPoint(listView,screenPt))return;
   ExecuteBlankDesktopHideToggle();
  }

  void ShowDesktopAgain(){
   partialHide=null;hidden=false;pureWallpaperActive=false;
   if(tray!=null){RestoreDesktopIconsIfNeeded();Rebuild();RefreshTray();}
   if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();
  }

  internal void ExecuteBlankDesktopHideToggle(){
   if(exiting||editing||Layout==null)return;
   if(partialHide!=null){ShowDesktopAgain();return;}
   if(pureWallpaperActive){
    TogglePureWallpaper();
    return;
   }
   if(hidden){
    ToggleHidden();
    return;
   }
   var mode=Layout.DoubleClickDesktopHideMode;
   if(mode=="zones"){ToggleHidden();return;}
   if(mode=="pure"){TogglePureWallpaper();return;}
   try{if(tray!=null)StartupGuard.HideShellForPureWallpaper(false);}
   catch(Exception ex){SetStatus(ex.Message);return;}
   partialHide=mode;
   if(mode=="both"){
    hidden=true;
    foreach(var overlay in Overlays)overlay.Hide();
    if(Capsules!=null)Capsules.SetVisible(false);
   }
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.SyncHiddenState();
  }

  internal bool CanReplace(IEnumerable<Zone> next){
   if(!LayoutHistory.OrphansArchive(Layout,new Layout{Zones=next.ToList()},Ledger))return true;
   string msg=Ui.Text("此操作会断开仍有归档的胶囊。请先通过托盘的文件安全中心核对并放回文件。","This would disconnect archived items. Review and return them in File safety first.");
   SetStatus(msg);if(tray!=null)MessageBox.Show(msg,Ui.Text("保护归档","Archive protection"));
   return false;
  }
  internal void ApplyProfile(LayoutProfile profile){
   if(profile==null||!CanReplace(profile.Zones))return;
   PushUndo();
   Layout.Zones=Layout.CloneZones(profile.Zones,false);
   Layout.Normalize();
   SelectSingle(Layout.Zones.FirstOrDefault());
   bool reveal=hidden||partialHide!=null;
   Save();
   if(reveal)ShowDesktopAgain();else Rebuild();
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
  }

  internal void RefreshTray(){
   if(tray==null)return;
   if(Notes!=null){Notes.Translate();Notes.SetVisible(!hidden);}
   var previous=tray.ContextMenuStrip;
   var menu=new ContextMenuStrip();
   menu.Items.Add(Ui.Text("打开设置","Open settings"),null,delegate{OpenEditor();});
   if(partialHide!=null)menu.Items.Add(Ui.Text("恢复桌面图标","Restore desktop icons"),null,delegate{ShowDesktopAgain();});
   menu.Items.Add(Ui.Text("新建便签","New sticky note"),null,delegate{NewNote();});
   menu.Items.Add(Ui.Text("找回便签","Bring notes forward"),null,delegate{
    if(hidden)ShowDesktopAgain();
    if(Notes.Windows.Count==0)NewNote();
    else{Notes.KeepOnScreen();foreach(var note in Notes.Windows){note.Show();note.BringToFront();note.Activate();}}
   });
   menu.Items.Add(Ui.Text("文件安全中心…","File safety…"),null,delegate{ArchiveSafety.Show(null,Ledger,this);});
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
  void SessionEnding(object sender,Microsoft.Win32.SessionEndingEventArgs e){if(Notes!=null)Notes.Flush();RestoreDesktopIconsIfNeeded();Save();}

  internal void Rebuild(bool snap=false){
   var previous=Overlays.ToArray();
   Overlays.Clear();
   try{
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
    if(Capsules!=null)Capsules.Rebuild(!hidden&&!pureWallpaperActive);
    hostMissing=false;
    SetStatus(Ui.Text("就绪","Ready"));
    WriteDiagnostics();
   }catch(Exception e){
    hostMissing=true;
    foreach(var o in Overlays)o.Hide();
    if(Capsules!=null)Capsules.SetVisible(false);
    Log(e.ToString());
    SetStatus(Ui.Text("桌面层挂载失败：","Could not attach: ")+e.Message);
   }
   }finally{foreach(var o in previous)o.Dispose();}
  }

  internal void Render(){
   renderTimer.Stop();
   if(hidden||exiting)return;
   foreach(var o in Overlays){
    try{o.Render();}
    catch(Exception e){hostMissing=true;Log(e.ToString());SetStatus(Ui.Text("绘制失败：","Render failed: ")+e.Message);}
   }
   if(!editing&&Capsules!=null)Capsules.RenderAll();
  }

  internal void Save(){
   saveTimer.Stop();
   try{
    if(store==null)return;
    if(Layout.AutoMonitorProfile)Layout.RememberMonitorLayout(screens);
    if(History!=null)try{History.BeforeChange(store.FileName,Layout,DateTime.UtcNow);}catch(Exception problem){Log(problem.Message);}
    store.Save(Layout);
    SetStatus(Ui.Text("已保存","Saved"));
   }catch(Exception e){
    Log(e.ToString());
    SetStatus(Ui.Text("保存失败：","Save failed: ")+e.Message);
   }
  }

  internal void ScheduleSave(){saveTimer.Stop();saveTimer.Start();}
  internal void ScheduleRender(){if(tray!=null&&!renderTimer.Enabled)renderTimer.Start();}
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
   trimTimer.Stop();
   bool reuse=Editor!=null&&!Editor.IsDisposed;
   var ed=EnsureEditor();
   if(!ed.Visible){if(reuse)ed.RefreshAll();ed.Show();}
   if(ed.WindowState==FormWindowState.Minimized)Native.ShowWindow(ed.Handle,9);
   ed.Activate();
  }

  internal void StartEdit(){
   if(editing)return;
   if(Overlays.Count==0&&!hidden){OpenEditor();return;}
   Metrics=DesktopMetrics.Read();
   if(hidden||partialHide!=null)ShowDesktopAgain();
   if(Editor!=null&&!Editor.IsDisposed)Editor.Hide();
   Native.ShowDesktop();
   var editOverlays=new List<Overlay>();
   try{
    foreach(var live in Overlays){
     var overlay=new Overlay(this,live.Display);
     editOverlays.Add(overlay);
     overlay.BeginEdit();
    }
   }catch(Exception error){
    foreach(var overlay in editOverlays)overlay.Dispose();
    Log(error.ToString());
    SetStatus(Ui.Text("无法进入桌面编辑模式。","Could not enter desktop edit mode."));
    return;
   }
   foreach(var overlay in Overlays)overlay.Dispose();
   Overlays.Clear();
   Overlays.AddRange(editOverlays);
   editing=true;
   if(Capsules!=null)Capsules.SetVisible(false);
  }

  internal void FinishEdit(){editing=false;Rebuild();Save();ScheduleTrim();}

  internal void NotifyCapsuleStateChanged(Zone z){
   if(Capsules!=null)Capsules.NotifyStateChanged(z);
   ScheduleSave();
  }

  internal bool ConvertZoneToPortalInteractive(Zone z,IWin32Window owner=null){
   if(z==null)return false;
   if(editing)FinishEdit();
   var scr=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==z.ScreenName)??Screen.PrimaryScreen;
   string defaultDir=string.IsNullOrWhiteSpace(z.FolderPath)
    ?IconLedgerStore.DefaultPortalFolderForZone(z)
    :z.FolderPath;
   if(string.IsNullOrWhiteSpace(defaultDir)){
    using(var picker=new FolderBrowserDialog{Description=Ui.Text("文档目录不可用，请选择独立的个人归档文件夹。","Documents is unavailable. Choose a personal archive folder.")}){
     if(picker.ShowDialog(owner)!=DialogResult.OK)return false;defaultDir=picker.SelectedPath;
    }
   }
   var found=DesktopShellCatalog.CaptureZoneItems(z,scr);
   var movable=found.Where(it=>it.CanMoveToPortal).ToList();
   var skipped=found.Where(it=>!it.CanMoveToPortal).ToList();
   int publicCount=movable.Count(it=>it.IsPublicDesktop);

   var msg=new StringBuilder();
   msg.AppendLine(Ui.Format("将分区「{0}」转为可折叠文件夹胶囊：","Convert zone \"{0}\" into a collapsible folder capsule:",z.Name));
   msg.AppendLine();
   msg.AppendLine(Ui.Text("默认归档目录：","Archive folder:")+" "+defaultDir);
   msg.AppendLine(Ui.Format("检测到框内共有 {0} 个桌面项目（其中可归档 {1} 项，含公共桌面 {2} 项）：","Detected {0} desktop items inside this zone ({1} movable, including {2} from Public Desktop):",found.Count,movable.Count,publicCount));
   for(int i=0;i<Math.Min(6,movable.Count);i++)msg.AppendLine("  • "+movable[i].DisplayName);
   if(movable.Count>6)msg.AppendLine(Ui.Format("  … 等共 {0} 项","  … ({0} items total)",movable.Count));
   if(publicCount>0){
    msg.AppendLine();
    msg.AppendLine(Ui.Text("提示：涉及系统「公共桌面」的项目在移动或日后还原时，如目录权限受限，Windows 可能会弹出一次管理员确认（UAC）。","Note: Public Desktop items may trigger a Windows administrator prompt (UAC) when moving or restoring."));
   }
   if(skipped.Count>0){
    msg.AppendLine();
    msg.AppendLine(Ui.Format("以下 {0} 项系统虚拟图标（如此电脑/回收站等）将原样保留在桌面（不会移动）：","The following {0} virtual system items will stay untouched on desktop:",skipped.Count));
    for(int i=0;i<Math.Min(4,skipped.Count);i++)msg.AppendLine("  - "+skipped[i].DisplayName);
   }
   msg.AppendLine();
   msg.AppendLine(Ui.Text("• 点击「是」：自动建立目录、写入坐标账本并将可归档图标收编后折叠为 38px 标题胶囊条（随时可一键放回原桌面坐标）。\n• 点击「否」：仅绑定该目录为文件夹胶囊，不移动现有桌面图标。\n• 点击「取消」：不做任何修改。",
    "• Yes: Archive movable icons into the folder and collapse into a 38px pill.\n• No: Bind this folder as a portal capsule without moving existing desktop icons.\n• Cancel: Abort."));
   msg.AppendLine(Ui.Text("撤销只调整布局。放回文件请使用「还原为常规桌面框」。","Undo changes the layout. To return the files, use Restore to Background Frame."));

   var res=MessageBox.Show(owner,msg.ToString(),Ui.Text("收编为文件夹胶囊","Archive Zone into Folder Capsule"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
   if(res==DialogResult.Cancel)return false;

   string reason;
   if(!ArchiveSafety.AllowDestination(defaultDir,out reason)){
    MessageBox.Show(owner,reason,Ui.Text("目录安全校验","Folder Safety Check"));
    return false;
   }
   PushUndo();
   try{
    if(!Directory.Exists(defaultDir))Directory.CreateDirectory(defaultDir);
   }catch(Exception ex){
    MessageBox.Show(owner,Ui.Text("无法创建归档目录：\n","Could not create folder:\n")+ex.Message,Ui.Text("桌面分区","DesktopZones"));
    return false;
   }

   IntPtr ownerHwnd=owner!=null?owner.Handle:(Editor!=null&&!Editor.IsDisposed?Editor.Handle:IntPtr.Zero);
   int movedCount=0, skipCount=0;
   if(res==DialogResult.Yes&&movable.Count>0){
    string err;
    movedCount=Ledger.ArchiveItemsIntoFolder(z,movable,defaultDir,ownerHwnd,out skipCount,out err);
    if(err!=null){
     MessageBox.Show(owner,
      Ui.Format("部分或全部文件未能收编（已成功 {0} 项）：\n{1}","Some or all items could not be archived ({0} moved):\n{1}",movedCount,err),
      Ui.Text("桌面分区","DesktopZones"));
    }
   }

   z.ZoneMode=ZoneModes.Portal;
   z.FolderPath=defaultDir;
   if(string.IsNullOrWhiteSpace(z.CapsuleStyle))z.CapsuleStyle=CapsuleStyles.Pill;
   z.Collapsed=true;
   z.Normalize();
   Save();
   Rebuild();
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
   SetStatus(res==DialogResult.Yes
    ?Ui.Format("已归档 {0} 项并收起为文件夹胶囊","Archived {0} item(s) into folder capsule",movedCount)
    :Ui.Text("已转为文件夹胶囊（未移动桌面文件）","Converted to folder capsule"));
   return true;
  }

  internal bool RestorePortalToFrameInteractive(Zone z,IWin32Window owner=null){
   if(z==null)return false;
   if(editing)FinishEdit();
   var doc=Ledger.Read();
   if(Ledger.Warning!=null){MessageBox.Show(owner,Ledger.Warning);return false;}
   int archivedCount=doc.Entries.Count(e=>e!=null&&e.WasMoved&&e.ZoneId==z.Id);
   bool restoreFiles=false;
   if(archivedCount>0){
    var ans=MessageBox.Show(owner,
     Ui.Format("检测到该胶囊中记录了 {0} 个已归档项目。\n\n是否将它们放回原始目录？已记录的桌面坐标也会尝试还原。\n（选「否」会保留文件在归档目录中。）",
      "Found {0} archived item(s) in this capsule.\n\nReturn them to their original folders and try restoring any recorded desktop positions?\n(Choose No to keep files in the archive.)",archivedCount),
     Ui.Text("还原为常规桌面框","Restore to Background Frame"),
     MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
    if(ans==DialogResult.Cancel)return false;
    restoreFiles=(ans==DialogResult.Yes);
   }

   IntPtr ownerHwnd=owner!=null?owner.Handle:(Editor!=null&&!Editor.IsDisposed?Editor.Handle:IntPtr.Zero);
   int restoredCount=0;
   if(restoreFiles){
    string err;
    restoredCount=RestorePortalFiles(z,ownerHwnd,out err);
    if(err!=null){
     MessageBox.Show(owner,Ui.Text("部分文件还原失败：\n","Partial restore error:\n")+err,Ui.Text("桌面分区","DesktopZones"));
     return false;
    }
   }
   PushUndo();
   z.ZoneMode=ZoneModes.Frame;
   z.Collapsed=false;
   z.Normalize();
   Save();
   Rebuild();
   RefreshTray();
   if(Editor!=null&&!Editor.IsDisposed)Editor.RefreshAll();
   SetStatus(restoreFiles
    ?Ui.Format("已还原为常规框并放回 {0} 个项目","Reverted the frame and returned {0} item(s)",restoredCount)
    :Ui.Text("已还原为常规桌面框","Reverted to background frame"));
   return true;
  }

  internal int RestorePortalFiles(Zone z,IntPtr owner,out string error,string onlyPath=null){
   List<IconRestoreTarget> pending;
   int restored;
   bool monitoring=Inbox!=null&&Inbox.Running;
   if(monitoring)Inbox.Stop();
   try{restored=Ledger.RestoreArchivedItems(z.Id,owner,out pending,out error,onlyPath);}
   finally{if(monitoring)Inbox.Start();}
   if(pending.Count>0)ScheduleIconRestore(pending);
   return restored;
  }

  internal void CaptureLiveWallpaper(Action onDone=null){
   if(editing)FinishEdit();
   bool editorWasVisible=(Editor!=null&&!Editor.IsDisposed&&Editor.Visible);
   if(editorWasVisible)Editor.Hide();
   foreach(var o in Overlays)o.Hide();
   if(Capsules!=null)Capsules.SetVisible(false);
   bool hidIcons=false;
   if(Native.AreDesktopIconsVisible()){Native.SetDesktopIconsVisible(false);hidIcons=true;}
   Native.ShowDesktop();
   var timer=new System.Windows.Forms.Timer{Interval=380};
   timer.Tick+=delegate{
    timer.Stop();timer.Dispose();
    try{
     string cacheDir=StartupGuard.Data(".");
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
      b.Save(StartupGuard.Data("desktop-check.png"),ImageFormat.Png);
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

  internal void TrayTip(string text){if(tray!=null)tray.ShowBalloonTip(3500,Ui.Text("桌面分区","DesktopZones"),text,ToolTipIcon.Info);}
  internal void Log(string text){try{File.AppendAllText(StartupGuard.Data("errors.log"),DateTime.Now.ToString("s")+" "+text+Environment.NewLine,Encoding.UTF8);}catch{}}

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
   File.WriteAllText(StartupGuard.Data("diagnostics.txt"),b.ToString(),Encoding.UTF8);
   File.WriteAllText(StartupGuard.Data("grid-calibration.txt"),Metrics.Calibration??"Calibration unavailable",Encoding.UTF8);
  }

  internal void Exit(){
   if(exiting)return;
   if(Notes!=null&&!Notes.Flush()&&MessageBox.Show(Ui.Text("便签未能保存。仍要退出吗？","Notes not saved. Exit anyway?"),"DesktopZones",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   exiting=true;
   if(Notes!=null){Notes.Dispose();Notes=null;}
   if(Inbox!=null)Inbox.Stop();
   Save();
   File.WriteAllText(StartupGuard.ExitMarker,DateTime.UtcNow.ToString("o"));
   taskbarDebounce.Stop();taskbarDebounce.Dispose();
   watch.Stop();saveTimer.Stop();renderTimer.Stop();dpiTimer.Stop();trimTimer.Stop();iconRestoreTimer.Stop();
   pendingIconRestores.Clear();
   if(flashTimer!=null){flashTimer.Stop();flashTimer.Dispose();flashTimer=null;}
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=OnDisplaySettingsChanged;
   Microsoft.Win32.SystemEvents.SessionEnding-=SessionEnding;
   for(int id=1;id<=6;id++)Native.UnregisterHotKey(receiver.Handle,id);
   if(blankMouseHook!=IntPtr.Zero){Native.UnhookWindowsHookEx(blankMouseHook);blankMouseHook=IntPtr.Zero;}
   RestoreDesktopIconsIfNeeded();
   tray.Visible=false;tray.Dispose();
   foreach(var o in Overlays)o.Dispose();
   if(Capsules!=null){Capsules.Dispose();Capsules=null;}
   if(Editor!=null&&!Editor.IsDisposed)Editor.Dispose();
   Effects.ClearWallpaperCache();
   try{TaskbarManager.Shutdown();}catch(Exception error){Log(error.ToString());}
   receiver.Dispose();watch.Dispose();saveTimer.Dispose();renderTimer.Dispose();dpiTimer.Dispose();trimTimer.Dispose();iconRestoreTimer.Dispose();
   ExitThread();
  }

  internal void ScheduleIconRestore(IEnumerable<IconRestoreTarget> targets){
   if(targets==null)return;
   foreach(var t in targets)if(t!=null)pendingIconRestores.Add(t);
   iconRestoreAttempts=0;
   iconRestoreTimer.Stop();
   iconRestoreTimer.Start();
  }

  void OnIconRestoreTick(object sender,EventArgs e){
   if(exiting||pendingIconRestores.Count==0){
    iconRestoreTimer.Stop();
    return;
   }
   iconRestoreAttempts++;
   int matched;
   bool autoArrange;
   DesktopShellCatalog.TrySetDesktopIconPositions(pendingIconRestores,out matched,out autoArrange);
   if(autoArrange){
    pendingIconRestores.Clear();
    iconRestoreTimer.Stop();
    var message=Ui.Text("文件已放回。桌面开启了「自动排列图标」，原图标位置未恢复。可通过右键桌面 → 查看关闭该选项。",
     "Files were returned. Auto arrange icons is on, so their desktop positions were skipped. You can turn it off under Desktop > View.");
    SetStatus(message);
    if(tray!=null)TrayTip(message);
    return;
   }
   foreach(var t in pendingIconRestores){
    if(t.MatchedOnce)t.AppliedPasses++;
   }
   // Keep each item for 2 confirmation passes after appearing so Explorer's late layout wave cannot override it
   pendingIconRestores.RemoveAll(t=>t.AppliedPasses>=2);
   if(pendingIconRestores.Count==0||iconRestoreAttempts>=16){
    pendingIconRestores.Clear();
    iconRestoreTimer.Stop();
   }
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
    if(args.Contains("--metrics")){File.WriteAllText(StartupGuard.Data("metrics.txt"),DesktopMetrics.Read().ToString());return;}
    if(args.Contains("--startup-check")||args.Contains("--guard-demo")){StartupGuard.Run(args.Contains("--guard-demo"));return;}
    if(args.Contains("--request-exit")){Native.PostMessage(Native.FindWindow(null,StartupGuard.ReceiverTitle),0x8006,IntPtr.Zero,IntPtr.Zero);return;}
    StartupGuard.Trace("launch background="+args.Contains("--background"));
    bool created;
    using(var mutex=new Mutex(true,"Local\\DesktopZones.Session.v1",out created)){
     if(args.Contains("--review-uninstall")||args.Contains("--file-safety")){
      Environment.ExitCode=3;
      if(!created){MessageBox.Show(Ui.Text("请先从托盘退出 DesktopZones。","Exit DesktopZones from the tray first."));return;}
      if(args.Contains("--review-uninstall")){if(ArchiveSafety.ReviewUninstall())Environment.ExitCode=0;}
      else{ArchiveSafety.Show(null,new IconLedgerStore(StartupGuard.Data("icon-ledger.json")),null);Environment.ExitCode=0;}
      return;
     }
     if(!created){
      StartupGuard.Trace("existing instance");
      var control=Native.FindWindow(null,StartupGuard.ReceiverTitle);
      if(control!=IntPtr.Zero){if(!args.Contains("--background"))Native.PostMessage(control,0x8005,IntPtr.Zero,IntPtr.Zero);}
      else if(!args.Contains("--background"))MessageBox.Show(Ui.Text("旧版桌面分区仍在运行，请先从托盘退出旧版后再启动。","An older DesktopZones instance is running. Exit it from the tray and try again."),Ui.Text("桌面分区","DesktopZones"));
      return;
     }
     Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
     Application.ThreadException+=delegate(object s,ThreadExceptionEventArgs e){
      StartupGuard.RestorePureWallpaper();
      StartupGuard.LogError("fatal.log",e.Exception);
      MessageBox.Show(Ui.Text("发生错误，请重启程序：\n","An error occurred. Please restart the app:\n")+e.Exception.Message,Ui.Text("桌面分区","DesktopZones"));
     };
     Application.Run(new Controller(args.Contains("--background")));
    }
   }catch(Exception e){
    Environment.ExitCode=1;
    StartupGuard.Trace("startup failed: "+e);
    StartupGuard.LogError("startup-error.txt",e);
    if(!args.Contains("--background"))MessageBox.Show(Ui.Text("无法启动桌面分区：\n","Could not start DesktopZones:\n")+e.Message,Ui.Text("桌面分区","DesktopZones"));
   }
  }
 }
}
