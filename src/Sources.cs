using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace WallpaperMood {
public class Sources {
    readonly string cache;
    readonly Random rng=new Random();
    readonly Dictionary<string,Queue<Map>> batches=new Dictionary<string,Queue<Map>>();
    DateTime wallReady, bingReady, alphaReady, lastAlpha;
    public Sources(string directory){cache=directory;}
    static string S(Map data,string key) {return data.ContainsKey(key)?Convert.ToString(data[key],CultureInfo.InvariantCulture):"";}
    static Map[] Rows(Map obj,string key){return !obj.ContainsKey(key)?new Map[0]:((System.Collections.IEnumerable)obj[key]).Cast<Map>().ToArray();}
    static string Escape(string value){return Uri.EscapeDataString(value);}
    static byte[] Get(string address,int max,CancellationToken token) {
        Uri u=new Uri(address);
        bool alphaImage=System.Text.RegularExpressions.Regex.IsMatch(u.Host,@"^images[0-9]*\.alphacoders\.com$");
        if(u.Scheme!="https" || !u.IsDefaultPort || (!alphaImage && !new[]{"api.alphacoders.com","www.bing.com","wallhaven.cc","w.wallhaven.cc","geocoding-api.open-meteo.com","api.open-meteo.com"}.Contains(u.Host)))throw new IOException("Endereço de origem inválido.");
        var req=(HttpWebRequest)WebRequest.Create(u);
        req.AllowAutoRedirect=false; req.Timeout=12000;req.ReadWriteTimeout=15000;
        req.UserAgent="WallpaperMood/1.0 (Windows; personal desktop)";
        req.Headers[HttpRequestHeader.AcceptEncoding]="identity";
        using(token.Register(req.Abort))
        using(var res=(HttpWebResponse)req.GetResponse())
        using(var stream=res.GetResponseStream())
        using(var output=new MemoryStream()){
            if(res.StatusCode!=HttpStatusCode.OK || res.ContentLength>max)throw new IOException("Resposta inválida ou arquivo grande demais.");
            var buffer=new byte[65536]; int count;
            while((count=stream.Read(buffer,0,buffer.Length))>0) {
                token.ThrowIfCancellationRequested();
                if(output.Length+count>max)throw new IOException("Arquivo grande demais.");
                output.Write(buffer,0,count);
            }
            return output.ToArray();
        }
    }
    static Map Read(string url,CancellationToken token){return Store.Json.Deserialize<Map>(System.Text.Encoding.UTF8.GetString(Get(url,2097152,token)));}
    static DateTime lastWall;
    static Map WallApi(string path,CancellationToken token) {
        int wait=(int)Math.Max(0,(lastWall.AddMilliseconds(1400)-DateTime.UtcNow).TotalMilliseconds);
        if(wait>0 && token.WaitHandle.WaitOne(wait))token.ThrowIfCancellationRequested();
        lastWall=DateTime.UtcNow;
        return Read("https://wallhaven.cc/api/v1/"+path,token);
    }
    public static string[] Weather(string city,CancellationToken token) {
        var cities=Rows(Read("https://geocoding-api.open-meteo.com/v1/search?count=1&language=pt&name="+Escape(city),token),"results");
        if(cities.Length==0)throw new IOException("Cidade não encontrada.");
        Map c=cities[0];
        Map now=(Map)Read("https://api.open-meteo.com/v1/forecast?current=weather_code&latitude="+S(c,"latitude")+"&longitude="+S(c,"longitude"),token)["current"];
        int code=Convert.ToInt32(now["weather_code"]);
        return new[]{S(c,"name")+", "+S(c,"admin1")+" · "+S(c,"country_code"),code<2?"Sol":code<50?"Nublado":(code>=71 && code<=77 || code==85 || code==86)?"Neve":"Chuva"};
    }
    public static Picture Decode(byte[] bytes,Picture p) {
        using(var sha=SHA256.Create())p.Hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        using(var stream=new MemoryStream(bytes))
        using(var image=Image.FromStream(stream,false,true)){
            if(image.RawFormat.Guid!=ImageFormat.Jpeg.Guid && image.RawFormat.Guid!=ImageFormat.Png.Guid)throw new IOException("Use JPG ou PNG.");
            if((long)image.Width*image.Height>75000000)throw new IOException("Imagem maior que 75 megapixels.");
            p.Width=image.Width;p.Height=image.Height;
            using(var small=new Bitmap(40,40)) {
                using(var g=Graphics.FromImage(small)){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(image,0,0,40,40);}
                var colors=new List<Color>();
                for(int x=0;x<40;x++)for(int y=0;y<40;y++)colors.Add(small.GetPixel(x,y));
                var main=colors.GroupBy(c=>(c.R>>6)*16+(c.G>>6)*4+(c.B>>6)).OrderByDescending(g=>g.Count()).First();
                p.Tone=String.Format("#{0:X2}{1:X2}{2:X2}",(int)main.Average(c=>c.R),(int)main.Average(c=>c.G),(int)main.Average(c=>c.B));
            }
        }
        return p;
    }
    const int Limit=33554432;
    Picture Save(Picture p,byte[] bytes,Display display,Options options,HashSet<string> known) {
        Decode(bytes,p);
        if(known.Contains(p.Hash) || !display.Fits(p,options.Quality) || !options.Allows(p))return null;
        p.File=Path.Combine(cache,p.Hash+(bytes[0]==137?".png":".jpg"));
        if(!File.Exists(p.File)) {
            string temp=p.File+".part";
            File.WriteAllBytes(temp,bytes);
            File.Move(temp,p.File);
        }
        return p;
    }
    Picture Wall(Options o,Display d,Mood m,string query,HashSet<string> known,CancellationToken token) {
        var min=d.Minimum(o.Quality);
        string keywords=query+" "+String.Join(" ",o.Blocked.Split(',').Select(b=>b.Trim()).Where(b=>b.Length>0).Select(b=>"-"+b));
        string path="search?sorting=random&purity="+(o.Safe?"100":"110")+"&atleast="+min.W+"x"+min.H+"&q="+Escape(keywords.Trim());
        if(o.Palette!="")path+="&colors="+o.Palette.TrimStart('#').ToLowerInvariant();
        Queue<Map> batch;
        if(!batches.TryGetValue(path,out batch) || batch.Count==0) {
            var items=Rows(WallApi(path,token),"data").Where(x=>Convert.ToInt64(x["file_size"])<=Limit)
              .OrderByDescending(x=>d.RatioScore(new Picture{Width=Convert.ToInt32(x["dimension_x"]),Height=Convert.ToInt32(x["dimension_y"])}));
            if(batches.Count>80)batches.Clear();
            batches[path]=batch=new Queue<Map>(items);
        }
        while(batch.Count>0) {
            Map item=batch.Dequeue(); string id=S(item,"id");
            if(known.Contains("w/"+id))continue;
            Map data=(Map)WallApi("w/"+Escape(id),token)["data"];
            var tags=Rows(data,"tags").Select(x=>S(x,"name")).ToArray();
            var p=new Picture{Source="Wallhaven",Page=S(data,"url"),Key="w/"+id,Mood=m.Name,Query=m.Query,
                Safe=S(data,"purity")=="sfw",Title=tags.Length>0?String.Join(" · ",tags.Take(3)):m.Name,Tags=String.Join(", ",tags),
                Credit=data.ContainsKey("uploader")?"Envio de "+S((Map)data["uploader"],"username"):""};
            if(!o.Allows(p))continue;
            return Save(p,Get(S(data,"path"),Limit,token),d,o,known);
        }
        return null;
    }
    public static string Protect(string key) {
        return key==""?"":Convert.ToBase64String(ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
    }
    static string Reveal(string key) {
        return System.Text.Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(key),null,DataProtectionScope.CurrentUser));
    }
    Picture Alpha(Options o,Display d,Mood m,string query,HashSet<string> known,CancellationToken token) {
        bool demo=o.ProtectedKey=="";
        var min=d.Minimum(o.Quality);
        string path=demo?"contents?content_type=wallpaper&sort=highest_rated":
            (query==""?"random?":"search?term="+Escape(query)+"&")+"content_type=wallpaper&operator=min&width="+min.W+"&height="+min.H;
        string cacheKey="alpha/"+path+o.ProtectedKey;
        Queue<Map> batch;
        if(!batches.TryGetValue(cacheKey,out batch) || (!demo && batch.Count==0)){
            int wait=(int)Math.Max(0,(lastAlpha.AddMilliseconds(2200)-DateTime.UtcNow).TotalMilliseconds);
            if(wait>0 && token.WaitHandle.WaitOne(wait))token.ThrowIfCancellationRequested();
            lastAlpha=DateTime.UtcNow;
            var result=Read("https://api.alphacoders.com/4.0/"+path+(demo?"":"&auth="+Escape(Reveal(o.ProtectedKey))),token);
            if(S(result,"success")!="True")throw new IOException("Verifique a chave e o limite da API do Alpha Coders.");
            batches[cacheKey]=batch=new Queue<Map>(Rows(result,"contents").OrderBy(x=>rng.Next()));
        }
        while(batch.Count>0){
            var row=batch.Dequeue();
            var pic=new Picture{Source="Wallpaper Abyss",Key="a/"+S(row,"content_id"),Title=S(row,"name"),Page=S(row,"url_page"),
                Width=Convert.ToInt32(row["width"]),Height=Convert.ToInt32(row["height"]),
                Tags=S(row,"alt_text")+" "+String.Join(", ",Rows(row,"tags").Select(t=>S(t,"name"))),
                Credit=row["submitted_by"] is Map?"Envio de "+S((Map)row["submitted_by"],"name"):""};
            if(!demo){pic.Mood=m.Name;pic.Query=m.Query;}
            if(known.Contains(pic.Key) || !d.Fits(pic,o.Quality) || !o.Allows(pic) || Convert.ToInt64(row["file_size"])>Limit)continue;
            return Save(pic,Get(S(row,"src"),Limit,token),d,o,known);
        }
        return null;
    }
    List<Map> bing;DateTime bingDate;
    Picture Bing(Options o,Display d,HashSet<string> known,CancellationToken token) {
        if(bing==null || bingDate!=DateTime.Today) {
            bing=Rows(Read("https://www.bing.com/HPImageArchive.aspx?format=js&idx=0&n=8&mkt=pt-BR",token),"images").Where(i=>S(i,"wp")=="True").ToList();
            bingDate=DateTime.Today;
        }
        foreach(var item in bing.OrderBy(x=>rng.Next())){
            string key=S(item,"urlbase");
            var p=new Picture{Source="Bing",Title=S(item,"title"),Tags=S(item,"copyright"),Credit=S(item,"copyright"),Page=S(item,"copyrightlink"),Key="b/"+key};
            if(known.Contains(p.Key) || !o.Allows(p))continue;
            return Save(p,Get("https://www.bing.com"+key+"_UHD.jpg",Limit,token),d,o,known);
        }
        return null;
    }
    Picture Local(Options o,Display d,HashSet<string> known,CancellationToken token) {
        foreach(var f in new DirectoryInfo(o.Folder).EnumerateFiles().Where(f=>new[]{".png",".jpg",".jpeg"}.Contains(f.Extension.ToLowerInvariant()) && f.Length<=Limit).OrderBy(x=>rng.Next())) {
            token.ThrowIfCancellationRequested();
            var p=new Picture{Source="Local",Title=Path.GetFileNameWithoutExtension(f.Name),Page=f.FullName,Key="l/"+f.FullName+"/"+f.LastWriteTimeUtc.Ticks};
            if(known.Contains(p.Key) || !o.Allows(p))continue;
            try{var item=Save(p,File.ReadAllBytes(f.FullName),d,o,known);if(item!=null)return item;}
            catch(ArgumentException){}catch(IOException){}
        }
        return null;
    }
    public Picture Fetch(Options o,Display d,Mood m,string query,HashSet<string> known,CancellationToken token) {
        var choices=new List<string>();
        if(o.Wall && DateTime.UtcNow>=wallReady)choices.Add("Wallhaven");
        if(o.Bing && DateTime.UtcNow>=bingReady)choices.Add("Bing");
        if(o.Alpha && DateTime.UtcNow>=alphaReady)choices.Add("Wallpaper Abyss");
        if(o.Local)choices.Add("Local");
        string failure="";
        foreach(string choice in choices.OrderByDescending(c=>rng.NextDouble()*(c=="Wallhaven"?4:1))){
            token.ThrowIfCancellationRequested();
            try {
                var p=choice=="Local"?Local(o,d,known,token):choice=="Bing"?Bing(o,d,known,token):
                    choice=="Wallpaper Abyss"?Alpha(o,d,m,query,known,token):Wall(o,d,m,query,known,token);
                if(p==null && query!=m.Query) {
                    if(choice=="Wallhaven")p=Wall(o,d,m,m.Query,known,token);
                    if(choice=="Wallpaper Abyss" && o.ProtectedKey!="")p=Alpha(o,d,m,m.Query,known,token);
                }
                if(p!=null)return p;
            }catch(Exception e){
                token.ThrowIfCancellationRequested();
                failure=choice+" • "+e.Message;
                if(choice=="Wallhaven")wallReady=DateTime.UtcNow.AddSeconds(60);
                if(choice=="Bing")bingReady=DateTime.UtcNow.AddSeconds(60);
                if(choice=="Wallpaper Abyss")alphaReady=DateTime.UtcNow.AddMinutes(2);
            }
        }
        if(failure!="")throw new IOException(failure);
        return null;
    }
}
}
