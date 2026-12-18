using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
namespace Snow {
internal sealed class Library:Form {
    static Color Page=Color.FromArgb(246,248,252),Ink=Color.FromArgb(28,44,70),Muted=Color.FromArgb(79,99,125),Blue=Color.FromArgb(18,100,154),Sky=Color.FromArgb(223,240,252);
    readonly Pet owner;
    readonly Image[] covers=new Image[Assets.Looks.Length];
    readonly Button[] skins=new Button[Assets.Looks.Length];
    readonly ComboBox characters=new ComboBox();
    readonly Label hint=new Label();
    readonly Button[] tabs=new Button[2];
    readonly ListBox rows=new ListBox();
    readonly ComboBox filter=new ComboBox();
    readonly Label heading=new Label(),status=new Label(),volumeLabel=new Label(),count=new Label();
    readonly TrackBar volume=new TrackBar();
    readonly CheckBox startup=new AutoSwitch();
    readonly Timer refresh=new Timer{Interval=220};
    readonly List<Row> content=new List<Row>();
    readonly Button stop;
    int mode,shown=-1;
    float ratio;
    bool syncing;
    string prev="";
    sealed class AutoSwitch:CheckBox {
        public AutoSwitch(){AutoCheck=false;DoubleBuffered=true;Cursor=Cursors.Hand;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.Clear(BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
            int h=Math.Max(12,(int)Math.Round(Height*.62)),w=(int)(1.85*h);
            int x=Width-w-2,y=(Height-h)/2,pad=Math.Max(2,h/8);
            var c=CheckState==System.Windows.Forms.CheckState.Indeterminate?Muted:Checked?Blue:Ink;
            TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,x-2,Height),c,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            using(var track=new SolidBrush(CheckState==System.Windows.Forms.CheckState.Checked?Blue:Color.FromArgb(167,183,200))){
                g.FillEllipse(track,x,y,h,h);g.FillEllipse(track,x+w-h,y,h,h);
                g.FillRectangle(track,x+h/2,y,w-h+1,h);
            }
            int dx=CheckState==System.Windows.Forms.CheckState.Indeterminate?(w-h)/2:Checked?w-h:0;
            g.FillEllipse(Brushes.White,x+dx+pad,y+pad,h-pad*2,h-pad*2);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }
    void ReadStartup(){
        try{
            startup.CheckState=AutoStart.Enabled?CheckState.Checked:CheckState.Unchecked;
            startup.Text="开机自启动";
        }catch(Exception){
            startup.CheckState=CheckState.Indeterminate;
            startup.Text="自启动待检查";
        }
    }
    void ToggleStartup(){
        try{
            AutoStart.Set(!AutoStart.Enabled);
        }catch(Exception ex){
            MessageBox.Show(this,"无法更改开机自启动设置。\n"+ex.GetBaseException().Message,
                "雪风桌宠",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        ReadStartup();
    }
    class Row{
        public string Name,Tag,Seconds,Action;public Line Line;
        public override string ToString(){return Name;}
    }
    int D(float x){return (int)Math.Round(x*ratio);}
    void Put(Control c,int x,int y,int w,int h){
        c.SetBounds(D(x),D(y),D(w),D(h));Controls.Add(c);
    }
    Font F(float px,bool bold=false){return new Font("Microsoft YaHei UI",px*ratio,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    Label TextAt(Label l,string text,int x,int y,int w,int h,float px,Color color,bool bold=false){
        l.Text=text;l.Font=F(px,bold);l.ForeColor=color;l.TextAlign=ContentAlignment.MiddleLeft;
        Put(l,x,y,w,h);return l;
    }
    Button Btn(string text,int x,int y,int w,int h,Action act){
        Button b=new Button{Text=text,ForeColor=Ink,BackColor=Color.White,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,Font=F(13,true),UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Sky;
        b.Click+=(sender,e)=>act();Put(b,x,y,w,h);
        return b;
    }
    public Library(Pet p){
        owner=p; AutoScaleMode=AutoScaleMode.None; StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;Text="雪风  ·  桌宠设置";Icon=p.Icon;
        Rectangle work=Screen.FromControl(p).WorkingArea;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))ratio=Math.Min(Math.Min(1.65f,g.DpiX/96f),Math.Min((work.Height-90)/658f,(work.Width-30)/548f));
        ratio=Math.Max(.62f,ratio);
        ClientSize=new Size(D(548),D(658));BackColor=Page;DoubleBuffered=true;
        Location=new Point(Math.Max(work.Left,Math.Min(p.Left-Width-D(14),work.Right-Width)),work.Top+(work.Height-Height)/2);
        TextAt(heading,p.ActorName,22,12,276,44,24,Ink,true);
        TextAt(hint,"",24,55,500,22,13,Muted);
        characters.DropDownStyle=ComboBoxStyle.DropDownList;characters.FlatStyle=FlatStyle.Flat;
        characters.Font=F(15,true);characters.AccessibleName="切换角色";
        characters.Items.AddRange(Assets.Actors);
        characters.SelectionChangeCommitted+=(s,e)=>owner.ChangeActor(characters.SelectedIndex);
        Put(characters,303,24,96,32);
        Btn("回到右下角",410,21,114,32,()=>owner.ResetLocation());
        for(int i=0;i<Assets.Looks.Length;i++){
            int n=i;
            var look=Assets.Looks[n];var outfits=Assets.Wardrobes[look.Actor];
            int width=(502-6*(outfits.Length-1))/outfits.Length;
            var box=Btn("",22+Array.IndexOf(outfits,n)*(width+6),90,width,105,()=>owner.ChangeSkin(n));
            box.AccessibleName=look.Name;skins[i]=box;box.Visible=false;
            box.Paint+=(s,e)=>{
                bool sel=n==owner.Pref.Skin;var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.Clear(sel?Sky:Color.White);
                if(covers[n]==null)using(var raw=Image.FromFile(Path.Combine(Assets.Folder(n),"cover.png")))covers[n]=new Bitmap(raw);
                var align=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding;
                if(width>=200){
                    g.DrawImage(covers[n],new Rectangle(D(5),D(4),D(96),D(96)));
                    using(var fn=F(16,true))TextRenderer.DrawText(g,look.Name,fn,new Rectangle(D(110),D(23),box.Width-D(116),D(28)),sel?Blue:Ink,align);
                    using(var fn=F(13))TextRenderer.DrawText(g,sel?"Live2D  ·  使用中":"Live2D",fn,new Rectangle(D(110),D(52),box.Width-D(116),D(24)),sel?Blue:Muted,align);
                }else{
                    g.DrawImage(covers[n],new Rectangle(D(3),D(3),D(73),D(73)));
                    using(var fn=F(look.Live?10.5f:12,sel))
                        TextRenderer.DrawText(g,look.Name,fn,new Rectangle(0,D(76),box.Width,D(24)),sel?Blue:Ink,TextFormatFlags.HorizontalCenter|align);
                }
                if(sel)using(var brush=new SolidBrush(Blue))g.FillRectangle(brush,0,box.Height-D(3),box.Width,D(3));
            };
        }
        tabs[0]=Btn("语音",22,214,83,35,()=>SetPage(0));tabs[1]=Btn("动作",105,214,83,35,()=>SetPage(1));
        TextAt(count,"",203,213,112,35,13,Muted);
        filter.DropDownStyle=ComboBoxStyle.DropDownList;filter.FlatStyle=FlatStyle.Flat;filter.Font=F(14);
        filter.Items.AddRange(new object[]{"全部语音","当前外观与通用","日常","战斗","礼物","触摸互动"});
        filter.SelectedIndex=0;filter.SelectedIndexChanged+=(s,e)=>Bind();Put(filter,359,218,166,32);
        rows.DrawMode=DrawMode.OwnerDrawFixed;rows.IntegralHeight=false;rows.ItemHeight=D(38);rows.BorderStyle=BorderStyle.None;
        rows.Font=F(14);rows.Cursor=Cursors.Hand;rows.DrawItem+=DrawRow;
        rows.MouseClick+=(s,e)=>{int index=rows.IndexFromPoint(e.Location);if(e.Button==MouseButtons.Left&&index>=0)Run(index);};
        rows.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){Run(rows.SelectedIndex);e.SuppressKeyPress=true;}};
        Put(rows,22,260,502,304);
        TextAt(status,"",23,570,345,30,13,Blue,true);
        stop=Btn("停止播放",414,571,110,30,()=>{owner.ChooseAction(owner.Idle);UpdateStatus();});
        TextAt(volumeLabel,"音量",22,609,87,32,13,Ink,true);
        volume.Minimum=0;volume.Maximum=100;volume.TickStyle=TickStyle.None;volume.AutoSize=false;
        volume.Scroll+=(s,e)=>{if(!syncing){owner.SetVolume(volume.Value);volumeLabel.Text="音量  "+volume.Value+"%";}};
        Put(volume,106,613,195,26);
        startup.BackColor=Page;startup.Font=F(13,true);
        startup.AccessibleName="开机自启动";
        startup.AccessibleDescription="登录 Windows 时自动启动桌宠，并按当前外观播放登录问候。";
        Put(startup,392,609,132,32);
        startup.Click+=(s,e)=>ToggleStartup();
        ReadStartup();Activated+=(s,e)=>ReadStartup();
        refresh.Tick+=(s,e)=>{if(shown!=p.Pref.Skin)Bind();UpdateStatus();};
        refresh.Start();
    }
    void Run(int i){
        if(shown!=owner.Pref.Skin){Bind();return;}
        if(i<0||i>=content.Count)return;
        Row t=content[i];
        if(!owner.Visible)owner.SetManualHidden(false);
        if(t.Line!=null)owner.PlayLine(t.Line);else owner.ChooseAction(t.Action);
        UpdateStatus();
    }
    void DrawRow(object s,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=content.Count)return;
        var r=content[e.Index];var a=e.Bounds;Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        bool playing=r.Line!=null&&r.Line.Key==owner.Selected;
        bool sel=(e.State&DrawItemState.Selected)!=0;
        using(var fill=new SolidBrush(playing?Sky:sel?Color.FromArgb(237,244,250):Color.White))g.FillRectangle(fill,a);
        int cy=a.Top+a.Height/2;
        using(var br=new SolidBrush(playing?Color.FromArgb(216,93,98):Blue)){
            if(playing){g.FillRectangle(br,D(16),cy-D(4),D(3),D(9));g.FillRectangle(br,D(22),cy-D(4),D(3),D(9));}
            else g.FillPolygon(br,new[]{new Point(D(16),cy-D(5)),new Point(D(16),cy+D(5)),new Point(D(24),cy)});
        }
        var tf=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g,r.Name,rows.Font,new Rectangle(D(40),a.Top,D(212),a.Height),Ink,tf);
        using(Font f=F(12)){
            TextRenderer.DrawText(g,r.Tag,f,new Rectangle(D(260),a.Top,D(135),a.Height),Muted,tf);
            TextRenderer.DrawText(g,r.Seconds,f,new Rectangle(a.Right-D(75),a.Top,D(58),a.Height),Muted,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        }
    }
    public void SetPage(int value){mode=value;Bind();}
    internal void Bind(){
        shown=owner.Pref.Skin;
        int actor=owner.Pref.Actor;
        var look=Assets.Looks[shown];
        Text=owner.ActorName+"  ·  桌宠设置";
        heading.Text=owner.ActorName+"  /  "+look.Name;
        characters.SelectedIndex=actor;
        hint.Text=look.Live?"点"+look.Ornament+"听好感语音，点腰部或腿部轮播主界面语音。":
            "点头饰听好感语音，点腰部轮播主界面语音，点 Q 版舰装听战斗语音。";
        for(int n=0;n<skins.Length;n++){
            skins[n].Visible=Assets.Looks[n].Actor==actor;
            if(skins[n].Visible)skins[n].Invalidate();
        }
        for(int j=0;j<2;j++){
            tabs[j].BackColor=j==mode?Blue:Color.White;tabs[j].ForeColor=j==mode?Color.White:Muted;
            tabs[j].FlatAppearance.MouseOverBackColor=j==mode?Blue:Sky;
        }
        filter.Visible=mode==0;
        rows.BeginUpdate();rows.Items.Clear();content.Clear();
        if(mode==0){
            int f=filter.SelectedIndex;
            var lines=Assets.Voices[actor];
            foreach(Line v in lines){
                if(f==1&&v.Variant!=0&&v.Variant!=look.Variant)continue;
                if(f==2&&v.Group!="daily"||f==3&&v.Group!="battle"||f==4&&v.Group!="gift"||f==5&&!v.Code.StartsWith("touch"))continue;
                string cat=v.Group=="daily"?"日常":v.Group=="battle"?"战斗":"礼物";
                string label=v.Variant!=0?Assets.Looks[Assets.Wardrobes[actor].First(n=>Assets.Looks[n].Variant==v.Variant)].Name:
                    (lines.Any(l=>l.Code==v.Code&&l.Variant!=0)?"原装":"通用");
                content.Add(new Row{Name=v.Name,Tag=cat+"  ·  "+label,Seconds=(v.Ms/1000d).ToString("0.0")+" 秒",Line=v});
            }
        }else{
            foreach(var entry in Assets.Motions){
                string path=Assets.ActionPath(shown,entry.Key);if(!File.Exists(path))continue;
                float dur;using(var reader=new BinaryReader(File.OpenRead(path))){reader.BaseStream.Position=12;dur=reader.ReadSingle();}
                content.Add(new Row{Name=entry.Value,Tag=entry.Key,Action=entry.Key,Seconds=dur.ToString("0.0")+" 秒"});
            }
        }
        rows.Items.AddRange(content.Cast<object>().ToArray());rows.EndUpdate();
        count.Text=content.Count+(mode==0?" 条录音":" 段动画"); UpdateStatus();
    }
    void UpdateStatus(){
        syncing=true;volume.Value=owner.Pref.Volume;volumeLabel.Text="音量  "+volume.Value+"%";syncing=false;
        status.Text=owner.Now==null?(mode==0?"单击录音，播放语音和对应动作":"单击动作预览，播放后自动回到待机"):"正在播放   "+owner.Now;
        if(prev!=owner.Selected){prev=owner.Selected;rows.Invalidate();}
    }
    protected override void Dispose(bool disposing){
        if(disposing){refresh.Dispose();foreach(var img in covers)if(img!=null)img.Dispose();}
        base.Dispose(disposing);
    }
}
}
