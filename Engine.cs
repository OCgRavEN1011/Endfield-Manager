using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32;

internal static class Engine {
    internal const string Assets = @"Endfield_Data\StreamingAssets";
    internal static readonly string[] Names = {"Official","Bilibili","Global"};
    // Beta 8 saved the game in slot 2. Keep it separate from the channel IDs.
    internal static int Slot(int channel){return channel==2?3:channel;}
    internal static string[] Launchers(string[] p){return new[]{p[0],p[1],p.Length>=4?p[3]:""};}
    internal static void Unique(string[] p,int channel){
        var dirs=Launchers(p);
        for(int i=0;i<3;i++)if(i!=channel&&!String.IsNullOrWhiteSpace(dirs[i])&&Same(dirs[channel],dirs[i]))
            throw new IOException("各渠道启动器必须位于不同目录。");
    }
    internal static bool Missing(string game,int target){
        if(Kind(game)==target)return false;
        if(!Shared(game))return true;
        var root=game+".Switch";
        return Exists(root,@"Manager\active.txt")&&!Directory.Exists(P(root,@"Channels\"+Names[target]))&&!Exists(root,@"Manager\"+Names[target]+".sha256");
    }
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
        if(!Exists(path,"Endfield.exe")||Exists(path,"steam_api64.dll")) return -1;
        bool bili=Exists(path,"PCGameSDK.dll") || Directory.Exists(P(path,"BLPlatform64"));
        bool cn=Exists(path,"hgsdk.dll");
        if(Exists(path,"gfsdk.dll")&&Exists(path,"glfoundation.dll"))return cn||bili?-1:2;
        return cn==bili ? -1 : (bili?1:0);
    }
    internal static bool Shared(string game) {
        if(String.IsNullOrWhiteSpace(game)||!Directory.Exists(game)) return false;
        var parent=Directory.GetParent(game);
        if(Exists(game+".Switch",@"Manager\active.txt"))return true;
        return parent!=null && Exists(parent.FullName,@"Manager\active.txt") &&
            Directory.Exists(P(parent.FullName,"Channels")) && Same(game,P(parent.FullName,"Game"));
    }
    internal static bool ValidGame(string dir){
        try{
            return !String.IsNullOrWhiteSpace(dir)&&Path.IsPathRooted(dir)&&Kind(dir)>=0&&
                Directory.Exists(P(dir,Assets+@"\VFS"))&&
                (File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0;
        }catch(Exception){return false;}
    }
    internal static string CopyPath(string raw){
        string dir=(raw??"").Trim().Trim('"');
        Online.Require(ValidGame(dir),"请先选择包含 Endfield.exe 和完整资源的游戏目录。");
        return Path.GetFullPath(dir).TrimEnd('\\','/');
    }
    internal static string[] WithSelection(string[] games,string selected){
        if(!ValidGame(selected))return games;
        return new[]{CopyPath(selected)}.Concat(games).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string[] Candidates(IEnumerable<string> roots){
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var d in roots.Where(d=>!String.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                if(!Directory.Exists(d)||(File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)continue;
                if(ValidGame(d))paths.Add(Path.GetFullPath(d).TrimEnd('\\'));
                foreach(string child in Directory.EnumerateDirectories(d).Take(200)){
                    if(ValidGame(child))paths.Add(Path.GetFullPath(child).TrimEnd('\\'));
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        return paths.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string[] Detect(string app) {string[] games;return Detect(app,null,out games);}
    internal static string[] Detect(string app,string[] preferred,out string[] games) {
        var result=new string[4];
        var bases=new List<string>{app};
        var parent=Directory.GetParent(app);
        if(parent!=null) bases.Add(parent.FullName);
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
            bases.Add(P(drive.Name,"Endfield"));
        var search=new List<string>();
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
            foreach(string folder in new[]{"","Games","Program Files","Program Files (x86)","Game","zmd"}){
                var dir=P(drive.Name,folder);
                if(folder!="")bases.Add(dir);
            }
        for(int i=0;i<3;i++){
            int slot=Slot(i);
            var dirs=bases.Select(d=>P(d,Names[i])).ToList();
            if(i==2)dirs.AddRange(bases.Select(d=>P(d,@"Global\GRYPHLINK")));
            foreach(var d in bases.Concat(DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed).Select(x=>x.Name)))
                foreach(string name in i==2?new[]{"GRYPHLINK"}:i==0?new[]{"Hypergryph Launcher","Arknights Endfield","Endfield Launcher"}:
                    new[]{"Arknights Endfield bilibili","Hypergryph Launcher bilibili","Endfield bilibili"})
                    dirs.Add(P(d,name));
            if(preferred!=null&&preferred.Length>slot&&!String.IsNullOrWhiteSpace(preferred[slot]))dirs.Insert(0,preferred[slot]);
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            foreach(var prefix in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\"}){
                try{
                    using(var k=hive.OpenSubKey(prefix+(i==2?"d9f71f86325c5b9733268efda40413c8":i==0?"33a0a6296a20400d503c59ac0fd6341e":"d957df99efbdf610162fd47c00ceaba7"))){
                        string loc=k==null?null:k.GetValue("InstallLocation") as string;
                        if(!String.IsNullOrWhiteSpace(loc)) dirs.Add(loc);
                    }
                }catch(UnauthorizedAccessException){}
            }
            try{
                if(i!=2)using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Hypergryph\Launcher\"+(i==0?"2f2b80a6f9c97df928b43297dd2c6980":"aea6a729ad7fec7d0de1685a3aeffe14"))){
                    var loc=key==null?null:key.GetValue("install_path") as string;
                    if(!String.IsNullOrWhiteSpace(loc))dirs.Add(loc);
                }
            }catch(UnauthorizedAccessException){}
            foreach(var dir in dirs){
                try{
                    if(!Launcher(dir)) continue;
                    result[slot]=dir;
                    var up=Directory.GetParent(dir);
                    search.Add(P(dir,"games"));search.Add(dir);
                    if(up!=null){search.Add(up.FullName);if(i==2&&up.Parent!=null)search.Add(P(up.Parent.FullName,"Game"));}
                    break;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        if(preferred!=null&&ValidGame(preferred[2]))games=new[]{preferred[2]};
        else {
            games=Candidates(search);
            if(games.Length==0){
                var extra=new List<string>{app}; foreach(var d in bases)foreach(var n in new[]{"Endfield","Endfield Game","Arknights Endfield","终末地"})extra.Add(P(d,n));
                foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed)){
                    foreach(string name in new[]{"Endfield","Games","Endfield Game","Hypergryph Launcher\\games","Program Files\\Hypergryph Launcher\\games"})
                        extra.Add(P(d.Name,name));
                }
                games=Candidates(extra);
            }
        }
        result[2]=games.Length==1?games[0]:null;
        return result;
    }
    // Keep every channel file. Detach only the switcher's state, never the game.
    internal static string Detach(string game,int keep){
        Online.Require(ValidGame(game)&&Shared(game)&&Kind(game)==keep,"请先切到要保留的版本并验证可以独立进入游戏。");
        Switch(game,keep,false,null);
        string root=game+".Switch";
        string suffix=".Backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if(Exists(root,@"Manager\active.txt")){
            Directory.Move(root,root+suffix);
            return root+suffix;
        }
        var parent=Directory.GetParent(game).FullName;
        var marker=P(parent,@"Manager\active.txt");
        File.Move(marker,marker+suffix);
        return P(parent,"Channels");
    }
    internal static string[] Normalize(string[] p) {
        if(p.Length==5&&p[4]=="channels-v1")return p.Take(4).ToArray();
        if(p.Length==3)return new[]{p[0],p[1],p[2],""};
        if(p.Length!=4)throw new IOException("配置格式无效，请重新识别。");
        string game=String.IsNullOrWhiteSpace(p[2])?p[3]:p[2];
        if(!String.IsNullOrWhiteSpace(p[2])&&!String.IsNullOrWhiteSpace(p[3])&&!Same(p[2],p[3]))game="";
        return new[]{p[0],p[1],game,""};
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
            throw new IOException("游戏版本变化，已阻止切换。请先检查各渠道版本。");
    }
    internal static void Check(string[] paths,int i) {
        if(!Launcher(paths[Slot(i)]))throw new IOException("请选择包含 Launcher.exe 的原版启动器目录。");
        Unique(paths,i);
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
