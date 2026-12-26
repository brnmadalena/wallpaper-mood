using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Text;
using System.Globalization;

namespace WallpaperMood {
public class Mood {
    public string Name, Query;
    public int Weight;
    public Mood() {}
    public Mood(string name,string query,int weight) { Name=name; Query=query; Weight=weight; }
}
public class Mix {
    public string Name;
    public string Palette="";
    public Dictionary<string,int> Weights=new Dictionary<string,int>();
}
public class Options {
    public List<Mix> Mixes=new List<Mix>();
    public void SaveMix(string label) {
        string name=label.Trim();
        if(name.Length==0 || name.Length>32)throw new ArgumentException("Escolha um nome de até 32 caracteres.");
        if(!Moods.Any(m=>m.Weight>0))throw new ArgumentException("Ative pelo menos um tema.");
        var mix=Mixes.FirstOrDefault(x=>String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase));
        if(mix==null){mix=new Mix{Name=name};Mixes.Add(mix);}
        mix.Palette=Palette;
        mix.Weights=Moods.ToDictionary(m=>m.Name,m=>m.Weight);
    }
    public void UseMix(Mix mix) {
        if(!Moods.Any(m=>mix.Weights.ContainsKey(m.Name) && mix.Weights[m.Name]>0))
            throw new ArgumentException("Os temas desta mistura foram removidos.");
        Palette=mix.Palette;
        foreach(var m in Moods){
            int value;
            m.Weight=mix.Weights.TryGetValue(m.Name,out value)?value:0;
        }
    }
    public bool Alpha;
    public bool MinimizeToTray=true;
    public bool Cadencia=true;
    public string ProtectedKey="";
    public bool Wall=true, Bing=true, Local, Different, Learn=true, Smart=true, Safe=true, South=true;
    public string Folder="", Blocked="", City="", Times="", Palette="", Quality="Auto";
    public List<Mood> Moods = new List<Mood> {
        new Mood("Natureza","landscape",45), new Mood("Dark","minimalism dark",10),
        new Mood("Cyberpunk","cyberpunk",10), new Mood("Espaço","space",15),
        new Mood("Automotivo","cars",0), new Mood("Games","video games",0),
        new Mood("Cinema","cinematic",10), new Mood("Arte","digital art",10),
        new Mood("Surpreenda-me","",0)
    };
    public bool Blocks(string s) {
        return Blocked.Split(new[]{',',';','\n'},StringSplitOptions.RemoveEmptyEntries)
          .Any(b=>b.Trim().Length>0 && s.IndexOf(b.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
    }
    public bool Allows(Picture p) {
        if ((p.Source=="Wallpaper Abyss" && !Alpha) ||
            (p.Source=="Wallhaven" && (!Wall || (Safe && !p.Safe))) ||
            (p.Source=="Bing" && !Bing) ||
            (p.Source=="Local" && (!Local || !string.Equals(Path.GetDirectoryName(p.Page),Folder,StringComparison.OrdinalIgnoreCase)))) return false;
        return !Blocks(p.Title+" "+p.Tags+" "+p.Mood) && Moods.Any(m=>m.Weight>0 && (p.Mood==m.Name && m.Query==p.Query || p.Mood==""));
    }
    public static List<TimeSpan> Schedule(string times) {
        var result=new List<TimeSpan>();
        foreach(string s in times.Split(new[]{',',';'},StringSplitOptions.RemoveEmptyEntries)) {
            TimeSpan time;
            if (!TimeSpan.TryParseExact(s.Trim(),@"hh\:mm",CultureInfo.InvariantCulture,out time)) throw new FormatException("Use horários de 00:00 a 23:59, separados por vírgula.");
            if (!result.Contains(time)) result.Add(time);
        }
        return result.OrderBy(x=>x).ToList();
    }
}
public class Picture {
    public string Hash, File, Source, Page, Credit="", Title="", Mood="", Query="", Tags="", Key="", Tone="#808080";
    public int Width,Height;
    public bool Favorite, Disliked, Safe=true;
    public long Used;
    public string Size {get { return Width+" × "+Height; }}
}
public class Library {
    public Options Settings=new Options();
    public List<Picture> Pictures=new List<Picture>();
    public List<string> Current=new List<string>();
    public string LastSlot="";
    public IEnumerable<Picture> Queue() {return Pictures.Where(p=>p.Used==0 && !p.Disliked && Settings.Allows(p) && System.IO.File.Exists(p.File));}
    public IEnumerable<Picture> Active() {return Current.Select(hash=>Pictures.FirstOrDefault(p=>p.Hash==hash)).Where(p=>p!=null);}
    public bool Known(Picture p) {return Pictures.Any(x=>x.Hash==p.Hash || (p.Key!="" && x.Key==p.Key));}
    public void Record(IEnumerable<Picture> chosen) {
        Current=chosen.Select(p=>p.Hash).ToList();
        foreach(var p in chosen) p.Used=DateTime.Now.Ticks;
    }
    public void Prune(string dir) {
        // Retain identity and feedback even after evicting a file.
        var old=Pictures.Where(p=>p.Used>0 && !p.Favorite && !Current.Contains(p.Hash)).OrderByDescending(p=>p.Used).Skip(60);
        var stale=Pictures.Where(p=>p.Used==0 && !p.Favorite && (p.Disliked || !Settings.Allows(p)));
        foreach(var p in old.Concat(stale).ToList()) {
            if(p.File=="" || !String.Equals(Path.GetDirectoryName(p.File),dir,StringComparison.OrdinalIgnoreCase)) continue;
            try { System.IO.File.Delete(p.File); p.File=""; if (!p.Disliked && p.Used==0) Pictures.Remove(p); } catch(IOException) {}
        }
    }
}
public class Display {
    public string Id;
    public int W,H;
    public Display(string id,int w,int h){Id=id;W=w;H=h;}
    public Display Minimum(string quality) {
        int width=quality=="Full HD"?1920:quality=="QHD"?2560:quality=="4K"?3840:quality=="8K"?7680:0;
        if(width==0) return this;
        int height=width*9/16;
        return H>W ? new Display(Id,height,width) : new Display(Id,width,height);
    }
    public bool Fits(Picture p,string quality) {var m=Minimum(quality);return p.Width>=m.W && p.Height>=m.H;}
    public double RatioScore(Picture p) {double r=(double)p.Width*H/(p.Height*(double)W);return Math.Pow(Math.Min(r,1/r),4);}
}
public class Curator {
    readonly Random rng;
    public string Weather="",Place="";
    public Curator(Random random) { rng=random; }
    public string MixedSearch(Library db,Mood primary,DateTime time) {
        var options=db.Settings;
        var query=Search(primary,options,time);
        if(primary.Query=="" || rng.Next(3)!=0)return query;
        var second=Pick(options.Moods.Where(m=>m.Query!="" && m.Query!=primary.Query),
            m=>Weight(db,m,time));
        if(second==null)return query;
        string pair=query+" "+second.Query;
        return pair.Length<=100?pair:query;
    }
    public double Weight(Library db,Mood mood,DateTime time) {
        double n=mood.Weight;
        if(n<=0)return 0;
        var s=db.Settings;
        if(s.Learn) {
            var rated=db.Pictures.Where(p=>p.Mood==mood.Name);
            n*=Math.Max(.25,Math.Min(3,1+.3*rated.Count(p=>p.Favorite)-.2*rated.Count(p=>p.Disliked)));
        }
        if(s.Smart) {
            string q=mood.Query.ToLowerInvariant();
            bool night=time.Hour<6 || time.Hour>=19;
            if(night && (q.Contains("dark") || q.Contains("space") || q.Contains("cyberpunk"))) n*=2;
            if(!night && time.Hour<12 && q.Contains("landscape")) n*=2;
            if(time.DayOfWeek==DayOfWeek.Friday && (q.Contains("art") || q.Contains("cyberpunk"))) n*=1.8;
            if(Weather=="Chuva" && (q.Contains("dark") || q.Contains("cyberpunk") || q.Contains("rain"))) n*=2.4;
            if((Weather=="Neve" || Weather=="Sol") && q.Contains("landscape")) n*=2;
        }
        return n;
    }
    public string Search(Mood m,Options s,DateTime t) {
        if(!s.Smart || rng.Next(3)==0)return m.Query;
        if(m.Query=="landscape") {
            bool winter=s.South ? t.Month>=6 && t.Month<=8 : t.Month==12 || t.Month<=2;
            if(Weather=="Neve" || winter)return "winter landscape";
            if(Weather=="Chuva")return "rain landscape";
            if(t.Hour>=5 && t.Hour<11)return "sunrise landscape";
            if(t.Hour>=18 || t.Hour<5)return "night landscape";
        }
        if(m.Query=="cyberpunk" && Weather=="Chuva")return "cyberpunk rain";
        return m.Query;
    }
    public T Pick<T>(IEnumerable<T> items,Func<T,double> weight) where T:class {
        var rows=items.Select(i=>new {Item=i,W=weight(i)}).Where(x=>x.W>0).ToArray();
        double v=rng.NextDouble()*rows.Sum(x=>x.W);
        foreach(var r in rows){v-=r.W;if(v<=0)return r.Item;}
        return rows.Length>0?rows.Last().Item:null;
    }
    public static double ColorScore(string a,string b) {
        if(String.IsNullOrEmpty(a) || String.IsNullOrEmpty(b))return 1;
        int x=Convert.ToInt32(a.TrimStart('#'),16),y=Convert.ToInt32(b.TrimStart('#'),16);
        double d=0;
        for(int i=0;i<3;i++) {d+=Math.Pow((x&255)-(y&255),2);x>>=8;y>>=8;}
        return .025+Math.Exp(-d/9500);
    }
    public List<Picture> ForScreens(Library db,List<Display> targets,DateTime time){
        var pool=db.Queue().ToList();
        var chosen=new Dictionary<Display,Picture>();
        // Assign the most constrained display first, then restore Windows device order.
        foreach(var screen in targets.OrderBy(d=>pool.Count(p=>d.Fits(p,db.Settings.Quality)))){
            var p=Next(db,screen,chosen.Values,time);
            if(p==null)return new List<Picture>();
            chosen.Add(screen,p);
        }
        return targets.Select(d=>chosen[d]).ToList();
    }
    public Picture Next(Library db,Display screen,IEnumerable<Picture> exclude,DateTime t) {
        var s=db.Settings;
        var pool=db.Queue().Except(exclude).Where(p=>screen.Fits(p,s.Quality)).ToList();
        var groups=pool.GroupBy(p=>p.Mood).ToList();
        var fav=db.Pictures.Where(p=>p.Favorite).OrderByDescending(p=>p.Used).Take(25).ToArray();
        Func<Picture,double> fit=p=>screen.RatioScore(p)*ColorScore(s.Palette,p.Tone)*
            (s.Learn && fav.Length>0?1+fav.Average(f=>ColorScore(f.Tone,p.Tone)):1);
        var group=Pick(groups,g=>{
            var m=s.Moods.FirstOrDefault(x=>x.Name==g.Key);
            return (m==null?15:Weight(db,m,t))*g.Max(fit);
        });
        return group==null?null:Pick(group,fit);
    }
}
// The complete state is committed in a single SQLite transaction, including the repeat blacklist.
public sealed class Store : IDisposable {
    IntPtr db;
    const string Dll="winsqlite3.dll";
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string path,out IntPtr handle);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr h);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr h,[MarshalAs(UnmanagedType.LPWStr)]string sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text16(IntPtr stmt,int i,[MarshalAs(UnmanagedType.LPWStr)]string s,int n,IntPtr destructor);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg16(IntPtr h);
    public readonly string Root,Cache;
    public Store(string root) {
        Root=root; Cache=Path.Combine(root,"Imagens");Directory.CreateDirectory(Cache);
        Check(sqlite3_open16(Path.Combine(root,"mood.sqlite"),out db));
        Run("CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY, json TEXT NOT NULL)",null);
    }
    void Check(int code){if(code!=0)throw new IOException("SQLite • "+Marshal.PtrToStringUni(sqlite3_errmsg16(db)));}
    string Run(string sql,string value) {
        IntPtr stmt;Check(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero));
        try {
            if(value!=null)Check(sqlite3_bind_text16(stmt,1,value,-1,new IntPtr(-1)));
            int result=sqlite3_step(stmt);
            if(result==100)return Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0));
            if(result!=101)Check(result);
            return null;
        } finally{sqlite3_finalize(stmt);}
    }
    public static JavaScriptSerializer Json {get{return new JavaScriptSerializer{MaxJsonLength=67108864};}}
    public Library Load(){string s=Run("SELECT json FROM state WHERE id=1",null);return s==null?new Library():Json.Deserialize<Library>(s);}
    public void Save(Library state){Run("INSERT OR REPLACE INTO state(id,json) VALUES(1,?)",Json.Serialize(state));}
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
}
}
