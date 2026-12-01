using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopZones {
 internal static class Ui {
  internal const string Auto="auto", Chinese="zh-CN", English="en";
  static readonly string windowsLanguage=GetWindowsLanguage();
  static readonly string preferenceFile=StartupGuard.Data("language.txt");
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

  internal static void Load(){Preference=ReadPreference(preferenceFile);}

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
   WritePreference(preferenceFile,value);
   Preference=value;
  }

  internal static string Text(string chinese,string english){return IsChinese?chinese:english;}
  internal static string Format(string chinese,string english,params object[] values){return string.Format(Text(chinese,english),values);}
 }
}
