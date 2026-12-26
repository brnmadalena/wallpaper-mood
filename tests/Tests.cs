using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WallpaperMood {
public partial class MainView {
    public void CheckTray(){
        Opacity=0;
        tray=new System.Windows.Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="Teste Wallpaper Mood",Visible=true};
        try{
            Show();
            foreach(bool enabled in new[]{false,true}){
                Navigate(6);
                var controls=Descendants(body).ToArray();
                var toggle=controls.OfType<System.Windows.Controls.CheckBox>().Single(x=>
                    ((System.Windows.Controls.TextBlock)x.Content).Text=="Minimizar para a bandeja do sistema");
                toggle.IsChecked=enabled;
                var save=controls.OfType<System.Windows.Controls.Button>().First(x=>
                    System.Windows.Automation.AutomationProperties.GetName(x)=="Salvar alterações");
                save.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if(store.Load().Settings.MinimizeToTray!=enabled)throw new Exception("Preferência não persistida.");
                WindowState=WindowState.Minimized;
                if(IsVisible==enabled || WindowState!=WindowState.Minimized)throw new Exception("Destino incorreto ao minimizar.");
                Restore();
                if(!IsVisible || WindowState!=WindowState.Normal)throw new Exception("Falha ao restaurar a janela.");
            }
            WindowState=WindowState.Maximized;
            WindowState=WindowState.Minimized;
            Restore();
            if(!IsVisible || WindowState!=WindowState.Maximized)throw new Exception("A janela perdeu o estado maximizado.");
        }finally{tray.Visible=false;tray.Dispose();Hide();}
    }
    public bool CheckDraft(){
        var mix=new Mix{Name="Minha mistura",Palette="#000000"};
        mix.Weights["Espaço"]=70;
        var before=Store.Json.Serialize(db.Settings);
        File.WriteAllText(DraftFile,Store.Json.Serialize(mix));
        try{
            Navigate(2);
            var all=Descendants(body).ToArray();
            return all.OfType<System.Windows.Controls.TextBox>().Single().Text==mix.Name &&
                all.OfType<System.Windows.Controls.Slider>().Sum(x=>x.Value)==70 &&
                all.OfType<System.Windows.Controls.TextBlock>().All(x=>x.Text!="Busca no Wallhaven") &&
                Store.Json.Serialize(db.Settings)==before;
        }finally{ClearDraft();}
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject item){
        foreach(var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>()){
            yield return child;
            foreach(var node in Descendants(child))yield return node;
        }
    }
    public bool CheckOffline(){
        db.Settings.Different=true;
        var ordered=db.Pictures.OrderByDescending(p=>(long)p.Width*p.Height).ToList();
        screens=new List<Display>{new Display("small",800,480),new Display("large",ordered[0].Width,ordered[0].Height)};
        var original=db.Current.ToArray();
        Rotate();
        bool valid=!pending && db.Current.Count==2 && db.Current.Distinct().Count()==2 && !db.Current.Intersect(original).Any() &&
            screens[1].Fits(db.Active().Last(),db.Settings.Quality);
        if(db.Queue().Count()>=2){
            var first=db.Current.ToArray();
            screens[1]=new Display("large",800,480);
            Rotate();
            valid=valid && !pending && db.Current.Count==2 && !db.Current.Intersect(first.Concat(original)).Any();
        }
        return valid && store.Load().Current.SequenceEqual(db.Current);
    }
    public void RenderTest(int number,string file,int width,int height){
        Width=width;Height=height;
        Navigate(number);
        var root=(FrameworkElement)Content;
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(file))encoder.Save(stream);
    }
}
static class Tests {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("OK  "+name);}
    [STAThread] public static int Main(string[] args) {
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            bool live=args.Contains("live");
            bool savedRun=args.Contains("cached");
            var app=new Application();
            var time=new DateTime(2026,12,15,14,30,4);
            Check(MainView.Due("08:00, 14:30",time.AddMinutes(-1),time,"")=="202612151430","horário");
            Check(MainView.Due("14:30",time.AddSeconds(-20),time,"202612151430")=="","horário sem duplicação");
            bool invalid=false;try{Options.Schedule("80:01");}catch(FormatException){invalid=true;}Check(invalid,"rejeita horário inválido");
            var screen=new Display("test",1920,1080);
            var db=new Library();
            var c=new Curator(new Random(4));
            var m=db.Settings.Moods.First();
            var mixed=new Library();
            mixed.Settings.Smart=false;
            foreach(var theme in mixed.Settings.Moods)theme.Weight=0;
            mixed.Settings.Moods[0].Weight=70;
            mixed.Settings.Moods[3].Weight=30;
            mixed.Settings.SaveMix("Fim de semana");
            var generator=new Curator(new Random(11));
            var terms=Enumerable.Range(0,80).Select(i=>generator.MixedSearch(mixed,mixed.Settings.Moods[0],time)).ToList();
            Check(terms.Contains("landscape space") && terms.Contains("landscape") &&
                terms.All(q=>q=="landscape" || q=="landscape space"),"combina só temas ativos, sem usar o nome da mistura");
            mixed.Settings.Moods[3].Weight=0;
            Check(Enumerable.Range(0,30).All(i=>generator.MixedSearch(mixed,mixed.Settings.Moods[0],time)=="landscape"),"peso zero exclui o tema da busca");
            var restored=Store.Json.Deserialize<Options>(Store.Json.Serialize(mixed.Settings));
            restored.UseMix(restored.Mixes.Single());
            Check(restored.Moods[3].Weight==30 && restored.Moods[0].Weight==70,"restaura os pesos salvos");
            var previous=Store.Json.Deserialize<Options>("{\"Moods\":[{\"Name\":\"Praia\",\"Query\":\"tropical beach\",\"Weight\":55}]}");
            Check(previous.Mixes.Count==0 && previous.Moods.Single().Query=="tropical beach","mantém temas personalizados antigos");
            Check(previous.MinimizeToTray,"minimização para bandeja ativada em configurações antigas");
            double w=c.Weight(db,m,time);
            var item=new Picture{Mood=m.Name,Favorite=true};
            db.Pictures.Add(item);Check(c.Weight(db,m,time)>w,"aprendizado positivo");
            item.Favorite=false;item.Disliked=true;Check(c.Weight(db,m,time)<w,"aprendizado negativo");db.Pictures.Clear();
            Check(c.Search(m,new Options{Smart=false},time)==m.Query,"desativar contexto");
            Check(c.Weight(db,m,time.AddHours(-6))>w,"preferência matinal");
            Check(Curator.ColorScore("#ff0000","#ff0000")>Curator.ColorScore("#ff0000","#0000ff"),"cor dominante");
            Check(!screen.Fits(new Picture{Width=3000,Height=1900},"4K"),"resolução mínima");
            Check(new Display("a",1080,1920).Fits(new Picture{Width=1440,Height=2560},"QHD"),"retrato");
            db.Settings.Blocked="spider, floresta";Check(db.Settings.Blocks("Floresta verde"),"bloqueio");db.Settings.Blocked="";
            var root=Path.GetFullPath(live || savedRun?"build/live":"build/fixture");
            var token=CancellationToken.None;
            using(var store=new Store(root)){
                var sources=new Sources(store.Cache);
                if(savedRun){
                    db=store.Load();db.Current.Clear();
                    foreach(var p in db.Pictures){p.Favorite=false;p.Used=0;}
                    db.Settings.Different=false;
                }else if(live){
                    string[] weather=Sources.Weather("Santos",token);
                    Check(weather[0].Contains("Santos"),"Open-Meteo "+String.Join(" ",weather));
                    for(int i=0;i<10;i++){
                        db.Settings.Bing=i==1;db.Settings.Alpha=i==2;db.Settings.Wall=!db.Settings.Bing && !db.Settings.Alpha;
                        var mood=db.Settings.Moods[new[]{0,0,0,3,2,7,0,1,3,0}[i]];
                        if(i!=2)screen=new Display("large",2560,1440);
                        var p=sources.Fetch(db.Settings,screen,mood,mood.Query,new HashSet<string>(db.Pictures.SelectMany(x=>new[]{x.Key,x.Hash})),token);
                        if(p!=null){db.Pictures.Add(p);Console.WriteLine(p.Source+" "+p.Title+" "+p.Size);}
                    }
                    db.Settings.Wall=db.Settings.Bing=db.Settings.Alpha=true;
                    Check(db.Pictures.Select(x=>x.Source).Distinct().Count()==3,"três fontes reais");
                }else {
                    var options=db.Settings;options.Local=true;options.Wall=options.Bing=false;
                    foreach(var dir in Directory.GetDirectories(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Web","Wallpaper"))){
                        options.Folder=dir;
                        for(int i=0;i<5;i++){
                            var p=sources.Fetch(options,new Display("test",800,480),m,m.Query,new HashSet<string>(db.Pictures.SelectMany(x=>new[]{x.Key,x.Hash})),token);
                            if(p==null)break;
                            db.Pictures.Add(p);
                        }
                        if(db.Pictures.Count>=5)break;
                    }
                    options.Folder=store.Cache;
                    foreach(var p in db.Pictures)p.Page=p.File;
                    Check(db.Pictures.Count>=2,"importação local");
                }
                var pick=db.Pictures.First();
                var other=c.Next(db,new Display("B",800,480),new[]{pick},time);
                Check(pick!=null && other!=null && pick.Hash!=other.Hash,"imagens distintas por monitor");
                db.Record(new[]{pick});pick.Favorite=true;
                Check(!db.Queue().Contains(pick) && db.Known(pick),"histórico sem repetição");
                store.Save(db);var saved=store.Load();
                Check(saved.Active().Single().Favorite && saved.Active().Single().Hash==pick.Hash,"persistência em SQLite");
                var view=new MainView(store,true);
                if(args.Contains("bridge")){
                    string file;
                    Check(view.BridgeCommand("image ../other",out file)==null && file==null,"ponte recusa caminhos");
                    view.StartBridge(".Test");
                    app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                    new Thread(()=>{Console.ReadLine();app.Dispatcher.BeginInvoke(new Action(()=>app.Shutdown()));}){IsBackground=true}.Start();
                    Console.WriteLine("READY");app.Run();return 0;
                }
                Check(view.CheckDraft(),"restaura rascunho sem mudar preferências e sem campo de busca");
                for(int i=0;i<7;i++)view.RenderTest(i,Path.Combine(root,"page"+i+".png"),1100,790);
                view.RenderTest(0,Path.Combine(root,"small.png"),850,590);
                Check(true,"renderização das sete páginas");
                Check(view.CheckOffline(),"trocas offline simuladas em duas telas e persistência após login");
                if(args.Contains("tray")){view.CheckTray();Check(true,"bandeja, barra de tarefas, restauração e persistência do ajuste");}
                store.Save(db);
            }
            var setup=System.Reflection.Assembly.LoadFile(Path.GetFullPath("dist/Instalar-WallpaperMood.exe"));
            using(var packed=setup.GetManifestResourceStream("app"))
            using(var data=new MemoryStream()){
                packed.CopyTo(data);Check(data.ToArray().SequenceEqual(File.ReadAllBytes("dist/WallpaperMood.exe")),"instalador contém o executável verificado");
            }
            if(live || args.Contains("windows")){
                foreach(var d in Desktop.Screens())Console.WriteLine("Windows "+d.W+"x"+d.H);
                string link=Path.Combine(root,"Teste.lnk");
                Desktop.Shortcut(link,Path.GetFullPath("dist/WallpaperMood.exe"),"--login");
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut=shell.CreateShortcut(link);
                Check(shortcut.Arguments=="--login" && shortcut.TargetPath==Path.GetFullPath("dist/WallpaperMood.exe"),"atalho de login isolado na pasta de testes");
                File.Delete(link);
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
}
