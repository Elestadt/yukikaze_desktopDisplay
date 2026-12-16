using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Snow {
internal static class Zoom {
    public const int Min=45,Max=300;
    public static int Clamp(int n){return Math.Max(Min,Math.Min(Max,n));}
    public static int Headroom(int side){return (int)Math.Ceiling(Words.Size(side)*4.2)+9;}
    // Keep the top subtitle and bottom controls in the work area at full zoom.
    // Use the same base for every percentage, including drag and +/- buttons.
    static double Unit(Rectangle area){
        int ideal=(int)Math.Round(area.Height*420d/1528*Max/100);
        int limit=Math.Min(2048,Math.Min(ideal,area.Width));
        limit=Math.Min(limit,area.Height-Headroom(limit)-Art.Height(limit)+1);
        return Math.Max(1,limit/(double)Max);
    }
    public static int Side(Rectangle area,int pct){
        return Math.Max(32,(int)Math.Round(Unit(area)*Clamp(pct)));
    }
    public static Point Dir(int grip){
        switch(grip){
            case 0:return new Point(-1,-1);
            case 1:return new Point(0,-1);
            case 2:return new Point(1,-1);
            case 3:return new Point(1,0);
            case 4:return new Point(1,1);
            case 5:return new Point(0,1);
            case 6:return new Point(-1,1);
            default:return new Point(-1,0);
        }
    }
    public static Point Grip(int i,int side){
        Point v=Dir(i);int margin=Math.Min(9,side/8);
        return new Point(v.X==0?side/2:v.X<0?margin:side-margin-1,
                         v.Y==0?side/2:v.Y<0?margin:side-margin-1);
    }
    public static int At(Point point,int side){
        int near=Math.Min(18,side/5),best=-1,dist=int.MaxValue;
        for(int i=0;i<8;i++){
            Point g=Grip(i,side);int d=Math.Max(Math.Abs(point.X-g.X),Math.Abs(point.Y-g.Y));
            if(d<=near&&d<dist){best=i;dist=d;}
        }
        if(best!=-1)return best;
        int edge=Math.Min(Math.Min(point.X,side-1-point.X),Math.Min(point.Y,side-1-point.Y));
        if(edge>12||edge<0)return -1;
        if(edge==point.Y)return 1;if(edge==point.X)return 7;
        return edge==side-1-point.X?3:5;
    }
    public static int DragScale(int startPct,Rectangle work,int grip,Point delta){
        var v=Dir(grip);
        double dist=(delta.X*v.X+delta.Y*v.Y)/(double)(v.X*v.X+v.Y*v.Y);
        return Clamp(startPct+(int)Math.Round(dist/Unit(work)));
    }
    public static Point Center(Rectangle original,int grip,int side){
        Point v=Dir(grip);
        int x=v.X>0?original.Left:v.X<0?original.Right-side:original.Left+(original.Width-side)/2;
        int y=v.Y>0?original.Top:v.Y<0?original.Bottom-side:original.Top+(original.Height-side)/2;
        return new Point(x+side/2,y+side/2);
    }
}

// The desktop remains click-through. No mouse hook or full-screen input layer.
// When over a maximized window Pet handles blank canvas presses directly.
internal sealed class DesktopSelection {
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flag);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder text,int cap);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int button);
    bool wasDown;
    public static bool Nearby(Rectangle bounds,Point p){
        bounds.Inflate(18,18);return bounds.Contains(p);
    }
    static bool DesktopAt(Point point){
        IntPtr w=WindowFromPoint(point);
        if(w==IntPtr.Zero)return false;
        var name=new StringBuilder(96);
        GetClassName(GetAncestor(w,2),name,name.Capacity);
        string c=name.ToString();
        return c=="Progman"||c=="WorkerW"||c=="SHELLDLL_DefView"||c=="SysListView32";
    }
    public void Poll(Pet pet,bool busy){
        var p=Cursor.Position;
        bool near=Nearby(pet.Bounds,p);
        if(!near&&!pet.BoxShown){wasDown=true;return;}
        bool down=GetAsyncKeyState(SystemInformation.MouseButtonsSwapped?2:1)<0;
        bool pressed=down&&!wasDown;wasDown=down;
        if(pressed&&!busy)Press(pet,p,DesktopAt);
    }
    internal static void Press(Pet pet,Point p,Predicate<Point> desktopAt){
        if(pet.BoxContains(p)||pet.BlankAt(pet.PointToClient(p)))return;
        pet.ShowBox(Nearby(pet.Bounds,p)&&desktopAt(p));
    }
}

