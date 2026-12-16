using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Snow {
// Read other windows' geometry and stacking order. Only reposition our own forms.
internal sealed class SmartTop {
    [StructLayout(LayoutKind.Sequential)]
    struct RECT {
        public int l,t,r,b;
        public Rectangle Rect{get{return Rectangle.FromLTRB(l,t,r,b);}}
    }
    delegate bool Visit(IntPtr hwnd,IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit f,IntPtr arg);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int len);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern uint Style(IntPtr h,int which);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DwmFrame(IntPtr h,int key,out RECT r,int bytes);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DwmFlag(IntPtr h,int key,out int value,int bytes);
    const uint Caption=0x00C00000,ResizeBorder=0x00040000,ExTop=8,ExNoActivate=0x08000000,ExTool=0x80;
    const string TrayOverflow="TopLevelWindowForOverflowXamlIsland",LegacyOverflow="NotifyIconOverflowWindow";
    static readonly string[] OverflowClasses={TrayOverflow,LegacyOverflow};
    static readonly uint ourPid=GetCurrentProcessId();
    IntPtr previous;
    internal static bool IsTop(IntPtr window){return (Style(window,-20)&ExTop)!=0;}
    static bool Cloaked(IntPtr h){
        int value;
        return DwmFlag(h,14,out value,4)==0&&value!=0;
    }
    static bool Shown(Form form){
        return form!=null&&!form.IsDisposed&&form.Visible&&form.IsHandleCreated;
    }
    // Explorer can keep the flyout HWND alive while closed, and opening it
    // does not always give it foreground focus. Check the actual visible area.
    internal static bool Overlaps(IntPtr h,Form[] layers){
        RECT bounds;
        if(!IsWindowVisible(h)||IsIconic(h)||!IsTop(h)||Cloaked(h)||!GetWindowRect(h,out bounds))return false;
        foreach(var layer in layers)
            if(Shown(layer)&&layer.Bounds.IntersectsWith(bounds.Rect))return true;
        return false;
    }
    internal static IntPtr FindOverflow(Form[] layers){
        foreach(string cls in OverflowClasses){
            IntPtr h=IntPtr.Zero;
            while((h=FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero)
                if(Overlaps(h,layers))return h;
        }
        return IntPtr.Zero;
    }
    internal static bool AbovePopup(IntPtr popup,Form[] layers){
        bool above=false;
        EnumWindows(delegate(IntPtr h,IntPtr arg){
            if(h==popup)return false;
            foreach(var layer in layers){
                if(Shown(layer)&&layer.Handle==h){above=true;return false;}
            }
            return true;
        },IntPtr.Zero);
        return above;
    }
    internal static void Stack(bool raise,IntPtr popup,Form[] layers){
        if(!raise&&(popup==IntPtr.Zero||!AbovePopup(popup,layers)))return;
        // Place the owner first, then its overlays in front of it. Keep the
        // whole group topmost without raising or activating Explorer itself.
        IntPtr after=popup==IntPtr.Zero?new IntPtr(-1):popup;
        const uint flags=0x213; // NOMOVE | NOSIZE | NOACTIVATE | NOOWNERZORDER
        foreach(var layer in layers)
            if(Shown(layer))SetWindowPos(layer.Handle,after,0,0,0,0,flags);
    }
    static bool Covers(Rectangle r,Rectangle screen){
        return r.Left<=screen.Left+2&&r.Top<=screen.Top+2&&r.Right>=screen.Right-2&&r.Bottom>=screen.Bottom-2;
    }
    internal static bool Full(Rectangle screen,Rectangle work,Rectangle frame,Rectangle client,bool zoomed,bool framed){
        if(!Covers(frame,screen)||!Covers(client,screen))return false;
        // With an auto-hidden taskbar the work area and display can coincide.
        if(zoomed&&framed&&Covers(work,screen))return false;
        return true;
    }
    internal static bool ShellClass(string cls){
        switch(cls){
            case "WorkerW":case "Progman":case "SHELLDLL_DefView":
            case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":case TrayOverflow:case LegacyOverflow:
            case "#32768":case "tooltips_class32":case "TaskListThumbnailWnd":return true;
        }
        return false;
    }
    static bool Ours(IntPtr h){
        uint id;GetWindowThreadProcessId(h,out id);return id==ourPid;
    }
    // null means that this window does not determine what is on the pet's screen.
    internal static bool? Inspect(IntPtr h,Rectangle screen,Rectangle work,bool background,bool allowTestWindow){
        if(h==IntPtr.Zero||!IsWindowVisible(h)||IsIconic(h)||(!allowTestWindow&&Ours(h)))return null;
        RECT rect;
        if(!GetWindowRect(h,out rect))return null;
        Rectangle overlap=Rectangle.Intersect(rect.Rect,screen);
        if(overlap.Width<16||overlap.Height<16)return null;
        if(background&&(Style(h,-20)&(ExTool|ExNoActivate))!=0)return null;
        var cls=new StringBuilder(128);
        GetClassName(h,cls,cls.Capacity);
        if(ShellClass(cls.ToString())||h==GetShellWindow()||h==GetDesktopWindow())return null;
        if(Cloaked(h))return null;
        if(!Covers(rect.Rect,screen))return false;
        RECT visible,content;
        Rectangle frame=DwmFrame(h,9,out visible,16)==0&&visible.r>visible.l?visible.Rect:rect.Rect;
        if(!GetClientRect(h,out content))return false;
        Point origin=new Point(content.l,content.t);
        if(!ClientToScreen(h,ref origin))return false;
        var client=new Rectangle(origin,content.Rect.Size);
        uint style=Style(h,-16);
        bool framed=(style&Caption)==Caption||(style&ResizeBorder)!=0;
        return Full(screen,work,frame,client,IsZoomed(h),framed);
    }
    internal static bool LargeWindow(bool zoomed,Rectangle bounds,Rectangle work){
        return zoomed||Covers(bounds,work);
    }
    internal bool Blocked(Screen target,bool wasBlocked,out bool raise,out bool maximized){
        raise=false;maximized=false;
        var foreground=GetForegroundWindow();
        if(foreground==IntPtr.Zero)return wasBlocked;
        Rectangle screen=target.Bounds,work=target.WorkingArea;
        bool? full=Inspect(foreground,screen,work,false,false);
        bool foregroundApp=full.HasValue;
        IntPtr front=foreground;
        if(!full.HasValue){
            // A taskbar popup, or the keyboard focus on another monitor, must
            // not cause a pet to appear over a still-visible full-screen app.
            EnumWindows(delegate(IntPtr h,IntPtr arg){
                if(h==foreground)return true;
                full=Inspect(h,screen,work,true,false);
                if(full.HasValue)front=h;
                return !full.HasValue;
            },IntPtr.Zero);
        }
        RECT bounds;
        maximized=full==false&&GetWindowRect(front,out bounds)&&LargeWindow(IsZoomed(front),bounds.Rect,work);
        if(foreground!=previous){
            previous=foreground;
            raise=foregroundApp&&full==false&&IsTop(foreground);
        }
        return full==true;
    }
}
}
