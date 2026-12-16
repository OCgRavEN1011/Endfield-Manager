using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Linq;
using System.Windows.Forms;
class Shutdown {
 public static string[] Dirs = new string[0];
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint rights,bool inherit,int id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder path,ref int len);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool TerminateProcess(IntPtr handle,uint exitCode);
 static string Image(IntPtr handle){
 var b=new StringBuilder(4096);int n=b.Capacity;
 return QueryFullProcessImageName(handle,0,b,ref n)?b.ToString():"";
 }
 static string Image(Process p){
 var h=OpenProcess(4096,false,p.Id);
 if(h==IntPtr.Zero)return "";
 try{return Image(h);}finally{CloseHandle(h);}
 }
 static bool Match(string path){
 var roots=Dirs.Where(d=>!String.IsNullOrWhiteSpace(d) && Engine.Launcher(d)).Select(d=>Path.GetFullPath(d).TrimEnd((char)92)+Path.DirectorySeparatorChar);
 foreach(var root in roots)if(path.StartsWith(root,StringComparison.OrdinalIgnoreCase)){
 var parts=path.Substring(root.Length).Split('\\');Version v;
 return parts.Length==1||(parts.Length==2&&Version.TryParse(parts[0],out v));}
 return false;
 }
 static Process[] Find(params string[] names){return names.SelectMany(n=>Process.GetProcessesByName(n)).Where(p=>Match(Image(p))).ToArray();}
 static Process[] Active(){return Find("Games","Launcher","GamesPerf","QtWebEngineProcess");}
 public static bool Busy(){return Find("Updater","Patch","7zg").Length>0||Process.GetProcessesByName("Endfield").Length>0;}
 public static int CloseAll(){
 if(Busy())return 2;
 var items=Active();if(items.Length==0)return 0;
 foreach(var p in items)try{if(p.MainWindowHandle!=IntPtr.Zero)p.CloseMainWindow();}catch{}
 Thread.Sleep(1100);
 if(Busy())return 2;
 foreach(var p in items){
     if(Busy())return 2;
     // HasExited needs broader access on .NET Framework. Revalidate the exact image on the same limited handle.
     var h=OpenProcess(0x1000 | 0x0001,false,p.Id);
     if(h==IntPtr.Zero)continue;
     try{
         string path=Image(h);
         if(Match(path) && new[]{"Games.exe","Launcher.exe","GamesPerf.exe","QtWebEngineProcess.exe"}.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase)){
             if(Busy())return 2;
             TerminateProcess(h,1);
         }
     }finally{CloseHandle(h);}
 }
 Thread.Sleep(750);
 if(Active().Length==0)return 1;
 return 3;
 }
 public static int Count(){return Active().Length;}
}
