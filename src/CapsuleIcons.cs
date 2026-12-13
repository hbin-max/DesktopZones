using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DesktopZones {
 internal sealed class CapsuleIconDef {
  internal readonly string Key;
  internal readonly string ZhName;
  internal readonly string EnName;
  internal CapsuleIconDef(string key,string zh,string en){Key=key;ZhName=zh;EnName=en;}
 }

 internal static class CapsuleIcons {
  internal const string DefaultKey="folder";
  internal static readonly CapsuleIconDef[] All=new[]{
   new CapsuleIconDef("folder","文件夹","Folder"),
   new CapsuleIconDef("briefcase","工作台","Work"),
   new CapsuleIconDef("message","通讯气泡","Chat"),
   new CapsuleIconDef("sparkles","AI 灵感","Sparkles"),
   new CapsuleIconDef("grid","应用网格","Grid"),
   new CapsuleIconDef("gamepad","游戏娱乐","Gamepad"),
   new CapsuleIconDef("code","代码开发","Code"),
   new CapsuleIconDef("wrench","工具基建","Tools"),
   new CapsuleIconDef("file","文档资料","Document"),
   new CapsuleIconDef("star","精选收藏","Star")
  };

  internal static string Normalize(string key){
   if(!string.IsNullOrWhiteSpace(key)){
    string k=key.Trim();
    foreach(var def in All){
     if(string.Equals(def.Key,k,StringComparison.OrdinalIgnoreCase))return def.Key;
    }
   }
   return DefaultKey;
  }

  internal static string DisplayName(string key){
   string k=Normalize(key);
   foreach(var def in All){
    if(def.Key==k)return Ui.Text(def.ZhName,def.EnName);
   }
   return Ui.Text("文件夹","Folder");
  }

  // Renders all icons in a unified 24x24 Lucide-inspired minimal rounded-stroke geometry.
  internal static void Draw(Graphics g,string key,RectangleF bounds,Color strokeColor,float dpiScale=1f,float strokeScale=1f){
   if(g==null||bounds.Width<4f||bounds.Height<4f)return;
   string k=Normalize(key);
   float size=Math.Min(bounds.Width,bounds.Height);
   float ox=bounds.X+(bounds.Width-size)*0.5f;
   float oy=bounds.Y+(bounds.Height-size)*0.5f;
   float unit=size/24f;
   float penPx=Math.Max(1.25f,2.0f*unit*strokeScale);

   var st=g.Save();
   var prevJoin=SmoothingMode.AntiAlias;
   g.SmoothingMode=prevJoin;
   g.TranslateTransform(ox,oy);
   g.ScaleTransform(unit,unit);

   using(var pen=new Pen(strokeColor,penPx/unit){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
    if(k=="folder"){
     using(var p=new GraphicsPath()){
      p.AddLines(new[]{
       new PointF(3f,6f),new PointF(3f,18.5f),new PointF(21f,18.5f),
       new PointF(21f,8.5f),new PointF(12f,8.5f),new PointF(10f,6f)
      });
      p.CloseFigure();
      g.DrawPath(pen,p);
     }
    }else if(k=="briefcase"){
     using(var body=RoundedRectF(3f,7f,18f,13f,2.2f))g.DrawPath(pen,body);
     using(var top=new GraphicsPath()){
      top.AddLines(new[]{new PointF(8.5f,7f),new PointF(8.5f,4.5f),new PointF(15.5f,4.5f),new PointF(15.5f,7f)});
      g.DrawPath(pen,top);
     }
     g.DrawLine(pen,3.5f,12.5f,20.5f,12.5f);
    }else if(k=="message"){
     using(var p=new GraphicsPath()){
      p.AddLines(new[]{
       new PointF(4f,5f),new PointF(20f,5f),new PointF(20f,16f),
       new PointF(9.5f,16f),new PointF(5f,20f),new PointF(5f,16f),new PointF(4f,16f)
      });
      p.CloseFigure();
      g.DrawPath(pen,p);
     }
     g.DrawLine(pen,8.5f,10.5f,15.5f,10.5f);
    }else if(k=="sparkles"){
     using(var star=new GraphicsPath()){
      star.AddLines(new[]{
       new PointF(11.5f,3f),new PointF(13.5f,9.5f),new PointF(20f,11.5f),new PointF(13.5f,13.5f),
       new PointF(11.5f,20f),new PointF(9.5f,13.5f),new PointF(3f,11.5f),new PointF(9.5f,9.5f)
      });
      star.CloseFigure();
      g.DrawPath(pen,star);
     }
     g.DrawLine(pen,19f,3.5f,19f,7.5f);
     g.DrawLine(pen,17f,5.5f,21f,5.5f);
    }else if(k=="grid"){
     using(var a=RoundedRectF(3.5f,3.5f,7f,7f,1.5f))g.DrawPath(pen,a);
     using(var b=RoundedRectF(13.5f,3.5f,7f,7f,1.5f))g.DrawPath(pen,b);
     using(var c=RoundedRectF(3.5f,13.5f,7f,7f,1.5f))g.DrawPath(pen,c);
     using(var d=RoundedRectF(13.5f,13.5f,7f,7f,1.5f))g.DrawPath(pen,d);
    }else if(k=="gamepad"){
     using(var body=RoundedRectF(2.5f,6.5f,19f,11f,4.5f))g.DrawPath(pen,body);
     g.DrawLine(pen,6.5f,12f,10.5f,12f);
     g.DrawLine(pen,8.5f,10f,8.5f,14f);
     g.DrawEllipse(pen,14.5f,10f,1.6f,1.6f);
     g.DrawEllipse(pen,17f,12.5f,1.6f,1.6f);
    }else if(k=="code"){
     g.DrawLines(pen,new[]{new PointF(8f,7.5f),new PointF(3.5f,12f),new PointF(8f,16.5f)});
     g.DrawLines(pen,new[]{new PointF(16f,7.5f),new PointF(20.5f,12f),new PointF(16f,16.5f)});
     g.DrawLine(pen,13.5f,6f,10.5f,18f);
    }else if(k=="wrench"){
     g.DrawEllipse(pen,7f,7f,10f,10f);
     g.DrawEllipse(pen,10f,10f,4f,4f);
     g.DrawLine(pen,12f,3f,12f,5.5f);
     g.DrawLine(pen,12f,18.5f,12f,21f);
     g.DrawLine(pen,3f,12f,5.5f,12f);
     g.DrawLine(pen,18.5f,12f,21f,12f);
    }else if(k=="file"){
     using(var p=new GraphicsPath()){
      p.AddLines(new[]{
       new PointF(6f,3f),new PointF(14.5f,3f),new PointF(19f,7.5f),
       new PointF(19f,21f),new PointF(6f,21f)
      });
      p.CloseFigure();
      g.DrawPath(pen,p);
     }
     g.DrawLines(pen,new[]{new PointF(14f,3.2f),new PointF(14f,8f),new PointF(18.8f,8f)});
     g.DrawLine(pen,9.5f,13f,15.5f,13f);
     g.DrawLine(pen,9.5f,16.5f,14f,16.5f);
    }else if(k=="star"){
     using(var s=new GraphicsPath()){
      s.AddLines(new[]{
       new PointF(12f,3f),new PointF(14.8f,8.8f),new PointF(21f,9.7f),
       new PointF(16.5f,14.1f),new PointF(17.6f,20.3f),new PointF(12f,17.3f),
       new PointF(6.4f,20.3f),new PointF(7.5f,14.1f),new PointF(3f,9.7f),
       new PointF(9.2f,8.8f)
      });
      s.CloseFigure();
      g.DrawPath(pen,s);
     }
    }
   }
   g.Restore(st);
  }

  static GraphicsPath RoundedRectF(float x,float y,float w,float h,float r){
   var p=new GraphicsPath();
   float d=Math.Min(r*2f,Math.Min(w,h));
   if(d<0.8f){p.AddRectangle(new RectangleF(x,y,w,h));return p;}
   p.AddArc(x,y,d,d,180,90);
   p.AddArc(x+w-d,y,d,d,270,90);
   p.AddArc(x+w-d,y+h-d,d,d,0,90);
   p.AddArc(x,y+h-d,d,d,90,90);
   p.CloseFigure();
   return p;
  }
 }
}
