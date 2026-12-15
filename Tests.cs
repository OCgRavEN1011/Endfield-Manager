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
        if(args.Length==1&&args[0]=="--inspect"){
            string[] real=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory);
            for(int i=0;i<2;i++){Engine.Check(real,i);Console.WriteLine("Local validation OK "+i);}return;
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
            var paths=Engine.Detect(root);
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
            string game=P(root,"Game"),state=P(root,@"Manager\active.txt");
            Game(game,0,true);Game(P(root,@"Channels\Bilibili"),1,false);
            Put(root,@"Manager\active.txt","Official");
            foreach(var k in Engine.Names)Put(root,@"Manager\"+k+".sha256",Engine.Hash(P(root,k+@"\games\Endfield Game\Endfield.exe")));
            var s=Engine.Detect(P(root,"Manager"));Engine.Check(s,0);Engine.Check(s,1);
            Assert(s.Length==3&&s[2]==game,"shared auto detection");
            for(int i=1;i<=4;i++){
                Reject(()=>Engine.Switch(game,1,true,n=>{if(n==i)throw new IOException();}),"injected failure "+i);
                Assert(File.ReadAllText(state)=="Official"&&Engine.Kind(game)==0&&File.Exists(P(game,Engine.Assets+@"\VFS\example.chk")),"rollback "+i);
            }
            Engine.Switch(game,1,true,null);Assert(Engine.Kind(game)==1,"switch Bilibili");
            Engine.Switch(game,0,true,null);Assert(Engine.Kind(game)==0,"switch back");
            Put(root,@"Manager\pending.log","pending");Reject(()=>Engine.Check(s,1),"pending transaction");
            File.Delete(P(root,@"Manager\pending.log"));
            Put(game,"Endfield.exe","changed");Reject(()=>Engine.Check(s,1),"version mismatch");
            Console.WriteLine("Passed: "+count);
        }finally{if(Path.GetDirectoryName(tmp).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')&&Path.GetFileName(tmp).StartsWith("Endfield Tests "))Directory.Delete(tmp,true);}
    }
}
