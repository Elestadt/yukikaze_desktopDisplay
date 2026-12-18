using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
namespace Snow {
internal static class Program {
 static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
 static void Report(Exception ex){
    try{File.AppendAllText(Assets.FileAt("errors.log"),DateTime.Now.ToString("s")+" "+ex+Environment.NewLine);}catch{}
 }
 static void Tap(Pet p,Point pos,string key,string note){
    p.ChooseAction(p.Idle);
    int size=p.CurrentSide;
    var local=new Point(size*pos.X/480,size*pos.Y/480);
    p.BeginGesture(local,p.PointToScreen(local));
    p.EndGesture();
    Check(p.Selected==Assets.Resolve(p.Pref.Skin,key).Key,"tap "+note+" skin="+p.Pref.Skin+" actual="+p.Selected+" expected="+key);
 }
 static void CheckAreas(Pet p,StreamWriter writer){
    // Independent visible landmarks on the first idle frame (480px reference).
    var face=new[]{new Point(268,246),new Point(169,298),new Point(265,232),new Point(253,237),new Point(239,133),new Point(252,129)};
    var left=new[]{new Point(181,65),new Point(143,145),new Point(166,60),new Point(162,64),new Point(193,46),new Point(225,78)};
    var right=new[]{new Point(318,69),new Point(243,180),new Point(320,57),new Point(313,56),new Point(281,49),new Point(281,82)};
    var hair=new[]{new Point(269,157),new Point(181,248),new Point(190,157),new Point(251,137),new Point(244,87),new Point(248,109)};
    for(int skin=0;skin<6;skin++){
        p.ChangeSkin(skin);
        foreach(int pct in new[]{45,100,300}){
            p.SetSize(pct);
            Tap(p,face[skin],"touch_2","face");
            Tap(p,left[skin],"touch_head","left ear");
            Tap(p,right[skin],"touch_head","right ear");
            Tap(p,hair[skin],"touch_head","hair");
        }
        p.SetSize(100);
        var normal=new[]{new Point(263,312),new Point(175,362),new Point(206,309),new Point(214,305),new Point(180,278),new Point(292,192)};
        Tap(p,normal[skin],"touch_1","ordinary");
    }
    p.ChangeSkin(0);
    writer.WriteLine("Six skins: face, both ears and hair at 45%, 100%, 300%; ordinary taps OK.");
 }
 static void CheckVoices(Pet p,StreamWriter writer){
    var bows=new[]{new Point(268,85),new Point(207,194),new Point(271,87),new Point(177,122),new Point(240,54),new Point(253,84)};
    var waist=new[]{new Point(244,358),new Point(136,368),new Point(243,345),new Point(248,346),new Point(236,284),new Point(236,214)};
    var left=new[]{new Point(183,368),new Point(84,402),new Point(167,355),new Point(170,355)};
    var right=new[]{new Point(384,369),new Point(211,385),new Point(360,355),new Point(355,368)};
    var covered=new HashSet<string>();
    for(int skin=0;skin<6;skin++){
        p.ChangeSkin(skin);
        int variant=Assets.Looks[skin].Variant;
        var mains=Assets.Rotation(skin,false);
        var battles=Assets.Rotation(skin,true);
        Check(mains.Length==(variant==0?5:8)&&battles.Length==(variant==1?7:5),"voice queue size "+skin);
        foreach(bool combat in new[]{false,true}){
            var set=Assets.Voices[0].Where(v=>(combat?v.Group=="battle":v.Key.StartsWith("main_"))&&(v.Variant==0||v.Variant==variant));
            Check(new HashSet<Line>(combat?battles:mains).SetEquals(set),"skin and shared lines");
        }
        foreach(int pct in new[]{45,100,300}){
            p.SetSize(pct);
            Tap(p,bows[skin],"feeling3","ornament");
            if(skin<4){
                foreach(var pos in new[]{left[skin],right[skin]}){
                    p.ChooseAction(p.Idle);
                    double x=(Math.Floor(pos.X*p.CurrentSide/480d)+.5)/p.CurrentSide;
                    double y=(Math.Floor(pos.Y*p.CurrentSide/480d)+.5)/p.CurrentSide;
                    Check(Contact.Hit(skin,p.Idle,0,x,y)=="battle","gear "+skin+" "+pct+" "+pos);
                }
            }
        }
        p.SetSize(100);
        for(int level=1;level<=6;level++){
            p.SetAffinity(level);
            Tap(p,bows[skin],level==6?"propose":"feeling"+level,"affinity "+level);
            covered.Add(p.Selected);
        }
        var saved=new Settings{FileName=p.Pref.FileName};saved.Read();Check(saved.Affinity==6,"affinity saved");
        p.SetAffinity(3);
        for(int i=0;i<=mains.Length;i++){
            TapExact(p,waist[skin],mains[i%mains.Length]);
            covered.Add(p.Selected);
            if(skin<4&&i<=battles.Length){
                TapExact(p,(i%2==0?left:right)[skin],battles[i%battles.Length]);
                covered.Add(p.Selected);
            }
        }
    }
    Check(covered.Count(k=>k.StartsWith("main_"))==14&&Assets.Voices[0].Where(l=>l.Group=="battle"||l.Key.StartsWith("feeling")).All(l=>covered.Contains(l.Key)),"coverage");
    p.ChangeSkin(0);
    writer.WriteLine("Interaction: 14 main, 7 battle, 6 affinity recordings + oath. Six looks, head ornaments, both sides of Q gear and independent rotations OK.");
 }
 static void TapExact(Pet p,Point pos,Line expected){
    p.ChooseAction(p.Idle);
    var local=new Point(p.CurrentSide*pos.X/480,p.CurrentSide*pos.Y/480);
    p.BeginGesture(local,p.PointToScreen(local));p.EndGesture();
    Check(p.Selected==expected.Key&&Words.Table.ContainsKey(p.Selected),"exact line "+expected.Key+" actual "+p.Selected+" skin "+p.Pref.Skin);
 }
 static void CheckFleet(Pet p,StreamWriter writer){
    // Visible landmarks on each Live2D idle frame at 480px, independent of the hit maps.
    var face=new[]{new Point(233,155),new Point(268,124),new Point(242,157),new Point(239,181),new Point(238,137),new Point(224,134),new Point(239,133),new Point(239,132),new Point(243,151)};
    var hair=new[]{new Point(193,43),new Point(242,68),new Point(240,94),new Point(228,148),new Point(213,30),new Point(236,95),new Point(183,35),new Point(230,78),new Point(252,94)};
    var ornament=new[]{new Point(220,57),new Point(241,130),new Point(290,54),new Point(236,125),new Point(239,225),new Point(212,108),new Point(186,72),new Point(236,34),new Point(208,45)};
    var arm=new[]{new Point(161,318),new Point(237,181),new Point(186,270),new Point(290,185),new Point(186,281),new Point(264,144),new Point(165,313),new Point(185,275),new Point(299,270)};
    var waist=new[]{new Point(229,334),new Point(268,204),new Point(208,318),new Point(234,260),new Point(225,300),new Point(211,223),new Point(232,314),new Point(240,287),new Point(240,255)};
    var counts=new[]{6,9,6,9,3,6,3,5,5};
    Check(Assets.Wardrobes.Select(w=>w.Length).SequenceEqual(new[]{6,2,2,2,1,2}),"wardrobe sizes");
    var legacy=new Settings{FileName=Path.Combine(Path.GetDirectoryName(p.Pref.FileName),"legacy-five.ini")};
    File.WriteAllLines(legacy.FileName,new[]{"skin=9","look.0=4","look.1=7","look.2=9","look.3=11","look.4=12"});
    legacy.Read();
    Check(legacy.Actor==2&&legacy.LastLook.SequenceEqual(new[]{4,7,9,11,12,13}),"upgrade five-character settings");
    p.ChangeSkin(4);
    for(int actor=1;actor<Assets.Actors.Length;actor++){
        p.Trigger("login");p.Shortcut(Art.FirstActor+actor);
        var looks=Assets.Wardrobes[actor];
        Check(p.Pref.Skin==looks[0]&&p.Selected=="","actor switch and stop previous voice");
        foreach(int skin in looks){
            using(var menu=new ContextMenuStrip()){
                p.AddOutfits(menu.Items);
                var names=looks.Select(s=>(s==p.Pref.Skin?"✓  ":"")+Assets.Looks[s].Name);
                Check(menu.Items.Cast<ToolStripMenuItem>().Select(m=>m.Text).SequenceEqual(names),"wardrobe items");
                menu.Items[Array.IndexOf(looks,skin)].PerformClick();
            }
            Check(p.Pref.Skin==skin&&Assets.Looks[skin].Live,"outfit "+skin);
            int i=skin-6;
            var mains=Assets.Rotation(skin,false);
            Check(mains.Length==counts[i]&&mains.All(l=>l.Actor==actor)&&mains.Distinct().Count()==mains.Length,"rotation "+skin);
            foreach(var line in mains)TapExact(p,waist[i],line);
            int next=0;
            foreach(int pct in new[]{45,80,100,300}){
                p.SetSize(pct);
                Tap(p,face[i],"touch_2","face "+pct);
                Tap(p,hair[i],"touch_head","hair "+pct);
                Tap(p,arm[i],"touch_1","ordinary "+pct);
                Tap(p,ornament[i],"feeling3","ornament "+pct);
                TapExact(p,waist[i],mains[next++%mains.Length]);
                if(actor==5){
                    Tap(p,new Point(298,65),"feeling3","Z23 bow "+pct);
                    Tap(p,new Point(183,111),"feeling3","Z23 clip "+pct);
                    TapExact(p,new Point(225,435),mains[next++%mains.Length]);
                }
            }
            p.SetSize(100);
            for(int level=1;level<=6;level++){
                p.SetAffinity(level);
                Tap(p,ornament[i],Assets.AffinityKey(level),"affinity "+level);
            }
            p.SetAffinity(3);
        }
    }
    var expected=new[]{4,7,9,11,12,14};
    var saved=new Settings{FileName=p.Pref.FileName};saved.Read();
    Check(saved.LastLook.SequenceEqual(expected),"persist per-actor outfits");
    for(int i=0;i<expected.Length;i++){
        p.Shortcut(Art.FirstActor+i);
        Check(p.Pref.Skin==expected[i]&&p.Selected=="","remember outfit "+i);
        p.PlayLine(Assets.Voices[(i+1)%expected.Length][0]);Check(p.Selected=="","ignore stale voice");
    }
    p.ChangeSkin(0);p.ResetLocation();
    writer.WriteLine("Character buttons, outfit menus, settings upgrade and voice isolation OK. Live2D face, hair, ordinary, ornaments and main rotation at 45/80/100/300%, all 6 affinity levels OK.");
 }
 static void CheckLogin(string folder,StreamWriter writer){
    string dir=Path.Combine(folder,"mock-launch-"+Guid.NewGuid().ToString("N"));
    var exe=Application.ExecutablePath;
    Check(!AutoStart.IsEnabled(dir,exe),"clean startup test");
    AutoStart.Set(dir,exe,true);
    Check(AutoStart.IsEnabled(dir,exe),"startup shortcut");
    AutoStart.Set(dir,exe,false);
    Check(!AutoStart.IsEnabled(dir,exe),"startup disabled");Directory.Delete(dir);
    var expected=new[]{"login","login_1","login_2","login","login","login_2","lafei/login","lafei/login_3",
        "biaoqiang/login","biaoqiang/login_2","lingbo/login","lingbo/login_11","mingshi/login","z23/login","z23/login"};
    Check(expected.Length==Assets.Looks.Length,"login coverage");
    var screen=SystemInformation.VirtualScreen;
    var area=new Rectangle(screen.Left-4000,screen.Top-3000,2560,1528);
    for(int skin=0;skin<expected.Length;skin++){
        using(var sample=new Pet(true,true)){
            sample.Pref.FileName=Path.Combine(folder,"login-test.ini");sample.Pref.Volume=0;
            sample.ChangeSkin(skin);
            sample.TestViewport=area;
            sample.PreviewZoom(100,new Point(area.Left+1280,area.Top+760),area);
            sample.TryGreeting();Check(sample.Selected=="","defer hidden greeting");
            sample.Show();sample.TryGreeting();
            Check(sample.Selected==expected[skin]&&Words.Table.ContainsKey(sample.Selected),"login skin "+skin);
            sample.StopVoice();sample.TryGreeting();Check(sample.Selected=="","once only");
            sample.Hide();
        }
    }
    writer.WriteLine("Simulated startup: local shortcut on/off, deferred greeting exactly once for all "+expected.Length+" looks. Muted.");
 }
 static void CheckZoom(Pet p,StreamWriter writer){
    var work=new Rectangle(0,0,2560,1528);
    Check(Zoom.Side(work,100)==420&&Zoom.Side(work,300)==1260,"zoom calibration");
    var initial=new Rectangle(900,460,420,420);
    Check(DesktopSelection.Nearby(initial,new Point(895,461))&&!DesktopSelection.Nearby(initial,new Point(400,0)),"selection radius");
    foreach(int i in Enumerable.Range(0,8)){
        Point d=Zoom.Dir(i);
        Check(Zoom.At(Zoom.Grip(i,420),420)==i,"handle "+i);
        Check(Zoom.DragScale(100,work,i,new Point(210*d.X,210*d.Y))==150,"ratio");
        Check(Zoom.DragScale(100,work,i,new Point(2500*d.X,2500*d.Y))==300,"max");
        Check(Zoom.DragScale(100,work,i,new Point(-550*d.X,-550*d.Y))==45,"min");
        var center=Zoom.Center(initial,i,630);
        Check(center.X==1110+105*d.X&&center.Y==670+105*d.Y,"anchored transform "+i);
    }
    foreach(var area in new[]{work,new Rectangle(-1920,0,1920,1040),new Rectangle(0,0,1280,680),new Rectangle(0,0,3840,2100)}){
        int prev=0;
        for(int pct=45;pct<=300;pct++){
            int s=Zoom.Side(area,pct);
            var top=Pet.BoundPet(new Point(int.MinValue/2,-999),area,s);
            var bottom=Pet.BoundPet(new Point(9999,9999),area,s);
            Check(s>=prev&&s<=2048&&top.Y>=area.Top+Zoom.Headroom(s)&&bottom.Y+s+Art.Height(s)-1<=area.Bottom,"fit "+area+" "+pct);
            prev=s;
        }
    }
    p.SetSize(100);p.ResetLocation();
    using(var frame=new ResizeFrame(p)){
        frame.Align();
        var begin=p.Location;
        frame.Begin(0,begin,Screen.FromControl(p).WorkingArea);
        frame.Stretch(new Point(begin.X-3000,begin.Y-3000));frame.Align();
        Check(p.Pref.Scale==300&&frame.Width==p.CurrentSide&&frame.Height==p.CurrentSide,"interactive zoom");
        frame.Finish();
        var saved=new Settings{FileName=p.Pref.FileName};saved.Read();
        Check(saved.Scale==300&&saved.X==p.Pref.X&&saved.Y==p.Pref.Y,"persist zoom");
        p.Shortcut(6);Check(p.Pref.Scale==300,"upper limit");p.Shortcut(4);Check(p.Pref.Scale==290,"minus at max");
        p.Shortcut(5);Check(p.Pref.Scale==100,"reset zoom");
        frame.Begin(4,p.Location,Screen.FromControl(p).WorkingArea);
        frame.Stretch(new Point(p.Left-3000,p.Top-3000));frame.Finish();
        Check(p.Pref.Scale==45,"drag minimum");p.Shortcut(4);Check(p.Pref.Scale==45,"lower limit");
        p.SetSize(100);p.ResetLocation();
    }
    writer.WriteLine("Resize: 8 grips, anchored scaling, 45-300%, 4 work areas, save/reload, buttons OK.");
 }
 static void CheckTray(Pet p,Form[] overlays,StreamWriter writer){
    Check(SmartTop.ShellClass("TopLevelWindowForOverflowXamlIsland")&&SmartTop.ShellClass("NotifyIconOverflowWindow"),"tray classes");
    var layers=new Form[]{p}.Concat(overlays).ToArray();
    // Use an independent, non-activating topmost window on the test desktop.
    using(var popup=new ResizeFrame(p)){
        popup.Align();
        Check(!SmartTop.Overlaps(popup.Handle,layers),"closed tray");
        popup.Show();
        popup.Location=new Point(p.Right+100,p.Top);
        Check(!SmartTop.Overlaps(popup.Handle,layers),"unrelated tray");
        popup.Location=new Point(p.Left,p.Bottom+1);
        Check(!popup.Bounds.IntersectsWith(p.Bounds)&&SmartTop.Overlaps(popup.Handle,layers),"toolbar-only overlap");
        popup.Location=p.Location;
        SmartTop.Stack(true,IntPtr.Zero,layers);
        Check(SmartTop.AbovePopup(popup.Handle,layers),"reproduce covered tray");
        SmartTop.Stack(false,popup.Handle,layers);
        Check(!SmartTop.AbovePopup(popup.Handle,layers),"yield to tray");
        SmartTop.Stack(true,popup.Handle,layers);
        Check(!SmartTop.AbovePopup(popup.Handle,layers)&&layers.All(f=>f.Visible&&SmartTop.IsTop(f.Handle)),"tray before pinned group");
        popup.Hide();
        Check(!SmartTop.Overlaps(popup.Handle,layers)&&p.Pref.Top,"retain pin after close");
    }
    writer.WriteLine("Tray priority: both overflow classes, closed/separate, toolbar-only overlap, all four layers behind popup, pin preserved OK.");
 }
 static void CheckTop(Pet p,StreamWriter writer){
    Rectangle s=new Rectangle(0,0,2560,1600),work=new Rectangle(0,0,2560,1528);
    Check(SmartTop.Full(s,work,s,s,false,false),"borderless fullscreen");
    Check(SmartTop.Full(s,work,s,s,true,false),"zoomed borderless");
    Check(!SmartTop.Full(s,work,work,work,true,true),"normal maximize");
    Check(!SmartTop.Full(s,s,s,s,true,true),"auto-hide taskbar maximize");
    Check(!SmartTop.Full(s,work,s,new Rectangle(0,40,2560,1560),false,true),"framed app");
    Rectangle side=new Rectangle(-1920,-100,1920,1080);
    Check(!SmartTop.Full(s,work,side,side,false,false)&&SmartTop.Full(side,side,side,side,false,false),"display isolation");
    Check(SmartTop.ShellClass("WorkerW")&&SmartTop.ShellClass("Progman")&&SmartTop.ShellClass("Shell_TrayWnd"),"shell");
    // This real borderless HWND is outside the physical desktop. Use its own
    // rectangle as a simulated full display, then give it a visible taskbar.
    Rectangle display=p.Bounds,bigger=p.Bounds;bigger.Height+=72;
    Check(SmartTop.Inspect(p.Handle,display,display,false,false)==null,"ignore self");
    Check(SmartTop.Inspect(p.Handle,display,display,false,true)==true,"native full frame");
    Check(SmartTop.Inspect(p.Handle,bigger,display,false,true)==false,"native maximized frame");
    Check(SmartTop.Inspect(p.Handle,s,work,false,true)==null,"native other monitor");
    p.Trigger("touch_head");p.ShowBox(true);
    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var overlays=new[]{"controls","caption","box"}.Select(n=>(Form)typeof(Pet).GetField(n,flags).GetValue(p)).ToArray();
    Check(p.Pref.Top&&SmartTop.IsTop(p.Handle)&&overlays.All(f=>f.Visible&&SmartTop.IsTop(f.Handle)),"topmost group");
    CheckTray(p,overlays,writer);
    p.ApplyDisplay(true);
    Check(!p.Visible&&overlays.All(f=>!f.Visible)&&p.FullscreenHidden,"hide for fullscreen");
    p.ApplyDisplay(false);
    Check(p.Visible&&p.Bounds==display&&SmartTop.IsTop(p.Handle)&&overlays.All(f=>f.Visible&&SmartTop.IsTop(f.Handle)),"restore all windows");
    p.SetManualHidden(true);p.ApplyDisplay(true);p.ApplyDisplay(false);
    Check(p.ManuallyHidden&&!p.Visible&&!p.BoxShown,"manual hide wins");
    p.SetManualHidden(false);
    Check(p.Visible&&!p.BoxShown&&!p.ManuallyHidden,"manual restore");
    p.Pause();p.ApplyDisplay(true);p.ApplyDisplay(false);
    Check(p.Visible&&p.IsPaused,"preserve pause");p.Pause();
    p.Shortcut(8);
    Check(!SmartTop.IsTop(p.Handle)&&!SmartTop.IsTop(overlays[0].Handle),"unpin");
    p.Shortcut(8);
    var settings=new Settings{FileName=p.Pref.FileName};settings.Read();
    Check(settings.Top&&SmartTop.IsTop(p.Handle)&&SmartTop.IsTop(overlays[0].Handle),"pin and persist");
    writer.WriteLine("Smart top: native window bounds, maximized vs fullscreen, second monitor, shell exclusion, 4 pinned windows, hide/restore, manual hide, pause and toggle OK.");
 }
 static void CheckBox(Pet p,StreamWriter writer){
    // Show only this test instance on a synthetic work area beyond all monitors.
    var screen=SystemInformation.VirtualScreen;
    var work=new Rectangle(screen.Left-4000,screen.Top-3000,2560,1528);
    var middle=new Point(work.Left+1280,work.Top+760);
    p.TestViewport=work;p.StopVoice();p.PreviewZoom(100,middle,work);p.Show();
    try{
        Check(!screen.IntersectsWith(p.Bounds),"test isolation");
        Check(p.Selected=="","manual start is quiet");
        CheckTop(p,writer);
        Check(SmartTop.LargeWindow(true,p.Bounds,work)&&SmartTop.LargeWindow(false,work,work),"maximized detection");
        p.SetPadding(true);
        var localBlank=new Point(3,3);
        Check(p.BlankAt(localBlank)&&!p.BlankAt(new Point(p.Width/2,p.Height/3)),"blank hit area");
        p.BeginGesture(localBlank,p.PointToScreen(localBlank));p.EndGesture();
        Check(p.BoxShown&&p.Selected=="","maximized blank selects without voice");
        p.ShowBox(false);p.SetPadding(false);
        Check(!p.BlankAt(localBlank),"desktop transparency");
        writer.WriteLine("Maximized canvas select, transparent return, manual launch silent OK.");
        var blank=new Point(p.Left+25,p.Top+36);
        DesktopSelection.Press(p,blank,pt=>false);
        Check(!p.BoxShown,"covered point must not select");
        DesktopSelection.Press(p,blank,pt=>true);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var frame=(ResizeFrame)typeof(Pet).GetField("box",flags).GetValue(p);
        Check(p.BoxShown&&frame.Bounds==p.Bounds,"click blank selects");
        for(int i=0;i<8;i++){
            p.PreviewZoom(100,middle,work);
            Point d=Zoom.Dir(i),local=Zoom.Grip(i,frame.Width);
            Point point=frame.PointToScreen(local);
            Check(p.BoxContains(point),"screen handle "+i);
            frame.Begin(Zoom.At(local,frame.Width),point,work);
            frame.Stretch(new Point(point.X+d.X*210,point.Y+d.Y*210));
            frame.Finish();
            Check(p.Pref.Scale==150&&p.Bounds==frame.Bounds&&frame.Visible,"window drag "+i);
            Check(frame.Width==630&&!screen.IntersectsWith(frame.Bounds),"window frame "+i);
        }
        DesktopSelection.Press(p,new Point(work.Left,work.Top),pt=>true);
        Check(!p.BoxShown,"outside closes");
        p.ShowBox(true);
        Check(p.BoxShown,"menu reopens");
        p.BeginGesture(new Point(p.Width/2,p.Height/3),middle);
        Check(!p.BoxShown,"click pet deselects");
        p.EndGesture();p.StopVoice();
        writer.WriteLine("Layered window test: select, 8 transforms, dismiss/reopen, click-through safeguards OK.");
    }finally{
        p.Hide();p.TestViewport=null;p.Pref.Scale=100;p.ResetLocation();
    }
 }
 static void Verify(){
    string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"build");
    Directory.CreateDirectory(folder);
    using(var writer=new StreamWriter(Path.Combine(folder,"test.log"),false,Encoding.UTF8)){
        Check(Assets.Voices.Select(v=>v.Length).SequenceEqual(new[]{61,41,43,43,28,31}),"voice entries");
        Check(Assets.Lines.All(l=>File.Exists(Assets.VoicePath(l))),"missing wav");
        Check(Pet.DefaultCenter(new Rectangle(0,0,2560,1528))==new Point(2315,1311),"position");
        Check(Pet.Bound(new Point(-900,4567),new Rectangle(-1920,0,1920,1040),300)==new Point(-900,740),"multimonitor");
        int total=0;int trials=0;int tracked=0;
        using(var surf=new Surface(292)){
         for(int skin=0;skin<Assets.Looks.Length;skin++){
            Assets.ReadModel(skin);
            foreach(var line in Assets.Voices[Assets.Looks[skin].Actor]){
                string move=Assets.Move(skin,line);
                Check(File.Exists(Assets.ActionPath(skin,move)),move);
                trials++;
            }
            foreach(var k in new[]{"touch_1","touch_2","touch_head","present_like","main_1","main_2","main_3"})Check(Assets.Resolve(skin,k)!=null,k);
            int tested=0;
            foreach(string path in Directory.GetFiles(Assets.Folder(skin),"*.yka")){
                double secs;string name=Path.GetFileNameWithoutExtension(path);
                int nf=Assets.ReadAction(skin,name,out secs);
                Check(Contact.Count(skin,name)==nf,"contact map "+name);tracked+=nf;
                Check(secs>0&&nf>0&&Assets.Motions.ContainsKey(name),name);
                foreach(int index in new[]{0,nf/2,nf-1})Check(Engine.Paint(index,surf.side,1,surf.pixels)==1,name);
                tested++;total++;
            }
            writer.WriteLine(Assets.Looks[skin].Model+"   "+tested+" motions");
         }
        }
        Check(total==247,"motion count");
        CheckLogin(folder,writer);
        using(var p=new Pet(true)){
            p.Pref.FileName=Path.Combine(folder,"test-position.ini");p.Pref.Volume=0;
            var h=p.Handle;
            Check(p.Pref.Skin==0,"default skin");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(Pet).GetField("initialized",flags).SetValue(p,true);
            typeof(Pet).GetMethod("Draw",flags).Invoke(p,new object[]{true});
            Check(p.Width==p.CurrentSide&&p.Height==p.CurrentSide,"surface");
            writer.WriteLine("Desktop work area "+Screen.PrimaryScreen.WorkingArea+"  pet bounds "+p.Bounds);
            writer.WriteLine("Per-frame contact data: "+tracked+" frames.");
            CheckAreas(p,writer);CheckVoices(p,writer);CheckFleet(p,writer);CheckZoom(p,writer);CheckBox(p,writer);
            p.SetSize(80);p.Pref.Save();
            var settings=new Settings{FileName=p.Pref.FileName};settings.Read();
            Check(settings.X==p.Pref.X&&settings.Y==p.Pref.Y&&settings.Scale==80,"settings");
            p.SetSize(100);p.ResetLocation();
            Point old=p.Location;
            var spot=new Point(p.CurrentSide/2,p.CurrentSide/3);
            var cur=new Point(old.X+spot.X,old.Y+spot.Y);
            p.BeginGesture(spot,cur);p.MoveGesture(new Point(cur.X+1,cur.Y+1));p.EndGesture();
            Check(p.Selected=="touch_head","head click");
            p.ChooseAction(p.Idle);
            p.BeginGesture(spot,cur);p.MoveGesture(new Point(cur.X-64,cur.Y-42));p.EndGesture();
            Check(p.Left==old.X-64&&p.Top==old.Y-42&&p.Selected=="","drag interfered with speech");
            settings.Read();
            Check(settings.X==p.Left+p.Width/2&&settings.Y==p.Top+p.Height/2,"persist drag");
            p.ResetLocation();Check(p.Location==old,"restore");
            writer.WriteLine("Gesture simulation OK. Click, drag, persistence and restore.");
            Check(Words.Table.Count==Assets.Lines.Length&&Assets.Lines.All(t=>!String.IsNullOrWhiteSpace(Words.Table[t.Key])),"subtitle lookup");
            Check(Art.Actions.SequenceEqual(new[]{0,1,7,3,8,4,5,6}),"shortcut order");
            for(int pct=45;pct<=300;pct++){
                int side=(int)Math.Round(420*pct/100d);
                var bar=new Size((int)Math.Round(Art.BaseWidth*Art.Scale(side)),Art.Height(side));
                foreach(int row in new[]{0,1}){
                    int y=(row==0?22:64)*bar.Height/Art.BaseHeight;
                    var targets=Enumerable.Range(0,bar.Width).Select(x=>Art.Slot(new Point(x,y),bar)).Where(n=>n>=0).Distinct();
                    Check(targets.SequenceEqual(row==0?Art.Actions:Enumerable.Range(Art.FirstActor,Assets.Actors.Length)),"shortcut row "+row+" at "+pct);
                }
            }
            writer.WriteLine("Shortcut bar: 8 actions and "+Assets.Actors.Length+" character switches, 45-300% hit areas OK.");
            int captions=0;
            foreach(int pct in new[]{45,65,80,100,115,130,150,200,250,300}){
                int size=(int)Math.Round(420*pct/100d);
                using(var bar=Art.Bar(size,pct,true,-1)){
                    for(int i=0;i<Art.Actions.Length;i++){
                        int x=(int)((Art.Edges[i]+Art.Edges[i+1])*.5*bar.Width/Art.BaseWidth);
                        Check(Art.Slot(x,bar.Width)==Art.Actions[i],"wrong target");
                    }
                }
                foreach(string text in Words.Table.Values){
                    var pages=Words.Pages(text,size);
                    Check(String.Concat(pages).Replace("\n","")==text,"subtitle text");
                    Check(Words.Pick(pages,0)==0&&Words.Pick(pages,1)==pages.Length-1,"timeline");
                    foreach(string pg in pages){
                        using(var bubble=Art.Caption(pg,size)){
                            Check(bubble.Height<=Math.Ceiling(4.2*Words.Size(size))+9,"subtitle height");
                            Check(pg.Split('\n').Length<=2,"subtitle wrapping");
                        }
                        captions++;
                    }
                }
            }
            using(var holder=new Accessory(p,true))
            using(var textHolder=new Accessory(p,false)){
                holder.Redraw();
                textHolder.Present(Art.Caption(Words.Pages(Words.Table["touch_head"],p.CurrentSide)[0],p.CurrentSide));
                Check(holder.Top>=p.Bottom-1&&holder.Bottom<=Screen.FromControl(p).WorkingArea.Bottom,"shortcut position");
                Check(textHolder.Bottom<=p.Top,"subtitle position");
            }
            p.StopVoice();p.Shortcut(2);Check(p.Selected=="","removed shortcut must be inactive");
            p.Shortcut(3);settings.Read();Check(!p.Pref.Subtitles&&!settings.Subtitles,"subtitles off");
            p.Shortcut(3);settings.Read();Check(p.Pref.Subtitles&&settings.Subtitles,"subtitles on");
            p.Shortcut(4);Check(p.Pref.Scale==90,"smaller");
            p.Shortcut(6);Check(p.Pref.Scale==100,"larger");
            p.Shortcut(5);Check(p.Pref.Scale==100,"reset size");
            p.StopVoice();
            var previews=new Dictionary<int,string>{{0,"shortcuts"},{7,"fleet"},{13,"z23"}};
            foreach(int skin in previews.Keys)
            using(var preview=new Bitmap(550,650))
            using(var gfx=Graphics.FromImage(preview))
            using(var cover=Image.FromFile(Path.Combine(Assets.Folder(skin),"cover.png")))
            using(var bar=Art.Bar(420,100,true,-1,actor:Assets.Looks[skin].Actor))
            using(var bubble=Art.Caption(Words.Pages(Assets.Resolve(skin,skin==0?"touch_head":"login").Caption,420)[0],420)){
                gfx.Clear(Color.FromArgb(236,241,248));
                gfx.DrawImage(cover,65,121,420,420);
                gfx.DrawImageUnscaled(bar,(550-bar.Width)/2,540);
                gfx.DrawImageUnscaled(bubble,(550-bubble.Width)/2,121-bubble.Height);
                preview.Save(Path.Combine(folder,previews[skin]+".png"),System.Drawing.Imaging.ImageFormat.Png);
                if(skin!=0)continue;
                using(var overlay=new Bitmap(420,420))
                using(var g=Graphics.FromImage(overlay)){
                    ResizeFrame.PaintBox(g,420);
                    Check(overlay.GetPixel(210,210).A==0&&overlay.GetPixel(9,9).A>200,"selection hit transparency");
                    gfx.DrawImageUnscaled(overlay,65,121);
                    preview.Save(Path.Combine(folder,"resizing.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            writer.WriteLine("HUD: "+Assets.Lines.Length+" voice lines, ten sizes, "+captions+" pages. Gesture targets and subtitle state OK.");
            using(var ui=new Library(p)){
                typeof(Pet).GetField("library",flags).SetValue(p,ui);
                ui.ShowInTaskbar=false;ui.Opacity=0;ui.SetPage(0);ui.Show();Application.DoEvents();
                var rows=ui.Controls.OfType<ListBox>().Single();
                var actors=ui.Controls.OfType<ComboBox>().Single(c=>c.AccessibleName=="切换角色");
                var filter=ui.Controls.OfType<ComboBox>().Single(c=>c!=actors);
                for(int skin=0;skin<Assets.Looks.Length;skin++){
                    ui.SetPage(0);p.ChangeSkin(skin);
                    int actor=p.Pref.Actor;
                    Check(actors.SelectedIndex==actor&&rows.Items.Count==Assets.Voices[actor].Length,"voice UI "+skin);
                    Check(ui.Controls.OfType<Button>().Where(b=>b.Visible&&b.AccessibleName!=null)
                        .Select(b=>b.AccessibleName).OrderBy(x=>x).SequenceEqual(Assets.Wardrobes[actor].Select(n=>Assets.Looks[n].Name).OrderBy(x=>x)),"outfit UI "+skin);
                    if(previews.ContainsKey(skin))using(var img=new Bitmap(ui.Width,ui.Height)){
                        ui.Refresh();ui.DrawToBitmap(img,new Rectangle(0,0,ui.Width,ui.Height));
                        img.Save(Path.Combine(folder,skin==0?"library.png":previews[skin]+"-library.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                    filter.SelectedIndex=1;
                    Check(rows.Items.Count==Assets.Voices[actor].Count(v=>v.Variant==0||v.Variant==Assets.Looks[skin].Variant),"outfit filter "+skin);
                    filter.SelectedIndex=0;
                    ui.SetPage(1);Check(rows.Items.Count==Directory.GetFiles(Assets.Folder(skin),"*.yka").Length,"motion UI "+skin);
                }
                writer.WriteLine("Open settings panel follows all "+Assets.Looks.Length+" looks. Voice list, filter, outfit cards and motion counts OK.");
                ui.Hide();
            }
        }
        writer.WriteLine("OK "+total+" animations / "+Assets.Lines.Length+" cues / "+trials+" skin-voice combinations. Silent test.");
    }
 }
 [STAThread]
 public static int Main(string[] args){
   bool testing=args.Contains("--test"),autoStart=args.Contains("--autostart");
   try{
    try{Engine.SetProcessDpiAwarenessContext((IntPtr)(-4));}catch{Engine.SetProcessDPIAware();}
    Engine.SetDllDirectory(Assets.Home);
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    if(testing){Verify();return 0;}
    bool first;
    using(var mutex=new Mutex(true,@"Local\Yukikaze.DesktopDisplay.Private.9043",out first)){
       if(!first){if(!autoStart)Engine.PostMessage((IntPtr)0xffff,Pet.WakeId,IntPtr.Zero,IntPtr.Zero);return 0;}
       using(var pet=new Pet(false,autoStart))Application.Run(pet);
       mutex.ReleaseMutex();
    }
    return 0;
   }catch(Exception ex){
      Report(ex);
      if(!testing)MessageBox.Show("雪风桌宠无法运行，请查看 app 文件夹里的 errors.log。\n"+ex.Message,"雪风桌宠",MessageBoxButtons.OK,MessageBoxIcon.Warning);
      return 1;
   }
 }
}
}
