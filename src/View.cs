using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows.Input;
using Forms=System.Windows.Forms;

namespace WallpaperMood {
public partial class MainView {
    const string Ink="#F3F5F5",Muted="#ADB3BA",Accent="#C4F597",Surface="#23262B",Base="#141619",Side="#1A1D21";
    readonly string[] pages={"Início","Explorar","Meus Moods","Favoritos","Histórico","Fontes","Ajustes"};
    readonly string[] glyphs={"\uE80F","\uE721","\uE8B7","\uEB51","\uE81C","\uE774","\uE713"};
    readonly StackPanel body=new StackPanel(),nav=new StackPanel();
    readonly TextBlock status=Text(""),progress=Text("");
    readonly ScrollViewer scroll=new ScrollViewer();
    readonly Dictionary<string,BitmapImage> bitmaps=new Dictionary<string,BitmapImage>();
    int page,limit=24;
    string search="";
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int val,int length);
    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static Thickness Space(double top=0,double bottom=0,double left=0,double right=0){return new Thickness(left,top,right,bottom);}
    static TextBlock Text(string text,double size=14,string color=Ink,bool strong=false) {
        return new TextBlock{Text=text,FontSize=size,Foreground=Paint(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
    static Border Box(UIElement child,string color=Surface,double pad=16,double radius=12){
        return new Border{Background=Paint(color),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),Child=child};
    }
    static Grid Pair(FrameworkElement left,FrameworkElement right){
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Grid.SetColumn(right,1);grid.Children.Add(left);grid.Children.Add(right);return grid;
    }
    static readonly ControlTemplate ButtonStyle=(ControlTemplate)XamlReader.Parse(@"
      <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
        <Border x:Name='b' CornerRadius='8' BorderBrush='Transparent' BorderThickness='1' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
          <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#9CA6AC'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.62'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='White'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>");
    static Button Btn(string name,Action act,string glyph="",bool primary=false,string bg=Surface) {
        string fg=primary?Base:Ink;
        var content=Row();
        if(glyph!=""){
            var icon=Text(glyph,16,fg);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.Margin=Space(0,0,0,name==""?0:9);content.Children.Add(icon);
        }
        if(name!="")content.Children.Add(Text(name,14,fg,true));
        var b=new Button{Content=content,Cursor=Cursors.Hand,Background=Paint(primary?Accent:bg),Foreground=Paint(fg),
            Padding=new Thickness(14,9,14,9),MinHeight=38,Template=ButtonStyle,VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(b,name);
        b.Click+=(s,e)=>act();return b;
    }
    static Button Tool(string glyph,string tip,Action act,string bg=Surface) {
        var b=Btn("",act,glyph,false,bg);b.ToolTip=tip;AutomationProperties.SetName(b,tip);return b;
    }
    static T Add<T>(Panel panel,T child,double top=0,double bottom=0,double right=0) where T:FrameworkElement{
        child.Margin=Space(top,bottom,0,right);panel.Children.Add(child);return child;
    }
    void Build(){
        Title="Wallpaper Mood";Background=Paint(Base);Foreground=Paint(Ink);FontFamily=new FontFamily("Segoe UI");
        WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
        Width=Math.Min(1140,SystemParameters.WorkArea.Width);Height=Math.Min(830,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(850,Width);MinHeight=Math.Min(590,Height);
        SourceInitialized+=(s,e)=>{int on=1;DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref on,4);};
        var layout=new Grid{Background=Background};Content=layout;
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(202)});layout.ColumnDefinitions.Add(new ColumnDefinition());
        var sidebar=new DockPanel{Margin=new Thickness(15,27,15,18)};
        layout.Children.Add(Box(sidebar,Side,0,0));
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);sidebar.Children.Add(footer);
        progress.FontSize=13;progress.Foreground=Paint(Accent);Add(footer,progress,0,12);
        var settings=Btn("Ajustes",()=>Navigate(6),glyphs[6],false,Side);settings.HorizontalContentAlignment=HorizontalAlignment.Left;
        footer.Children.Add(settings);
        sidebar.Children.Add(nav);
        var area=new DockPanel{Margin=new Thickness(30,24,26,12)};Grid.SetColumn(area,1);layout.Children.Add(area);
        status.Foreground=Paint(Muted);status.FontSize=13;status.TextWrapping=TextWrapping.NoWrap;status.TextTrimming=TextTrimming.CharacterEllipsis;
        DockPanel.SetDock(status,Dock.Bottom);status.Margin=Space(10);area.Children.Add(status);
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        scroll.Content=body;body.Margin=Space(0,4,0,5);area.Children.Add(scroll);
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F5){Rotate();e.Handled=true;}};
        Navigate(0);Progress(Available().Count(),false);
    }
    void Progress(int count,bool busy){progress.Text=(busy?"Baixando  ·  ":"Reserva offline  ·  ")+count+" / "+Reserve;}
    void Navigate(int index) {
        if(index!=page)search="";page=index;limit=24;scroll.ScrollToTop();nav.Children.Clear();
        var logo=Row();
        var mark=new Image{Width=34,Height=34};using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Desktop.Exe))mark.Source=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(34,34));
        Add(logo,mark,0,0,10);
        Add(logo,Text("Wallpaper\nMood",17,Ink,true));Add(nav,logo,0,34);
        for(int i=0;i<6;i++) {
            if(i==3)Add(nav,Text("BIBLIOTECA",11,Muted,true),26,10);
            int k=i;
            var button=Btn(pages[i],()=>Navigate(k),glyphs[i],false,k==page?"#334033":Side);
            button.HorizontalContentAlignment=HorizontalAlignment.Left;button.MinHeight=43;
            if(k==page)foreach(TextBlock text in ((StackPanel)button.Content).Children)text.Foreground=Paint(Accent);
            Add(nav,button,0,4);
        }
        Draw();
    }
    void Refresh(){if(page==0 || page==1 || page==3 || page==4)Draw();}
    void Draw(){
        body.Children.Clear();
        if(page==0)Home();else if(page==1 || page==3 || page==4)Collection();else Form();
    }
    void Header(string heading,string sub,FrameworkElement aside=null){
        var stack=new StackPanel();Add(stack,Text(heading,28,Ink,true));
        if(sub!="") Add(stack,Text(sub,14,Muted),5);
        Add(body,Pair(stack,aside??new Border()),0,20);
    }
    BitmapImage Bitmap(string path,int width) {
        string key=width+path;
        if(bitmaps.ContainsKey(key))return bitmaps[key];
        if(!File.Exists(path))return null;
        try{
            var b=new BitmapImage();b.BeginInit();b.DecodePixelWidth=width;b.CacheOption=BitmapCacheOption.OnLoad;
            b.CreateOptions=BitmapCreateOptions.IgnoreImageCache;b.UriSource=new Uri(path);b.EndInit();b.Freeze();
            if(bitmaps.Count>55)bitmaps.Clear();bitmaps[key]=b;return b;
        }catch{return null;}
    }
    Border Photo(Picture p,double height,bool big){
        var img=Bitmap(p.File,big?1440:440);
        var photo=new Border{Height=height,CornerRadius=new CornerRadius(big?16:10),Background=img==null?Paint(Surface):new ImageBrush(img){Stretch=Stretch.UniformToFill}};
        RenderOptions.SetBitmapScalingMode(photo,BitmapScalingMode.HighQuality);return photo;
    }
    void Home(){
        var p=Current();bool sample=p==null;
        if(sample)p=Available().FirstOrDefault();
        var screen=screens.ElementAtOrDefault(selected)??screens[0];
        var monitor=Btn((screens.Count>1?"Tela "+(selected+1)+"   ·   ":"")+screen.W+" × "+screen.H,()=>{
            if(screens.Count>1){selected=(selected+1)%screens.Count;Draw();}else Navigate(6);
        },"\uE7F4");monitor.ToolTip=screens.Count>1?"Ver próxima tela":"Configurar tela";
        Header(sample?"Prévia do desktop":"Seu desktop",curator.Place==""?"":curator.Place+"   ·   "+curator.Weather,monitor);
        if(p==null){
            var empty=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            Add(empty,Text("Sua primeira paisagem",25,Ink,true));Add(empty,Text("A prévia aparece assim que uma imagem estiver disponível.",14,Muted),10,20);
            var actions=Row();Add(actions,Btn("Buscar imagens",Fill,"\uE72C",true),0,0,10);Add(actions,Btn("Escolher fontes",()=>Navigate(5),"\uE774"));
            empty.Children.Add(actions);var card=Box(empty,"#222C29",25,16);card.Height=300;Add(body,card,0,20);
        }else{
            var hero=Photo(p,Math.Max(260,Math.Min(395,(Height-390)*.92)),true);
            var overlay=Box(null,"Transparent",22,16);
            overlay.Background=new LinearGradientBrush(new GradientStopCollection{new GradientStop(Color.FromArgb(0,8,12,16),0.38),new GradientStop(Color.FromArgb(230,8,12,16),1)},90);
            var meta=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
            var label=Text((p.Mood==""?p.Source:p.Mood).ToUpperInvariant(),12,Accent,true);Add(meta,label,0,4);
            var heading=Text(p.Title,26,Ink,true);heading.TextTrimming=TextTrimming.CharacterEllipsis;heading.TextWrapping=TextWrapping.NoWrap;
            Add(meta,heading,0,6);
            var line=Text(p.Source+"    •    "+p.Size+(p.Credit==""?"":"    •    "+p.Credit),13,"#EEEEEE");line.TextTrimming=TextTrimming.CharacterEllipsis;line.TextWrapping=TextWrapping.NoWrap;line.ToolTip=p.Credit;
            meta.Children.Add(line);
            var open=Tool("\uE8A7","Abrir origem",()=>Desktop.Open(p.Page),"#A615191E");open.VerticalAlignment=VerticalAlignment.Bottom;
            overlay.Child=Pair(meta,open);hero.Child=overlay;Add(body,hero,0,14);
            var actions=Row();Add(actions,Btn(p.Favorite?"Nos favoritos":"Favoritar",()=>Favorite(p),p.Favorite?"\uEB52":"\uEB51"),0,0,9);
            Add(actions,Tool("\uE8E0","Descartar e mostrar menos imagens parecidas",()=>Dislike(p)),0,0,9);
            var swap=Btn(sample?"Aplicar imagem":"Trocar agora",()=>{if(sample)ApplyOne(p);else Rotate();},sample?"\uE73E":"\uE8B1",true);
            Add(body,Pair(actions,swap),0,21);
        }
        var next=Available().Where(x=>x!=p).Take(4).ToList();
        Add(body,Pair(Text("Na reserva",19,Ink,true),Btn("Ver todas",()=>Navigate(1),"\uE72A",false,Base)),0,9);
        var grid=new UniformGrid{Columns=4,Rows=1};
        foreach(var item in next)grid.Children.Add(Thumb(item,106));
        for(int i=next.Count;i<4;i++){var slot=Box(Text(""),"#202328",0,10);slot.Height=106;slot.Margin=Space(0,0,0,9);grid.Children.Add(slot);}
        body.Children.Add(grid);
    }
    Button Thumb(Picture p,double h){
        var b=Btn("",()=>Details(p),"",false,Base);b.Content=Photo(p,h,false);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Padding=new Thickness(0);b.Margin=Space(0,0,0,9);b.ToolTip=p.Title+"  ·  "+p.Size;
        AutomationProperties.SetName(b,"Ver "+p.Title);return b;
    }
    void Details(Picture p){
        var dialog=new Window{Title="Detalhes da imagem",Owner=this,Background=Paint(Base),Width=Math.Min(780,ActualWidth-40),
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
        var panel=new StackPanel{Margin=new Thickness(22)};dialog.Content=panel;
        Add(panel,Photo(p,Math.Min(365,SystemParameters.WorkArea.Height*.45),true),0,14);
        Add(panel,Text(p.Title,20,Ink,true));Add(panel,Text(p.Source+"   ·   "+p.Size+"   "+p.Credit,14,Muted),6,15);
        var row=Row();panel.Children.Add(row);
        Add(row,Btn("Aplicar",()=>{dialog.Close();ApplyOne(p);},"",true),0,0,8);
        Add(row,Btn(p.Favorite?"Desfavoritar":"Favoritar",()=>{dialog.Close();Favorite(p);},"\uEB51"),0,0,8);
        Add(row,Btn("Origem",()=>Desktop.Open(p.Page),"\uE8A7"),0,0,8);
        Add(row,Btn("Descartar",()=>{dialog.Close();Dislike(p);}),0,0,8);
        Add(row,Btn("Fechar",dialog.Close));dialog.ShowDialog();
    }
    void Collection(){
        var items=(page==1?Available():page==3?db.Pictures.Where(p=>p.Favorite).OrderByDescending(p=>p.Used):db.Pictures.Where(p=>p.Used!=0 && File.Exists(p.File)).OrderByDescending(p=>p.Used).AsEnumerable()).ToList();
        Header(pages[page],page==1?"Imagens inéditas prontas para usar.":page==3?"Suas escolhas ficam salvas neste computador.":"Último uso das imagens recentes e dos favoritos.",page==1?Btn("Atualizar",Fill,"\uE72C"):null);
        var field=Input(search);field.ToolTip="Pesquisar por título, Mood ou origem";
        var action=Btn("Pesquisar",()=>{search=field.Text.Trim();Draw();},"\uE721");
        field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){search=field.Text.Trim();Draw();}};
        Add(body,Pair(field,action),0,16);
        var filtered=items.Where(p=>(p.Title+" "+p.Mood+" "+p.Source+" "+p.Tags).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        if(filtered.Count==0)Add(body,Text(search!=""?"Nenhum resultado para essa busca.":page==3?"Use o coração para guardar uma imagem aqui.":page==4?"As imagens aplicadas aparecerão aqui.":"Aguardando imagens. Confira as fontes e a conexão.",16,Muted),25);
        var gallery=new UniformGrid{Columns=3};
        foreach(var p in filtered.Take(limit)){
            var panel=new StackPanel{Margin=Space(0,20)};
            panel.Children.Add(Thumb(p,135));
            var title=Text(p.Title,14,Ink,true);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;Add(panel,title,6,3,10);
            Add(panel,Text(p.Source+"  ·  "+(page==4?new DateTime(p.Used).ToString("dd/MM/yy HH:mm"):p.Size),13,Muted));
            gallery.Children.Add(panel);
        }
        body.Children.Add(gallery);
        if(filtered.Count>limit)Add(body,Btn("Mais imagens",()=>{limit+=24;Draw();}));
    }
}
}
