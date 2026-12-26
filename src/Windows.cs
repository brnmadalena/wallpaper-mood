using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Net;
using Forms=System.Windows.Forms;

namespace WallpaperMood {
[StructLayout(LayoutKind.Sequential)] struct Rect32{public int Left,Top,Right,Bottom;}
[ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopWallpaper {
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string file);
    [return:MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id);
    [return:MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i);
    uint GetMonitorDevicePathCount();
    [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string id,out Rect32 r);
    void SetBackgroundColor(uint color);
    uint GetBackgroundColor();
    void SetPosition(int position);
    int GetPosition();
}
static class Desktop {
    public static string Exe {get{return System.Reflection.Assembly.GetExecutingAssembly().Location;}}
    static string Link {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Wallpaper Mood.lnk");}}
    public static bool Startup {get{return File.Exists(Link);}set{
        if(value)Shortcut(Link,Exe,"--login");
        else if(File.Exists(Link))File.Delete(Link);
    }}
    public static void Shortcut(string link,string exe,string args) {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic s=shell.CreateShortcut(link);
        s.TargetPath=exe; s.WorkingDirectory=Path.GetDirectoryName(exe);s.Arguments=args;s.IconLocation=exe+",0";s.Save();
    }
    static IDesktopWallpaper Create(){return (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));}
    public static List<Display> Screens(){
        var list=new List<Display>();
        IDesktopWallpaper api=Create();
        try{
            for(uint i=0;i<api.GetMonitorDevicePathCount();i++){
                string id=api.GetMonitorDevicePathAt(i);Rect32 r;
                if(api.GetMonitorRECT(id,out r)==0 && r.Right>r.Left && r.Bottom>r.Top)
                    list.Add(new Display(id,r.Right-r.Left,r.Bottom-r.Top));
            }
        }finally{Marshal.FinalReleaseComObject(api);}
        if(list.Count==0)throw new IOException("Nenhuma tela ativa encontrada.");
        return list;
    }
    public static void Apply(List<Display> screens,List<Picture> pics) {
        if(pics.Count==0 || pics.Any(p=>!File.Exists(p.File)))throw new IOException("Imagem indisponível.");
        var api=Create();
        try{
            var previous=screens.Select(d=>api.GetWallpaper(d.Id)).ToList();
            int position=api.GetPosition();
            try {
                if(position==5)api.SetPosition(4);
                if(pics.Count==1)api.SetWallpaper(null,pics[0].File);
                else for(int i=0;i<screens.Count;i++)api.SetWallpaper(screens[i].Id,pics[i].File);
            } catch {
                try{for(int i=0;i<screens.Count;i++)api.SetWallpaper(screens[i].Id,previous[i]);api.SetPosition(position);}catch(COMException){}
                throw;
            }
        } finally {Marshal.FinalReleaseComObject(api);}
    }
    public static void Open(string location){
        Uri u;
        if(File.Exists(location) && new[]{".png",".jpg",".jpeg"}.Contains(Path.GetExtension(location).ToLowerInvariant()))
            Process.Start("explorer.exe","/select,\""+location+"\"");
        else if(Uri.TryCreate(location,UriKind.Absolute,out u) && u.Scheme=="https")Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});
        else throw new IOException("Origem indisponível.");
    }
}
static class Program {
    public const string Instance=@"Local\WallpaperMood_83D41524";
    [STAThread] public static void Main(string[] args) {
        try{
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            bool first;
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance,out first)) {
                bool login=args.Contains("--login");
                bool prepare=args.Contains("--prepare");
                if(!first){if(!login && !prepare)signal.Set();return;}
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WallpaperMood");
                using(var store=new Store(root)) {
                    var window=new MainView(store,false);
                    app.MainWindow=window;
                    app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;window.Report(e.Exception.Message);};
                    var wait=ThreadPool.RegisterWaitForSingleObject(signal,(s,t)=>app.Dispatcher.BeginInvoke(new Action(window.Restore)),null,-1,false);
                    app.Startup+=(s,e)=>{if(prepare)window.Prepare();else window.Start(login,args.Contains("--background"));};
                    Environment.ExitCode=app.Run();wait.Unregister(null);
                }
            }
        } catch(Exception e) {
            if(args.Contains("--prepare")){Console.Error.WriteLine(e.Message);Environment.ExitCode=1;}
            else MessageBox.Show(e.Message,"Wallpaper Mood",MessageBoxButton.OK,MessageBoxImage.Error);
        }
    }
}
}
