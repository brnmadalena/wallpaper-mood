using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace WallpaperMood {
public partial class MainView : Window {
    readonly Store store;
    readonly Library db;
    readonly Curator curator=new Curator(new Random());
    readonly Sources sources;
    readonly bool preview;
    List<Display> screens;
    CancellationTokenSource cancel=new CancellationTokenSource();
    Forms.NotifyIcon tray;
    WindowState restoreState=WindowState.Normal;
    DispatcherTimer timer;
    bool filling,pending,closing,changing,weatherBusy;
    DateTime lastAttempt=DateTime.MinValue,lastWeather=DateTime.MinValue,lastTick=DateTime.Now;
    string lastError="";
    int selected;
    const int Reserve=10;
    public MainView(Store storage,bool sample) {
        store=storage;db=store.Load();sources=new Sources(store.Cache);preview=sample;
        screens=sample?new List<Display>{new Display("1",1920,1080)}:Desktop.Screens();
        Build();
        StateChanged+=(s,e)=>{
            if(WindowState!=WindowState.Minimized)restoreState=WindowState;
            else if(!closing && db.Settings.MinimizeToTray && tray!=null && tray.Visible)Hide();
        };
        Closing+=(s,e)=>{if(!closing && !preview){e.Cancel=true;Hide();}};
    }
    public async void Start(bool login,bool background=false) {
        StartBridge();
        tray=new Forms.NotifyIcon{Text="Wallpaper Mood",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Desktop.Exe),Visible=true};
        tray.DoubleClick+=(s,e)=>Restore();
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Abrir Wallpaper Mood",null,(s,e)=>Restore());
        menu.Items.Add("Trocar agora",null,(s,e)=>Rotate());
        menu.Items.Add("Favoritar atual",null,(s,e)=>{var p=Current();if(p!=null)Favorite(p,true);});
        menu.Items.Add("Sair",null,(s,e)=>Exit());
        tray.ContextMenuStrip=menu;
        timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
        timer.Tick+=(s,e)=>Tick();timer.Start();
        if(!login && !background) {
            if(File.Exists(DraftFile))Navigate(2);
            Restore();
        }
        Task weather=UpdateWeather();
        if(login) {
            await Task.WhenAny(weather,Task.Delay(3000));
            if(!closing)Rotate();
        } else Fill();
    }
    void Exit(){
        closing=true;cancel.Cancel();timer.Stop();tray.Visible=false;tray.Dispose();
        Application.Current.Shutdown();
    }
    public void Restore(){
        if(WindowState==WindowState.Minimized)WindowState=restoreState;
        Show();
        Activate();
    }
    public void Report(string message) {
        if(closing)return;
        status.Text=message;status.ToolTip=message;
        if(!IsVisible && tray!=null && message!=lastError && (message.Contains("Não foi possível") || (pending && message.Contains("Nenhuma outra"))))tray.ShowBalloonTip(3500,"Wallpaper Mood",message,Forms.ToolTipIcon.Info);
        lastError=message;
    }
    internal static string Due(string times,DateTime from,DateTime to,string done){
        var latest=Options.Schedule(times).Select(x=>to.Date+x).Where(x=>x>from && x<=to).LastOrDefault();
        if(latest==DateTime.MinValue)return "";
        string key=latest.ToString("yyyyMMddHHmm");
        return key==done?"":key;
    }
    void Tick(){
        var now=DateTime.Now;
        string key=Due(db.Settings.Times,lastTick,now,db.LastSlot);
        lastTick=now;
        if(key!=""){db.LastSlot=key;store.Save(db);Rotate();}
        if((now-lastWeather).TotalMinutes>=60)RefreshWeather();
        if((now-lastAttempt).TotalMinutes>=10)Fill();
    }
    async void RefreshWeather(){await UpdateWeather();}
    async Task UpdateWeather() {
        var o=db.Settings;
        if(weatherBusy || !o.Smart || String.IsNullOrWhiteSpace(o.City))return;
        weatherBusy=true;lastWeather=DateTime.Now;
        var token=cancel.Token;
        try{
            var result=await Task.Run(()=>Sources.Weather(o.City,token));
            if(!token.IsCancellationRequested){curator.Place=result[0];curator.Weather=result[1];Refresh();}
        }catch(Exception e){if(!token.IsCancellationRequested){curator.Weather="";curator.Place="";Report("Clima indisponível • "+e.Message);}}
        finally{weatherBusy=false;if(token.IsCancellationRequested && !closing)RefreshWeather();}
    }
    Picture Current(){return db.Active().ElementAtOrDefault(selected)??db.Active().FirstOrDefault();}
    List<Display> Targets() {
        if(db.Settings.Different)return screens;
        var big=screens.OrderByDescending(d=>(long)d.W*d.H).First();
        return new List<Display>{new Display(big.Id,screens.Max(d=>d.W),screens.Max(d=>d.H))};
    }
    List<Picture> Choose() {
        return curator.ForScreens(db,Targets(),DateTime.Now);
    }
    IEnumerable<Picture> Available(){
        var targets=Targets();
        return db.Queue().Where(p=>targets.Any(d=>d.Fits(p,db.Settings.Quality)));
    }
    void Apply(List<Picture> chosen) {
        if(changing)return;
        changing=true;
        try {
            if(!preview)Desktop.Apply(screens,chosen);
            db.Record(chosen);pending=false;selected=0;
            db.Prune(store.Cache);store.Save(db);
            Report("Papel de parede atualizado às "+DateTime.Now.ToString("HH:mm")+".");
            Navigate(0);
        }catch(Exception e){pending=false;Report("Não foi possível aplicar • "+e.Message);}
        finally{changing=false;}
    }
    void ApplyOne(Picture p){
        if(!preview)screens=Desktop.Screens();
        if(db.Settings.Different && screens.Count>1) {
            var others=db.Active().ToList();
            var chosen=new List<Picture>();
            int target=Math.Min(selected,screens.Count-1);
            for(int i=0;i<screens.Count;i++){
                var next=i==target?p:others.ElementAtOrDefault(i);
                if(next==null || (i!=target && next==p))
                    next=curator.Next(db,screens[i],chosen.Concat(new[]{p}),DateTime.Now);
                if(next==null){Report("Aguarde uma imagem para cada tela.");Fill();return;}
                chosen.Add(next);
            }
            Apply(chosen);
        }else Apply(new List<Picture>{p});
        Fill();
    }
    void Rotate() {
        if(changing)return;
        if(!preview)screens=Desktop.Screens();pending=true;
        var picks=Choose();
        if(picks.Count==Targets().Count)Apply(picks);
        else Report("Preparando uma imagem inédita para cada tela…");
        Fill();
    }
    Display Needed() {
        var targets=Targets();var pool=db.Queue().ToList();
        return targets.Select(d=>new{D=d,N=pool.Count(p=>d.Fits(p,db.Settings.Quality) && d.RatioScore(p)>.1)})
            .OrderBy(x=>x.N).First().D;
    }
    public async void Prepare(){
        await FillAsync();
        Application.Current.Shutdown(Available().Count()>=Reserve?0:2);
    }
    async void Fill(){await FillAsync();}
    async Task FillAsync(){
        if(filling || closing || preview)return;
        filling=true;lastAttempt=DateTime.Now;
        var token=cancel.Token;
        int misses=0;string error="";
        try{
            while(!token.IsCancellationRequested && misses<4){
                var o=db.Settings;
                if(pending) {
                    var picks=Choose();
                    if(picks.Count==Targets().Count)Apply(picks);
                }
                int count=Available().Count();
                if(count>=Math.Max(Reserve,Targets().Count) && !pending)break;
                if(count>Reserve+2*Targets().Count){Report("Faltam imagens compatíveis com uma das telas.");break;}
                var display=Needed();
                var mood=curator.Pick(o.Moods,m=>curator.Weight(db,m,DateTime.Now));
                if(mood==null){error="Escolha pelo menos um Mood.";break;}
                string query=curator.MixedSearch(db,mood,DateTime.Now);
                var known=new HashSet<string>(db.Pictures.SelectMany(p=>new[]{p.Hash,p.Key}));
                Progress(count,true);
                Picture fetched;
                try{fetched=await Task.Run(()=>sources.Fetch(o,display,mood,query,known,token));}
                catch(Exception e){if(token.IsCancellationRequested)break;error=e.Message;misses++;continue;}
                if(token.IsCancellationRequested) {
                    if(fetched!=null && !db.Known(fetched))File.Delete(fetched.File);
                    break;
                }
                if(fetched==null || db.Known(fetched)){misses++;continue;}
                misses=0;db.Pictures.Add(fetched);store.Save(db);Refresh();
            }
            if(!token.IsCancellationRequested && misses>=4)Report(error!=""?error:"Nenhuma outra imagem compatível. Revise fontes, resolução ou filtros.");
        }catch(Exception e){if(!token.IsCancellationRequested)Report(e.Message);}
        finally{
            filling=false;
            if(!closing){
                Progress(Available().Count(),false);Refresh();
                if(token.IsCancellationRequested)Fill();
            }
        }
    }
    void SaveOptions(Options next) {
        cancel.Cancel();cancel=new CancellationTokenSource();
        db.Settings=next;db.Prune(store.Cache);store.Save(db);
        curator.Weather="";curator.Place="";lastTick=DateTime.Now;
        Report("Preferências salvas.");Navigate(0);RefreshWeather();Fill();
    }
    void Favorite(Picture p,bool force=false) {
        p.Favorite=force || !p.Favorite;if(p.Favorite)p.Disliked=false;
        store.Save(db);Refresh();Report(p.Favorite?"Imagem salva nos favoritos.":"Imagem removida dos favoritos.");
    }
    void Dislike(Picture p) {
        p.Disliked=true;p.Favorite=false;store.Save(db);
        if(db.Active().Contains(p))Rotate();else{Refresh();Fill();}
    }
}
}
