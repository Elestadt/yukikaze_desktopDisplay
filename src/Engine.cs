using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace Snow {
internal static class Engine {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] internal static extern bool SetDllDirectory(string dir);
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr w);
    [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr w,IntPtr d);
    [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr d);
    [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr d);
    [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr d,IntPtr b);
    [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr b);
    [StructLayout(LayoutKind.Sequential)]
    internal struct BI {public int sz,w,h; public short planes,bpp; public int compression,image,x,y,colors,important;}
    [DllImport("gdi32.dll")] internal static extern IntPtr CreateDIBSection(IntPtr dc,ref BI info,uint usage,out IntPtr bits, IntPtr section,uint offset);
    [DllImport("user32.dll", SetLastError=true)]
    internal static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr screen,ref Point pt,ref Size size,IntPtr dc,ref Point src,uint key,ref uint blend,uint flags);
    [DllImport("YukiRender.dll", CallingConvention=CallingConvention.Cdecl)] internal static extern int Atlas(byte[] b,int length);
    [DllImport("YukiRender.dll", CallingConvention=CallingConvention.Cdecl)] internal static extern int Motion(byte[] b,int length);
    [DllImport("YukiRender.dll", CallingConvention=CallingConvention.Cdecl)] internal static extern int Paint(int frame,int width,int aa,IntPtr output);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
    [DllImport("YukiRender.dll", CallingConvention=CallingConvention.Cdecl)] internal static extern int Pick(int frame,float x,float y);
    [DllImport("YukiRender.dll", CallingConvention=CallingConvention.Cdecl)] internal static extern void PadBlank(IntPtr output,int width);
    [DllImport("winmm.dll",EntryPoint="PlaySoundW")] static extern bool Sound(IntPtr ptr,IntPtr mod,uint flags);
    static IntPtr buf;
    internal static void Stop(){
        Sound(IntPtr.Zero,IntPtr.Zero,0);
        if(buf!=IntPtr.Zero){Marshal.FreeHGlobal(buf);buf=IntPtr.Zero;}
    }
    internal static void Speak(string path,int volume){
        Stop(); if(volume==0)return;
        byte[] b=File.ReadAllBytes(path);
        int pos=12;
        while(pos+8<=b.Length) {
            int n=BitConverter.ToInt32(b,pos+4);if(n<0||n>b.Length-pos-8)throw new InvalidDataException(path);
            if(BitConverter.ToInt32(b,pos)==0x61746164) {
                for(int i=pos+8;i+1<pos+8+n;i+=2) {
                    int s=(short)(b[i]|(b[i+1]<<8))*volume/100;
                    b[i]=(byte)s;b[i+1]=(byte)(s>>8);
                }
                buf=Marshal.AllocHGlobal(b.Length); Marshal.Copy(b,0,buf,b.Length);
                if(!Sound(buf,IntPtr.Zero,7))Stop();
                return;
            }
            pos+=8+n+(n&1);
        }
        throw new InvalidDataException(path);
    }
}
internal sealed class Surface:IDisposable {
    IntPtr dc,bitmap,old; public IntPtr pixels;
    public int side, height;
    public Surface(int side):this(side,side){}
    public Surface(int side,int height){
        this.side=side; this.height=height;
        IntPtr screen=Engine.GetDC(IntPtr.Zero);
        dc=Engine.CreateCompatibleDC(screen);
        Engine.BI info=new Engine.BI{sz=40,w=side,h=-height,bpp=32,planes=1};
        bitmap=Engine.CreateDIBSection(screen,ref info,0,out pixels,IntPtr.Zero,0);
        Engine.ReleaseDC(IntPtr.Zero,screen);
        if(bitmap==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
        old=Engine.SelectObject(dc,bitmap);
    }
    public void ShowAt(IntPtr handle,Point pt){
        Point src=Point.Empty;Size size=new Size(side,height);uint blend=0x01FF0000;
        if(!Engine.UpdateLayeredWindow(handle,IntPtr.Zero,ref pt,ref size,dc,ref src,0,ref blend,2))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    public void Dispose(){
        if(dc!=IntPtr.Zero){ Engine.SelectObject(dc,old);Engine.DeleteObject(bitmap);Engine.DeleteDC(dc);dc=IntPtr.Zero; }
    }
}
internal sealed class Line {
    public string Key,File,Group,Name;
    public int Ms,Variant;
    public Line(string line){
        string[] a=line.Split('\t');Key=a[0];File=a[1];Group=a[2];Ms=int.Parse(a[3]);Name=a[4];Variant=int.Parse(a[5]);
    }
}
internal static class Assets {
    public static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app");
    public static string FileAt(string name){return Path.Combine(Home,name);}
    public static readonly string[] Models={"xuefeng","xuefeng_2","xuefeng_3","xuefeng_h","live_xuefeng","live_xuefeng_3"};
    public static readonly string[] Names={"原装","白伞","红绸","花嫁","原装 · Live2D","红绸 · Live2D"};
    public static readonly int[] Variant={0,1,2,8,0,2};
    public static readonly Line[] Lines=File.ReadAllLines(FileAt("voices.tsv")).Select(x=>new Line(x)).ToArray();
    public static readonly Dictionary<string,string> Motions=File.ReadAllLines(FileAt("actions.tsv")).Select(x=>x.Split('\t')).ToDictionary(x=>x[0],x=>x[1]);
    public static string Folder(int skin){return FileAt(Path.Combine("models",Models[skin]));}
    public static string ActionPath(int skin,string label){return Path.Combine(Folder(skin),label+".yka");}
    public static string VoicePath(Line line){return Path.Combine(FileAt("voice"),line.File);}
    public static void ReadModel(int skin){
        byte[] atlas=File.ReadAllBytes(Path.Combine(Folder(skin),"atlas.bin"));
        if(Engine.Atlas(atlas,atlas.Length)<1)throw new InvalidDataException("atlas");
    }
    public static int ReadAction(int skin,string move,out double length){
        byte[] clip=File.ReadAllBytes(ActionPath(skin,move));
        int frames=Engine.Motion(clip,clip.Length);
        length=BitConverter.ToSingle(clip,12);
        if(frames<1)throw new InvalidDataException(move);
        return frames;
    }
    public static Line Resolve(int skin,string key){
        string alt=key+"_"+Variant[skin];
        return Lines.FirstOrDefault(v=>v.Key==alt)??Lines.First(v=>v.Key==key);
    }
    // Current outfit first, then any base recordings not already included.
    // Keep exact Line objects to prevent the resolver from replacing a base
    // recording with the same outfit-specific clip a second time.
    public static Line[] Rotation(int skin,bool battle){
        var keys=battle?new[]{"warcry","skill","hp","mvp","lose"}:new[]{"main_1","main_2","main_3","main_4","main_5"};
        return keys.Select(k=>Resolve(skin,k))
            .Concat(keys.Select(k=>Lines.First(v=>v.Key==k))).Distinct().ToArray();
    }
    public static readonly string[] Affinities={"失望","陌生","友好","喜欢","爱","誓约"};
    public static string AffinityKey(int n){return n==6?"propose":"feeling"+n;}
    public static string Move(int skin,Line voice){
        string k=voice.Key;
        if(voice.Variant!=0)k=k.Substring(0,k.LastIndexOf('_'));
        if(skin>=4){
            switch(k){
                case "touch_1":return "touch_body";
                case "touch_2":return "touch_special";
                case "touch_head":return "touch_head";
                case "login":case "get":return "login";
                case "propose":return "wedding";
                case "home":case "mvp":return "home";
                case "task":return "mission";
                case "expedition":case "present_like":return "complete";
                case "mission_complete":case "mail":case "main_1":case "main_2":case "main_3":return k;
                case "lose":case "hp":case "feeling1":case "main_4":return "main_2";
                case "skill":case "warcry":case "upgrade":case "main_5":return "main_3";
                default:return "main_1";
            }
        }
        switch(k){
            case "touch_head":return "motou";
            case "touch_1":return "touch";
            case "touch_2":return skin==2?"dafuweng_jump":"yun";
            case "mvp":case "mission_complete":case "get":case "upgrade":case "home":return "victory";
            case "lose":return "dead";
            case "hp":case "feeling1":return "yun";
            case "warcry":return "attack";
            case "skill":return "skill";
            case "mail":case "expedition":return "walk";
            case "present_like":case "propose":case "login":case "feeling5":case "main_3":return "dance";
            case "main_2":case "feeling3":return "sit";
            case "main_4":case "task":return "stand2";
            case "feeling4":return "motou";
            default:return "stand";
        }
    }
}
}