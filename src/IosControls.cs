using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DesktopZones {
 internal static class IosTheme {
  // Calm, airy modern light palette calibrated to the reference Settings design
  internal static readonly Color CanvasBg      = Color.FromArgb(255,255,255); // Pure crisp white main pane
  internal static readonly Color SidebarBg     = Color.FromArgb(244,244,246); // Soft neutral stone sidebar
  internal static readonly Color CardBg        = Color.FromArgb(255,255,255); // White card
  internal static readonly Color CardHover     = Color.FromArgb(250,250,252);
  internal static readonly Color Separator     = Color.FromArgb(240,240,244); // Whisper hairline divider
  internal static readonly Color Border        = Color.FromArgb(232,232,237); // Delicate 1px card border
  internal static readonly Color WindowBorder  = Color.FromArgb(218,218,224);
  internal static readonly Color TextPrimary   = Color.FromArgb(24,24,27);    // Deep neutral charcoal ink
  internal static readonly Color TextSecondary = Color.FromArgb(113,113,122); // Muted zinc secondary
  internal static readonly Color TextMuted     = Color.FromArgb(156,156,166); // Quiet caption / group header
  internal static readonly Color Accent        = Color.FromArgb(47,111,237);  // Restrained slate-blue accent
  internal static readonly Color AccentHover   = Color.FromArgb(37,96,216);
  internal static readonly Color SelectTint    = Color.FromArgb(238,243,251); // Whisper ice-blue selected card fill
  internal static readonly Color SelectBorder  = Color.FromArgb(176,198,234); // Soft blue selected card border
  internal static readonly Color SidebarActive = Color.FromArgb(228,228,232); // Quiet neutral gray active nav pill
  internal static readonly Color SidebarHover  = Color.FromArgb(235,235,239);
  internal static readonly Color PillBg        = Color.FromArgb(241,241,244); // Soft control capsule / dropdown bg
  internal static readonly Color PillHover     = Color.FromArgb(232,232,237);
  internal static readonly Color TrackOff      = Color.FromArgb(220,220,226);
  internal static readonly Color Red           = Color.FromArgb(220,56,48);
  internal static readonly Color RedBg         = Color.FromArgb(254,244,244);
  internal static readonly Color RedBorder     = Color.FromArgb(250,218,216);

  // Compatibility aliases
  internal static readonly Color Blue          = Accent;
  internal static readonly Color BlueHover     = AccentHover;
  internal static readonly Color Green         = Accent;

  internal static float DpiScale=1f;
  internal static int S(float px){return Math.Max(1,(int)Math.Round(px*DpiScale));}
  internal static float Sf(float px){return px*DpiScale;}
  internal static Font F(float logicalPx,FontStyle style=FontStyle.Regular){
   return new Font("Microsoft YaHei UI",Math.Max(9f,logicalPx*DpiScale),style,GraphicsUnit.Pixel);
  }

  internal static GraphicsPath RoundedRect(RectangleF r,float radius){
   var p=new GraphicsPath();
   float d=Math.Min(radius*2f,Math.Min(r.Width,r.Height));
   if(d<1f){p.AddRectangle(r);return p;}
   p.AddArc(r.X,r.Y,d,d,180,90);
   p.AddArc(r.Right-d,r.Y,d,d,270,90);
   p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
   p.AddArc(r.X,r.Bottom-d,d,d,90,90);
   p.CloseFigure();
   return p;
  }
 }

 internal class IosCard:Panel {
  internal float CornerRadius=12f;
  internal IosCard(){
   BackColor=IosTheme.CanvasBg;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
  }
  protected override CreateParams CreateParams {
   get{
    var p=base.CreateParams;
    p.Style|=0x02000000; // WS_CLIPCHILDREN: never overpaint child controls
    return p;
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   using(var bg=new SolidBrush(Parent!=null?Parent.BackColor:IosTheme.CanvasBg))e.Graphics.FillRectangle(bg,ClientRectangle);
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var path=IosTheme.RoundedRect(rect,IosTheme.Sf(CornerRadius))){
    using(var fill=new SolidBrush(IosTheme.CardBg))e.Graphics.FillPath(fill,path);
    using(var pen=new Pen(IosTheme.Border,1f))e.Graphics.DrawPath(pen,path);
   }
  }
 }

 internal class IosSwitch:Control {
  bool isChecked;
  internal event EventHandler CheckedChanged;
  internal bool Checked {
   get{return isChecked;}
   set{if(isChecked==value)return;isChecked=value;Invalidate();if(CheckedChanged!=null)CheckedChanged(this,EventArgs.Empty);}
  }
  internal void SetQuiet(bool value){if(isChecked==value)return;isChecked=value;Invalidate();}
  internal IosSwitch(){
   Size=new Size(IosTheme.S(38),IosTheme.S(22));
   Cursor=Cursors.Hand;
   TabStop=true;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnClick(EventArgs e){base.OnClick(e);if(Enabled)Checked=!Checked;}
  protected override void OnKeyDown(KeyEventArgs e){
   base.OnKeyDown(e);
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){Checked=!Checked;e.Handled=true;}
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   float h=Height-2f, w=Width-2f;
   var track=new RectangleF(1f,1f,w,h);
   Color trackCol=!Enabled?(isChecked?Color.FromArgb(165,198,248):Color.FromArgb(232,232,236)):isChecked?IosTheme.Accent:IosTheme.TrackOff;
   using(var tp=IosTheme.RoundedRect(track,h/2f))
   using(var tb=new SolidBrush(trackCol))g.FillPath(tb,tp);

   float pad=Math.Max(2f,IosTheme.Sf(2.2f)), knob=h-pad*2f;
   float kx=isChecked?(track.Right-pad-knob):(track.Left+pad);
   float ky=track.Top+pad;
   using(var sh=new SolidBrush(Color.FromArgb(Enabled?26:12,0,0,0)))g.FillEllipse(sh,kx,ky+1f,knob,knob);
   using(var kb=new SolidBrush(Color.White))g.FillEllipse(kb,kx,ky,knob,knob);
   using(var kp=new Pen(Color.FromArgb(18,0,0,0),0.8f))g.DrawEllipse(kp,kx,ky,knob,knob);
  }
 }

 internal class IosSlider:Control {
  int min=0, max=100, val=0;
  bool dragging;
  internal event EventHandler ValueChanged;
  internal event EventHandler DragStarted;
  internal event EventHandler DragEnded;
  internal int Minimum {get{return min;} set{min=value;if(val<min)val=min;Invalidate();}}
  internal int Maximum {get{return max;} set{max=value;if(val>max)val=max;Invalidate();}}
  internal int Value {
   get{return val;}
   set{
    int clamped=Math.Max(min,Math.Min(max,value));
    if(val==clamped)return;
    val=clamped;Invalidate();
    if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);
   }
  }
  internal void SetQuiet(int value){
   int clamped=Math.Max(min,Math.Min(max,value));
   if(val==clamped)return;
   val=clamped;Invalidate();
  }
  internal IosSlider(){
   Size=new Size(IosTheme.S(160),IosTheme.S(24));
   Cursor=Cursors.Hand;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  void UpdateFromX(int mouseX){
   if(!Enabled||max<=min)return;
   float knob=IosTheme.Sf(14f), pad=knob/2f+2f;
   float span=Math.Max(1f,Width-pad*2f);
   double ratio=Math.Max(0,Math.Min(1,(mouseX-pad)/span));
   Value=min+(int)Math.Round(ratio*(max-min),MidpointRounding.AwayFromZero);
  }
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(!Enabled||e.Button!=MouseButtons.Left)return;dragging=true;Capture=true;if(DragStarted!=null)DragStarted(this,EventArgs.Empty);UpdateFromX(e.X);}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging)UpdateFromX(e.X);}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(dragging){dragging=false;Capture=false;if(DragEnded!=null)DragEnded(this,EventArgs.Empty);}}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   float knob=Math.Min(IosTheme.Sf(14.5f),Height-4f);
   float pad=knob/2f+2f;
   float trackH=Math.Max(3f,IosTheme.Sf(3.5f));
   float trackY=(Height-trackH)/2f;
   float span=Math.Max(1f,Width-pad*2f);
   float ratio=max>min?(float)(val-min)/(max-min):0f;
   float cx=pad+span*ratio;

   var bgRect=new RectangleF(pad,trackY,span,trackH);
   using(var bp=IosTheme.RoundedRect(bgRect,trackH/2f))
   using(var bb=new SolidBrush(Color.FromArgb(228,228,234)))g.FillPath(bb,bp);

   if(cx>pad){
    var fgRect=new RectangleF(pad,trackY,Math.Max(trackH,cx-pad),trackH);
    using(var fp=IosTheme.RoundedRect(fgRect,trackH/2f))
    using(var fb=new SolidBrush(Enabled?IosTheme.Accent:IosTheme.TrackOff))g.FillPath(fb,fp);
   }

   float kx=cx-knob/2f, ky=(Height-knob)/2f;
   using(var sh=new SolidBrush(Color.FromArgb(Enabled?30:12,0,0,0)))g.FillEllipse(sh,kx,ky+1f,knob,knob);
   using(var kb=new SolidBrush(Color.White))g.FillEllipse(kb,kx,ky,knob,knob);
   using(var kp=new Pen(Color.FromArgb(Enabled?42:22,0,0,0),1f))g.DrawEllipse(kp,kx,ky,knob,knob);
  }
 }

 internal enum IosButtonKind { Primary, Secondary, Danger, Ghost }

 internal class IosButton:Control {
  IosButtonKind kind=IosButtonKind.Secondary;
  internal IosButtonKind Kind {get{return kind;} set{if(kind!=value){kind=value;Invalidate();}}}
  internal bool Pill=true;
  bool hovered, pressed;
  internal IosButton(){
   Size=new Size(IosTheme.S(88),IosTheme.S(30));
   Cursor=Cursors.Hand;
   TabStop=true;
   Font=IosTheme.F(12.2f);
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;pressed=false;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
  protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){OnClick(EventArgs.Empty);e.Handled=true;}}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   float rad=Pill?rect.Height/2f:IosTheme.Sf(8f);
   Color bg, fg, border=Color.Transparent;
   if(!Enabled){
    bg=Kind==IosButtonKind.Ghost?Color.Transparent:Color.FromArgb(244,244,246);
    fg=IosTheme.TextMuted;
   }else if(Kind==IosButtonKind.Primary){
    bg=pressed?Color.FromArgb(14,14,17):hovered?Color.FromArgb(46,46,52):IosTheme.TextPrimary;
    fg=Color.White;
   }else if(Kind==IosButtonKind.Danger){
    bg=pressed?Color.FromArgb(252,226,224):hovered?Color.FromArgb(254,236,235):IosTheme.RedBg;
    fg=IosTheme.Red;
    border=IosTheme.RedBorder;
   }else if(Kind==IosButtonKind.Ghost){
    bg=pressed?IosTheme.PillHover:hovered?IosTheme.PillBg:Color.Transparent;
    fg=IosTheme.TextSecondary;
   }else{
    bg=pressed?Color.FromArgb(222,222,228):hovered?IosTheme.PillHover:IosTheme.PillBg;
    fg=IosTheme.TextPrimary;
   }
   if(bg.A>0){
    using(var p=IosTheme.RoundedRect(rect,rad))
    using(var b=new SolidBrush(bg))g.FillPath(b,p);
   }
   if(border.A>0){
    using(var p=IosTheme.RoundedRect(rect,rad))
    using(var pen=new Pen(border,1f))g.DrawPath(pen,p);
   }
   using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   using(var tb=new SolidBrush(fg))g.DrawString(Text,Font,tb,ClientRectangle,sf);
  }
 }

 // Reference-style capsule segmented control (like "Queue | Send Immediately" & "Enter | Ctrl+Enter")
 internal class IosSegment:Control {
  string[] labels=new string[0];
  string[] values=new string[0];
  int index=0;
  internal event EventHandler SelectedIndexChanged;
  internal int SelectedIndex {
   get{return index;}
   set{
    if(labels.Length==0)return;
    int clamped=Math.Max(0,Math.Min(labels.Length-1,value));
    if(index==clamped)return;
    index=clamped;Invalidate();
    if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
   }
  }
  internal string SelectedValue {
   get{return (index>=0&&index<values.Length)?values[index]:"";}
   set{
    for(int i=0;i<values.Length;i++)if(string.Equals(values[i],value,StringComparison.OrdinalIgnoreCase)){SelectedIndex=i;return;}
   }
  }
  internal void SetQuietIndex(int i){
   if(labels.Length==0)return;
   index=Math.Max(0,Math.Min(labels.Length-1,i));
   Invalidate();
  }
  internal void SetQuietValue(string v){
   for(int i=0;i<values.Length;i++)if(string.Equals(values[i],v,StringComparison.OrdinalIgnoreCase)){SetQuietIndex(i);return;}
  }
  internal IosSegment(string[] itemLabels,string[] itemValues){
   labels=itemLabels??new string[0];
   values=itemValues??labels;
   Font=IosTheme.F(12f);
   Height=IosTheme.S(30);
   Cursor=Cursors.Hand;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
   AutoFitWidth();
  }
  internal void AutoFitWidth(){
   int maxSeg=IosTheme.S(46);
   foreach(var s in labels){
    int w=TextRenderer.MeasureText(s??"",Font).Width+IosTheme.S(24);
    if(w>maxSeg)maxSeg=w;
   }
   Width=maxSeg*Math.Max(1,labels.Length)+IosTheme.S(6);
  }
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(!Enabled||labels.Length==0||e.Button!=MouseButtons.Left)return;
   int segW=Math.Max(1,Width/labels.Length);
   SelectedIndex=Math.Max(0,Math.Min(labels.Length-1,e.X/segW));
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var track=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var tp=IosTheme.RoundedRect(track,track.Height/2f))
   using(var tb=new SolidBrush(IosTheme.PillBg))g.FillPath(tb,tp);
   if(labels.Length==0)return;
   float pad=IosTheme.Sf(2.5f);
   float segW=(Width-pad*2f)/labels.Length;
   for(int i=0;i<labels.Length;i++){
    var seg=new RectangleF(pad+i*segW,pad,segW,Height-pad*2f);
    if(i==index){
     using(var sp=IosTheme.RoundedRect(seg,seg.Height/2f)){
      using(var sb=new SolidBrush(Color.White))g.FillPath(sb,sp);
      using(var spen=new Pen(Color.FromArgb(26,0,0,0),0.9f))g.DrawPath(spen,sp);
     }
    }
    using(var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
    using(var fg=new SolidBrush(!Enabled?IosTheme.TextMuted:i==index?IosTheme.TextPrimary:IosTheme.TextSecondary))
     g.DrawString(labels[i],Font,fg,seg,sf);
   }
  }
 }

 // Reference-style quiet dropdown pill (like "Turbo v" / "System default v")
 internal class CleanDropdown:Control {
  readonly List<string> items=new List<string>();
  int selectedIndex=-1;
  bool hovered;
  internal event EventHandler SelectedIndexChanged;
  internal int SelectedIndex {
   get{return selectedIndex;}
   set{
    int clamped=items.Count==0?-1:Math.Max(0,Math.Min(items.Count-1,value));
    if(selectedIndex==clamped)return;
    selectedIndex=clamped;Invalidate();
    if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);
   }
  }
  internal string SelectedItem {get{return (selectedIndex>=0&&selectedIndex<items.Count)?items[selectedIndex]:"";}}
  internal void SetItems(IEnumerable<string> list){
   items.Clear();
   if(list!=null)items.AddRange(list);
   if(selectedIndex>=items.Count)selectedIndex=items.Count-1;
   Invalidate();
  }
  internal void SetQuietIndex(int idx){
   selectedIndex=items.Count==0?-1:Math.Max(0,Math.Min(items.Count-1,idx));
   Invalidate();
  }
  internal void SetQuietText(string text){
   int idx=items.FindIndex(s=>string.Equals(s,text,StringComparison.OrdinalIgnoreCase));
   if(idx<0&&!string.IsNullOrWhiteSpace(text)){items.Insert(0,text);idx=0;}
   SetQuietIndex(idx);
  }
  internal CleanDropdown(int logicalW=150){
   Size=new Size(IosTheme.S(logicalW),IosTheme.S(30));
   Font=IosTheme.F(12f);
   Cursor=Cursors.Hand;
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
  sealed class DropdownPopup:Form {
   readonly List<string> allItems;
   readonly List<int> filteredIndices=new List<int>();
   readonly ListBox listBox;
   readonly TextBox filterBox;
   readonly Action<int> onCommit;
   readonly int initialSelected;
   bool committed;
   int hoverRow=-1;

   internal DropdownPopup(List<string> sourceItems,int selectedIdx,Font font,int minWidth,Action<int> commitCallback){
    allItems=sourceItems;
    initialSelected=selectedIdx;
    onCommit=commitCallback;
    FormBorderStyle=FormBorderStyle.None;
    ShowInTaskbar=false;
    StartPosition=FormStartPosition.Manual;
    TopMost=true;
    BackColor=Color.White;
    Font=font;
    Padding=new Padding(1);

    int rowH=Math.Max(26,IosTheme.S(30));
    bool useSearch=allItems.Count>16;
    int pad=IosTheme.S(6);
    int topY=pad;
    if(useSearch){
     var searchHost=new Panel{Bounds=new Rectangle(pad,topY,minWidth-pad*2,IosTheme.S(28)),BackColor=IosTheme.PillBg};
     filterBox=new TextBox{
      BorderStyle=BorderStyle.None,
      BackColor=IosTheme.PillBg,
      ForeColor=IosTheme.TextPrimary,
      Font=IosTheme.F(12f),
      Bounds=new Rectangle(IosTheme.S(8),IosTheme.S(6),searchHost.Width-IosTheme.S(16),IosTheme.S(18))
     };
     filterBox.TextChanged+=delegate{RebuildFiltered();};
     filterBox.KeyDown+=OnPopupKeyDown;
     searchHost.Controls.Add(filterBox);
     Controls.Add(searchHost);
     topY=searchHost.Bottom+IosTheme.S(4);
    }

    int visRows=Math.Max(1,Math.Min(10,allItems.Count));
    int listH=visRows*rowH;
    listBox=new ListBox{
     BorderStyle=BorderStyle.None,
     DrawMode=DrawMode.OwnerDrawFixed,
     ItemHeight=rowH,
     IntegralHeight=false,
     BackColor=Color.White,
     ForeColor=IosTheme.TextPrimary,
     Font=font,
     Bounds=new Rectangle(1,topY,minWidth-2,listH)
    };
    listBox.DrawItem+=OnDrawItem;
    listBox.MouseMove+=delegate(object s,MouseEventArgs e){
     int r=listBox.IndexFromPoint(e.Location);
     if(r!=hoverRow){hoverRow=r;listBox.Invalidate();}
    };
    listBox.MouseLeave+=delegate{if(hoverRow!=-1){hoverRow=-1;listBox.Invalidate();}};
    listBox.MouseUp+=delegate(object s,MouseEventArgs e){
     if(e.Button!=MouseButtons.Left)return;
     int r=listBox.IndexFromPoint(e.Location);
     if(r>=0&&r<filteredIndices.Count)CommitAndClose(filteredIndices[r]);
    };
    listBox.KeyDown+=OnPopupKeyDown;
    Controls.Add(listBox);

    ClientSize=new Size(minWidth,topY+listH+pad);
    Paint+=delegate(object s,PaintEventArgs e){
     using(var pen=new Pen(IosTheme.Border,1f))
      e.Graphics.DrawRectangle(pen,0,0,ClientSize.Width-1,ClientSize.Height-1);
    };
    RebuildFiltered();
    Deactivate+=delegate{if(!IsDisposed&&!committed)BeginInvoke((Action)delegate{if(!IsDisposed)Close();});};
   }

   protected override void OnShown(EventArgs e){
    base.OnShown(e);
    Native.ApplyRoundedWindow(Handle,true);
    if(filterBox!=null)filterBox.Focus();
    else listBox.Focus();
   }

   void OnPopupKeyDown(object sender,KeyEventArgs e){
    if(e.KeyCode==Keys.Escape){e.Handled=true;Close();return;}
    if(e.KeyCode==Keys.Enter){
     int sel=listBox.SelectedIndex;
     if(sel>=0&&sel<filteredIndices.Count){e.Handled=true;CommitAndClose(filteredIndices[sel]);}
     else if(filteredIndices.Count>0){e.Handled=true;CommitAndClose(filteredIndices[0]);}
     return;
    }
    if(sender==filterBox&&(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up)&&filteredIndices.Count>0){
     e.Handled=true;
     int cur=listBox.SelectedIndex;
     int next=e.KeyCode==Keys.Down?Math.Min(filteredIndices.Count-1,cur+1):Math.Max(0,cur-1);
     listBox.SelectedIndex=next;
    }
   }

   void RebuildFiltered(){
    string q=filterBox!=null?(filterBox.Text??"").Trim():"";
    filteredIndices.Clear();
    listBox.BeginUpdate();
    listBox.Items.Clear();
    int selectRow=-1;
    for(int i=0;i<allItems.Count;i++){
     if(q.Length==0||allItems[i].IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0){
      if(i==initialSelected)selectRow=filteredIndices.Count;
      filteredIndices.Add(i);
      listBox.Items.Add(allItems[i]);
     }
    }
    if(selectRow>=0&&selectRow<listBox.Items.Count)listBox.SelectedIndex=selectRow;
    else if(listBox.Items.Count>0)listBox.SelectedIndex=0;
    listBox.EndUpdate();
   }

   void OnDrawItem(object sender,DrawItemEventArgs e){
    if(e.Index<0||e.Index>=filteredIndices.Count)return;
    int origIdx=filteredIndices[e.Index];
    bool isCurrent=(origIdx==initialSelected);
    bool isActive=(e.Index==hoverRow)||((e.State&DrawItemState.Selected)==DrawItemState.Selected);
    Color bg=isActive?IosTheme.PillBg:Color.White;
    using(var b=new SolidBrush(bg))e.Graphics.FillRectangle(b,e.Bounds);
    e.Graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    if(isCurrent){
     using(var cb=new SolidBrush(IosTheme.Accent))
     using(var cf=IosTheme.F(11.5f,FontStyle.Bold))
      e.Graphics.DrawString("✓",cf,cb,new RectangleF(e.Bounds.X+IosTheme.S(8),e.Bounds.Y,IosTheme.S(16),e.Bounds.Height),
       new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center});
    }
    var tr=new RectangleF(e.Bounds.X+IosTheme.S(26),e.Bounds.Y,Math.Max(20f,e.Bounds.Width-IosTheme.S(34)),e.Bounds.Height);
    using(var tb=new SolidBrush(isCurrent?IosTheme.Accent:IosTheme.TextPrimary))
    using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
     e.Graphics.DrawString(allItems[origIdx],Font,tb,tr,sf);
   }

   void CommitAndClose(int origIdx){
    if(committed)return;
    committed=true;
    Close();
    if(onCommit!=null)onCommit(origIdx);
   }
  }

  DropdownPopup activePopup;
  int lastClosedTick;

  internal void OpenPopup(){OnClick(EventArgs.Empty);}

  protected override void OnClick(EventArgs e){
   base.OnClick(e);
   if(!Enabled||items.Count==0)return;
   if(activePopup!=null&&!activePopup.IsDisposed){
    activePopup.Close();
    activePopup=null;
    lastClosedTick=Environment.TickCount;
    return;
   }
   if(unchecked(Environment.TickCount-lastClosedTick)<180)return;
   int popW=Math.Max(Width,IosTheme.S(220));
   var popup=new DropdownPopup(items,selectedIndex,Font,popW,delegate(int idx){SelectedIndex=idx;});
   activePopup=popup;
   popup.Closed+=delegate{
    if(activePopup==popup)activePopup=null;
    lastClosedTick=Environment.TickCount;
    popup.Dispose();
   };
   var scr=Screen.FromControl(this);
   var pt=PointToScreen(new Point(0,Height+4));
   if(pt.Y+popup.Height>scr.WorkingArea.Bottom){
    int aboveY=PointToScreen(new Point(0,-popup.Height-4)).Y;
    pt.Y=Math.Max(scr.WorkingArea.Top,aboveY);
   }
   pt.X=Math.Max(scr.WorkingArea.Left,Math.Min(scr.WorkingArea.Right-popup.Width,pt.X));
   popup.Location=pt;
   popup.Show(FindForm());
  }

  protected override void Dispose(bool disposing){
   if(disposing&&activePopup!=null&&!activePopup.IsDisposed){
    activePopup.Close();
    activePopup=null;
   }
   base.Dispose(disposing);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var p=IosTheme.RoundedRect(rect,rect.Height/2f))
   using(var b=new SolidBrush(!Enabled?Color.FromArgb(245,245,247):hovered?IosTheme.PillHover:IosTheme.PillBg))g.FillPath(b,p);
   float chevArea=IosTheme.Sf(22f);
   var textRect=new RectangleF(IosTheme.Sf(12f),0,Math.Max(20f,Width-IosTheme.Sf(14f)-chevArea),Height);
   using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   using(var tb=new SolidBrush(Enabled?IosTheme.TextPrimary:IosTheme.TextMuted))
    g.DrawString(SelectedItem,Font,tb,textRect,sf);
   float cx=Width-IosTheme.Sf(13f), cy=Height/2f, cs=IosTheme.Sf(3.2f);
   using(var pen=new Pen(IosTheme.TextSecondary,1.3f)){
    pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
    g.DrawLines(pen,new[]{new PointF(cx-cs,cy-cs*0.45f),new PointF(cx,cy+cs*0.55f),new PointF(cx+cs,cy-cs*0.45f)});
   }
  }
 }

 // Clean quiet pill chip for sticky multi-select zone bar
 internal class IosChip:Control {
  bool selected, hovered;
  internal Color? DotColor;
  internal bool Selected {get{return selected;} set{if(selected==value)return;selected=value;Invalidate();}}
  internal IosChip(){
   Height=IosTheme.S(28);
   Cursor=Cursors.Hand;
   Font=IosTheme.F(12f);
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   Color bg=!Enabled?Color.FromArgb(246,246,248):selected?IosTheme.SelectTint:hovered?IosTheme.PillBg:Color.White;
   Color bd=!Enabled?IosTheme.Separator:selected?IosTheme.SelectBorder:IosTheme.Border;
   Color fg=!Enabled?IosTheme.TextMuted:selected?IosTheme.TextPrimary:IosTheme.TextSecondary;
   using(var p=IosTheme.RoundedRect(rect,rect.Height/2f)){
    using(var b=new SolidBrush(bg))g.FillPath(b,p);
    using(var pen=new Pen(bd,1f))g.DrawPath(pen,p);
   }
   var textRect=new RectangleF(0,0,Width,Height);
   if(DotColor.HasValue){
    float d=IosTheme.Sf(8f), dx=IosTheme.Sf(10f), dy=(Height-d)/2f;
    using(var db=new SolidBrush(DotColor.Value))g.FillEllipse(db,dx,dy,d,d);
    using(var dp=new Pen(Color.FromArgb(55,0,0,0),0.8f))g.DrawEllipse(dp,dx,dy,d,d);
    textRect=new RectangleF(dx+d+IosTheme.Sf(6f),0,Width-(dx+d+IosTheme.Sf(14f)),Height);
   }
   using(var sf=new StringFormat{Alignment=DotColor.HasValue?StringAlignment.Near:StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   using(var tb=new SolidBrush(fg))g.DrawString(Text,Font,tb,textRect,sf);
  }
 }

 // Reference-style minimalist sidebar text item (quiet gray pill on active, zero loud colors)
 internal class IosSidebarItem:Control {
  bool selected, hovered;
  internal bool Selected {get{return selected;} set{if(selected==value)return;selected=value;Invalidate();}}
  internal IosSidebarItem(){
   Height=IosTheme.S(32);
   Cursor=Cursors.Hand;
   Font=IosTheme.F(13f);
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   if(selected){
    using(var p=IosTheme.RoundedRect(rect,IosTheme.Sf(7f)))
    using(var b=new SolidBrush(IosTheme.SidebarActive))g.FillPath(b,p);
   }else if(hovered){
    using(var p=IosTheme.RoundedRect(rect,IosTheme.Sf(7f)))
    using(var b=new SolidBrush(IosTheme.SidebarHover))g.FillPath(b,p);
   }
   var textRect=new RectangleF(IosTheme.Sf(11f),0,Width-IosTheme.Sf(18f),Height);
   using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   using(var fb=new SolidBrush(selected?IosTheme.TextPrimary:Color.FromArgb(52,52,58)))
    g.DrawString(Text,Font,fb,textRect,sf);
  }
 }

 // Reference-style selectable option card (like "Knowledge Work" / "Software Engineering"!)
 internal class SelectableOptionCard:Control {
  bool selected, hovered;
  internal string Subtitle="";
  internal string IconGlyph="";
  internal Color? SwatchFill;
  internal bool Selected {get{return selected;} set{if(selected==value)return;selected=value;Invalidate();}}
  internal SelectableOptionCard(){
   Height=IosTheme.S(76);
   Cursor=Cursors.Hand;
   Font=IosTheme.F(12.5f);
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   Color bg=!Enabled?Color.FromArgb(248,248,250):selected?IosTheme.SelectTint:hovered?IosTheme.CardHover:Color.White;
   Color bd=!Enabled?IosTheme.Separator:selected?IosTheme.SelectBorder:IosTheme.Border;
   using(var p=IosTheme.RoundedRect(rect,IosTheme.Sf(10f))){
    using(var b=new SolidBrush(bg))g.FillPath(b,p);
    using(var pen=new Pen(bd,selected?1.25f:1f))g.DrawPath(pen,p);
   }
   float padX=IosTheme.Sf(13f), curY=IosTheme.Sf(11f);
   if(string.IsNullOrEmpty(Subtitle)){
    // Compact single-line centered layout (swatch on left + bold title)
    float textLeft=padX;
    if(SwatchFill.HasValue){
     float swW=IosTheme.Sf(22f), swH=IosTheme.Sf(15f);
     var sw=new RectangleF(padX,(Height-swH)/2f,swW,swH);
     using(var sp=IosTheme.RoundedRect(sw,IosTheme.Sf(4.5f))){
      using(var wp=new LinearGradientBrush(sw,Color.FromArgb(148,196,245),Color.FromArgb(238,224,218),135f))g.FillPath(wp,sp);
      using(var sb=new SolidBrush(Color.FromArgb(185,SwatchFill.Value)))g.FillPath(sb,sp);
      using(var spen=new Pen(Color.FromArgb(140,255,255,255),0.9f))g.DrawPath(spen,sp);
     }
     textLeft=padX+swW+IosTheme.Sf(9f);
    }
    using(var tf=IosTheme.F(12.5f,FontStyle.Bold))
    using(var tb=new SolidBrush(Enabled?IosTheme.TextPrimary:IosTheme.TextMuted))
    using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
     g.DrawString(Text,tf,tb,new RectangleF(textLeft,0,Width-textLeft-padX,Height),sf);
    }
    return;
   }
   if(SwatchFill.HasValue){
    var sw=new RectangleF(padX,curY,IosTheme.Sf(20f),IosTheme.Sf(14f));
    using(var sp=IosTheme.RoundedRect(sw,IosTheme.Sf(4f))){
     using(var wp=new LinearGradientBrush(sw,Color.FromArgb(88,120,176),Color.FromArgb(146,124,174),135f))g.FillPath(wp,sp);
     using(var sb=new SolidBrush(Color.FromArgb(175,SwatchFill.Value)))g.FillPath(sb,sp);
     using(var spen=new Pen(Color.FromArgb(130,255,255,255),0.9f))g.DrawPath(spen,sp);
    }
    curY+=IosTheme.Sf(20f);
   }
   using(var tf=IosTheme.F(12.5f,FontStyle.Bold))
   using(var tb=new SolidBrush(Enabled?IosTheme.TextPrimary:IosTheme.TextMuted))
   using(var sf=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
    g.DrawString(Text,tf,tb,new RectangleF(padX,curY,Width-padX*2,IosTheme.Sf(18f)),sf);
   }
   if(!string.IsNullOrEmpty(Subtitle)){
    using(var df=IosTheme.F(11f))
    using(var db=new SolidBrush(IosTheme.TextSecondary))
    using(var sf=new StringFormat{Trimming=StringTrimming.EllipsisCharacter}){
     g.DrawString(Subtitle,df,db,new RectangleF(padX,curY+IosTheme.Sf(19f),Width-padX*2,Height-(curY+IosTheme.Sf(24f))),sf);
    }
   }
  }
 }

 internal class IosColorSwatch:Control {
  Color swatch=Color.LightBlue;
  bool hovered;
  internal Color SwatchColor {get{return swatch;} set{swatch=value;Invalidate();}}
  internal IosColorSwatch(){
   Size=new Size(IosTheme.S(96),IosTheme.S(30));
   Cursor=Cursors.Hand;
   Font=IosTheme.F(12f);
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var p=IosTheme.RoundedRect(rect,rect.Height/2f))
   using(var bg=new SolidBrush(!Enabled?Color.FromArgb(245,245,247):hovered?IosTheme.PillHover:IosTheme.PillBg))g.FillPath(bg,p);
   float dot=IosTheme.Sf(13f), dx=IosTheme.Sf(9f), dy=(Height-dot)/2f;
   using(var sb=new SolidBrush(Enabled?swatch:Color.FromArgb(200,200,205)))g.FillEllipse(sb,dx,dy,dot,dot);
   using(var sp=new Pen(Color.FromArgb(55,0,0,0),0.9f))g.DrawEllipse(sp,dx,dy,dot,dot);
   var textRect=new RectangleF(dx+dot+IosTheme.Sf(7f),0,Width-(dx+dot+IosTheme.Sf(12f)),Height);
   using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   using(var tb=new SolidBrush(Enabled?IosTheme.TextPrimary:IosTheme.TextMuted))g.DrawString(Text,Font,tb,textRect,sf);
  }
 }

 // Clean rounded TextBox wrapper (no harsh 1px black Win95 border)
 internal class CleanTextBox:Panel {
  internal readonly TextBox Inner;
  bool focused;
  internal string Placeholder="";
  internal event EventHandler InputChanged;
  internal string InputText {get{return Inner.Text;} set{if(Inner.Text!=value)Inner.Text=value??"";}}
  internal CleanTextBox(int logicalW=220){
   Size=new Size(IosTheme.S(logicalW),IosTheme.S(32));
   BackColor=Color.Transparent;
   DoubleBuffered=true;
   Inner=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(246,246,248),ForeColor=IosTheme.TextPrimary,Font=IosTheme.F(12.2f)};
   Inner.TextChanged+=delegate{if(InputChanged!=null)InputChanged(this,EventArgs.Empty);};
   Inner.GotFocus+=delegate{focused=true;Inner.BackColor=Color.White;Invalidate();};
   Inner.LostFocus+=delegate{focused=false;Inner.BackColor=Color.FromArgb(246,246,248);Invalidate();};
   Controls.Add(Inner);
   Resize+=delegate{PositionInner();};
   PositionInner();
  }
  void PositionInner(){
   int padX=IosTheme.S(11);
   Inner.SetBounds(padX,Math.Max(2,(Height-Inner.Height)/2),Math.Max(20,Width-padX*2),Inner.Height);
  }
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var p=IosTheme.RoundedRect(rect,IosTheme.Sf(8f))){
    using(var bg=new SolidBrush(focused?Color.White:Color.FromArgb(246,246,248)))e.Graphics.FillPath(bg,p);
    using(var pen=new Pen(focused?IosTheme.SelectBorder:IosTheme.Border,focused?1.2f:1f))e.Graphics.DrawPath(pen,p);
   }
  }
 }

 // Clean modern numeric stepper pill (replaces clunky Win95 NumericUpDown; never jumps decimals!)
 internal class StableNumeric:Panel {
  internal event EventHandler Committed;
  readonly TextBox edit;
  decimal min, max, val, inc;
  int decimals;
  bool suppress, focused;
  int hoverBtn; // -1 = minus, 1 = plus, 0 = none

  internal decimal Value {get{return val;} set{SetValueInternal(value,false);}}

  internal StableNumeric(decimal minimum,decimal maximum,int decimalPlaces,decimal increment){
   min=minimum;max=maximum;decimals=decimalPlaces;inc=increment;val=minimum;
   Size=new Size(IosTheme.S(decimalPlaces==0?84:96),IosTheme.S(28));
   BackColor=Color.Transparent;
   DoubleBuffered=true;
   edit=new TextBox{
    BorderStyle=BorderStyle.None,
    TextAlign=HorizontalAlignment.Center,
    BackColor=IosTheme.PillBg,
    ForeColor=IosTheme.TextPrimary,
    Font=IosTheme.F(12f)
   };
   edit.GotFocus+=delegate{focused=true;edit.BackColor=Color.White;Invalidate();};
   edit.LostFocus+=delegate{focused=false;edit.BackColor=IosTheme.PillBg;CommitFromText();Invalidate();};
   edit.KeyDown+=delegate(object s,KeyEventArgs e){
    if(e.KeyCode==Keys.Enter){CommitFromText();e.SuppressKeyPress=true;}
    else if(e.KeyCode==Keys.Up){Step(inc);e.SuppressKeyPress=true;}
    else if(e.KeyCode==Keys.Down){Step(-inc);e.SuppressKeyPress=true;}
   };
   Controls.Add(edit);
   Resize+=delegate{LayoutEdit();};
   LayoutEdit();
   SetQuiet(minimum);
  }

  void LayoutEdit(){
   int btnW=IosTheme.S(22);
   edit.SetBounds(btnW,Math.Max(2,(Height-edit.Height)/2),Math.Max(20,Width-btnW*2),edit.Height);
  }

  internal void SetQuiet(decimal value){SetValueInternal(value,true);}

  void SetValueInternal(decimal value,bool quiet){
   suppress=true;
   try{
    decimal clamped=Math.Max(min,Math.Min(max,Math.Round(value,decimals,MidpointRounding.AwayFromZero)));
    val=clamped;
    string formatted=clamped.ToString("F"+decimals,CultureInfo.CurrentCulture);
    if(edit.Text!=formatted)edit.Text=formatted;
   }finally{suppress=false;}
   if(!quiet&&Committed!=null)Committed(this,EventArgs.Empty);
  }

  void CommitFromText(){
   if(suppress)return;
   decimal parsed;
   if(decimal.TryParse((edit.Text??"").Trim(),NumberStyles.Float,CultureInfo.CurrentCulture,out parsed)
    ||decimal.TryParse((edit.Text??"").Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out parsed)){
    SetValueInternal(parsed,false);
   }else{
    SetQuiet(val);
   }
  }

  void Step(decimal delta){
   if(!Enabled)return;
   SetValueInternal(val+delta,false);
  }

  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   int btnW=IosTheme.S(22);
   int next=e.X<btnW?-1:e.X>Width-btnW?1:0;
   if(next!=hoverBtn){hoverBtn=next;Cursor=next!=0?Cursors.Hand:Cursors.Default;Invalidate();}
  }
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hoverBtn=0;Cursor=Cursors.Default;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(!Enabled||e.Button!=MouseButtons.Left)return;
   int btnW=IosTheme.S(22);
   if(e.X<btnW)Step(-inc);
   else if(e.X>Width-btnW)Step(inc);
  }

  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var p=IosTheme.RoundedRect(rect,IosTheme.Sf(7f))){
    using(var bg=new SolidBrush(focused?Color.White:IosTheme.PillBg))g.FillPath(bg,p);
    using(var pen=new Pen(focused?IosTheme.SelectBorder:IosTheme.Border,1f))g.DrawPath(pen,p);
   }
   float btnW=IosTheme.Sf(22f), cy=Height/2f, arm=IosTheme.Sf(3.5f);
   Color cMinus=!Enabled?IosTheme.TextMuted:hoverBtn==-1?IosTheme.TextPrimary:IosTheme.TextSecondary;
   Color cPlus=!Enabled?IosTheme.TextMuted:hoverBtn==1?IosTheme.TextPrimary:IosTheme.TextSecondary;
   using(var pm=new Pen(cMinus,1.3f)){float cx=btnW/2f;g.DrawLine(pm,cx-arm,cy,cx+arm,cy);}
   using(var pp=new Pen(cPlus,1.3f)){float cx=Width-btnW/2f;g.DrawLine(pp,cx-arm,cy,cx+arm,cy);g.DrawLine(pp,cx,cy-arm,cx,cy+arm);}
  }
 }

 // Reference-style clean grouped zone list row with inline Locate and Fold pills
 internal class IosZoneRow:Control {
  bool selected, hovered, locateHovered, collapseHovered;
  internal Zone ZoneRef;
  internal event EventHandler LocateClicked;
  internal event EventHandler CollapseClicked;
  internal bool Selected {get{return selected;} set{if(selected==value)return;selected=value;Invalidate();}}
  internal bool ShowBottomDivider=true;
  internal IosZoneRow(Zone z){
   ZoneRef=z;
   Height=IosTheme.S(46);
   Cursor=Cursors.Hand;
   Font=IosTheme.F(13f);
   DoubleBuffered=true;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);
   BackColor=Color.Transparent;
  }
  RectangleF LocateRect(){
   float checkR=IosTheme.Sf(16f), checkX=Width-checkR-IosTheme.Sf(16f);
   float lw=IosTheme.Sf(44f), lh=IosTheme.Sf(22f);
   return new RectangleF(checkX-lw-IosTheme.Sf(10f),(Height-lh)/2f,lw,lh);
  }
  RectangleF CollapseRect(){
   if(ZoneRef==null||ZoneRef.ZoneMode!=ZoneModes.Portal)return RectangleF.Empty;
   var loc=LocateRect();
   float cw=IosTheme.Sf(44f), ch=IosTheme.Sf(22f);
   return new RectangleF(loc.Left-cw-IosTheme.Sf(6f),(Height-ch)/2f,cw,ch);
  }
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovered=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=false;locateHovered=false;collapseHovered=false;Invalidate();}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   bool lh=LocateRect().Contains(e.Location);
   var cr=CollapseRect();
   bool ch=!cr.IsEmpty&&cr.Contains(e.Location);
   if(lh!=locateHovered||ch!=collapseHovered){locateHovered=lh;collapseHovered=ch;Invalidate();}
  }
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button==MouseButtons.Left){
    var cr=CollapseRect();
    if(!cr.IsEmpty&&cr.Contains(e.Location)){
     if(CollapseClicked!=null)CollapseClicked(this,EventArgs.Empty);
     return;
    }
    if(LocateRect().Contains(e.Location)){
     if(LocateClicked!=null)LocateClicked(this,EventArgs.Empty);
     return;
    }
   }
   base.OnMouseDown(e);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   if(selected){
    using(var b=new SolidBrush(IosTheme.SelectTint))g.FillRectangle(b,1,0,Width-2,Height);
   }else if(hovered){
    using(var b=new SolidBrush(IosTheme.CardHover))g.FillRectangle(b,1,0,Width-2,Height);
   }
   if(ZoneRef!=null){
    float d=IosTheme.Sf(11f), dx=IosTheme.Sf(16f), dy=(Height-d)/2f;
    using(var sb=new SolidBrush(Color.FromArgb(255,ZoneRef.R,ZoneRef.G,ZoneRef.B)))g.FillEllipse(sb,dx,dy,d,d);
    using(var sp=new Pen(Color.FromArgb(55,0,0,0),0.9f))g.DrawEllipse(sp,dx,dy,d,d);

    string meta=(ZoneRef.ZoneMode==ZoneModes.Portal?(Ui.Text("胶囊 · ","Capsule · ")):"")+ZoneStyles.DisplayName(ZoneRef.Style);
    if(ZoneRef.Locked)meta+=" · "+Ui.Text("已锁定","Locked");
    if(ZoneRef.Hidden)meta+=" · "+Ui.Text("已隐藏","Hidden");

    float checkR=IosTheme.Sf(16f), checkX=Width-checkR-IosTheme.Sf(16f), checkY=(Height-checkR)/2f;
    var locR=LocateRect();
    var colR=CollapseRect();
    float rightEdge=colR.IsEmpty?locR.Left:colR.Left;
    float metaW=IosTheme.Sf(142f);
    var titleRect=new RectangleF(dx+d+IosTheme.Sf(11f),0,Math.Max(60f,rightEdge-metaW-(dx+d+IosTheme.Sf(20f))),Height);
    using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
    using(var tb=new SolidBrush(ZoneRef.Hidden?IosTheme.TextMuted:IosTheme.TextPrimary))
     g.DrawString(ZoneRef.Name,Font,tb,titleRect,sf);

    var metaRect=new RectangleF(rightEdge-metaW-IosTheme.Sf(8f),0,metaW,Height);
    using(var msf=new StringFormat{Alignment=StringAlignment.Far,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
    using(var mf=IosTheme.F(11.3f))
    using(var mb=new SolidBrush(IosTheme.TextMuted))
     g.DrawString(meta,mf,mb,metaRect,msf);

    if(!colR.IsEmpty){
     using(var cp2=IosTheme.RoundedRect(colR,colR.Height/2f))
     using(var cb2=new SolidBrush(collapseHovered?IosTheme.SelectTint:IosTheme.PillBg))g.FillPath(cb2,cp2);
     using(var cf=IosTheme.F(11f))
     using(var ctb=new SolidBrush(IosTheme.Accent))
     using(var csf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
      g.DrawString(ZoneRef.Collapsed?Ui.Text("展开","Open"):Ui.Text("收起","Fold"),cf,ctb,colR,csf);
    }

    // Inline Locate pill button (inspired by ClearDesk Component Manager)
    using(var lp=IosTheme.RoundedRect(locR,locR.Height/2f))
    using(var lb=new SolidBrush(locateHovered?IosTheme.PillHover:IosTheme.PillBg))g.FillPath(lb,lp);
    using(var lf=IosTheme.F(11f))
    using(var ltb=new SolidBrush(locateHovered?IosTheme.TextPrimary:IosTheme.TextSecondary))
    using(var lsf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
     g.DrawString(Ui.Text("定位","Find"),lf,ltb,locR,lsf);

    if(selected){
     using(var cb=new SolidBrush(IosTheme.Accent))g.FillEllipse(cb,checkX,checkY,checkR,checkR);
     using(var cp=new Pen(Color.White,1.6f)){
      cp.StartCap=LineCap.Round;cp.EndCap=LineCap.Round;cp.LineJoin=LineJoin.Round;
      g.DrawLines(cp,new[]{
       new PointF(checkX+checkR*0.26f,checkY+checkR*0.52f),
       new PointF(checkX+checkR*0.44f,checkY+checkR*0.69f),
       new PointF(checkX+checkR*0.75f,checkY+checkR*0.33f)});
     }
    }else{
     using(var cp=new Pen(IosTheme.Border,1.1f))g.DrawEllipse(cp,checkX,checkY,checkR,checkR);
    }
   }
   if(ShowBottomDivider){
    using(var pen=new Pen(IosTheme.Separator,1f))g.DrawLine(pen,IosTheme.S(38),Height-1,Width-IosTheme.S(16),Height-1);
   }
  }
 }

 // Search pill at top-left of sidebar (exact match to reference "Search settings" capsule)
 internal class SidebarSearchBox:Panel {
  internal readonly TextBox Inner;
  readonly string hintText;
  internal event EventHandler QueryChanged;
  internal string Query {get{return (Inner.Text??"").Trim();}}
  internal SidebarSearchBox(string hint){
   hintText=hint??"";
   Height=IosTheme.S(32);
   BackColor=Color.Transparent;
   Cursor=Cursors.IBeam;
   DoubleBuffered=true;
   Inner=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(232,232,236),ForeColor=IosTheme.TextPrimary,Font=IosTheme.F(12.2f),Visible=false};
   Inner.TextChanged+=delegate{if(QueryChanged!=null)QueryChanged(this,EventArgs.Empty);Invalidate();};
   Inner.LostFocus+=delegate{if(string.IsNullOrEmpty(Inner.Text)){Inner.Visible=false;Invalidate();}};
   Controls.Add(Inner);
   Click+=delegate{Inner.Visible=true;Inner.Focus();Invalidate();};
   Resize+=delegate{LayoutInner();};
   LayoutInner();
  }
  void LayoutInner(){
   int left=IosTheme.S(30);
   int y=Math.Max(2,(Height-Inner.Height)/2);
   Inner.SetBounds(left,y,Math.Max(20,Width-left-IosTheme.S(12)),Inner.Height);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   var rect=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
   using(var p=IosTheme.RoundedRect(rect,rect.Height/2f))
   using(var b=new SolidBrush(Color.FromArgb(232,232,236)))g.FillPath(b,p);
   float cx=IosTheme.Sf(15f), cy=Height/2f-IosTheme.Sf(1f), r=IosTheme.Sf(4.2f);
   using(var pen=new Pen(IosTheme.TextMuted,1.3f)){
    g.DrawEllipse(pen,cx-r,cy-r,r*2,r*2);
    g.DrawLine(pen,cx+r*0.72f,cy+r*0.72f,cx+r*1.45f,cy+r*1.45f);
   }
   if(!Inner.Visible&&string.IsNullOrEmpty(Inner.Text)){
    var hr=new RectangleF(IosTheme.Sf(30f),0,Width-IosTheme.Sf(38f),Height);
    using(var f=IosTheme.F(12.2f))
    using(var hb=new SolidBrush(IosTheme.TextMuted))
    using(var sf=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
     g.DrawString(hintText,f,hb,hr,sf);
   }
  }
 }
}
