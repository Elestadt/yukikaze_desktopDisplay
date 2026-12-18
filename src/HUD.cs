using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using System.IO;

namespace Snow {
internal static class Words {
    public static readonly Dictionary<string,string> Table=Assets.Lines.ToDictionary(v=>v.Key,v=>v.Caption);
    const string Stop="，。！？：；、…～~—,.!?）】」”’》";
    const string Strong="。！？；!?」”";
    static double Width(char c){return c<128?.63:1;}
    public static double Weight(string s){return s.Sum(c=>Width(c)+(Strong.Contains(c)?.85:0));}
    static List<string> Chunks(string s,int limit){
        var chunks=new List<string>();
        for(int p=0;p<s.Length;){
            int e=p,last=p,preferred=p;
            double n=0;
            while(e<s.Length && n+Width(s[e])<=limit-.01){
                n+=Width(s[e++]);
                if(Stop.Contains(s[e-1])&&n>=limit*.50)last=e;
                if(Strong.Contains(s[e-1])&&n>=limit*.64)preferred=e;
            }
            if(e<s.Length){
                if(preferred>p)e=preferred;
                else if(last>p)e=last;
                while(e<s.Length&&Stop.Contains(s[e])&&e-p<limit+2)e++;
                if(e>p+1&&"（“‘「《".Contains(s[e-1]))e--;
            }
            chunks.Add(s.Substring(p,e-p));p=e;
        }
        return chunks;
    }
    internal static string[] Pages(string text,int side){
        int limit=(int)(MaxWidth(side)/Size(side))-1;
        var lines=Chunks(text,limit);var pages=new List<string>();
        for(int i=0;i<lines.Count;i+=2){
            string page=lines[i];
            if(i+1<lines.Count)page+="\n"+lines[i+1];
            pages.Add(page);
        }
        return pages.ToArray();
    }
    // Reserve room for both rows at 300% without shrinking the character.
    public static float Size(int side){return Math.Max(14f,Math.Min(52f,Math.Min(side*.051f,21.42f+(side-420)*.017f)));}
    public static int MaxWidth(int side){return (int)Math.Max(258,Math.Min(side*1.02,1060));}
    public static int Pick(string[] pages,double fraction){
        double pos=Math.Max(0,Math.Min(1,fraction))*pages.Sum(s=>Weight(s));
        for(int i=0;i<pages.Length;i++)if((pos-=Weight(pages[i]))<0)return i;
        return pages.Length-1;
    }
}
internal static class Art {
    static readonly Color Ink=Color.FromArgb(32,55,78),Blue=Color.FromArgb(14,106,153);
    static readonly Color Pink=Color.FromArgb(188,70,93);
    public const int BaseWidth=470,BaseHeight=90,FirstActor=9;
    // Positions are visual. Slot always returns the action ID used by Pet.Shortcut.
    public static readonly int[] Actions={0,1,7,3,8,4,5,6};
    public static readonly int[] Edges={6,72,138,222,288,354,385,433,464};
    internal static int LeftEdge(int action){return Edges[Array.IndexOf(Actions,action)];}
    public static int Height(int side){return (int)Math.Round(BaseHeight*Scale(side));}
    public static double Scale(int side){return Math.Min(1.18,Math.Max(.81,side/420d));}
    const int Inset=7;
    static readonly int ActorWidth=(BaseWidth-2*Inset)/Assets.Actors.Length;
    public static int Slot(Point p,Size size){
        if(size.Width<=0||size.Height<=0||p.Y<0||p.Y>=size.Height||p.X<0||p.X>=size.Width)return -1;
        double y=p.Y*(double)BaseHeight/size.Height;
        if(y<43)return Slot(p.X,size.Width);
        if(y<44||y>=86)return -1;
        double x=p.X*(double)BaseWidth/size.Width-Inset;
        if(x<0||x>=ActorWidth*Assets.Actors.Length)return -1;
        return FirstActor+(int)(x/ActorWidth);
    }
    public static int Slot(int x,int width){
        if(width<=0||x<0||x>=width)return -1;
        double rx=x*(double)BaseWidth/width;
        for(int i=0;i<Actions.Length;i++)if(rx>=Edges[i]&&rx<Edges[i+1])return Actions[i];
        return -1;
    }
    static GraphicsPath Round(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();float a=r*2;
        p.AddArc(x,y,a,a,180,90);p.AddArc(x+w-a,y,a,a,270,90);
        p.AddArc(x+w-a,y+h-a,a,a,0,90);p.AddArc(x,y+h-a,a,a,90,90);
        p.CloseFigure();return p;
    }
    static void Fill(Graphics g,Color c,float x,float y,float w,float h,float r){
        using(var brush=new SolidBrush(c))using(var shape=Round(x,y,w,h,r))g.FillPath(brush,shape);
    }
    static void Setup(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    }
    static void Label(Graphics g,string text,Font font,Color c,float x,float y){
        using(var brush=new SolidBrush(c))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
            fmt.Alignment=StringAlignment.Center;fmt.LineAlignment=StringAlignment.Center;
            fmt.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
            g.DrawString(text,font,brush,new PointF(x,y),fmt);
        }
    }
    static void Symbol(Graphics g,int i,float x,float y,Color c,bool on){
        var state=g.Save();g.TranslateTransform(x,y);
        using(var pen=new Pen(c,1.8f)){
            pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
            if(i==0){
                g.DrawLines(pen,new PointF[]{new PointF(-3,-7),new PointF(-9,-4),new PointF(-7,0),new PointF(-5,-1),new PointF(-5,7),new PointF(5,7),new PointF(5,-1),new PointF(7,0),new PointF(9,-4),new PointF(3,-7)});
                g.DrawArc(pen,-3,-10,6,6,0,180);
            }else if(i==1){
                int[] h={2,5,8,4,2};
                for(int j=0;j<h.Length;j++)g.DrawLine(pen,j*3.5f-7,-h[j],j*3.5f-7,h[j]);
            }else if(i==3){
                using(var shape=Round(-8,-6,16,12,2))g.DrawPath(pen,shape);
                g.DrawLine(pen,-5,-2,4,-2);g.DrawLine(pen,-5,2,0,2);
                if(!on)g.DrawLine(pen,-8,-8,8,8);
            }else if(i==7){
                using(var path=new GraphicsPath()){
                    path.AddBezier(0,-4,-4,-10,-12,-4,-6,1);
                    path.AddLine(-6,1,0,7);
                    path.AddLine(0,7,6,1);
                    path.AddBezier(6,1,12,-4,4,-10,0,-4);
                    path.CloseFigure();
                    using(var fill=new SolidBrush(c))g.FillPath(fill,path);
                }
            }else if(i==8){
                if(!on)g.RotateTransform(34);
                var pin=new PointF[]{new PointF(-5,-8),new PointF(5,-8),new PointF(3,-6),new PointF(3,-2),
                    new PointF(6,2),new PointF(-6,2),new PointF(-3,-2),new PointF(-3,-6)};
                if(on)using(var fill=new SolidBrush(c))g.FillPolygon(fill,pin);
                g.DrawPolygon(pen,pin);g.DrawLine(pen,0,2,0,8);
            }else{
                g.DrawLine(pen,-5,0,5,0);if(i==6)g.DrawLine(pen,0,-5,0,5);
            }
        }
        g.Restore(state);
    }
    // Consistent portraits from the original Live2D covers, independent of
    // the selected outfit. Decode only once and do not hold any files open.
    static readonly Lazy<Bitmap[]> Portraits=new Lazy<Bitmap[]>(()=>{
        var frames=new[]{new Rectangle(165,32,145,145),new Rectangle(159,44,151,151),
            new Rectangle(163,36,158,158),new Rectangle(172,40,134,134),new Rectangle(170,36,138,138),
            new Rectangle(160,19,160,160)};
        return frames.Select((rect,i)=>{
            int skin=Assets.Wardrobes[i].First(n=>Assets.Looks[n].Live);
            using(var original=new Bitmap(Path.Combine(Assets.Folder(skin),"cover.png")))
                return original.Clone(rect,PixelFormat.Format32bppPArgb);
        }).ToArray();
    });
    static void CharacterRow(Graphics g,Font text,int actor,int hover){
        using(var line=new Pen(Color.FromArgb(212,225,236)))g.DrawLine(line,16,43,BaseWidth-16,43);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        for(int i=0;i<Assets.Actors.Length;i++){
            bool selected=actor==i,hot=hover==FirstActor+i;
            int left=Inset+i*ActorWidth;
            if(selected||hot)Fill(g,selected?(hot?Color.FromArgb(15,100,150):Blue):Color.FromArgb(221,240,252),
                                 left+2,47,ActorWidth-4,35,16);
            var rect=new Rectangle(left+6,51,27,27);
            var state=g.Save();
            using(var clip=new GraphicsPath()){
                clip.AddEllipse(rect);
                g.FillEllipse(Brushes.White,rect);
                g.SetClip(clip);
                g.DrawImage(Portraits.Value[i],rect);
            }
            g.Restore(state);
            using(var ring=new Pen(selected?Color.White:Color.FromArgb(181,206,222),1.2f))g.DrawEllipse(ring,rect);
            Label(g,Assets.Actors[i],text,selected?Color.White:Ink,left+52,64);
        }
    }
    public static Bitmap Bar(int side,int pct,bool sub,int hover,bool pinned=true,string affinity="友好",int actor=0){
        float z=(float)Scale(side);
        var img=new Bitmap((int)Math.Round(BaseWidth*z),Height(side),PixelFormat.Format32bppPArgb);
        using(Graphics g=Graphics.FromImage(img))
        using(var text=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var number=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel)){
            Setup(g);g.ScaleTransform(z,z);
            Fill(g,Color.FromArgb(35,19,51,79),2,4,BaseWidth-4,85,20);
            Fill(g,Color.FromArgb(250,250,252,255),2,1,BaseWidth-4,85,20);
            using(var path=Round(2,1,BaseWidth-4,85,20))using(var p=new Pen(Color.FromArgb(175,198,216),1))g.DrawPath(p,path);
            using(var p=new Pen(Color.FromArgb(195,212,225),1))g.DrawLine(p,LeftEdge(4),11,LeftEdge(4),34);
            string[] words={"换装","语音","","字幕","","","",affinity,"置顶"};
            for(int j=0;j<Actions.Length;j++){
                int i=Actions[j],x=Edges[j],w=Edges[j+1]-x;float mid=x+w*.5f;
                bool toggle=i==3||i==8,on=i==3?sub:i==8&&pinned;
                Color col=i==7?Pink:toggle?(on?Blue:Color.FromArgb(102,119,137)):Ink;
                if(i==7){
                    Fill(g,i==hover?Color.FromArgb(255,222,230):Color.FromArgb(255,238,243),x+2,6,w-4,33,12);
                    Symbol(g,i,mid-23,22,col,true);Label(g,affinity,text,col,mid+3,22);
                    using(var pen=new Pen(col,1.6f)){
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        g.DrawLines(pen,new[]{new PointF(mid+24,21),new PointF(mid+28,25),new PointF(mid+32,21)});
                    }
                    continue;
                }
                if(i==hover||on)Fill(g,i==hover?Color.FromArgb(205,229,247):Color.FromArgb(223,241,252),x+2,6,w-4,33,12);
                if(i==0||i==1||i==3||i==8){Symbol(g,i,mid-17,22,col,on);Label(g,words[i],text,col,mid+10,22);}
                else if(i==5)Label(g,pct+"%",number,Blue,mid,22);
                else Symbol(g,i,mid,22,col,true);
            }
            CharacterRow(g,text,actor,hover);
        }
        return img;
    }
    public static Bitmap Caption(string page,int side){
        float px=Words.Size(side);
        string[] lines=page.Split('\n');
        using(var font=new Font("Microsoft YaHei UI",px,FontStyle.Regular,GraphicsUnit.Pixel)){
            int w; float line=px*1.46f;
            using(var b=new Bitmap(1,1))using(Graphics g=Graphics.FromImage(b)){
                Setup(g);
                w=(int)Math.Ceiling(lines.Max(s=>g.MeasureString(s,font,2000,StringFormat.GenericTypographic).Width)+px*1.8)+10;
            }
            int h=(int)Math.Ceiling(lines.Length*line+px*.86f);
            int tip=(int)Math.Ceiling(px*.42f);
            var img=new Bitmap(w,h+tip+5,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(img)){
                Setup(g);
                Color c=Color.FromArgb(234,25,45,67);
                Fill(g,Color.FromArgb(36,18,39,56),2,4,w-4,h,px*.71f);
                Fill(g,c,2,1,w-4,h,px*.71f);
                float cx=w/2f;
                using(var b=new SolidBrush(c))g.FillPolygon(b,new PointF[]{new PointF(cx-tip,h+.6f),new PointF(cx+tip,h+.6f),new PointF(cx,h+tip+1)});
                for(int j=0;j<lines.Length;j++)Label(g,lines[j],font,Color.White,cx,h*.5f+.4f+(j-(lines.Length-1)*.5f)*line);
            }
            return img;
        }
    }
}
internal sealed class Accessory:Form {
    readonly Pet pet;readonly bool bar;
    int hover=-1;Surface canvas;
    readonly ToolTip tips;
    public Accessory(Pet owner,bool toolbar){
        bar=toolbar;pet=owner;TopMost=pet.Pref.Top;
        FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
        if(bar){
            Cursor=Cursors.Hand;
            tips=new ToolTip{ShowAlways=true,InitialDelay=400,ReshowDelay=100,AutoPopDelay=4500};
        }
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{var c=base.CreateParams;c.ExStyle|=0x80000|0x80|0x8000000|(bar?0:0x20);return c;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);
    }
    public void Position(){
        var area=pet.TestViewport??Screen.FromControl(pet).WorkingArea;
        var pt=new Point(pet.Left+(pet.Width-Width)/2,bar?pet.Bottom-1:pet.Top-Height);
        Location=Pet.BoundRect(pt,area,Width,Height);
    }
    public void Present(Bitmap b){
        using(b){
            Text=pet.ActorName+(bar?" · 快捷栏":" · 字幕");
            if(canvas==null||b.Width!=Width||b.Height!=Height){
                if(canvas!=null)canvas.Dispose();
                canvas=new Surface(b.Width,b.Height);ClientSize=b.Size;
            }
            using(var dst=new Bitmap(b.Width,b.Height,b.Width*4,PixelFormat.Format32bppPArgb,canvas.pixels))
            using(var g=Graphics.FromImage(dst)){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.DrawImageUnscaled(b,0,0);
            }
            Position();canvas.ShowAt(Handle,Location);
            if(pet.Visible&&!Visible)Show(pet);
        }
    }
    string Hint(int action){
        if(action>=Art.FirstActor&&action<Art.FirstActor+Assets.Actors.Length){
            int actor=action-Art.FirstActor;
            return (actor==pet.Pref.Actor?"当前角色 · ":"切换到 ")+Assets.Actors[actor]+" · "+Assets.Looks[pet.Pref.LastLook[actor]].Name;
        }
        switch(action){
            case 0:return pet.ActorName+" · 切换外观";
            case 1:return "语音一览和桌宠设置";
            case 3:return pet.Pref.Subtitles?"关闭字幕":"开启字幕";
            case 4:return "缩小桌宠";
            case 5:return "单击恢复 100%，右击显示或收起缩放框";
            case 6:return "放大桌宠";
            case 7:return "好感度 · "+pet.AffinityName+"。单击切换，点"+Assets.Looks[pet.Pref.Skin].Ornament+"播放对应语音。";
            case 8:return pet.Pref.Top?"关闭智能置顶":"开启智能置顶，全屏时自动隐藏";
            default:return "";
        }
    }
    public void Redraw(){
        Present(Art.Bar(pet.CurrentSide,pet.Pref.Scale,pet.Pref.Subtitles,hover,pet.Pref.Top,pet.AffinityName,pet.Pref.Actor));
        if(tips!=null)tips.SetToolTip(this,Hint(hover));
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(!bar)return;
        int i=Art.Slot(e.Location,ClientSize);if(i!=hover){hover=i;Redraw();}
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);if(bar&&hover!=-1){hover=-1;Redraw();}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(!bar||!ClientRectangle.Contains(e.Location))return;
        int slot=Art.Slot(e.Location,ClientSize);
        tips.Hide(this);
        if(e.Button==MouseButtons.Left&&slot>=0)pet.Shortcut(slot);
        else if(e.Button==MouseButtons.Right&&slot==5)pet.ShowBox(!pet.BoxShown);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&tips!=null)tips.Dispose();
        if(disposing&&canvas!=null){canvas.Dispose();canvas=null;}
        base.Dispose(disposing);
    }
}
}
