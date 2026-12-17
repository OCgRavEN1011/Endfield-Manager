using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Diagnostics;
using System.Web.Script.Serialization;

internal static class Online {
    internal const string GameVersion="1.7.2";
    internal const string Tag="v1.0.0";
    internal const string Releases="https://github.com/OCgRavEN1011/Endfield-Manager/releases";
    internal static readonly string[] Sites={"https://endfield.hypergryph.com/","https://www.biligame.com/detail/?id=108406","https://endfield.gryphline.com/"};
    internal static string Installer(int channel){
        if(channel==2)return "https://launcher.gryphline.com/launcher/get_latest_launcher?appcode=TiaytKBUIEdoEwRT&channel=6";
        if(channel==0)return "https://launcher.hypergryph.com/launcher/get_latest_launcher?appcode=abYeZZ16BPluCFyT&channel=1";
        var result=Json("https://line1-h5-pc-api.biligame.com/game/detail/gameinfo?game_base_id=108406",null);
        string link=(string)Field(Field(Field(result,"data"),"related_pc_game"),"pc_download_link");
        var u=new Uri(link);
        Require(u.Host=="pkg.biligame.com"&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
            u.AbsolutePath.StartsWith("/games/mrfzzmdPCb_bilibili_")&&u.AbsolutePath.EndsWith(".exe"),"下载地址需要重新确认。");
        return link;
    }
    internal static void Require(bool ok,string message){if(!ok)throw new IOException(message);}
    internal static void Init(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
    static HttpWebRequest Request(string url){
        var req=(HttpWebRequest)WebRequest.Create(url);
        if(req.Host=="line1-h5-pc-api.biligame.com")req.Referer="https://www.biligame.com/";
        req.UserAgent="EndfieldManager/"+Tag;
        req.Timeout=20000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=false;
        return req;
    }
    static object Json(string url,string body){
        var req=Request(url);
        if(body!=null){
            var bytes=Encoding.UTF8.GetBytes(body);req.Method="POST";req.ContentType="application/json";
            req.ContentLength=bytes.Length;using(var s=req.GetRequestStream())s.Write(bytes,0,bytes.Length);
        }
        using(var response=(HttpWebResponse)req.GetResponse())
        using(var reader=new StreamReader(response.GetResponseStream())){
            Require(response.StatusCode==HttpStatusCode.OK,"版本服务返回异常。");
            var text=new char[2097152];int n=reader.ReadBlock(text,0,text.Length);
            Require(n<text.Length,"版本数据过大。");
            return new JavaScriptSerializer().DeserializeObject(new string(text,0,n));
        }
    }
    static object Field(object o,string key){return ((Dictionary<string,object>)o)[key];}
    internal static string Base(int i){
        var channel=i==2?"6":(i+1).ToString();
        var query=new {seq="5",proxy_reqs=new[]{new{kind="get_latest_game",get_latest_game_req=new{
            appcode=i==2?"YDUTE5gscDZ229CW":"6LL0KJuqHBVz33WK",launcher_appcode=i==2?"TiaytKBUIEdoEwRT":"abYeZZ16BPluCFyT",channel=channel,sub_channel=channel,version=""}}}};
        var obj=Json(i==2?"https://launcher.gryphline.com/api/proxy/batch_proxy":"https://launcher.hypergryph.com/api/proxy/batch_proxy",new JavaScriptSerializer().Serialize(query));
        var rsp=Field(((object[])Field(obj,"proxy_rsps"))[0],"get_latest_game_rsp");
        var version=(string)Field(rsp,"version");
        Require(version==GameVersion,"官方版本为 "+version+"，此版仅支持 "+GameVersion+"。请先检查管理器更新。");
        string url=(string)Field(Field(rsp,"pkg"),"file_path");
        var uri=new Uri(url);
        Require(uri.Scheme=="https" && uri.Host==(i==2?"beyond.hg-cdn.com":"beyond.hycdn.cn") && uri.IsDefaultPort && uri.UserInfo=="" &&
            uri.Query=="" && uri.Fragment=="" && uri.AbsolutePath.Contains("/"+channel+"/"+channel+"/Windows/"+GameVersion+"_") &&
            uri.AbsolutePath.EndsWith("/files"),"官方资源地址发生变化，已停止。");
        if(i==2)Require(url=="https://beyond.hg-cdn.com/YDUTE5gscDZ229CW/1.7/update/6/6/Windows/1.7.2_0JZrgEJ21r1lBwTl/files","国际服构建已变化。");return url;
    }
    internal static Version ReleaseVersion(string tag){
        var match=System.Text.RegularExpressions.Regex.Match(tag,@"^v(\d+)\.(\d+)\.(\d+)(?:-beta\.(\d+))?$");
        if(!match.Success)return new Version(0,0);
        return new Version(int.Parse(match.Groups[1].Value),int.Parse(match.Groups[2].Value),
            int.Parse(match.Groups[3].Value),match.Groups[4].Success?int.Parse(match.Groups[4].Value):int.MaxValue);
    }
    internal static string NewRelease(){
        var items=(object[])Json("https://api.github.com/repos/OCgRavEN1011/Endfield-Manager/releases?per_page=20",null);
        return items.Where(o=>!(bool)Field(o,"draft")&&!(bool)Field(o,"prerelease")).Select(o=>(string)Field(o,"tag_name"))
            .Where(t=>ReleaseVersion(t)>ReleaseVersion(Tag)).OrderByDescending(t=>ReleaseVersion(t)).FirstOrDefault();
    }
    internal static string DownloadRelease(string tag,string directory){
        Require(ReleaseVersion(tag)>new Version(0,0),"无效的版本号。");
        var info=Json("https://api.github.com/repos/OCgRavEN1011/Endfield-Manager/releases/tags/"+tag,null);
        Require((string)Field(info,"tag_name")==tag&&!(bool)Field(info,"draft"),"版本信息异常。");
        var asset=((object[])Field(info,"assets")).Single(a=>(string)Field(a,"name")=="EndfieldManager.exe");
        string url=Releases+"/download/"+tag+"/EndfieldManager.exe";
        long size=Convert.ToInt64(Field(asset,"size"));
        string digest=(string)Field(asset,"digest");
        Require((string)Field(asset,"browser_download_url")==url&&size>0&&size<33554432&&digest!=null&&digest.StartsWith("sha256:"),"缺少可信的发布信息。");
        Directory.CreateDirectory(directory);
        string file=Path.Combine(directory,"EndfieldManager.exe");
        string temp=file+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            for(int i=0;i<4;i++){
                using(var r=(HttpWebResponse)Request(url).GetResponse()){
                    if((int)r.StatusCode>=300&&(int)r.StatusCode<400){
                        var u=new Uri(r.Headers["Location"]);
                        Require(u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
                            (u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com"),"下载重定向异常。");
                        url=u.AbsoluteUri;continue;
                    }
                    Require(r.StatusCode==HttpStatusCode.OK,"下载失败。");
                    using(var src=r.GetResponseStream())
                    using(var dest=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        byte[] buf=new byte[65536];int n;
                        while((n=src.Read(buf,0,buf.Length))>0){
                            Require(dest.Length+n<=size,"更新包过大。");dest.Write(buf,0,n);
                        }
                    }
                    Require(new FileInfo(temp).Length==size&&String.Equals("sha256:"+Engine.Hash(temp),digest,StringComparison.OrdinalIgnoreCase),"更新包校验失败。");
                    if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
                    return file;
                }
            }
            throw new IOException("下载跳转次数过多。");
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static void Fetch(string url,string dest,long expected){
        var req=Request(url);
        long start=File.Exists(dest)?new FileInfo(dest).Length:0;
        if(start>0)req.AddRange(start);
        using(var r=(HttpWebResponse)req.GetResponse()){
            if(r.StatusCode==HttpStatusCode.OK)start=0;
            else Require(start>0&&r.StatusCode==HttpStatusCode.PartialContent&&
                r.Headers["Content-Range"]=="bytes "+start+"-"+(expected-1)+"/"+expected,"续传区间异常。");
            Require(r.ContentLength<0||r.ContentLength==expected-start,"下载文件长度异常。");
            using(var input=r.GetResponseStream())
            using(var output=new FileStream(dest,start>0?FileMode.Append:FileMode.Create,FileAccess.Write)){
                byte[] buffer=new byte[131072];int n;
                while((n=input.Read(buffer,0,buffer.Length))>0){
                    Require(output.Length+n<=expected,"差异文件超过清单大小。");
                    output.Write(buffer,0,n);
                }
                Require(output.Length==expected,"差异文件下载不完整。");
            }
        }
    }
}

internal static class Payload {
    internal class Item {
        public string Sha,Name;public long Size;
        public Item(string line){
            var parts=line.Split('|');Sha=parts[0];Size=long.Parse(parts[1]);Name=parts[2];
            Online.Require(Sha.Length==64&&Size>=0&&Size<512L*1024*1024&&!Path.IsPathRooted(Name)&&
                !Name.Contains("..")&&!Name.Contains(":")&&!Name.StartsWith(Engine.Assets,StringComparison.OrdinalIgnoreCase),"差异清单异常。");
        }
    }
    static string P(string dir,string file){return Path.Combine(dir,file);}
    static string[] Lines(string name){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".txt"))
        using(var reader=new StreamReader(s))return reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
    }
    internal static Dictionary<string,Item> List(int id){
        return Lines(Engine.Names[id]).Select(x=>new Item(x)).ToDictionary(x=>x.Name,StringComparer.OrdinalIgnoreCase);
    }
    internal static long Amount(int source,int target){
        var other=List(source);
        return List(target).Values.Where(x=>!other.ContainsKey(x.Name)||other[x.Name].Sha!=x.Sha).Sum(x=>x.Size);
    }
    internal static void CheckAssets(string game){
        foreach(string line in Lines("Streaming")){
            var row=line.Split('|');var f=new FileInfo(P(P(game,Engine.Assets),row[1]));
            Online.Require(f.Exists&&f.Length==long.Parse(row[0]),"公共资源不匹配，请用原渠道核对游戏版本。未下载游戏本体。");
        }
    }
    internal static void Idle(){
        foreach(var n in new[]{"Games","Launcher","Endfield","PlatformProcess","ChannelManager","Patch","Updater"})
            Online.Require(Process.GetProcessesByName(n).Length==0,"请先退出游戏及启动器，确认更新结束。占用进程："+n);
    }
    internal static void Validate(string game,int source){
        Online.Require(source==0||source==1||source==2,"未识别到游戏，请先通过任一原版启动器安装一份游戏。");
        var index=List(source);
        foreach(var name in new[]{"Endfield.exe","GameAssembly.dll","game_files"}){
            Online.Require(File.Exists(P(game,name))&&Engine.Hash(P(game,name))==index[name].Sha,
                "游戏文件与当前支持版本 "+Online.GameVersion+" 不匹配："+name+"。请核对版本。");
        }
        CheckAssets(game);
    }
    internal static void Prepare(string game,int target,Action<string> report){
        Idle();int from=Engine.Kind(game);
        Online.Require(from>=0&&from!=target&&Engine.Missing(game,target),"当前渠道或共享状态已变化，请重新识别。");
        var drive=new DriveInfo(Path.GetPathRoot(game));
        Online.Require(drive.DriveType==DriveType.Fixed&&drive.DriveFormat=="NTFS","请使用本地 NTFS 游戏目录。");
        Online.Require(drive.AvailableFreeSpace>3L*1024*1024*1024,"请至少预留 3 GiB，并为后续游戏缓存留出空间。");
        foreach(string dir in new[]{game,P(game,"Endfield_Data"),P(game,Engine.Assets)})
            Online.Require((File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0,"请使用实际游戏目录，不要选择链接。");
        var root=game+".Switch";
        bool adding=Engine.Shared(game);
        if(adding){
            Engine.Switch(game,from,false,null);
            Online.Require(File.ReadAllText(P(root,@"Manager\version.txt")).Trim()==Online.GameVersion,"现有版本不匹配。");
            foreach(var dir in new[]{P(root,"Channels"),P(root,"Manager")})
                Online.Require((File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0,"共享目录不能是链接。");
        }else Online.Require(!Directory.Exists(root)&&!File.Exists(root),"已存在 .Switch 目录，已停止以保护文件。");
        report("正在核对本地版本和公共资源…");Validate(game,from);
        var url=Online.Base(target);
        var stage=game+".Stage-"+Guid.NewGuid().ToString("N").Substring(0,8);
        var next=P(stage,@"Channels\"+Engine.Names[target]);
        var manager=P(stage,"Manager");
        var source=List(from);var items=List(target);
        var previous=Directory.GetDirectories(Directory.GetParent(game).FullName,Path.GetFileName(game)+".Stage-????????")
            .Where(d=>(File.GetAttributes(d)&FileAttributes.ReparsePoint)==0)
            .OrderByDescending(Directory.GetLastWriteTimeUtc).Take(3).ToArray();
        Directory.CreateDirectory(manager);
        try{
            int n=0;
            foreach(Item item in items.Values.OrderBy(x=>x.Size)){
                string dest=P(next,item.Name);Directory.CreateDirectory(Path.GetDirectoryName(dest));
                bool local=source.ContainsKey(item.Name)&&source[item.Name].Sha==item.Sha;
                n++;
                if(!local||n%20==0)report((local?"复用本地文件 ":"下载渠道差异 ")+n+"/"+items.Count+"    "+Path.GetFileName(dest));
                if(item.Size==0)File.WriteAllBytes(dest,new byte[0]);
                else if(local){
                    Online.Require(File.Exists(P(game,item.Name))&&new FileInfo(P(game,item.Name)).Length==item.Size,
                        "本地通用文件缺失或长度变化："+item.Name);
                    File.Copy(P(game,item.Name),dest);
                }
                else {
                    string uri=url+"/"+String.Join("/",item.Name.Split('\\').Select(Uri.EscapeDataString));
                    foreach(var dir in previous){
                        string old=P(P(dir,@"Channels\"+Engine.Names[target]),item.Name);
                        if(!File.Exists(old))continue;
                        var info=new FileInfo(old);
                        if(info.Length<=0||info.Length>item.Size||(info.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                        if(info.Length==item.Size && Engine.Hash(old)!=item.Sha)continue;
                        File.Copy(old,dest);
                        break;
                    }
                    for(int attempt=0;;attempt++){
                        try{
                            if(!File.Exists(dest)||new FileInfo(dest).Length!=item.Size)Online.Fetch(uri,dest,item.Size);
                            if(Engine.Hash(dest)==item.Sha)break;
                            File.Delete(dest);
                            throw new IOException("下载校验失败："+item.Name);
                        }catch(Exception error){
                            if(attempt>=3||(!(error is IOException)&&!(error is WebException)))throw;
                            report("正在重试 "+(attempt+1)+"/3    "+Path.GetFileName(dest));
                            System.Threading.Thread.Sleep(1000*(attempt+1));
                        }
                    }
                }
                Online.Require(Engine.Hash(dest)==item.Sha,"文件校验失败："+item.Name);
            }
            File.WriteAllText(P(manager,"active.txt"),Engine.Names[from]);
            File.WriteAllText(P(manager,Engine.Names[from]+".sha256"),source["Endfield.exe"].Sha);
            File.WriteAllText(P(manager,Engine.Names[target]+".sha256"),items["Endfield.exe"].Sha);
            File.WriteAllText(P(manager,"version.txt"),Online.GameVersion);
            Engine.CheckShared(stage,target,next);
            Idle();Validate(game,from);
            if(!adding)Directory.Move(stage,root);
            else PublishChannel(game,from,target,stage);
        }catch(Exception e){
            throw new IOException(e.Message+"\n原游戏尚未切换。未完成的临时目录："+stage);
        }
    }

    internal static void PublishChannel(string game,int from,int target,string stage){
        Engine.Switch(game,from,false,null);
        Online.Require(Engine.Kind(game)==from&&Engine.Missing(game,target),"渠道状态已改变，请重新检查。");
        string root=game+".Switch",name=Engine.Names[target],marker=@"Manager\"+name+".sha256";
        string src=P(stage,@"Channels\"+name),dst=P(root,@"Channels\"+name);
        Engine.CheckShared(stage,target,src);
        Directory.Move(src,dst);
        try{File.Move(P(stage,marker),P(root,marker));}
        catch{Directory.Move(dst,src);throw;}
        // Remove only marker files created by this preparation.
        try{
            foreach(string file in new[]{"active.txt","version.txt",Engine.Names[from]+".sha256"})
                File.Delete(P(P(stage,"Manager"),file));
            Directory.Delete(P(stage,"Manager"));Directory.Delete(P(stage,"Channels"));Directory.Delete(stage);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
