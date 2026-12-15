using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading;

class Manager : Form {
    static readonly string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EndfieldManager","paths.txt");
    TextBox[] boxes=new TextBox[3];
    Label status;
    Color dark=Color.FromArgb(26,28,29), yellow=Color.FromArgb(255,220,35);
    Label Caption(string text,int x,int y,int width,int height,float size,Color color){
        var l=new Label{Bounds=new Rectangle(x,y,width,height),Text=text,Font=new Font("Microsoft YaHei UI",size,FontStyle.Bold),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(l);return l;
    }
    void ButtonAt(string title,int x,int y,int w,int h,Color color,Action action){
        var b=new Button{Text=title,Bounds=new Rectangle(x,y,w,h),BackColor=color,ForeColor=dark,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        b.Click+=delegate{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,Text);}};
        Controls.Add(b);
    }
    string[] Paths(){return boxes.Select(b=>b.Text.Trim().Trim('"')).ToArray();}
    void FillPaths(string[] p){for(int i=0;i<3;i++)boxes[i].Text=p[i]??"";}
    void Browse(int i){
        using(var dlg=new FolderBrowserDialog{Description=i<2?"选择 Launcher.exe 所在目录":"选择 Endfield.exe 所在目录",ShowNewFolderButton=false}){
            if(Directory.Exists(boxes[i].Text))dlg.SelectedPath=boxes[i].Text;
            if(dlg.ShowDialog()==DialogResult.OK)boxes[i].Text=dlg.SelectedPath;
        }
    }
    void Detect(){var p=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
        for(int i=0;i<3;i++)if(!String.IsNullOrEmpty(p[i]))boxes[i].Text=p[i];
        status.Text="自动识别完成，请核对路径后保存。";
    }
    void Save(string[] p){
        Directory.CreateDirectory(Path.GetDirectoryName(Config));
        File.WriteAllLines(Config,p);
    }
    void ValidatePaths(){
        var p=Paths();
        if(String.IsNullOrWhiteSpace(p[2]))throw new IOException("请选择一个游戏目录。");
        string[] channels={"官服","B 服"};
        var ready=new System.Collections.Generic.List<string>();
        var errors=new System.Collections.Generic.List<string>();
        for(int i=0;i<2;i++){
            if(String.IsNullOrWhiteSpace(p[i]))continue;
            try{Engine.Check(p,i);ready.Add(channels[i]);}
            catch(Exception ex){errors.Add(channels[i]+"  "+ex.Message);}
        }
        if(ready.Count==0)throw new IOException(errors.Count==0?"请至少选择一个启动器。":String.Join(Environment.NewLine,errors));
        Save(p);status.Text="已保存   /   本地检查通过   "+String.Join("、",ready);
        if(errors.Count>0)MessageBox.Show(String.Join(Environment.NewLine,errors),Text);
    }
    bool working;
    static void OpenLink(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
    async void Updates(bool manual){
        try{
            string newer=await System.Threading.Tasks.Task.Run(()=>Online.NewRelease());
            if(working||IsDisposed)return;
            if(newer!=null){
                if(MessageBox.Show(this,"发现新版本 "+newer+"，打开 GitHub 发布页查看更新？","Endfield Manager",MessageBoxButtons.YesNo)==DialogResult.Yes)
                    OpenLink(Online.Releases+"/tag/"+newer);
            }else if(manual)MessageBox.Show("当前版本 "+Online.Tag+"，未发现更新。支持游戏 "+Online.GameVersion+"。");
        }catch(Exception e){if(manual)MessageBox.Show("无法检查更新。\n"+e.Message);}
    }
    void Help(){
        string path=Paths()[2];
        if(!Engine.Exists(path,"Endfield.exe")){
            MessageBox.Show("请先用任一原版启动器安装一份游戏，再选择 Endfield.exe 所在目录。本工具不下载游戏本体。");return;
        }
        string message="若显示「下载游戏」，请不要重新下载。\n\n1. 退出游戏，确认无更新任务，再关闭全部启动器。\n2. 从这里启动出问题的渠道。\n3. 在原版启动器中重新定位已有游戏，选择：\n"+path+"\n\n复制此路径？";
        if(MessageBox.Show(this,message,"安装与定位",MessageBoxButtons.YesNo)==DialogResult.Yes)Clipboard.SetText(path);
    }
    async void Launch(int i){
        if(working)return;
        working=true;Enabled=false;
        try{
            string[] p=Paths();
            for(int j=0;j<3;j++)if(p[j].Length>0){
                Online.Require(Path.IsPathRooted(p[j])&&!p[j].StartsWith(@"\\"),"请选择本机完整目录。");
                p[j]=Path.GetFullPath(p[j]).TrimEnd('\\','/');
                Online.Require(p[j].Length>3,"请勿选择磁盘根目录。");
            }
            string game=p[2];
            if(!Engine.Launcher(p[i])){
                string name=i==0?"鹰角官网":"哔哩哔哩游戏中心";
                if(MessageBox.Show(this,"未找到启动器。已安装可点「选择」手动定位。要通过浏览器从"+name+"下载启动器吗？不会自动安装或下载游戏本体。","缺少启动器",MessageBoxButtons.YesNo)==DialogResult.Yes){
                    string url;
                    try{url=await System.Threading.Tasks.Task.Run(()=>Online.Installer(i));}
                    catch{url=Online.Sites[i];}
                    OpenLink(url);
                    status.Text="请安装启动器后重新识别。已有游戏时不要重新下载游戏本体。";
                }
                return;
            }
            if(!Engine.Exists(game,"Endfield.exe")||!Directory.Exists(Engine.P(game,Engine.Assets+@"\VFS"))){
                MessageBox.Show("未找到完整游戏。请选择游戏目录，或用任一原版启动器自行安装一份。本工具不会下载游戏本体。");return;
            }
            if(p[1-i].Length>0&&Engine.Same(p[i],p[1-i]))throw new IOException("两个启动器不能使用同一目录。");
            foreach(var dir in new[]{p[0],p[1],AppDomain.CurrentDomain.BaseDirectory})
                if(dir.Length>0)Online.Require(!(dir.TrimEnd('\\')+"\\").StartsWith(game+"\\",StringComparison.OrdinalIgnoreCase),"请把启动器和管理器放在游戏目录外。");
            Shutdown.Dirs=p.Take(2).ToArray();
            Payload.Idle();
            int original=Engine.Kind(game);
            if(!Engine.Shared(game)&&original!=i){
                Online.Require(original>=0,"渠道无法识别，请用原版启动器核对安装。");
                string size=(Payload.Amount(i)/1048576.0).ToString("F0");
                if(MessageBox.Show(this,"将从鹰角服务器获取约 "+size+" MiB 的差异文件，复用本机资源，不下载完整游戏。\n\n工具会在游戏目录旁创建 .Switch，切换时移动渠道目录。请备份重要数据，不要同时打开原版启动器。继续吗？","首次切换",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                var progress=new Progress<string>(s=>{if(working)status.Text=s;});
                await System.Threading.Tasks.Task.Run(()=>Payload.Prepare(game,i,s=>((IProgress<string>)progress).Report(s)));
            }
            Engine.Check(p,i);
            Save(p);
            if(Engine.Shared(game)){
                status.Text="正在检查版本和渠道文件，请勿启动游戏…";
                await System.Threading.Tasks.Task.Run(()=>{
                    Payload.Idle();
                    if(original!=i)Online.Base(i);
                    Engine.Switch(game,i,true,null);
                });
            }
            Process.Start(new ProcessStartInfo(Engine.P(p[i],"Launcher.exe")){WorkingDirectory=p[i],UseShellExecute=true});
            status.Text="已请求打开"+(i==0?"官服":"B 服")+"启动器。若提示下载，请点「定位帮助」。";
        }catch(Exception e){status.Text="操作未完成，请查看提示。";MessageBox.Show(e.Message,Text);}
        finally{working=false;Enabled=true;}
    }
    async void StopAll(){
        if(MessageBox.Show("将关闭所选目录中的两个启动器，必要时结束其后台进程。请确认没有下载、更新或修复任务。","关闭启动器",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        Enabled=false;
        try{Shutdown.Dirs=Paths().Take(2).ToArray();int n=await System.Threading.Tasks.Task.Run(()=>Shutdown.CloseAll());
            status.Text=new[]{"未找到所选目录下的启动器进程。","已关闭所选启动器。","游戏或更新程序正在运行，已停止关闭。","请从系统托盘手动退出剩余启动器。"}[n];
        }catch(Exception e){MessageBox.Show(e.Message);}finally{Enabled=true;}
    }
    public Manager(){
        Text="Endfield Manager   /   终末地双服切换器";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize=new Size(746,465);Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=Color.FromArgb(241,242,239);
        Caption("    ENDFIELD   /   MANAGER",0,0,746,78,18,yellow).BackColor=dark;
        ButtonAt("自动识别",595,20,122,38,yellow,Detect);Controls[Controls.Count-1].BringToFront();
        string[] labels={"官服启动器","B 服启动器","游戏目录"};
        int row=0;
        foreach(int i in new[]{0,1,2}){
            int y=100+row++*52;
            Caption(labels[i],24,y,125,34,10,dark);
            boxes[i]=new TextBox{Bounds=new Rectangle(152,y+4,475,30),Font=new Font("Microsoft YaHei UI",10),BorderStyle=BorderStyle.FixedSingle};
            boxes[i].TextChanged+=delegate{if(status!=null)status.Text="路径已更改，请检查并保存。";};
            Controls.Add(boxes[i]);ButtonAt("选择",638,y,80,33,Color.White,()=>Browse(i));
        }
        status=Caption("",24,263,695,36,10,dark);
        Caption("只从这里切服，先退出游戏和两个启动器。首次切换将询问是否获取差异文件。",24,296,700,33,9,Color.DimGray);
        ButtonAt("启动官服",25,343,340,51,yellow,()=>Launch(0));
        ButtonAt("启动 B 服",379,343,340,51,yellow,()=>Launch(1));
        ButtonAt("检查并保存",25,408,166,39,Color.White,ValidatePaths);
        ButtonAt("定位帮助",208,408,150,39,Color.White,Help);
        ButtonAt("检查更新",378,408,150,39,Color.White,()=>Updates(true));
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
        ButtonAt("关闭全部启动器",547,408,172,39,Color.White,StopAll);
        try{if(File.Exists(Config)){var p=Engine.Normalize(File.ReadAllLines(Config));FillPaths(p);status.Text=String.IsNullOrWhiteSpace(p[2])?"请选择一个游戏目录。":"已载入本机路径。";}else Detect();}catch(Exception e){status.Text=e.Message;}
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles(); Online.Init();
        using(var mutex=new Mutex(false,@"Local\EndfieldSingleGame")){
            if(!mutex.WaitOne(0)){MessageBox.Show("切换器已在运行。");return;}
            try{using(var f=new Manager()){
                if(args.Length==1&&args[0]=="--preview"){
                    f.Show();f.FillPaths(new[]{"D:\\Endfield\\Official","D:\\Endfield\\Bilibili","D:\\Endfield\\Game"});
                    f.status.Text="示例配置  /  两服共用游戏目录";
                    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save(Path.GetFullPath("preview.png"));}return;}
                f.Shown+=delegate{f.Updates(false);};Application.Run(f);
            }}finally{mutex.ReleaseMutex();}
        }
    }
}
