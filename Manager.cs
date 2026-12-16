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

    readonly Color yellow=Color.FromArgb(248,252,48);
    Color ink,tile,muted;
    bool light,settings,checking;
    static readonly string Theme=Path.ChangeExtension(Config,"theme");
    Label Caption(string text,int x,int y,int width,int height,float size,Color color){
        var l=new Label{Bounds=new Rectangle(x,y,width,height),Text=text,Font=new Font("Microsoft YaHei UI",size,FontStyle.Bold),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        Controls.Add(l);return l;
    }
    class ActionButton:Button{
        internal string code;
        int lift;
        System.Windows.Forms.Timer fx;

        public ActionButton(){
            DoubleBuffered=true;fx=new System.Windows.Forms.Timer{Interval=16};
            fx.Tick+=delegate{int target=ClientRectangle.Contains(PointToClient(Cursor.Position))?8:0;
                lift+=Math.Sign(target-lift);Invalidate();if(lift==target)fx.Stop();};
            MouseEnter+=delegate{fx.Start();};MouseLeave+=delegate{fx.Start();};
        }
        protected override void Dispose(bool disposing){if(disposing)fx.Dispose();base.Dispose(disposing);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Parent.BackColor);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int d=code==null?18:30;
            using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
                path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d-1,0,d,d,270,90);
                path.AddArc(Width-d-1,Height-d-1,d,d,0,90);path.AddArc(0,Height-d-1,d,d,90,90);path.CloseFigure();
                using(var b=new SolidBrush(BackColor))g.FillPath(b,path);
                using(var b=new SolidBrush(Color.FromArgb(MouseButtons==MouseButtons.Left&&lift>0?50:lift*3,ForeColor)))g.FillPath(b,path);
                if(Focused&&ShowFocusCues)using(var pen=new Pen(ForeColor,3))g.DrawPath(pen,path);
            }
            var center=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine;
            if(code==null)TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,center);
            else{
                using(var f=new Font("Consolas",11,FontStyle.Bold))TextRenderer.DrawText(g,code,f,new Point(23,19),ForeColor);
                TextRenderer.DrawText(g,Text,Font,new Point(20,59),ForeColor);
                TextRenderer.DrawText(g,"→",Font,new Point(Width-76+lift,56),ForeColor);
            }
        }
    }
    void Btn(string title,int x,int y,int w,int h,Action action,Color bg,Color fg,float size=10,string code=null){
        var b=new ActionButton{Text=title,code=code,Bounds=new Rectangle(x,y,w,h),Font=new Font("Microsoft YaHei UI",size,FontStyle.Bold),BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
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
    void Detect(){Detect(false);}
    void Detect(bool rescan){
        string[] games;
        var current=Paths(); if(rescan)current[2]="";
        var p=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory,current,out games);
        if(games.Length==0&&Engine.ValidGame(Paths()[2])){p[2]=Paths()[2];games=new[]{p[2]};}
        for(int i=0;i<2;i++)if(!String.IsNullOrEmpty(p[i]))boxes[i].Text=p[i];
        boxes[2].Text=p[2]??"";RefreshState();
        status.Text=games.Length==1?"已定位游戏目录，请核对路径后保存。":
            games.Length==0?"未找到本体，请选择 Endfield.exe 所在目录。":"检测到多份游戏，请选择一份。";
        if(games.Length>1){
            var menu=new ContextMenuStrip();
            foreach(string candidate in games){
                string selected=candidate;
                menu.Items.Add(selected,null,delegate{boxes[2].Text=selected;RefreshState();});
            }
            if(!settings)Page(true); if(Visible)menu.Show(boxes[2],0,boxes[2].Height);
            else Shown+=delegate{menu.Show(boxes[2],0,boxes[2].Height);};
        }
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
            try{if(!Engine.Shared(p[2])&&Engine.ValidGame(p[2])&&Engine.Launcher(p[i])&&(String.IsNullOrWhiteSpace(p[1-i])||!Engine.Same(p[i],p[1-i])))ready.Add(channels[i]+(Engine.Kind(p[2])==i?"":"（待准备）"));
                else {Engine.Check(p,i);ready.Add(channels[i]);}}
            catch(Exception ex){errors.Add(channels[i]+"  "+ex.Message);}
        }
        if(ready.Count==0||errors.Count>0)throw new IOException(errors.Count==0?"请至少选择一个启动器。":String.Join(Environment.NewLine,errors));
        Save(p);status.Text="已保存   /   本地检查通过   "+String.Join("、",ready);

    }
    bool working;
    static void OpenLink(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
    async void Updates(bool manual){
        if(checking||working)return; checking=true;
        try{
            string newer=await System.Threading.Tasks.Task.Run(()=>Online.NewRelease());
            if(working||IsDisposed||!Enabled)return;
            if(newer!=null){
                if(MessageBox.Show(this,"发现 "+newer+"。自动下载并校验更新包？下载后请退出旧版，再手动替换。","Endfield Manager",MessageBoxButtons.YesNo)==DialogResult.Yes){
                    working=true;Enabled=false;status.Text="正在下载并校验 "+newer;
                    try{
                        var folder=Path.Combine(Path.GetDirectoryName(Config),"Updates",newer);
                        string file=await System.Threading.Tasks.Task.Run(()=>Online.DownloadRelease(newer,folder));
                        status.Text="校验通过。退出管理器后，用下载的 EXE 替换旧版。";
                        Process.Start("explorer.exe","/select,\""+file+"\"");
                    }finally{working=false;Enabled=true;}
                }
            }else if(manual)MessageBox.Show("当前版本 "+Online.Tag+"，未发现更新。支持游戏 "+Online.GameVersion+"。");
        }catch(Exception e){
            if(!IsDisposed&&!working){
                if(manual||!Enabled||status.Text.StartsWith("正在下载并校验")){
                    status.Text="更新失败，可通过 GitHub Releases 手动下载。";
                    if(MessageBox.Show("无法完成更新。打开 GitHub Releases？\n"+e.Message,Text,MessageBoxButtons.YesNo)==DialogResult.Yes)
                        try{OpenLink(Online.Releases);}catch{MessageBox.Show(Online.Releases);}
                }else status.Text="无法检查更新，可在设置与维护中重试。";
            }
        }finally{checking=false;}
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
                string[] found;var detected=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory,p,out found);
                if(Engine.Launcher(detected[i])){boxes[i].Text=detected[i];Page(true);status.Text="发现启动器，请核对路径后保存，再返回首页启动。";return;}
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
        finally{working=false;Enabled=true;RefreshState();}
    }
    async void StopAll(){
        if(MessageBox.Show("将关闭所选目录中的两个启动器，必要时结束其后台进程。请确认没有下载、更新或修复任务。","关闭启动器",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        Enabled=false;
        try{Shutdown.Dirs=Paths().Take(2).ToArray();int n=await System.Threading.Tasks.Task.Run(()=>Shutdown.CloseAll());
            status.Text=new[]{"未找到所选目录下的启动器进程。","已关闭所选启动器。","游戏或更新程序正在运行，已停止关闭。","请从系统托盘手动退出剩余启动器。"}[n];
        }catch(Exception e){MessageBox.Show(e.Message);}finally{Enabled=true;}
    }

    Label state;
    void RefreshState(){
        int k=Engine.Kind(Paths()[2]);
        state.Text=k<0?"待定位游戏":(k==0?"当前文件  ·  官服":"当前文件  ·  B 服");
    }
    void Restore(){
        var game=Paths()[2].TrimEnd('\\','/');
        Online.Require(Engine.ValidGame(game)&&Engine.Shared(game),"未发现双服配置，请先核对游戏目录。");
        Online.Require(!Path.GetFullPath(Application.ExecutablePath).StartsWith(game+".Switch"+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"请将管理器移到 .Switch 目录外。");
        int k=Engine.Kind(game);
        var name=k==0?"官服":"B 服";
        Payload.Idle();
        if(MessageBox.Show(this,"保留当前"+name+"？\n"+game+"\n\n请先确认该服可以独立进游戏。如需保留另一服，请取消并先切服。\n此操作停用双服，保留备用文件，不卸载启动器。重新切服可能需要重新下载。","恢复单服",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        Payload.Idle();
        var saved=Engine.Detach(game,k);
        status.Text="已恢复"+name+"。请用原版启动器验证。";
        MessageBox.Show(status.Text+"\n备用文件保留在：\n"+saved);
    }
    void Page(bool maintenance){
        settings=maintenance;
        string message=status==null?"":status.Text;
        SuspendLayout();
        foreach(var b in boxes)Controls.Remove(b);
        foreach(var c in Controls.Cast<Control>().ToArray())c.Dispose();
        ink=light?Color.FromArgb(25,29,35):Color.WhiteSmoke;
        tile=light?Color.White:Color.FromArgb(47,52,57);
        muted=light?Color.FromArgb(80,87,96):Color.FromArgb(180,190,197);
        BackColor=light?Color.FromArgb(233,236,238):Color.FromArgb(22,25,29);
        var black=Color.FromArgb(26,29,31);
        Caption("///",27,15,46,42,17,light?black:yellow);
        Caption("ENDFIELD  MANAGER",72,15,285,42,15,ink);
        Caption("BETA  04",343,15,100,42,10,muted);
        Btn(light?"深色模式":"浅色模式",494,18,108,37,()=>{light=!light;Page(settings);Directory.CreateDirectory(Path.GetDirectoryName(Config));File.WriteAllText(Theme,light?"light":"dark");},tile,ink);
        Btn(settings?"←  返回首页":"设置与维护  →",614,18,151,37,()=>Page(!settings),tile,ink);
        state=Caption("",28,77,290,35,12,ink);RefreshState();
        if(!settings){
            Btn("启动官服",30,124,360,134,()=>Launch(0),yellow,black,21,"01    /    OFFICIAL");
            Btn("启动 B 服",405,124,360,134,()=>Launch(1),tile,ink,21,"02    /    BILIBILI");
            Caption("切服前请退出游戏。下载、更新或修复期间，请勿关闭启动器。",30,276,735,34,10,muted);
            Btn("关闭全部启动器",30,318,735,58,StopAll,Color.FromArgb(191,49,61),Color.White,14);
            Btn("配置路径",30,395,156,42,()=>Page(true),tile,ink);
            Btn("定位帮助",197,395,156,42,Help,tile,ink);
            Btn("检查更新",609,395,156,42,()=>Updates(true),tile,ink);
        }else{
            Btn("自动识别",495,74,126,40,()=>Detect(true),tile,ink);
            Btn("检查并保存",633,74,132,40,()=>{ValidatePaths();RefreshState();},yellow,black);
            for(int j=0;j<3;j++){
                int i=j,y=130+i*53;
                Caption(new[]{"官服启动器","B 服启动器","游戏目录"}[i],30,y,120,40,10,ink);
                boxes[i].Bounds=new Rectangle(154,y+6,509,32);boxes[i].BackColor=tile;boxes[i].ForeColor=ink;
                Controls.Add(boxes[i]);Btn("选择",676,y,89,39,()=>Browse(i),tile,ink);
            }
            Caption("前两项分别选择 Launcher.exe 所在目录，游戏只选一个 Endfield.exe 所在目录。",30,288,735,35,10,muted);
            Btn("检查更新",30,342,148,43,()=>Updates(true),tile,ink);
            Btn("GitHub Releases",190,342,192,43,()=>OpenLink(Online.Releases),tile,ink);
            Btn("定位帮助",394,342,148,43,Help,tile,ink);
            Btn("恢复单服",609,342,156,43,Restore,tile,ink);
            Caption("恢复单服会保留当前渠道，停用双服切换并保留备份。",30,397,735,36,10,muted);
        }
        status=Caption(message,30,452,735,46,10,muted);ResumeLayout();
    }
    public Manager(bool preview){
        Text="Endfield Manager  /  Beta 4";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
        ClientSize=new Size(795,513);Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        for(int i=0;i<3;i++){
            boxes[i]=new TextBox{Font=new Font("Microsoft YaHei UI",10),BorderStyle=BorderStyle.FixedSingle};
            boxes[i].TextChanged+=delegate{if(status!=null)status.Text="路径已更改，请检查并保存。";};
        }
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
        if(preview){Page(false);return;}
        try{light=File.Exists(Theme)&&File.ReadAllText(Theme)=="light";}catch(IOException){}
        Page(false);
        try{if(File.Exists(Config)){var p=Engine.Normalize(File.ReadAllLines(Config));FillPaths(p);
            if(!Engine.ValidGame(p[2])||!Engine.Launcher(p[0])||!Engine.Launcher(p[1]))Detect();
            else status.Text="已载入上次使用的游戏目录。";
        }else Detect();}catch(Exception e){status.Text=e.Message;}
        RefreshState();if(!settings&&!Engine.ValidGame(Paths()[2])&&(Engine.Launcher(Paths()[0])||Engine.Launcher(Paths()[1])))Page(true);
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles(); Online.Init();
        if(args.Length==1&&args[0]=="--preview"){
            using(var f=new Manager(true)){
                f.FillPaths(new[]{@"E:\Endfield\Official",@"E:\Endfield\Bilibili",@"E:\Endfield\Game"});
                f.status.Text="示例配置  /  两服共用一个游戏目录";
                f.Show();
                foreach(string name in new[]{"preview","light","settings"}){
                    f.light=name=="light";f.Page(name=="settings");f.state.Text="当前文件  ·  官服";
                    using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
                        using(var g=Graphics.FromImage(bmp))g.Clear(f.BackColor);
                        foreach(Control c in f.Controls)c.DrawToBitmap(bmp,c.Bounds);
                        bmp.Save(Path.GetFullPath(name+".png"));
                    }
                }
            }return;
        }
        using(var mutex=new Mutex(false,@"Local\EndfieldSingleGame")){
            if(!mutex.WaitOne(0)){MessageBox.Show("切换器已在运行。");return;}
            try{using(var f=new Manager(false)){
                f.Shown+=delegate{f.Updates(false);};Application.Run(f);
            }}finally{mutex.ReleaseMutex();}
        }
    }
}
