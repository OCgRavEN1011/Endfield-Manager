using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Manager {
    static Bitmap LoadMark(string name){
        using(var stream=typeof(Manager).Assembly.GetManifestResourceStream(name))
        using(var source=new Bitmap(stream))return new Bitmap(source);
    }
    static readonly Bitmap official=LoadMark("OfficialMark.png"),tv=LoadMark("TvMark.png");
    int channel=-1;
    float angle,fromAngle;
    readonly System.Diagnostics.Stopwatch motion=new System.Diagnostics.Stopwatch();
    readonly System.Windows.Forms.Timer dialTimer=new System.Windows.Forms.Timer{Interval=16};
    void InitDial(){
        Disposed+=delegate{dialTimer.Dispose();};
        dialTimer.Tick+=delegate{
            double t=Math.Min(1,motion.Elapsed.TotalMilliseconds/620.0);
            angle=fromAngle+((channel*120)-fromAngle)*(float)(1-Math.Pow(1-t,3));
            if(t>=1)dialTimer.Stop();
            Invalidate(Box(10,72,340,284));
        };
    }
    void SetChannel(int value,bool snap=false){
        if(value!=channel||snap){
            dialTimer.Stop();
            if(!snap && channel>=0 && value>=0 && Visible && !settings && SystemInformation.IsMenuAnimationEnabled){
                fromAngle=angle;motion.Restart();dialTimer.Start();
            }else angle=Math.Max(0,value)*120;
            channel=value;
        }
        if(settings||sub!=0)return;
        state.Text=value<0?"待定位游戏":value==1?"B 服":value==2?"国际服":"官服";
        foreach(Control c in Controls){
            var b=c as ActionButton;
            if(b==null||b.code==null)continue;
            bool active=(b.code[1]-49)==value;
            b.BackColor=active?yellow:tile;b.ForeColor=active?Color.Black:ink;
        }
        Invalidate();
    }
    void Terminal(Graphics g){
        if(settings||sub!=0)return;
        var save=g.Save();
        g.ScaleTransform(zoom,zoom);
        using(var dots=new SolidBrush(Color.FromArgb(38,ink)))
            for(int x=14;x<790;x+=14)for(int y=80;y<353;y+=14)g.FillRectangle(dots,x,y,1.3f,1.3f);
        using(var line=new Pen(Color.FromArgb(42,ink)))g.DrawLine(line,26,356,769,356);
        g.TranslateTransform(181,212);
        using(var tick=new Pen(Color.FromArgb(125,ink))){
            for(int i=0;i<180;i++){g.DrawLine(tick,0,-134,0,i%5==0?-125:-130);g.RotateTransform(2);}
            g.DrawEllipse(tick,-139,-139,278,278);
            g.DrawEllipse(tick,-96,-96,192,192);
            for(int i=0;i<4;i++){g.DrawLines(tick,new[]{new Point(-63,-47),new Point(-63,-57),new Point(-53,-57)});g.RotateTransform(90);}
        }
        var orbit=g.Save();g.RotateTransform(angle);
        using(var track=new Pen(Color.FromArgb(35,ink),12))
        using(var edge=new Pen(ink,15))
        using(var strip=new Pen(channel<0?tile:yellow,12))
        using(var fill=new SolidBrush(ink)){
            for(int i=0;i<3;i++)g.DrawArc(track,-111,-111,222,222,i*120-29,118);
            g.DrawArc(edge,-111,-111,222,222,230,80);
            g.DrawArc(strip,-111,-111,222,222,230,80);
            edge.Width=4;for(int i=0;i<2;i++)g.DrawArc(edge,-116,-116,232,232,5+120*i,50);
            g.FillPolygon(fill,new[]{new Point(-7,-140),new Point(7,-140),new Point(0,-129)});
        }
        g.Restore(orbit);
        g.TranslateTransform(0,-13);

        int symbol=channel;
        if(symbol>=0){
            var icon=symbol!=1?official:tv;
            var target=symbol!=1?new Rectangle(-58,-57,114,114):new Rectangle(-57,-51,110,104);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(var attributes=new System.Drawing.Imaging.ImageAttributes()){
                var matrix=new System.Drawing.Imaging.ColorMatrix();
                matrix.Matrix00=ink.R/255f;matrix.Matrix11=ink.G/255f;matrix.Matrix22=ink.B/255f;
                attributes.SetColorMatrix(matrix);
                g.DrawImage(icon,target,0,0,icon.Width,icon.Height,GraphicsUnit.Pixel,attributes);
            }            if(symbol==2){
                using(var brush=new SolidBrush(BackColor))g.FillEllipse(brush,32,13,34,34);
                using(var pen=new Pen(ink,2)){
                    g.DrawEllipse(pen,36,17,26,26);g.DrawEllipse(pen,44,17,10,26);g.DrawLine(pen,36,30,62,30);
                }
            }
        }else using(var pen=new Pen(ink,4)){
            g.DrawEllipse(pen,-30,-32,49,49);g.DrawLine(pen,12,10,32,30);
        }
        g.Restore(save);
    }
}
