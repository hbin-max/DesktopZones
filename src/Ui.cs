using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopZones {
 internal static class Ui {
  internal const string Auto="auto", Chinese="zh-CN", English="en";
  static readonly string windowsLanguage=GetWindowsLanguage();
  static string PreferenceFile {get{return StartupGuard.Data("language.txt");}}
  internal static string Preference {get; private set;}
  internal static bool IsChinese {get{return Resolve(Preference,windowsLanguage)==Chinese;}}

  static Ui(){Preference=Auto;}

  [DllImport("kernel32.dll")]
  static extern ushort GetUserDefaultUILanguage();

  static string GetWindowsLanguage(){
   try{return CultureInfo.GetCultureInfo((int)GetUserDefaultUILanguage()).Name;}
   catch(ArgumentException){return CultureInfo.CurrentUICulture.Name;}
  }

  internal static string Resolve(string preference,string windows){
   if(preference==Chinese||preference==English)return preference;
   return windows.Equals("zh",StringComparison.OrdinalIgnoreCase)||windows.StartsWith("zh-",StringComparison.OrdinalIgnoreCase)?Chinese:English;
  }

  internal static string ReadPreference(string path){
   try{
    var value=File.ReadAllText(path).Trim();
    return value==Chinese||value==English?value:Auto;
   }catch(IOException){return Auto;}catch(UnauthorizedAccessException){return Auto;}
  }

  internal static void Load(){Preference=ReadPreference(PreferenceFile);}

  internal static void WritePreference(string path,string value){
   if(value!=Auto&&value!=Chinese&&value!=English)throw new ArgumentException("Invalid UI language.", "value");
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    File.WriteAllText(temp,value,new UTF8Encoding(false));
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
   }finally{
    if(File.Exists(temp))File.Delete(temp);
   }
  }

  internal static void Select(string value){
   WritePreference(PreferenceFile,value);
   Preference=value;
  }

  internal static string Text(string chinese,string english){return IsChinese?chinese:english;}
  internal static Font CreateFont(string name,float size,FontStyle style,GraphicsUnit unit){
   if(float.IsNaN(size)||float.IsInfinity(size)||size<=0)size=12;
   if(!string.IsNullOrWhiteSpace(name)){
    try{
     using(var family=new FontFamily(name)){
      var face=style&(FontStyle.Bold|FontStyle.Italic);
      if(family.IsStyleAvailable(face))return new Font(family,size,style,unit);
      foreach(var fallback in new[]{FontStyle.Regular,FontStyle.Bold,FontStyle.Italic,FontStyle.Bold|FontStyle.Italic}){
       if(family.IsStyleAvailable(fallback))return new Font(family,size,fallback,unit);
      }
     }
    }catch(ArgumentException){}
   }
   using(var fallbackFamily=FontFamily.GenericSansSerif){
    var fallbackStyle=fallbackFamily.IsStyleAvailable(style&(FontStyle.Bold|FontStyle.Italic))?style:FontStyle.Regular;
    return new Font(fallbackFamily,size,fallbackStyle,unit);
   }
  }
  internal static string Format(string chinese,string english,params object[] values){return string.Format(Text(chinese,english),values);}
 }
}
