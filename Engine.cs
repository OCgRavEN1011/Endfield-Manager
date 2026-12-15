using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32;

internal static class Engine {
    internal const string Assets = @"Endfield_Data\StreamingAssets";
    internal static readonly string[] Names = {"Official","Bilibili"};
    internal static string P(string dir, string file) { return Path.Combine(dir,file); }
    internal static bool Exists(string dir,string file) {
        return !String.IsNullOrWhiteSpace(dir) && File.Exists(P(dir,file));
    }
    internal static bool Same(string a,string b) {
        return String.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Launcher(string path) {
        return Exists(path,"Launcher.exe") && (Exists(path,"Games.exe") ||
            Directory.GetDirectories(path).Any(d=>Exists(d,"Games.exe")));
    }
    internal static int Kind(string path) {
        if(!Exists(path,"Endfield.exe")) return -1;
        bool bili=Exists(path,"PCGameSDK.dll") || Directory.Exists(P(path,"BLPlatform64"));
        bool cn=Exists(path,"hgsdk.dll");
        return cn==bili ? -1 : (bili?1:0);
    }
    internal static bool Shared(string game) {
        if(String.IsNullOrWhiteSpace(game)||!Directory.Exists(game)) return false;
        var parent=Directory.GetParent(game);
        if(Exists(game+".Switch",@"Manager\active.txt"))return true;
        return parent!=null && Exists(parent.FullName,@"Manager\active.txt") &&
            Directory.Exists(P(parent.FullName,"Channels")) && Same(game,P(parent.FullName,"Game"));
    }
    internal static string[] Detect(string app) {
        var result=new string[3];
        var bases=new List<string>{app};
        var parent=Directory.GetParent(app);
        if(parent!=null) bases.Add(parent.FullName);
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
            bases.Add(P(drive.Name,"Endfield"));
        for(int i=0;i<2;i++){
            var dirs=bases.Select(d=>P(d,Names[i])).ToList();
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            foreach(var prefix in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\"}){
                try{
                    using(var k=hive.OpenSubKey(prefix+(i==0?"33a0a6296a20400d503c59ac0fd6341e":"d957df99efbdf610162fd47c00ceaba7"))){
                        string loc=k==null?null:k.GetValue("InstallLocation") as string;
                        if(!String.IsNullOrWhiteSpace(loc)) dirs.Add(loc);
                    }
                }catch(UnauthorizedAccessException){}
            }
            try{
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Hypergryph\Launcher\"+(i==0?"2f2b80a6f9c97df928b43297dd2c6980":"aea6a729ad7fec7d0de1685a3aeffe14"))){
                    var loc=key==null?null:key.GetValue("install_path") as string;
                    if(!String.IsNullOrWhiteSpace(loc))dirs.Add(loc);
                }
            }catch(UnauthorizedAccessException){}
            foreach(var dir in dirs){
                try{
                    if(!Launcher(dir)) continue;
                    result[i]=dir;
                    var up=Directory.GetParent(dir);
                    string game=up==null?"":P(up.FullName,"Game");
                    if(Shared(game)) result[2]=game;
                    else {
                        string normal=P(dir,@"games\Endfield Game");
                        if(result[2]==null && (Shared(normal)||Kind(normal)==i)) result[2]=normal;
                    }
                    break;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        return result;
    }
    internal static string[] Normalize(string[] p) {
        if(p.Length==3)return p;
        if(p.Length!=4)throw new IOException("配置格式无效，请重新识别。");
        string game=String.IsNullOrWhiteSpace(p[2])?p[3]:p[2];
        if(!String.IsNullOrWhiteSpace(p[2])&&!String.IsNullOrWhiteSpace(p[3])&&!Same(p[2],p[3]))game="";
        return new[]{p[0],p[1],game};
    }
    internal static string Hash(string path) {
        using(var h=SHA256.Create()) using(var f=File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
    }
    internal static void CheckShared(string root,int i,string path) {
        if(Kind(path)!=i || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("渠道文件不匹配，或目录为链接。请核对安装位置。");
        string expected=File.ReadAllText(P(root,@"Manager\"+Names[i]+".sha256")).Trim();
        if(!String.Equals(expected,Hash(P(path,"Endfield.exe")),StringComparison.OrdinalIgnoreCase))
            throw new IOException("游戏版本变化，已阻止切换。请先检查两服版本。");
    }
    internal static void Check(string[] paths,int i) {
        if(!Launcher(paths[i])) throw new IOException("请选择包含 Launcher.exe 和鹰角启动器组件的文件夹。");
        if(!String.IsNullOrWhiteSpace(paths[1-i]) && Same(paths[i],paths[1-i]))
            throw new IOException("两个启动器必须位于不同目录。");
        string game=paths[2];
        if(String.IsNullOrWhiteSpace(game)||!Exists(game,"Endfield.exe")||
           !Directory.Exists(P(game,Assets+@"\VFS"))) throw new IOException("请选择含 Endfield.exe 和完整资源的游戏目录。");
        if(Shared(game)){
            Switch(game,i,false,null);
        } else if(Kind(game)!=i) throw new IOException("尚未准备该渠道。点击对应启动按钮后可确认下载差异文件。");
    }
    internal static void Switch(string game,int to,bool apply,Action<int> hook) {
        var root=Exists(game+".Switch",@"Manager\active.txt")?game+".Switch":Directory.GetParent(game).FullName;
        Online.Require((File.GetAttributes(root)&FileAttributes.ReparsePoint)==0,"切换目录不能是链接。");
        var state=P(root,@"Manager\active.txt");
        var log=P(root,@"Manager\pending.log");
        var transit=P(root,@"Channels\Transit");
        if(File.Exists(log)||Directory.Exists(transit)) throw new IOException("上次切换未完成，请保留 pending.log 和 Transit 并检查文件。");
        int from=Array.IndexOf(Names,File.ReadAllText(state).Trim());
        if(from<0) throw new IOException("无法确认当前渠道。");
        CheckShared(root,from,game);
        if(from==to) return;
        if(File.Exists(P(root,@"Manager\version.txt"))){
            Online.Require(File.ReadAllText(P(root,@"Manager\version.txt")).Trim()==Online.GameVersion,"共享布局版本已变化，请检查更新。");
            if(apply)Payload.Validate(game,from);
        }
        string next=P(root,@"Channels\"+Names[to]), old=P(root,@"Channels\"+Names[from]);
        CheckShared(root,to,next);
        if(apply&&File.Exists(P(root,@"Manager\version.txt"))){
            foreach(var item in Payload.List(to).Values)
                Online.Require(Exists(next,item.Name)&&Hash(P(next,item.Name))==item.Sha,"目标渠道校验失败："+item.Name);
            Payload.Idle();
        }
        if(Directory.Exists(old)||Directory.Exists(P(next,Assets))) throw new IOException("存在重复渠道目录，已停止。");
        foreach(var folder in new[]{P(root,"Channels"),P(root,"Manager"),P(game,"Endfield_Data"),P(game,Assets),P(next,"Endfield_Data")})
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) throw new IOException("共享布局内存在目录链接，已停止。");
        if(!apply)return;
        if(hook==null)Payload.Idle();
        string[] a={P(game,Assets),game,next,transit};
        string[] b={transit,old,game,P(game,Assets)};
        string temp=state+"."+Guid.NewGuid().ToString("N");
        int moved=0;
        using(var stream=new FileStream(log,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream)){
            for(int j=0;j<4;j++)writer.WriteLine(a[j]+" -> "+b[j]);
        }
        try{
            for(int j=0;j<4;j++){
                Directory.Move(a[j],b[j]); moved++;
                if(hook!=null)hook(moved);
            }
            CheckShared(root,to,game);
            File.WriteAllText(temp,Names[to]);
            File.Replace(temp,state,null);
        }catch{
            while(moved>0){moved--;Directory.Move(b[moved],a[moved]);}
            File.Delete(log);
            if(File.Exists(temp))File.Delete(temp);
            throw;
        }
        File.Delete(log);
    }
}
