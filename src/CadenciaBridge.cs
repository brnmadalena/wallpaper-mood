using System;
using System.Linq;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Text;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace WallpaperMood {
public partial class MainView {
    // One short command per connection. Only pictures already in the visible library
    // are addressable. Never accept paths, URLs or arbitrary queries from a client.
    internal void StartBridge(string suffix="") {
        var worker=new Thread(()=>Listen(suffix)){IsBackground=true,Name="Cadência"};
        worker.Start();
    }
    void Listen(string suffix) {
        var user=WindowsIdentity.GetCurrent().User;
        var security=new PipeSecurity();
        security.SetAccessRuleProtection(true,false);
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
        string name="WallpaperMood.Cadencia.1."+user.Value+suffix;
        while(!closing) {
            try {
                using(var pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,4096,65536,security)) {
                    pipe.WaitForConnection();
                    using(var timeout=new Timer(_=>pipe.Dispose(),null,5000,Timeout.Infinite)){
                        var cmd=new StringBuilder();
                        int value;
                        while((value=pipe.ReadByte())>=32 && value<=126 && cmd.Length<100)cmd.Append((char)value);
                        if(value!=10 || cmd.Length==0)continue;
                        byte[] result=null;
                        string path=null;
                        Dispatcher.Invoke(new Action(()=>{result=BridgeCommand(cmd.ToString(),out path);}));
                        if(path!=null)result=SmallJpeg(path);
                        if(result==null)result=new byte[0];
                        byte[] length=BitConverter.GetBytes(result.Length);
                        pipe.Write(length,0,length.Length);
                        pipe.Write(result,0,result.Length);
                        pipe.Flush();
                        pipe.WaitForPipeDrain();
                    }
                }
            }catch(Exception){if(!closing)Thread.Sleep(100);}
        }
    }
    static byte[] SmallJpeg(string path){
        var frame=new BitmapImage();
        frame.BeginInit();frame.DecodePixelWidth=640;
        frame.CacheOption=BitmapCacheOption.OnLoad;
        frame.UriSource=new Uri(path);frame.EndInit();
        using(var stream=new MemoryStream()){
            var enc=new JpegBitmapEncoder{QualityLevel=77};
            enc.Frames.Add(BitmapFrame.Create(frame));enc.Save(stream);
            return stream.ToArray();
        }
    }
    IEnumerable<Picture> Shared() {
        return db.Active().Concat(Available()).Concat(db.Pictures.Where(p=>p.Favorite && !p.Disliked))
            .Where(p=>File.Exists(p.File) && (!db.Settings.Safe || p.Safe)).Distinct();
    }
    static byte[] Response(object result){return Encoding.UTF8.GetBytes(Store.Json.Serialize(result));}
    internal byte[] BridgeCommand(string command,out string path) {
        path=null;
        if(closing || !db.Settings.Cadencia)return Response(new {error="disabled"});
        if(command=="list") {
            var active=db.Active().ToList();
            var queue=new HashSet<Picture>(Available());
            var items=Shared().Select(p=>new {
                id=p.Hash,title=p.Source=="Local"?"Imagem local":p.Title,source=p.Source,mood=p.Mood,
                width=p.Width,height=p.Height,favorite=p.Favorite,queued=queue.Contains(p),screen=active.IndexOf(p)
            }).ToArray();
            return Response(new {items,monitors=db.Settings.Different?screens.Count:1,different=db.Settings.Different});
        }
        if(command=="next"){
            var old=db.Current.ToArray();
            Rotate();
            return Response(new {ok=!old.SequenceEqual(db.Current),pending});
        }
        var parts=command.Split(' ');
        if(parts.Length<2 || parts[1].Length!=64)return null;
        var image=Shared().FirstOrDefault(p=>p.Hash==parts[1]);
        if(image==null)return null;
        if(parts[0]=="image" && parts.Length==2){path=image.File;return null;}
        if(parts[0]=="favorite" && parts.Length==2){
            Favorite(image);return Response(new {ok=true,favorite=image.Favorite});
        }
        int screen;
        if(parts[0]=="apply" && parts.Length==3 && int.TryParse(parts[2],out screen) && screen>=0 &&
            screen<(db.Settings.Different?screens.Count:1)) {
            selected=screen;
            ApplyOne(image);
            return Response(new {ok=db.Current.ElementAtOrDefault(screen)==image.Hash});
        }
        return null;
    }
}
}
