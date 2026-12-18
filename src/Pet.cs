using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Snow {
internal sealed class Settings {
    public int Affinity=3,Skin=0, Scale=100, Volume=60, X=int.MinValue,Y=int.MinValue;
    public readonly int[] LastLook=Assets.Wardrobes.Select(w=>w[0]).ToArray();
    public int Actor {get{return Assets.Looks[Skin].Actor;}}
    public bool Top=true,Subtitles=true;
    public string FileName=Assets.FileAt("position.ini");
    public void Read(){
        if(!File.Exists(FileName))return;
        foreach(string s in File.ReadAllLines(FileName)){
            string[] v=s.Split('=');int n;
            if(v.Length!=2||!int.TryParse(v[1],out n))continue;
            switch(v[0]){
                case "centerX":X=n;break;
                case "centerY":Y=n;break;
                case "affinity":if(n>=1&&n<=Assets.Affinities.Length)Affinity=n;break;
                case "skin":if(n>=0&&n<Assets.Looks.Length)Skin=n;break;
                case "size":if(n>=Zoom.Min&&n<=Zoom.Max)Scale=n;break;
                case "volume":Volume=Math.Min(100,Math.Max(n,0));break;
                case "top":Top=n!=0;break;
                case "subtitles":Subtitles=n!=0;break;
                default:
                    int actor;
                    if(v[0].StartsWith("look.")&&int.TryParse(v[0].Substring(5),out actor)&&
                        actor>=0&&actor<LastLook.Length&&Assets.Wardrobes[actor].Contains(n))LastLook[actor]=n;
                    break;
            }
        }
        LastLook[Actor]=Skin;
    }
    public void Save(){
        string tmp=FileName+".tmp";
        LastLook[Actor]=Skin;
        var common=new[]{"centerX="+X,"centerY="+Y,"skin="+Skin,"size="+Scale,"volume="+Volume,"top="+(Top?1:0),"subtitles="+(Subtitles?1:0),"affinity="+Affinity};
        File.WriteAllLines(tmp,common.Concat(LastLook.Select((s,i)=>"look."+i+"="+s)));
        if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);
    }
}
internal sealed class Pet:Form {
    public Settings Pref=new Settings();
    internal static readonly uint WakeId=Engine.RegisterWindowMessage("YukiPet.Local.9043.Wake");
    readonly bool testing;
    internal Rectangle? TestViewport;
    readonly Timer tick=new Timer{Interval=15};
    readonly Stopwatch clock=Stopwatch.StartNew();
    Surface surface;
    int frames,last=-1;
    double start,duration;
    bool repeat,held,drag,initialized,paused,shuttingDown;
    Point origin,down;
    string pressedKey;
    readonly DesktopSelection selection=new DesktopSelection();
    ResizeFrame box;
    internal bool BoxShown{get{return box!=null&&box.Visible;}}
    internal bool BoxContains(Point screen){
        return BoxShown&&(box.Resizing||box.Bounds.Contains(screen)&&Zoom.At(box.PointToClient(screen),box.Width)>=0);
    }
    internal void ShowBox(bool show){
        if(!show){
            if(box!=null){box.Finish();box.Hide();}
        }else if(Visible&&!shuttingDown){
            if(box==null)box=new ResizeFrame(this);
            box.Reveal();
        }
    }
    internal void PreviewZoom(int size,Point center,Rectangle area){
        Pref.Scale=Zoom.Clamp(size);Pref.X=center.X;Pref.Y=center.Y;
        Place(area);Draw(true);
    }
    string anim;
    NotifyIcon tray;
    ContextMenuStrip menu;
    Library library;
    int lineIndex,battleIndex;
    bool welcomePending,padBlank;
    int oldVolume=60;
    public string Idle {get{return Assets.Looks[Pref.Skin].Live?"idle":"normal";}}
    public string ActorName {get{return Assets.Actors[Pref.Actor];}}
    internal string TrayLabel {get{return ActorName+"桌宠  ·  双击打开控制台";}}
    public bool IsPaused {get{return paused;}}
    public string Now {get;private set;}
    string activeVoice="";
    public string Selected {get{return activeVoice;}}
    double audioEnd;
    Accessory controls,caption;
    ContextMenuStrip wardrobe;
    double audioStart;
    string[] pages;
    int page=-1;
    void SyncOverlays(){
        if((testing&&!TestViewport.HasValue)||!initialized||shuttingDown||!Visible)return;
        if(controls==null)controls=new Accessory(this,true);
        controls.Redraw();
        RefreshCaption(true);
    }
    void RefreshCaption(bool reflow=false){
        if(Now==null||!Pref.Subtitles||!Visible||shuttingDown||WindowState==FormWindowState.Minimized){
            if(caption!=null&&caption.Visible)caption.Hide();
            page=-1;return;
        }
        if(reflow||pages==null)pages=Words.Pages(Words.Table[activeVoice],CurrentSide);
        double fraction=(clock.Elapsed.TotalSeconds-audioStart)/Math.Max(.01,audioEnd-audioStart);
        int next=Words.Pick(pages,fraction);
        if(!reflow&&next==page&&caption!=null&&caption.Visible)return;
        if(caption==null)caption=new Accessory(this,false);
        page=next;caption.Present(Art.Caption(pages[page],CurrentSide));
    }
    public void ToggleSubtitles(){
        Pref.Subtitles=!Pref.Subtitles;Pref.Save();SyncOverlays();
    }
    public string AffinityName{get{return Assets.Affinities[Pref.Affinity-1];}}
    internal void SetAffinity(int level){
        if(level<1||level>Assets.Affinities.Length)return;
        Pref.Affinity=level;Pref.Save();SyncOverlays();
    }
    void AddAffinityItems(ToolStripItemCollection items){
        for(int i=1;i<=Assets.Affinities.Length;i++){
            int level=i;
            if(level==6)items.Add(new ToolStripSeparator());
            items.Add(Item(Assets.Affinities[level-1],()=>SetAffinity(level),Pref.Affinity==level));
        }
    }
    void AffinityPopup(){
        if(wardrobe!=null)wardrobe.Dispose();
        wardrobe=new ContextMenuStrip{Font=new Font("Microsoft YaHei UI",10f),ShowImageMargin=false};
        wardrobe.Items.Add(new ToolStripMenuItem("好感度  ·  点"+Assets.Looks[Pref.Skin].Ornament+"播放"){Enabled=false});
        wardrobe.Items.Add(new ToolStripSeparator());
        AddAffinityItems(wardrobe.Items);
        int x=controls.Left+Art.LeftEdge(7)*controls.Width/Art.BaseWidth;
        wardrobe.Show(new Point(x,controls.Top),ToolStripDropDownDirection.AboveRight);
    }
    void NextLine(bool battle){
        var clips=Assets.Rotation(Pref.Skin,battle);
        int pos=battle?battleIndex:lineIndex;
        PlayLine(clips[pos%clips.Length]);
        if(battle)battleIndex=(pos+1)%clips.Length;
        else lineIndex=(pos+1)%clips.Length;
    }
    internal void TryGreeting(){
        if(!welcomePending||!Visible||FullscreenHidden||ManuallyHidden||shuttingDown)return;
        welcomePending=false;
        if(Now==null&&!paused)Trigger("login");
    }
    internal void AddOutfits(ToolStripItemCollection items){
        foreach(int skin in Assets.Wardrobes[Pref.Actor]){
            int n=skin;
            items.Add(Item(Assets.Looks[n].Name,()=>ChangeSkin(n),Pref.Skin==n));
        }
    }
    public void Shortcut(int index){
        if(index>=Art.FirstActor&&index<Art.FirstActor+Assets.Actors.Length){
            ChangeActor(index-Art.FirstActor);return;
        }
        switch(index){
            case 0:
                if(wardrobe!=null)wardrobe.Dispose();
                wardrobe=new ContextMenuStrip{Font=new Font("Microsoft YaHei UI",10f),ShowImageMargin=false};
                AddOutfits(wardrobe.Items);
                wardrobe.Show(new Point(controls.Left,controls.Top),ToolStripDropDownDirection.AboveRight);break;
            case 1: OpenLibrary(0);break;
            case 3: ToggleSubtitles();break;
            case 4: SetSize(Pref.Scale-10);break;
            case 5: SetSize(100);break;
            case 6: SetSize(Pref.Scale+10);break;
            case 7: AffinityPopup();break;
            case 8: ToggleTop();break;
        }
    }
    protected override void OnLocationChanged(EventArgs e){
        base.OnLocationChanged(e);
        if(shuttingDown||!initialized)return;
        if(BoxShown)box.Location=Location;
        if(controls!=null&&controls.Visible)controls.Position();
        if(caption!=null&&caption.Visible)caption.Position();
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);
        if(shuttingDown||!initialized)return;
        if(Visible)SyncOverlays();
        else{
            ShowBox(false);
            if(controls!=null)controls.Hide();
            if(caption!=null)caption.Hide();
        }
    }
    public static Point BoundRect(Point p,Rectangle area,int width,int height){
        return new Point(Math.Max(area.Left,Math.Min(area.Right-width,p.X)),Math.Max(area.Top,Math.Min(area.Bottom-height,p.Y)));
    }
    public static Point BoundPet(Point p,Rectangle area,int side){
        int top=Zoom.Headroom(side);
        int bottom=Art.Height(side)-1;
        area.Y+=top;area.Height-=top+bottom;
        return Bound(p,area,side);
    }

    public int CurrentSide {get{return surface.side;}}
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x8000000;return p;}
    }
    public Pet(bool test=false,bool autoStart=false){
        welcomePending=autoStart;
        testing=test;
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        Text="雪风桌宠"; Icon=new Icon(Assets.FileAt("snow.ico"));
        if(!test)Pref.Read();
        if(Pref.Volume>0)oldVolume=Pref.Volume;
        TopMost=Pref.Top;
        Assets.ReadModel(Pref.Skin);
        if(Pref.X==int.MinValue||Pref.Y==int.MinValue)DefaultPoint();
        Place();
        SetMotion(Idle,true);
        Cursor=Cursors.Hand;
        tick.Tick+=(o,e)=>Step();
        if(!test){
            menu=new ContextMenuStrip{Font=new Font("Microsoft YaHei UI",10f),ShowImageMargin=false};
            menu.Opening+=(o,e)=>PrepareMenu();
            menu.Items.Add(ActorName);
            tray=new NotifyIcon{Icon=Icon,Text=TrayLabel,Visible=true,ContextMenuStrip=menu};
            tray.DoubleClick+=(o,e)=>OpenLibrary(0);
            SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        }
    }
    void DisplayChanged(object sender,EventArgs args){
        if(IsHandleCreated&&!shuttingDown)BeginInvoke((Action)(()=>{
            if(shuttingDown)return;
            layoutPending=true;Probe();
            if(Visible)Draw(true);
        }));
    }
    public static Point DefaultCenter(Rectangle work){
        return new Point(work.Left+(int)Math.Round(work.Width*2315d/2560),work.Top+(int)Math.Round(work.Height*1311d/1528));
    }
    void DefaultPoint(){
        Point pt=DefaultCenter(Screen.PrimaryScreen.WorkingArea);
        Pref.X=pt.X;Pref.Y=pt.Y;
    }
    void Place(){Place(Screen.FromPoint(new Point(Pref.X,Pref.Y)).WorkingArea);}
    void Place(Rectangle area){
        int side=Zoom.Side(area,Pref.Scale);
        if(surface==null||surface.side!=side){
            if(surface!=null)surface.Dispose();
            surface=new Surface(side); ClientSize=new Size(side,side);
        }
        Point pt=BoundPet(new Point(Pref.X-side/2,Pref.Y-side/2),area,side);
        Location=pt;Pref.X=pt.X+side/2;Pref.Y=pt.Y+side/2;
        SyncOverlays();
        if(BoxShown)box.Align();
    }
    public static Point Bound(Point lt,Rectangle area,int side){
        return new Point(Math.Max(area.Left,Math.Min(area.Right-side,lt.X)),Math.Max(area.Top,Math.Min(area.Bottom-side,lt.Y)));
    }
    public void ResetLocation(){
        DefaultPoint(); Place(); Draw(true);Pref.Save();
    }
    public void SetSize(int size){
        Pref.Scale=Zoom.Clamp(size);Place();Draw(true);Pref.Save();
    }
    public void SetVolume(int vol){
        Pref.Volume=Math.Min(100,Math.Max(0,vol));
        if(vol>0)oldVolume=vol;else StopVoice();
        Pref.Save();
    }
    internal bool ManuallyHidden{get;private set;}
    internal bool FullscreenHidden{get;private set;}
    readonly SmartTop front=new SmartTop();
    long nextProbe;
    bool restoreBox,layoutPending;
    void ApplyLayer(){
        TopMost=Pref.Top;
        if(controls!=null)controls.TopMost=Pref.Top;
        if(caption!=null)caption.TopMost=Pref.Top;
        if(box!=null)box.TopMost=Pref.Top;
    }
    public void ToggleTop(){
        Pref.Top=!Pref.Top;ApplyLayer();Pref.Save();SyncOverlays();
        if(!testing)Probe();
    }
    public void SetManualHidden(bool hide){
        ManuallyHidden=hide;
        if(hide){restoreBox=false;StopVoice();}
        else if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        if(testing)ApplyDisplay(FullscreenHidden);else Probe();
    }
    internal void ApplyDisplay(bool fullscreen){
        FullscreenHidden=fullscreen;
        bool hide=ManuallyHidden||fullscreen;
        if(!testing)tick.Interval=hide?190:15;
        if(hide){
            if(Visible){
                restoreBox=!ManuallyHidden&&BoxShown;
                if(drag)ReleaseDrag();else if(held){held=false;Capture=false;}
                if(wardrobe!=null&&wardrobe.Visible)wardrobe.Close();
                Hide();
            }
            return;
        }
        if(layoutPending){layoutPending=false;Place();}
        if(!Visible){
            Draw(true);Show();
            if(restoreBox)ShowBox(true);
            restoreBox=false;
        }
    }
    void Probe(){
        nextProbe=clock.ElapsedMilliseconds+160;
        bool raise=false,large=false;
        bool full=Pref.Top&&!ManuallyHidden&&front.Blocked(Screen.FromPoint(new Point(Pref.X,Pref.Y)),FullscreenHidden,out raise,out large);
        ApplyDisplay(full);
        SetPadding(large);
        if(Pref.Top&&Visible){
            Form[] layers={this,controls,caption,box};
            SmartTop.Stack(raise||!SmartTop.IsTop(Handle),SmartTop.FindOverflow(layers),layers);
        }
    }
    public void ChangeActor(int actor){
        if(actor<0||actor>=Assets.Actors.Length||actor==Pref.Actor)return;
        ChangeSkin(Pref.LastLook[actor]);
    }
    public void ChangeSkin(int n){
        if(n==Pref.Skin||n<0||n>=Assets.Looks.Length)return;
        StopVoice();
        Pref.LastLook[Pref.Actor]=Pref.Skin;
        Assets.ReadModel(n);
        Pref.Skin=n;lineIndex=battleIndex=0;paused=false;
        SetMotion(Idle,true);Pref.Save();
        if(tray!=null)tray.Text=TrayLabel;
        SyncOverlays();
        if(library!=null&&!library.IsDisposed)library.Bind();
    }
    void SetMotion(string name,bool loop){
        frames=Assets.ReadAction(Pref.Skin,name,out duration);
        anim=name;start=clock.Elapsed.TotalSeconds;last=-1;repeat=loop;
        if(initialized)Draw(true);
    }
    public void ChooseAction(string name){StopVoice();paused=false;SetMotion(name,name==Idle);}
    public void StopVoice(){Engine.Stop();activeVoice="";audioEnd=0;Now=null;pages=null;RefreshCaption();}
    public void PlayLine(Line line){
        if(line.Actor!=Pref.Actor)return;
        StopVoice(); paused=false;
        SetMotion(Assets.Move(Pref.Skin,line),false);
        Engine.Speak(Assets.VoicePath(line),Pref.Volume);
        Now=line.Name;activeVoice=line.Key;audioStart=clock.Elapsed.TotalSeconds;audioEnd=audioStart+line.Ms/1000d;
        RefreshCaption(true);
    }
    public void Trigger(string key){PlayLine(Assets.Resolve(Pref.Skin,key));}
    public void Pause(){
        if(!paused){StopVoice();SetMotion(Idle,true);paused=true;}
        else{paused=false;SetMotion(Idle,true);}
    }
    void Step(){
        if(shuttingDown)return;
        if(clock.ElapsedMilliseconds>=nextProbe)Probe();
        if(Now!=null){if(clock.Elapsed.TotalSeconds>=audioEnd)StopVoice();else RefreshCaption();}
        if(!Visible||WindowState==FormWindowState.Minimized||shuttingDown)return;
        TryGreeting();
        selection.Poll(this,held||box!=null&&box.Resizing);
        if(paused)return;
        if(!repeat&&clock.Elapsed.TotalSeconds-start>=duration){SetMotion(Idle,true);return;}
        Draw(false);
    }
    void Draw(bool force){
        if(surface==null||!IsHandleCreated)return;
        double elapsed=clock.Elapsed.TotalSeconds-start;
        int i=(int)(Math.Max(0,elapsed)*frames/duration);
        i=repeat?i%frames:Math.Min(i,frames-1);
        if(paused&&last>=0)i=last;
        if(!force&&last==i)return;
        if(Engine.Paint(i,surface.side,(Assets.Looks[Pref.Skin].Live&&surface.side<370)?2:1,surface.pixels)==0)throw new InvalidOperationException("无法绘制 "+anim);
        if(padBlank)Engine.PadBlank(surface.pixels,surface.side);
        surface.ShowAt(Handle,Location);last=i;
    }
    // A native layered window passes alpha-zero pixels to the application below.
    // While pinned over a maximized app, catch blank presses inside this canvas.
    internal void SetPadding(bool on){
        if(padBlank==on)return;
        padBlank=on;
        if(Visible&&initialized)Draw(true);
    }
    internal bool BlankAt(Point local){
        if(!padBlank||local.X<0||local.Y<0||local.X>=surface.side||local.Y>=surface.side)return false;
        return Marshal.ReadInt32(surface.pixels,4*(local.Y*surface.side+local.X))==0x01000000;
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);initialized=true;
        if(!testing){Probe();tick.Start();}
        if(Visible){Draw(true);SyncOverlays();TryGreeting();}
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        BeginGesture(e.Location,Cursor.Position);if(held)Capture=true;
    }
    internal void BeginGesture(Point point,Point pointer){
        if(BlankAt(point)){ShowBox(true);return;}
        ShowBox(false);
        down=pointer;origin=Location;held=true;drag=false;
        pressedKey=Contact.Hit(Pref.Skin,anim,last,(point.X+.5)/surface.side,(point.Y+.5)/surface.side);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(held)MoveGesture(Cursor.Position);
    }
    internal void MoveGesture(Point pt){
        if(!held)return;
        int dx=pt.X-down.X,dy=pt.Y-down.Y;
        if(!drag&&Math.Abs(dx)+Math.Abs(dy)<Math.Max(6,surface.side/60))return;
        if(!drag){
            drag=true;StopVoice();Cursor=Cursors.SizeAll;
            if(!Assets.Looks[Pref.Skin].Live&&!paused)SetMotion(dx<0?"tuozhuai2":"tuozhuai",true);
        }
        Point target=BoundPet(new Point(origin.X+dx,origin.Y+dy),Screen.FromPoint(pt).WorkingArea,surface.side);
        if(Location!=target)Location=target;
    }
    void ReleaseDrag(){
        held=false;drag=false;Capture=false;Cursor=Cursors.Hand;
        Pref.X=Left+surface.side/2;Pref.Y=Top+surface.side/2;
        Place();SetMotion(Idle,true);Pref.Save();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(held&&!Capture&&Control.MouseButtons!=MouseButtons.None){
            if(drag)ReleaseDrag();else held=false;
        }
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Right){if(menu!=null)menu.Show(Cursor.Position);return;}
        if(e.Button==MouseButtons.Left&&held)EndGesture();
    }
    internal void EndGesture(){
        if(!held)return;
        if(drag){ReleaseDrag();return;}
        held=false;Capture=false;
        string key=pressedKey;
        if(key=="main"||key=="battle")NextLine(key=="battle");
        else if(key=="affinity")Trigger(Assets.AffinityKey(Pref.Affinity));
        else Trigger(key);
    }
    public void OpenLibrary(int mode){
        if(library==null||library.IsDisposed)library=new Library(this);
        library.SetPage(mode);
        if(!library.Visible)library.Show();
        library.WindowState=FormWindowState.Normal;library.BringToFront();library.Activate();
    }
    ToolStripMenuItem Item(string title,Action action,bool check=false){
        var item=new ToolStripMenuItem(title);
        if(check)item.Text="✓  "+title;
        item.Click+=(s,e)=>action();
        return item;
    }
    void PrepareMenu(){
        var old=menu.Items.Cast<ToolStripItem>().ToArray();menu.Items.Clear();foreach(var item in old)item.Dispose();
        menu.Items.Add(Item(ActorName+"  ·  外观与语音",()=>OpenLibrary(0)));
        menu.Items.Add(Item("动作一览",()=>OpenLibrary(1)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("摸摸头  ·  耳朵 / 头发",()=>Trigger("touch_head")));
        menu.Items.Add(Item("特殊互动  ·  面部",()=>Trigger("touch_2")));
        var bond=new ToolStripMenuItem("好感度  ·  "+AffinityName);
        AddAffinityItems(bond.DropDownItems);menu.Items.Add(bond);
        menu.Items.Add(Item("送礼物",()=>Trigger("present_like")));
        var actor=new ToolStripMenuItem("切换角色");
        for(int i=0;i<Assets.Actors.Length;i++){
            int n=i;actor.DropDownItems.Add(Item(Assets.Actors[i],()=>ChangeActor(n),n==Pref.Actor));
        }
        menu.Items.Add(actor);
        var look=new ToolStripMenuItem("切换外观");
        AddOutfits(look.DropDownItems);
        menu.Items.Add(look);
        var zoom=new ToolStripMenuItem("大小  ·  "+Pref.Scale+"%");
        foreach(int s in new[]{45,50,65,80,100,115,130,150,175,200,225,250,275,300}){int q=s;zoom.DropDownItems.Add(Item(q+"%",()=>SetSize(q),q==Pref.Scale));}
        menu.Items.Add(zoom);
        menu.Items.Add(Item(BoxShown?"收起缩放框":"显示缩放框",()=>ShowBox(!BoxShown)));
        menu.Items.Add(Item("回到右下角",ResetLocation));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item(Pref.Volume==0?"恢复声音":"静音",()=>SetVolume(Pref.Volume==0?oldVolume:0)));
        menu.Items.Add(Item("显示字幕",ToggleSubtitles,Pref.Subtitles));
        menu.Items.Add(Item("智能置顶（全屏时隐藏）",ToggleTop,Pref.Top));
        menu.Items.Add(Item(paused?"继续动画":"暂停动画",Pause));
        bool hidden=ManuallyHidden||WindowState==FormWindowState.Minimized;
        menu.Items.Add(Item(hidden?"显示"+ActorName:FullscreenHidden?"退出全屏后仍隐藏":"暂时隐藏",()=>SetManualHidden(!hidden)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("退出桌宠",Close));
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
        if(m.Msg==WakeId&&initialized){SetManualHidden(false);OpenLibrary(0);return;}
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!shuttingDown){
            shuttingDown=true;
            SystemEvents.DisplaySettingsChanged-=DisplayChanged;
            tick.Stop();tick.Dispose();StopVoice();
            if(box!=null)box.Dispose();
            if(wardrobe!=null)wardrobe.Dispose();
            if(controls!=null)controls.Dispose();
            if(caption!=null)caption.Dispose();
            if(library!=null)library.Dispose();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            if(menu!=null)menu.Dispose();
            if(surface!=null)surface.Dispose();
        }
        base.Dispose(disposing);
    }
}
}
