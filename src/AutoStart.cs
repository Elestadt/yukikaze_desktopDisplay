using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Snow {
internal static class AutoStart {
    const string LinkName="雪风桌宠.lnk";
    const string Args="--autostart";
    static string StartupDir {
        get {return Environment.GetFolderPath(Environment.SpecialFolder.Startup,Environment.SpecialFolderOption.DoNotVerify);}
    }
    internal static bool Enabled {get{return IsEnabled(StartupDir,Application.ExecutablePath);}}
    internal static void Set(bool enable){Set(StartupDir,Application.ExecutablePath,enable);}

    static object Com(object obj,string member,BindingFlags mode,params object[] args){
        return obj.GetType().InvokeMember(member,mode,null,obj,args);
    }
    static bool SamePath(string a,string b){
        if(String.IsNullOrWhiteSpace(a)||!Path.IsPathRooted(a))return false;
        return String.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
    }
    static bool Shortcut(string dir,string exe,bool? change){
        if(String.IsNullOrWhiteSpace(dir)||!Path.IsPathRooted(dir))
            throw new IOException("找不到当前用户的启动文件夹。");
        string path=Path.Combine(dir,LinkName);
        string target=Path.GetFullPath(exe),work=Path.GetDirectoryName(target);
        bool exists=File.Exists(path);
        if(!exists&&change!=true)return false;
        if(exists&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("启动文件夹内有同名的重定向文件，已保留原文件。");
        if(change==true){
            if(!File.Exists(target))throw new FileNotFoundException("找不到桌宠程序。",target);
            Directory.CreateDirectory(dir);
        }
        object shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=Com(shell,"CreateShortcut",BindingFlags.InvokeMethod,path);
            if(exists){
                string stored=(string)Com(link,"TargetPath",BindingFlags.GetProperty);
                string arguments=(string)Com(link,"Arguments",BindingFlags.GetProperty);
                if(!SamePath(stored,target)||(!String.IsNullOrEmpty(arguments)&&arguments!=Args)){
                    if(change.HasValue)throw new IOException("启动文件夹内已有其他同名快捷方式，已保留原文件。");
                    return false;
                }
                if(change==false){File.Delete(path);return false;}
                string folder=(string)Com(link,"WorkingDirectory",BindingFlags.GetProperty);
                if(arguments==Args&&SamePath(folder,work))return true;
                if(!change.HasValue)return false;
            }
            Com(link,"TargetPath",BindingFlags.SetProperty,target);
            Com(link,"WorkingDirectory",BindingFlags.SetProperty,work);
            Com(link,"Arguments",BindingFlags.SetProperty,Args);
            Com(link,"Description",BindingFlags.SetProperty,"登录 Windows 时启动雪风桌宠并播放登录问候");
            Com(link,"Save",BindingFlags.InvokeMethod);
            return true;
        }finally{
            if(link!=null)Marshal.ReleaseComObject(link);
            if(shell!=null)Marshal.ReleaseComObject(shell);
        }
    }
    internal static bool IsEnabled(string dir,string exe){return Shortcut(dir,exe,null);}
    internal static void Set(string dir,string exe,bool enable){
        Shortcut(dir,exe,enable);
        if(IsEnabled(dir,exe)!=enable)throw new IOException("启动快捷方式未能保存，请检查启动文件夹的访问权限。");
    }
}
}