using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;

partial class Manager {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    static void EnableDpi(){
        try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}catch(EntryPointNotFoundException){}
        SetProcessDPIAware();
    }
    float zoom=1;
    bool shellReady,rendering;
    readonly Timer expiry=new Timer{Interval=4300};
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;p.ClassStyle|=0x20000;return p;}
    }
    int U(int x){return (int)Math.Round(x*zoom);}
    Rectangle Box(int x,int y,int w,int h){return new Rectangle(U(x),U(y),U(x+w)-U(x),U(y+h)-U(y));}
    Font Face(float size,string name="Microsoft YaHei UI",FontStyle style=FontStyle.Bold){
        return new Font(name,size*zoom*96/72,style,GraphicsUnit.Pixel);
    }
    static GraphicsPath Rounded(int width,int height,int d){
        var p=new GraphicsPath();
        p.AddArc(0,0,d,d,180,90);p.AddArc(width-d,0,d,d,270,90);
        p.AddArc(width-d,height-d,d,d,0,90);p.AddArc(0,height-d,d,d,90,90);p.CloseFigure();return p;
    }
    void Shape(){
        if(!rendering){
            int round=2;
            try{if(DwmSetWindowAttribute(Handle,33,ref round,4)==0){Region=null;return;}}catch(ExternalException){}
        }
        using(var path=Rounded(Width,Height,U(26)))Region=new Region(path);
    }
    void DragBar(object sender,MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||WindowState!=FormWindowState.Normal)return;
        ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
    }
    void ResizeUI(float scale,Rectangle work){
        zoom=Math.Min(scale,Math.Min((work.Width-16)/795f,(work.Height-16)/436f));
        ClientSize=new Size(U(795),U(436));
        foreach(var box in boxes)if(box!=null)box.Font=Face(10,"Microsoft YaHei UI",FontStyle.Regular);
        Shape();
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x02E0&&shellReady&&!rendering){
            var r=(Rectangle)Marshal.PtrToStructure(m.LParam,typeof(Rectangle));
            var work=Screen.FromPoint(new Point(r.X,r.Y)).WorkingArea;
            ResizeUI((m.WParam.ToInt32()&65535)/96f,work);
            Location=new Point(Math.Max(work.Left,Math.Min(r.X,work.Right-Width)),Math.Max(work.Top,Math.Min(r.Y,work.Bottom-Height)));
            Page(settings,sub);return;
        }
        base.WndProc(ref m);
    }
    void StartShell(bool preview){
        rendering=preview;
        expiry.Tick+=delegate{
            if(working||!Enabled||status.Text=="正在检查更新…")return;
            expiry.Stop();
            if(status!=null&&!status.IsDisposed)status.Text="";
        };
        Disposed+=delegate{expiry.Dispose();foreach(var box in boxes)if(box!=null&&!box.IsDisposed)box.Dispose();};
        MouseDown+=delegate(object o,MouseEventArgs e){if(e.Y<U(69))DragBar(o,e);};
        float dpi=96;
        try{dpi=GetDpiForWindow(Handle);}catch(EntryPointNotFoundException){using(var g=CreateGraphics())dpi=g.DpiX;}
        ResizeUI(Math.Max(96,dpi)/96,Screen.FromHandle(Handle).WorkingArea);
        shellReady=true;
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var pen=new Pen(Color.FromArgb(35,ink),1)){
            if(shellReady)g.DrawLine(pen,U(30),U(68),Width-U(30),U(68));
            using(var outline=Rounded(Width-1,Height-1,U(22)))g.DrawPath(pen,outline);
        }
        if(!shellReady)return;
        using(var bar=new SolidBrush(Color.FromArgb(21,22,24)))g.FillRectangle(bar,0,0,Width,U(68)); Terminal(g); using(var b=new SolidBrush(yellow))
            for(int i=0;i<3;i++){
                int x=30+i*10;
                g.FillPolygon(b,new[]{new Point(U(x),U(46)),new Point(U(x+9),U(24)),new Point(U(x+15),U(24)),new Point(U(x+6),U(46))});
            }
    }
    void Header(Color black){
        var title=Caption("ENDFIELD  MANAGER",72,14,226,42,14,Color.White);
        title.BackColor=Color.FromArgb(21,22,24);title.Font=Face(14,"Segoe UI");title.MouseDown+=DragBar;
        var beta=Caption("BETA 08",304,22,78,26,10,light?black:yellow);
        beta.BackColor=light?yellow:tile;beta.Font=Face(10,"Consolas");
        beta.TextAlign=ContentAlignment.MiddleCenter;beta.MouseDown+=DragBar;
        Btn(light?"深色模式":"浅色模式",451,17,99,36,()=>{
            light=!light;Page(settings,sub);Directory.CreateDirectory(Path.GetDirectoryName(Config));File.WriteAllText(Theme,light?"light":"dark");
        },tile,ink);
        if(settings||sub!=0)Btn(sub==1||sub==3?"←  返回设置":"←  返回首页",560,17,117,36,()=>Page(sub==1||sub==3),tile,ink);
        else Btn("设置",560,17,117,36,()=>Page(true),tile,ink);
        Btn("最小化",692,16,39,38,()=>WindowState=FormWindowState.Minimized,Color.FromArgb(21,22,24),Color.White);
        Btn("关闭窗口",734,16,39,38,Close,Color.FromArgb(21,22,24),Color.White);
    }
    DialogResult Notice(string message,string heading="操作提示",MessageBoxButtons buttons=MessageBoxButtons.OK,
        MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton def=MessageBoxDefaultButton.Button1){
        using(var dialog=CreateNotice(message,heading,buttons)){
            return dialog.ShowDialog(this);
        }
    }
    Manager CreateNotice(string message,string heading,MessageBoxButtons buttons){
        var d=new Manager(true);
        d.shellReady=false;d.rendering=rendering;d.zoom=zoom;d.light=light;d.ink=ink;d.muted=muted;d.tile=tile;d.BackColor=BackColor;
        foreach(var c in d.Controls.Cast<Control>().ToArray())c.Dispose();
        d.ShowInTaskbar=false;d.StartPosition=FormStartPosition.CenterParent;d.Text=heading;
        bool ask=buttons!=MessageBoxButtons.OK;
        var body=d.Face(11,"Microsoft YaHei UI",FontStyle.Regular);
        int measured=TextRenderer.MeasureText(message,body,new Size(U(415),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
        int h=Math.Min(238,Math.Max(76,(int)Math.Ceiling(measured/zoom)+20));
        d.ClientSize=new Size(U(486),U(h+162));d.Shape();
        var name=d.Caption(heading==Text?"操作提示":heading,28,18,380,44,15,ink);name.MouseDown+=d.DragBar;
        d.Btn("关闭窗口",426,19,38,36,d.Close,Color.FromArgb(21,22,24),Color.White);
        if(measured<=U(h)){
            var desc=d.Caption(message,29,64,427,h,11,muted);
            desc.Font=body;desc.UseMnemonic=false;
        }else{
            d.Controls.Add(new TextBox{Text=message.Replace("\r\n","\n").Replace("\n","\r\n"),Bounds=Box(29,64,427,h),Multiline=true,ReadOnly=true,
                BorderStyle=BorderStyle.None,Font=body,BackColor=BackColor,ForeColor=ink,ScrollBars=ScrollBars.Vertical});
        }
        string ok=heading=="首次切换"?"继续下载":heading=="缺少启动器"?"前往下载":ask?"确认":"知道了";
        d.Btn(ok,310,h+91,146,45,()=>{},yellow,Color.FromArgb(22,25,29),11);
        var yes=(Button)d.Controls[d.Controls.Count-1];
        yes.DialogResult=buttons==MessageBoxButtons.YesNo?DialogResult.Yes:DialogResult.OK;
        Button safe=yes;
        if(ask){
            d.Btn("取消",180,h+91,118,45,()=>{},tile,ink,11);
            safe=(Button)d.Controls[d.Controls.Count-1];safe.DialogResult=DialogResult.Cancel;
        }
        d.AcceptButton=safe;d.CancelButton=safe;d.ActiveControl=safe;
        return d;
    }
}