internal sealed class ResizeFrame:Form {
    readonly Pet owner;
    Surface canvas;
    int active=-1,startPct;
    Point start;
    Rectangle original,area;
    public bool Resizing{get{return active>=0;}}
    public ResizeFrame(Pet pet){
        owner=pet;TopMost=pet.Pref.Top;Text="雪风 · 缩放框";
        FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{var c=base.CreateParams;c.ExStyle|=0x80000|0x80|0x8000000;return c;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);
    }
    public static void PaintBox(Graphics g,int side){
        g.Clear(Color.Transparent);
        int edge=Zoom.Grip(0,side).X;
        int span=side-1-edge*2;
        using(var hot=new SolidBrush(Color.FromArgb(1,0,0,0)))
        using(var white=new Pen(Color.FromArgb(230,255,255,255),4))
        using(var blue=new Pen(Color.FromArgb(255,27,133,213),2)){
            // Alpha 1 enlarges the grip targets only. The interior is transparent.
            g.FillRectangle(hot,0,0,side,13);g.FillRectangle(hot,0,side-13,side,13);
            g.FillRectangle(hot,0,0,13,side);g.FillRectangle(hot,side-13,0,13,side);
            g.DrawRectangle(white,edge,edge,span,span);
            g.DrawRectangle(blue,edge,edge,span,span);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int i=0;i<8;i++){
                var pt=Zoom.Grip(i,side);
                int r=Math.Min(14,side/6);
                g.FillRectangle(hot,pt.X-r,pt.Y-r,r*2+1,r*2+1);
                int size=i%2==0?14:12;
                var b=new Rectangle(pt.X-size/2,pt.Y-size/2,size,size);
                g.FillEllipse(Brushes.White,b);g.DrawEllipse(blue,b);
            }
        }
    }
    public void Align(){
        int side=owner.CurrentSide;
        if(canvas==null||canvas.side!=side){
            if(canvas!=null)canvas.Dispose();
            canvas=new Surface(side);
            using(var bmp=new Bitmap(side,side,side*4,PixelFormat.Format32bppPArgb,canvas.pixels))
            using(var g=Graphics.FromImage(bmp))PaintBox(g,side);
            ClientSize=new Size(side,side);
        }
        Location=owner.Location;
        canvas.ShowAt(Handle,Location);
    }
    public void Reveal(){
        Align();if(!Visible&&owner.Visible)Show(owner);
    }
    static Cursor Shape(int i){
        if(i<0)return Cursors.Default;
        switch(i%4){
            case 0:return Cursors.SizeNWSE;
            case 1:return Cursors.SizeNS;
            case 2:return Cursors.SizeNESW;
            default:return Cursors.SizeWE;
        }
    }
    internal void Begin(int i,Point pt,Rectangle work){
        if(i<0||i>7||Resizing)return;
        original=owner.Bounds;start=pt;startPct=owner.Pref.Scale;
        area=work;active=i;
        Cursor=Shape(i);
    }
    internal void Stretch(Point pt){
        if(!Resizing)return;
        Point delta=new Point(pt.X-start.X,pt.Y-start.Y);
        int pct=Zoom.DragScale(startPct,area,active,delta);
        if(pct==owner.Pref.Scale)return;
        Point center=Zoom.Center(original,active,Zoom.Side(area,pct));
        owner.PreviewZoom(pct,center,area);
    }
    internal void Finish(){
        if(!Resizing)return;
        active=-1;
        if(Capture)Capture=false;
        owner.Pref.Save();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Right){owner.ShowBox(false);return;}
        if(e.Button!=MouseButtons.Left)return;
        Begin(Zoom.At(e.Location,Width),Cursor.Position,Screen.FromControl(owner).WorkingArea);
        if(Resizing)Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(Resizing)Stretch(Cursor.Position);else Cursor=Shape(Zoom.At(e.Location,Width));
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Left&&Resizing){Stretch(Cursor.Position);Finish();}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(Resizing&&!Capture)Finish();
    }
    protected override void Dispose(bool disposing){
        if(disposing&&canvas!=null){canvas.Dispose();canvas=null;}
        base.Dispose(disposing);
    }
}
}