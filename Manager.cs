using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading;

partial class Manager : Form {
    static readonly string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EndfieldManager","paths.txt");
    TextBox[] boxes=new TextBox[4];
    Label status;

    readonly Color yellow=Color.FromArgb(255,252,0);
    Color ink,tile,muted;
    bool light,settings,checking;
    static readonly string Theme=Path.ChangeExtension(Config,"theme");
    Label Caption(string text,int x,int y,int width,int height,float size,Color color){
        var l=new Label{Bounds=Box(x,y,width,height),Text=text,Font=Face(size),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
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
            var g=e.Graphics;g.Clear(Top<((Manager)Parent).U(68)&&((Manager)Parent).shellReady?Color.FromArgb(21,22,24):Parent.BackColor);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var host=(Manager)Parent;
            var unit=new Func<int,int>(host.U);
            if(Text=="关闭窗口"||Text=="最小化"){
                g.Clear(BackColor);bool over=ClientRectangle.Contains(PointToClient(Cursor.Position));
                if(over)using(var b=new SolidBrush(Text=="关闭窗口"?Color.FromArgb(194,49,63):Color.FromArgb(66,68,71)))
                using(var p=Rounded(Width,Height,unit(16)))g.FillPath(b,p);
                int cx=Width/2,cy=Height/2,r=unit(6);
                using(var pen=new Pen(over&&Text=="关闭窗口"?Color.White:ForeColor,Math.Max(1.45f,1.5f*host.zoom))){
                    if(Text=="最小化")g.DrawLine(pen,cx-r,cy,cx+r,cy);
                    else{g.DrawLine(pen,cx-r,cy-r,cx+r,cy+r);g.DrawLine(pen,cx+r,cy-r,cx-r,cy+r);}
                }
                if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
                return;
            }
            int d=unit(code==null?19:32);
            using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
                path.AddLines(new[]{new Point(0,0),new Point(Width,0),new Point(Width,Height-d/2),new Point(Width-d/2,Height),new Point(0,Height)});
                path.CloseFigure();
                using(var b=new SolidBrush(BackColor))g.FillPath(b,path);
                using(var b=new SolidBrush(Color.FromArgb(MouseButtons==MouseButtons.Left&&lift>0?50:lift*3,ForeColor)))g.FillPath(b,path);
                if(Focused&&ShowFocusCues)using(var pen=new Pen(ForeColor,3))g.DrawPath(pen,path);
            }
            var center=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine;
            if(code==null)TextRenderer.DrawText(g,Text,Font,ClientRectangle,ForeColor,center);
            else{
                using(var f=host.Face(24,"Arial"))TextRenderer.DrawText(g,code.Substring(0,2),f,new Point(unit(12),unit(8)),ForeColor.GetBrightness()>.5f?Color.Silver:ControlPaint.Dark(BackColor));
                using(var f=host.Face(9,"Consolas"))TextRenderer.DrawText(g,code.Substring(2),f,new Point(unit(81),unit(4)),ForeColor);
                TextRenderer.DrawText(g,Text,Font,new Point(unit(78),unit(21)),ForeColor);
                using(var pen=new Pen(ForeColor,2f*host.zoom)){
                    int x=Width-unit(34-lift),y=unit(22),r=unit(11);
                    g.DrawLine(pen,x-unit(16),y+unit(16),x,y);
                    g.DrawLines(pen,new[]{new Point(x-r,y),new Point(x,y),new Point(x,y+r)});
                }
            }
        }
    }
    void Btn(string title,int x,int y,int w,int h,Action action,Color bg,Color fg,float size=10,string code=null){
        var b=new ActionButton{Text=title,code=code,Bounds=Box(x,y,w,h),Font=Face(size),BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.Click+=delegate{try{
            action();}catch(Exception ex){Notice(ex.Message,Text);}};
        Controls.Add(b);
    }
    string[] Paths(){return boxes.Select(b=>b.Text.Trim().Trim('"')).ToArray();}
    void FillPaths(string[] p){for(int i=0;i<4;i++)boxes[i].Text=p[i]??"";}
    void Browse(int i){
        using(var dlg=new FolderBrowserDialog{Description=i!=2?"选择 Launcher.exe 所在目录":"选择 Endfield.exe 所在目录",ShowNewFolderButton=false}){
            if(Directory.Exists(boxes[i].Text))dlg.SelectedPath=boxes[i].Text;
            if(dlg.ShowDialog()==DialogResult.OK)boxes[i].Text=dlg.SelectedPath;
        }
    }
    void Detect(){Detect(false);}
    void Detect(bool rescan){
        string[] games;
        var current=Paths(); if(rescan)current[2]="";
        var p=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory,current,out games);
        if(rescan){
            games=Engine.WithSelection(games,Paths()[2]);
            p[2]=games.Length==1?games[0]:null;
        }
        FillPaths(p);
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
    void CopyGame(){
        string path=Engine.CopyPath(Paths()[2]);
        try{
            Clipboard.SetText(path);
            status.Text="已复制。请在原版启动器定位已有游戏，按 Ctrl+V 粘贴路径。";
        }catch(System.Runtime.InteropServices.ExternalException){
            boxes[2].Focus();boxes[2].SelectAll();
            status.Text="剪贴板正忙。已选中游戏目录，请稍后按 Ctrl+C 复制。";
        }
    }
    void Save(string[] p){
        Directory.CreateDirectory(Path.GetDirectoryName(Config));
        string file=Path.ChangeExtension(Config,"v1");
        string tmp=file+"."+Guid.NewGuid().ToString("N");
        File.WriteAllLines(tmp,p.Concat(new[]{"channels-v1"}));
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
    void ValidatePaths(){
        var p=Paths();
        if(String.IsNullOrWhiteSpace(p[2]))throw new IOException("请选择一个游戏目录。");
        string[] channels={"官服","B 服","国际服"};
        var ready=new System.Collections.Generic.List<string>();
        var errors=new System.Collections.Generic.List<string>();
        if(!Engine.ValidGame(p[2]))throw new IOException("请选择有效的非 Steam 游戏目录。");
        for(int i=0;i<3;i++){
            var dir=p[Engine.Slot(i)];
            if(String.IsNullOrWhiteSpace(dir))continue;
            try{
                Engine.Unique(p,i);
                Online.Require(Engine.Launcher(dir),"请选择 Launcher.exe 所在目录。");
                bool missing=Engine.Missing(p[2],i);
                if(!missing)Engine.Check(p,i);
                else if(Engine.Shared(p[2]))Engine.Switch(p[2],Engine.Kind(p[2]),false,null);
                ready.Add(channels[i]+(missing?"（待准备）":""));
            }catch(Exception ex){errors.Add(channels[i]+"  "+ex.Message);}
        }
        if(ready.Count==0||errors.Count>0)throw new IOException(errors.Count==0?"请至少选择一个启动器。":String.Join(Environment.NewLine,errors));
        Save(p);status.Text="已保存   /   本地检查通过   "+String.Join("、",ready);

    }
    bool working,explicitCheck;
    static void OpenLink(string url){Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
    async void Updates(bool manual){
        if(working)return; if(checking){if(manual){explicitCheck=true;status.Text="正在检查更新…";}return;} checking=true;explicitCheck=manual;if(manual)status.Text="正在检查更新…";
        try{
            string newer=await System.Threading.Tasks.Task.Run(()=>Online.NewRelease());
            if(working||IsDisposed||!Enabled||sub==1||sub==3)return;
            if(newer!=null){
                status.Text="发现新版本  ·  "+newer;
                if(Notice("发现 "+newer+"。自动下载并校验更新包？下载后请退出旧版，再手动替换。","Endfield Manager",MessageBoxButtons.YesNo)==DialogResult.Yes){
                    working=true;Enabled=false;status.Text="正在下载并校验 "+newer;
                    try{
                        var folder=Path.Combine(Path.GetDirectoryName(Config),"Updates",newer);
                        string file=await System.Threading.Tasks.Task.Run(()=>Online.DownloadRelease(newer,folder));
                        status.Text="校验通过。退出管理器后，用下载的 EXE 替换旧版。";
                        Process.Start("explorer.exe","/select,\""+file+"\"");
                    }finally{working=false;Enabled=true;}
                }
            }else if(explicitCheck)status.Text="已是最新版本  ·  "+Online.Tag+"     支持游戏 "+Online.GameVersion;
        }catch(Exception){
            if(!IsDisposed&&!working&&sub!=1&&sub!=3){
                if(explicitCheck||status.Text.StartsWith("正在下载并校验")){
                    status.Text="更新未完成，当前版本仍可使用。";
                    Page(false,2);
                }else status.Text="自动检查更新失败，可点击「检查更新」重试。";
            }
        }finally{checking=false;explicitCheck=false;}
    }
    async void Launch(int i){
        if(working)return;
        working=true;Enabled=false;
        try{
            string[] p=Paths();
            for(int j=0;j<4;j++)if(p[j].Length>0){
                Online.Require(Path.IsPathRooted(p[j])&&!p[j].StartsWith(@"\\"),"请选择本机完整目录。");
                p[j]=Path.GetFullPath(p[j]).TrimEnd('\\','/');
                Online.Require(p[j].Length>3,"请勿选择磁盘根目录。");
            }
            string game=p[2];
            int slot=Engine.Slot(i);string launcher=p[slot];
            if(!Engine.Launcher(launcher)){
                string[] found;var detected=Engine.Detect(AppDomain.CurrentDomain.BaseDirectory,p,out found);
                if(Engine.Launcher(detected[slot])){boxes[slot].Text=detected[slot];Page(true);status.Text="发现启动器，请核对路径后保存，再返回首页启动。";return;}
                string name=i==2?"GRYPHLINK 官网":i==0?"鹰角官网":"哔哩哔哩游戏中心";
                if(Notice("未找到启动器。已安装可点「选择」手动定位。要通过浏览器从"+name+"下载启动器吗？不会自动安装或下载游戏本体。","缺少启动器",MessageBoxButtons.YesNo)==DialogResult.Yes){
                    string url;
                    try{url=await System.Threading.Tasks.Task.Run(()=>Online.Installer(i));}
                    catch{url=Online.Sites[i];}
                    OpenLink(url);
                    status.Text="请安装启动器后重新识别。已有游戏时不要重新下载游戏本体。";
                }
                return;
            }
            if(!Engine.Exists(game,"Endfield.exe")||!Directory.Exists(Engine.P(game,Engine.Assets+@"\VFS"))){
                Notice("未找到完整游戏。请选择游戏目录，或用任一原版启动器自行安装一份。本工具不会下载游戏本体。");return;
            }
            Engine.Unique(p,i);
            Online.Require(Engine.ValidGame(game),"请选择有效的非 Steam 游戏目录。");
            foreach(var dir in new[]{p[0],p[1],p[3],AppDomain.CurrentDomain.BaseDirectory})
                if(dir.Length>0)Online.Require(!(dir.TrimEnd('\\')+"\\").StartsWith(game+"\\",StringComparison.OrdinalIgnoreCase),"请把启动器和管理器放在游戏目录外。");
            Shutdown.Dirs=Engine.Launchers(p);
            Payload.Idle();
            int original=Engine.Kind(game);
            if(Engine.Missing(game,i)){
                Online.Require(original>=0,"渠道无法识别，请用原版启动器核对安装。");
                string size=(Payload.Amount(original,i)/1048576.0).ToString("F0");
                if(Notice("将从官方服务器获取约 "+size+" MiB 的差异文件，复用本机资源，不下载完整游戏。\n\n工具会在游戏目录旁使用 .Switch，切换时移动渠道目录。请备份重要数据，不要同时打开原版启动器。继续吗？","首次切换",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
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
            Process.Start(new ProcessStartInfo(Engine.P(launcher,"Launcher.exe")){WorkingDirectory=launcher,UseShellExecute=true});
            status.Text="已请求打开"+(i==0?"官服":i==1?"B 服":"国际服")+"启动器。若已有游戏却提示下载，请看「设置 → 帮助」。";
        }catch(Exception e){status.Text="操作未完成，请查看提示。";Notice(e.Message,Text);}
        finally{working=false;Enabled=true;RefreshState();}
    }
    async void StopAll(){
        if(working)return;
        working=true;Enabled=false;status.Text="正在关闭启动器…";
        try{Shutdown.Dirs=Engine.Launchers(Paths());int n=await System.Threading.Tasks.Task.Run(()=>Shutdown.CloseAll());
            status.Text=new[]{"当前没有需要关闭的启动器。","已关闭所选启动器。","游戏或更新程序正在运行，已停止关闭。","请从系统托盘手动退出剩余启动器。"}[n];
        }catch(Exception e){status.Text="未能关闭启动器："+e.Message;}finally{working=false;Enabled=true;}
    }

    Label state;
    void RefreshState(){
        int k=Engine.ValidGame(Paths()[2])?Engine.Kind(Paths()[2]):-1;
        SetChannel(k);if(!settings&&sub==0)return;state.Text=k<0?"待定位游戏":(k==0?"当前文件  ·  官服":k==2?"当前文件  ·  国际服":"当前文件  ·  B 服");
    }
    int sub;
    void Restore(int keep){
        var game=Paths()[2].TrimEnd('\\','/');
        Online.Require(Engine.ValidGame(game)&&Engine.Shared(game),"未发现多服配置，请先核对游戏目录。");
        Online.Require(!Path.GetFullPath(Application.ExecutablePath).StartsWith(game+".Switch"+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"请将管理器移到 .Switch 目录外。");
        int k=Engine.Kind(game);
        Online.Require(k>=0,"无法识别当前渠道。");
        string name=keep==0?"官服":keep==1?"B 服":"国际服";
        var paths=Paths();paths[2]=game;
        Online.Require(Engine.Launcher(paths[Engine.Slot(keep)]),"请先在设置中选择要保留的启动器。");
        Engine.Unique(paths,keep);
        Online.Require(!Engine.Missing(game,keep),"请先从首页启动并验证要保留的渠道。");
        Payload.Idle();
        string action=k==keep?"将停用多服切换。":"将先切换到"+name+"，再停用多服切换。";
        if(Notice(action+"\n"+game+"\n\n请确认已测试过"+name+"，可以正常进入游戏。\n备用文件会保留，重新切服可能需要下载差异文件。","确认只保留"+name+"？",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        ApplyRestore(keep,k,game,paths,name);
    }
    async void ApplyRestore(int keep,int k,string game,string[] paths,string name){
        working=true;Enabled=false;status.Text="正在核对渠道文件，请勿启动游戏…";
        try{
            string saved=await System.Threading.Tasks.Task.Run(()=>{
                Payload.Idle();
                Online.Require(Engine.Kind(game)==k&&Engine.Shared(game),"游戏状态已变化，请重新检查。");
                Engine.Check(paths,keep);
                if(k!=keep){
                    Online.Base(keep);
                    Payload.Idle();
                    Engine.Switch(game,keep,true,null);
                }
                Payload.Idle();
                return Engine.Detach(game,keep);
            });
            Page(false);status.Text="已恢复"+name+"。请用原版启动器验证。";
            Notice(status.Text+"\n备用文件保留在：\n"+saved);
        }catch(Exception ex){status.Text="恢复未完成，请核对当前渠道。";Notice(ex.Message,Text);}
        finally{working=false;Enabled=true;RefreshState();}
    }
    void Page(bool maintenance,int detail=0){
        string message=status==null||settings!=maintenance||detail!=sub?"":status.Text;
        sub=detail;
        settings=maintenance;
        SuspendLayout();
        foreach(var b in boxes)Controls.Remove(b);
        foreach(var c in Controls.Cast<Control>().ToArray())c.Dispose();
        ink=light?Color.FromArgb(25,29,35):Color.WhiteSmoke;
        tile=light?Color.White:Color.FromArgb(47,52,57);
        muted=light?Color.FromArgb(80,87,96):Color.FromArgb(180,190,197);
        BackColor=light?Color.FromArgb(238,239,236):Color.FromArgb(32,34,36);
        var black=Color.FromArgb(26,29,31);
        Header(black);
        state=Caption("",30,75,410,35,12,ink);RefreshState();
        if(sub==1){
            Caption("你想保留哪个服？",30,121,725,50,19,ink);
            Caption("选好后还会再次确认。若选择另一服，管理器会先切换，再停用多服。",30,177,730,35,10,muted);
            Btn("保留官服",30,233,238,69,()=>Restore(0),tile,ink,14);
            Btn("保留 B 服",277,233,238,69,()=>Restore(1),tile,ink,14);
            Btn("保留国际服",525,233,240,69,()=>Restore(2),tile,ink,14);
            Caption("保留备用文件，不会删除游戏或卸载启动器。",30,326,735,36,10,muted);
        }else if(sub==3){
            state.Text="路径帮助";
            string[] titles={"01   自动识别会找什么？","02   没找到，怎么选？","03   已经装好了，却提示下载？","04   切服前要做什么？"};
            string[] tips={
                "管理器会查本机安装记录和常见目录，寻找官服、B 服、国际服启动器及一份游戏。不会扫描整个硬盘。",
                "已安装的启动器分别选 Launcher.exe 所在目录。游戏选含 Endfield.exe 和 Endfield_Data 的目录。\n缺启动器就回首页点对应服下载。没有游戏时，用任一原版启动器装一份。",
                "① 别点下载。确认游戏未运行，且没有下载、更新或修复任务后，在管理器首页点「关闭全部启动器」。\n② 点右上角「设置」→「复制游戏目录路径」，再点「返回首页」。\n③ 从管理器重新启动出问题的服。在原版启动器中选择定位已有游戏。\n④ 在目录选择窗口按 Ctrl+V 粘贴，确认路径后查看是否恢复「开始游戏」。",
                "确认游戏未运行且没有下载、更新或修复任务，再关闭全部启动器，从首页选服。"};
            int y=115;
            for(int i=0;i<titles.Length;i++){
                Caption(titles[i],30,y,735,26,11,light?ink:yellow);
                int h=i==2?84:i==1?43:25;
                Caption(tips[i],30,y+26,735,h,9,muted);
                y+=h+31;
            }
        }else if(sub==2){
            state.Text="软件更新";
            Caption("暂时无法完成更新",30,121,725,50,19,ink);
            Caption("你可以返回首页重试，或前往发布页下载最新版本。",30,180,735,35,10,muted);
            Btn("打开发布页  →",30,250,196,51,()=>OpenLink(Online.Releases),yellow,black,12);
        }else if(!settings){
            state.Bounds=Box(117,249,128,30);state.TextAlign=ContentAlignment.MiddleCenter;
            Caption("选择启动渠道",354,82,410,42,18,ink);
            Btn("启动官服",356,121,409,60,()=>Launch(0),tile,ink,16,"01OFFICIAL");
            Btn("启动 B 服",356,188,409,60,()=>Launch(1),tile,ink,16,"02BILIBILI");
            Btn("启动国际服",356,255,409,60,()=>Launch(2),tile,ink,15,"03GLOBAL");
            SetChannel(channel);
            Caption("切服前请关闭全部启动器。下载、更新或修复期间请勿关闭。",356,315,420,30,9,muted);
            Btn("检查更新",30,376,120,40,()=>Updates(true),tile,ink,10);
            Btn("关闭全部启动器",594,376,171,40,StopAll,Color.FromArgb(185,48,61),Color.White,11);
        }else{
            Btn("自动识别",478,74,143,40,()=>Detect(true),tile,ink);
            Btn("检查并保存",633,74,132,40,()=>{ValidatePaths();RefreshState();},yellow,black);
            for(int j=0;j<4;j++){
                int i=new[]{0,1,3,2}[j],y=120+j*48;
                Caption(new[]{"官服启动器","B 服启动器","游戏目录","国际服启动器"}[i],30,y,120,40,10,ink);
                boxes[i].Bounds=Box(154,y+6,509,32);boxes[i].BackColor=tile;boxes[i].ForeColor=ink;
                Controls.Add(boxes[i]);Btn("选择",676,y,89,39,()=>Browse(i),tile,ink);
            }

            Btn("复制游戏目录路径",30,322,181,45,CopyGame,tile,ink);
            Btn("帮助",222,322,96,45,()=>Page(true,3),tile,ink);
            Btn("恢复单服  →",590,322,175,45,()=>{Online.Require(Engine.Shared(Paths()[2].TrimEnd((char)92,'/')),"此目录尚未启用多服，无需恢复。");Page(true,1);},tile,ink);
        }
        status=Caption(sub>=2?"":message,30,383,735,43,10,muted);
        if(!settings&&sub==0)status.Bounds=Box(160,365,425,65);status.Visible=sub<2;
        status.TextChanged+=delegate{expiry.Stop();if(status.Text.Length>0)expiry.Start();};
        ResumeLayout();Invalidate();
    }
    public Manager(bool preview){
        Text="Endfield Manager  /  1.0.0";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
        ClientSize=new Size(795,458);Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;
        for(int i=0;i<4;i++){
            boxes[i]=new TextBox{Font=new Font("Microsoft YaHei UI",10),BorderStyle=BorderStyle.FixedSingle};
            boxes[i].TextChanged+=delegate{if(status!=null)status.Text="路径已更改，请检查并保存。";};
        }
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working)e.Cancel=true;};
        InitDial();StartShell(preview);if(preview){Page(false);return;}
        try{light=File.Exists(Theme)&&File.ReadAllText(Theme)=="light";}catch(IOException){}
        Page(false);
        try{var file=Path.ChangeExtension(Config,"v1");if(!File.Exists(file))file=Config;if(File.Exists(file)){var p=Engine.Normalize(File.ReadAllLines(file));FillPaths(p);
            if(!Engine.ValidGame(p[2])||!Engine.Launcher(p[0])||!Engine.Launcher(p[1])||!Engine.Launcher(p[3]))Detect();
            else status.Text="已载入上次使用的游戏目录。";
        }else Detect();}catch(Exception e){status.Text=e.Message;}
        RefreshState();if(!settings&&!Engine.ValidGame(Paths()[2])&&(Engine.Launcher(Paths()[0])||Engine.Launcher(Paths()[1])||Engine.Launcher(Paths()[3])))Page(true);
    }
    void Snapshot(string name){
        using(var bmp=new Bitmap(Width,Height)){
            DrawToBitmap(bmp,ClientRectangle);
            int r=U(13);
            for(int x=0;x<r;x++)for(int y=0;y<r;y++){
                double dx=r-x-.5,dy=r-y-.5;
                int alpha=(int)(255*Math.Max(0,Math.Min(1,r+.5-Math.Sqrt(dx*dx+dy*dy))));
                if(alpha==255)continue;
                foreach(int col in new[]{x,Width-1-x}){
                    bmp.SetPixel(col,y,Color.FromArgb(alpha,bmp.GetPixel(r,y)));
                    bmp.SetPixel(col,Height-1-y,Color.FromArgb(alpha,BackColor));
                }
            }
            bmp.Save(Path.GetFullPath(name+".png"));
        }
    }
    [STAThread] static void Main(string[] args){
        EnableDpi();Application.EnableVisualStyles(); Online.Init();
        if(args.Length>=1&&args[0]=="--preview"){
            using(var f=new Manager(true)){
                f.FillPaths(new[]{@"E:\Endfield\Official",@"E:\Endfield\Bilibili",@"E:\Endfield\Game",@"E:\Endfield\Global\GRYPHLINK"});
                f.status.Text="";
                if(args.Length==2)f.ResizeUI(int.Parse(args[1])/100f,new Rectangle(0,0,5000,5000));
                f.Show();
                foreach(string name in new[]{"preview","light","settings","restore","help","fallback"}){
                    f.light=name=="light";f.Page(name=="settings"||name=="restore"||name=="help",name=="help"?3:name=="restore"?1:name=="fallback"?2:0);if(name!="fallback"&&name!="help")f.state.Text="当前文件  ·  官服";
                    if(name=="light"||name=="preview")f.SetChannel(name=="light"?2:1,true);f.Snapshot(name);
                    if(name=="preview"||name=="light"){
                        using(var prompt=f.CreateNotice("要通过浏览器下载原版启动器吗？下载后请自行安装。","缺少启动器",MessageBoxButtons.YesNo)){
                            prompt.Show();prompt.Snapshot(name+"-prompt");
                        }
                    }
                }
            }return;
        }
        using(var mutex=new Mutex(false,@"Local\EndfieldSingleGame")){
            if(!mutex.WaitOne(0)){using(var other=new Manager(true))other.Notice("切换器已在运行。请使用已打开的窗口。");return;}
            try{using(var f=new Manager(false)){
                f.Shown+=delegate{f.Updates(false);};Application.Run(f);
            }}finally{mutex.ReleaseMutex();}
        }
    }
}
