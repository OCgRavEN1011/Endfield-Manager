using System;
using System.IO;
using System.Linq;
class Tests {
    static int count;
    static void Assert(bool ok,string title){if(!ok)throw new Exception(title);Console.WriteLine("PASS "+title);count++;}
    static void Reject(Action f,string name){try{f();}catch(IOException){Assert(true,name);return;}throw new Exception(name);}
    static string P(string a,string b){return Path.Combine(a,b);}
    static void Put(string folder,string file,string value){
        string path=P(folder,file);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value);
    }
    static void Game(string folder,int i,bool data){
        Put(folder,"Endfield.exe",Engine.Names[i]);Put(folder,i==0?"hgsdk.dll":"PCGameSDK.dll","mock");
        if(data)Put(folder,Engine.Assets+@"\VFS\example.chk","mock-content");
        Directory.CreateDirectory(P(folder,"Endfield_Data"));
    }
    static void Main(string[] args){
        Online.Init();
        if(args.Length==3&&args[0]=="--download"){
            Console.WriteLine(Engine.Hash(Online.DownloadRelease(args[1],args[2])));return;
        }
        if(args.Length==1&&args[0]=="--network"){
            Console.WriteLine(Online.Base(0));Console.WriteLine(Online.Base(1));Console.WriteLine(Online.NewRelease()??"current");
            foreach(int index in new[]{0,1})Console.WriteLine(new Uri(Online.Installer(index)).Host);
            return;
        }
        if(args.Length==2&&args[0]=="--fixture"){
            string dir=Path.GetFullPath(args[1]);
            if(!File.Exists(P(dir,"mock-only.flag")))throw new IOException("test marker missing");
            int first=Engine.Kind(dir);
            Payload.Prepare(dir,1-first,s=>Console.WriteLine(s));
            Engine.Switch(dir,1-first,true,null);
            Assert(Engine.Kind(dir)==1-first,"prepared and switched");
            Engine.Switch(dir,first,true,null);
            Assert(Engine.Kind(dir)==first,"returned to base install");return;
        }
        if(args.Length==1&&args[0]=="--inspect"){
            string[] real=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory);
            for(int i=0;i<2;i++){Engine.Check(real,i);Console.WriteLine("Local validation OK "+i);}return;
        }
        Assert(Online.ReleaseVersion("v1.0.0")>Online.ReleaseVersion("v1.0.0-beta.8"),"stable release");
        Assert(Online.ReleaseVersion("v1.0.0-beta.10")>Online.ReleaseVersion("v1.0.0-beta.9"),"beta ordering");
        foreach(int i in new[]{0,1}){
            var index=Payload.List(i);
            Assert(index.ContainsKey("Endfield.exe") && index.ContainsKey("game_files"),"embedded file list");
            Assert(!index.Keys.Any(x=>x.StartsWith(Engine.Assets)),"no game assets");
            Assert(Payload.Amount(i)>0&&Payload.Amount(i)<1024L*1024*1024,"bounded delta");
            Console.WriteLine(Engine.Names[i]+" "+Payload.Amount(i));
        }
        string tmp=P(Path.GetTempPath(),"Endfield Tests "+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try{
            string root=P(tmp,"中文 路径");
            for(int i=0;i<2;i++){
                string launcher=P(root,Engine.Names[i]);
                Put(launcher,"Launcher.exe","stub");Put(launcher,@"1.0\Games.exe","stub");
                Game(P(launcher,@"games\Endfield Game"),i,true);
            }
            string[] options;
            var paths=Engine.Detect(root,null,out options);
            Assert(options.Length==2&&paths[2]==null,"no silent choice for multiple installs");
            paths[2]=P(paths[0],@"games\Endfield Game");
            Assert(Engine.Detect(root,paths,out options)[2]==paths[2],"preserve selected game");
            Reject(()=>Payload.Validate(P(root,"absent"),-1),"no game does not trigger network");
            Reject(()=>Payload.CheckAssets(paths[2]),"incomplete shared assets");
            Reject(()=>new Payload.Item(new string('A',64)+"|20|..\\outside"),"reject traversal");
            Reject(()=>new Payload.Item(new string('A',64)+"|20|Endfield_Data\\StreamingAssets\\extra"),"reject full game downloads");
            Engine.Check(paths,0);
            Assert(paths.Length==3&&paths.All(p=>p.StartsWith(root)),"two launchers, one game");
            Reject(()=>Engine.Check(paths,1),"missing Bilibili channel");
            string bili=P(paths[1],@"games\Endfield Game");
            Assert(Engine.Normalize(new[]{"a","b",paths[2],bili})[2]=="","ambiguous legacy paths");
            Assert(Engine.Normalize(new[]{"a","b",bili,bili})[2]==bili,"merge previous shared paths");
            Assert(Engine.Normalize(new[]{"a","b","",bili})[2]==bili,"Bilibili-only legacy settings");
            paths[2]=bili;Engine.Check(paths,1);Reject(()=>Engine.Check(paths,0),"missing official channel");
            paths[2]=P(tmp,"missing");Reject(()=>Engine.Check(paths,0),"missing game");
            paths[2]=P(tmp,"Custom Install");Game(paths[2],0,true);Engine.Check(paths,0);
            Assert(true,"manual game path");
            Assert(Engine.CopyPath("\""+paths[2]+"\\\"")==paths[2],"copy clean directory only");
            Reject(()=>Engine.CopyPath(P(tmp,"missing")),"do not copy missing game");
            Assert(Engine.WithSelection(new[]{bili},paths[2]).Length==2,"rescan preserves custom game");
            Assert(Engine.WithSelection(new[]{paths[2]},paths[2]).Length==1,"rescan avoids duplicate");
            Assert(Online.ReleaseVersion(Online.Tag)>Online.ReleaseVersion("v0.1.0-beta.4"),"upgrade from Beta 4");
            string game=P(root,"Game"),state=P(root,@"Manager\active.txt");
            Game(game,0,true);Game(P(root,@"Channels\Bilibili"),1,false);
            Put(root,@"Manager\active.txt","Official");
            foreach(var k in Engine.Names)Put(root,@"Manager\"+k+".sha256",Engine.Hash(P(root,k+@"\games\Endfield Game\Endfield.exe")));
            foreach(string folder in new[]{P(root,@"Official\games\Endfield Game"),bili})
                Directory.Move(P(folder,"Endfield_Data"),P(folder,"InactiveData"));
            var s=Engine.Detect(P(root,"Manager"));Engine.Check(s,0);Engine.Check(s,1);
            Assert(Engine.Candidates(new[]{root,root,game}).Length==1,"ignore incomplete installations and duplicate roots");
            Assert(Engine.Candidates(new[]{P(root,"Channels")}).Length==0,"ignore dormant channel");
            Assert(s.Length==3&&s[2]==game,"shared auto detection");
            for(int i=1;i<=4;i++){
                Reject(()=>Engine.Switch(game,1,true,n=>{if(n==i)throw new IOException();}),"injected failure "+i);
                Assert(File.ReadAllText(state)=="Official"&&Engine.Kind(game)==0&&File.Exists(P(game,Engine.Assets+@"\VFS\example.chk")),"rollback "+i);
            }
            Engine.Switch(game,1,true,n=>{});Assert(Engine.Kind(game)==1,"switch Bilibili");
            Engine.Switch(game,0,true,n=>{});Assert(Engine.Kind(game)==0,"switch back");
            Put(root,@"Manager\pending.log","pending");Reject(()=>Engine.Check(s,1),"pending transaction");
            File.Delete(P(root,@"Manager\pending.log"));
            Reject(()=>Engine.Detach(game,1),"reject wrong channel");
            var backup=Engine.Detach(game,0);
            Assert(!Engine.Shared(game)&&Engine.ValidGame(game)&&Directory.Exists(backup),"legacy single channel");
            File.Move(Directory.GetFiles(P(root,"Manager"),"active.txt.Backup-*").Single(),state);
            string plain=P(tmp,"Standalone");
            Game(plain,1,true);Put(plain+".Switch",@"Manager\active.txt","Bilibili");
            Put(plain+".Switch",@"Manager\Bilibili.sha256",Engine.Hash(P(plain,"Endfield.exe")));
            Game(P(plain+".Switch",@"Channels\Official"),0,false);
            string copy=Engine.Detach(plain,1);
            Assert(!Engine.Shared(plain)&&Engine.ValidGame(plain)&&Engine.Kind(P(copy,@"Channels\Official"))==0,"single channel preserves original");
            Put(game,"Endfield.exe","changed");Reject(()=>Engine.Check(s,1),"version mismatch");
            Console.WriteLine("Passed: "+count);
        }finally{if(Path.GetDirectoryName(tmp).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')&&Path.GetFileName(tmp).StartsWith("Endfield Tests "))Directory.Delete(tmp,true);}
    }
}
