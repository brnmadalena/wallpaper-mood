using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using Dialogs=System.Windows.Forms;
using System.Diagnostics;

namespace WallpaperMood {
public partial class MainView {
    string DraftFile {get{return Path.Combine(store.Root,"mistura-pendente.json");}}
    void ClearDraft(){if(File.Exists(DraftFile))File.Delete(DraftFile);}
    static TextBox Input(string value,string label="Pesquisar"){
        var b=new TextBox{Text=value,Background=Paint("#111417"),Foreground=Paint(Ink),CaretBrush=Paint(Accent),FontSize=14,
            BorderBrush=Paint("#484F56"),Padding=new Thickness(10,7,10,7),Margin=Space(0,0,0,8),MinHeight=36,VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(b,label);return b;
    }
    static CheckBox Check(Panel box,string label,bool value,string description=""){
        var b=new CheckBox{Content=Text(label,15,Ink,true),IsChecked=value,VerticalContentAlignment=VerticalAlignment.Center,Padding=Space(0,0,7),MinHeight=32};
        Add(box,b,2,description==""?5:0);
        if(description!="")Add(box,Text(description,13,Muted),0,10);
        return b;
    }
    static void Field(Panel box,string label,FrameworkElement field,string help=""){
        Add(box,Text(label,14,Ink,true),8,6);
        Add(box,field,0,help==""?9:3);if(help!="")Add(box,Text(help,13,Muted),0,12);
    }
    StackPanel Section(string title){
        var panel=new StackPanel();Add(panel,Text(title,18,Ink,true),0,10);Add(body,Box(panel),0,15);return panel;
    }
    void Form(){
        var opt=Store.Json.Deserialize<Options>(Store.Json.Serialize(db.Settings));
        Action commit=delegate{};
        Action save=()=>{try{bool editing=page==2;commit();SaveOptions(opt);if(editing)ClearDraft();}catch(Exception ex){Report(ex.Message);}};
        Header(pages[page],page==2?"Ajuste os temas e o aplicativo monta as buscas automaticamente.":page==5?"Escolha de onde vêm as imagens da sua reserva.":"Defina quando e como seu desktop muda.",page==2?Btn("Salvar alterações",save,"\uE73E",true):null);
        if(page==2) {
            string draftName="";
            if(File.Exists(DraftFile)){
                try{
                    var draft=Store.Json.Deserialize<Mix>(File.ReadAllText(DraftFile));
                    if(draft.Palette!="" && !System.Text.RegularExpressions.Regex.IsMatch(draft.Palette,@"^#[0-9A-Fa-f]{6}$"))
                        throw new ArgumentException("Cor inválida.");
                    if(draft.Weights.Values.Any(n=>n<0 || n>100))throw new ArgumentException("Peso inválido.");
                    opt.UseMix(draft);draftName=draft.Name;
                    Report("Rascunho recuperado. Salve as alterações para aplicar a mistura.");
                }catch(Exception ex){Report("Não foi possível recuperar a mistura. "+ex.Message);}
            }
            var themes=Section("Mistura de temas");
            Add(themes,Text("Quanto maior o peso, mais o tema aparece. Use zero para desativá-lo.",13,Muted),0,8);
            var labels=new List<TextBlock>();
            var sliders=new List<Slider>();
            Action update=()=>{
                double total=Math.Max(1,opt.Moods.Sum(x=>x.Weight));
                for(int i=0;i<labels.Count;i++)labels[i].Text=opt.Moods[i].Weight+"   ·   "+(opt.Moods[i].Weight/total).ToString("P0");
            };
            Action<Mood> add=m=>{
                var title=Text(m.Name,14);title.Width=150;
                var slider=new Slider{Minimum=0,Maximum=100,Value=m.Weight,TickFrequency=1,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center,
                    Foreground=Paint(Accent),Margin=new Thickness(0,9,15,9)};
                AutomationProperties.SetName(slider,"Peso de "+m.Name);
                sliders.Add(slider);
                var label=Text("",14,Accent,true);label.Width=95;labels.Add(label);
                slider.ValueChanged+=(s,e)=>{m.Weight=(int)slider.Value;update();};
                var line=new DockPanel();DockPanel.SetDock(title,Dock.Left);DockPanel.SetDock(label,Dock.Right);
                line.Children.Add(title);line.Children.Add(label);
                if(opt.Moods.IndexOf(m)>=9){
                    var remove=Tool("\uE74D","Excluir "+m.Name,()=>{int index=opt.Moods.IndexOf(m);labels.RemoveAt(index);sliders.RemoveAt(index);opt.Moods.RemoveAt(index);themes.Children.Remove(line);update();});
                    DockPanel.SetDock(remove,Dock.Right);line.Children.Add(remove);
                }
                line.Children.Add(slider);themes.Children.Add(line);
            };
            foreach(var m in opt.Moods)add(m);update();
            var create=Section("Guardar esta mistura");
            var name=Input(draftName,"Nome opcional da mistura");name.MaxLength=32;
            Field(create,"Nome opcional",name,"Dê um nome para reutilizar os pesos e a paleta. Deixe em branco para apenas aplicar a mistura.");
            Action mark=delegate{};
            foreach(var mix in opt.Mixes.ToArray()){
                var controls=Row();
                Add(controls,Btn("Carregar",()=>{
                    try{
                        opt.UseMix(mix);
                        for(int i=0;i<sliders.Count;i++)sliders[i].Value=opt.Moods[i].Weight;
                        name.Clear();update();mark();scroll.ScrollToTop();Report("Mistura carregada. Salve as alterações para aplicar.");
                    }catch(ArgumentException ex){Report(ex.Message);}
                }),0,0,8);
                var line=Pair(Text(mix.Name,14,Ink,true),controls);
                Add(controls,Tool("\uE74D","Excluir mistura "+mix.Name,()=>{opt.Mixes.Remove(mix);create.Children.Remove(line);}));
                Add(create,line,6);
            }
            var colors=Section("Paleta preferida");
            var palette=new WrapPanel();colors.Children.Add(palette);
            var buttons=new Dictionary<string,Button>();
            mark=()=>{foreach(var pair in buttons)pair.Value.BorderThickness=new Thickness(0);foreach(var pair in buttons)pair.Value.Content=Text(pair.Key==opt.Palette?"✓":pair.Key==""?"Todas":"",14,
                new[]{"#FFFFFF","#CCCCCC","#FFCC33","#66CCCC","#77CC33"}.Contains(pair.Key)?Base:Ink,true);};
            foreach(var hex in new[]{"","#000000","#424153","#999999","#CCCCCC","#FFFFFF","#660000","#CC3333","#EA4C88","#993399","#663399","#333399","#0066CC","#0099CC","#66CCCC","#77CC33","#336600","#FFCC33","#FF6600","#996633"}){
                var b=Btn("",()=>{opt.Palette=hex;mark();},"",false,hex==""?"#484F56":hex);b.Padding=new Thickness(0);b.Width=hex==""?70:38;
                b.ToolTip=hex==""?"Qualquer cor":hex;AutomationProperties.SetName(b,b.ToolTip.ToString());buttons[hex]=b;Add(palette,b,0,8,8);
            }
            mark();Add(colors,Text("Os pesos são relativos entre temas disponíveis. A paleta influencia a busca e a escolha entre imagens da reserva.",13,Muted),4);
            commit=()=>{
                if(!opt.Moods.Any(m=>m.Weight>0))throw new Exception("Ative pelo menos um tema.");
                if(name.Text.Trim()!=""){
                    if(opt.Mixes.Any(x=>String.Equals(x.Name,name.Text.Trim(),StringComparison.OrdinalIgnoreCase)) &&
                        MessageBox.Show(this,"Substituir os pesos da mistura “"+name.Text.Trim()+"”?","Wallpaper Mood",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)
                        throw new ArgumentException("Escolha outro nome ou deixe o campo em branco.");
                    opt.SaveMix(name.Text);
                }
            };
        }else if(page==5) {
            var online=Section("Sites");
            var wall=Check(online,"Wallhaven",opt.Wall,"Busca por Mood, resolução, tags e cores. A página original identifica quem enviou a imagem.");
            var safe=Check(online,"Somente conteúdo seguro (SFW)",opt.Safe,"Usa a classificação do Wallhaven. Desmarcar inclui imagens da categoria Sketchy.");
            var bing=Check(online,"Bing • Imagens do dia",opt.Bing,"Apenas fotos liberadas para papel de parede. Entram como variedade extra, sem tema fixo.");
            var alpha=Check(online,"Wallpaper Abyss • Alpha Coders",opt.Alpha,"Sem chave, usa a seleção pública mais bem avaliada. A busca por Mood exige uma chave pessoal.");
            var key=new PasswordBox{Background=Paint(Base),Foreground=Paint(Ink),CaretBrush=Paint(Accent),Padding=new Thickness(9),Margin=Space(0,0,0,9)};
            AutomationProperties.SetName(key,"Chave opcional do Alpha Coders");
            Field(online,opt.ProtectedKey==""?"Chave opcional":"Chave salva • deixe em branco para manter",Pair(key,Btn("Obter chave",()=>Desktop.Open("https://api.alphacoders.com/api/instructions"),"\uE8A7",false,Base)),"A chave fica protegida pelo Windows na sua conta.");
            var clear=Check(online,"Remover a chave salva",false);if(opt.ProtectedKey=="")clear.Visibility=Visibility.Collapsed;
            var offline=Section("Neste computador");
            var local=Check(offline,"Usar uma pasta local",opt.Local,"JPG e PNG da pasta selecionada, sem subpastas ou classificação automática de conteúdo.");
            var folder=Input(opt.Folder,"Caminho da pasta");
            var browse=Btn("Procurar",()=>{
                using(var dialog=new Dialogs.FolderBrowserDialog{Description="Pasta de imagens",SelectedPath=folder.Text})
                if(dialog.ShowDialog()==Dialogs.DialogResult.OK){folder.Text=dialog.SelectedPath;local.IsChecked=true;}
            },"\uE8B7");
            Add(offline,Pair(folder,browse));
            var exclusions=Section("Temas bloqueados");
            var block=Input(opt.Blocked,"Termos bloqueados");
            Field(exclusions,"Palavras separadas por vírgula",block,"Compara tags, nomes e legendas disponíveis. Use também termos em inglês, como spider, horror.");
            commit=()=>{
                opt.Wall=wall.IsChecked==true;opt.Bing=bing.IsChecked==true;opt.Local=local.IsChecked==true;opt.Safe=safe.IsChecked==true;
                opt.Folder=folder.Text.Trim();opt.Blocked=block.Text.Trim();
                opt.Alpha=alpha.IsChecked==true;
                if(clear.IsChecked==true)opt.ProtectedKey="";
                else if(key.Password.Trim()!="")opt.ProtectedKey=Sources.Protect(key.Password.Trim());
                if(!opt.Wall && !opt.Bing && !opt.Local && !opt.Alpha)throw new Exception("Selecione ao menos uma fonte.");
                if(opt.Local){
                    if(!Directory.Exists(opt.Folder))throw new Exception("Selecione uma pasta local válida.");
                    opt.Folder=new DirectoryInfo(opt.Folder).FullName;
                    if(opt.Folder.Equals(store.Cache,StringComparison.OrdinalIgnoreCase))throw new Exception("Escolha uma pasta diferente da reserva.");
                }
            };
        }else{
            var auto=Section("Automação");
            var login=Check(auto,"Trocar ao entrar no Windows",Desktop.Startup,"Inicia em segundo plano e aplica uma nova imagem.");
            var minimize=Check(auto,"Minimizar para a bandeja do sistema",opt.MinimizeToTray,
                "Ao minimizar, o app sai da barra de tarefas. Para reabrir, clique duas vezes no ícone perto do relógio.");
            var cadencia=Check(auto,"Permitir controle pelo Cadência",opt.Cadencia,
                "O tablet pareado pode ver prévias da reserva, dos favoritos e das imagens atuais, trocar o fundo e marcar favoritos.");
            var times=Input(opt.Times,"Horários de troca");
            Field(auto,"Horários extras",times,"Use o formato 08:00, 14:30, 20:00. Deixe em branco para trocar só ao entrar ou manualmente.");
            var displays=Section("Telas e qualidade");
            var different=Check(displays,"Uma imagem diferente por monitor",opt.Different,String.Join("     ",screens.Select((d,i)=>"Tela "+(i+1)+"  ·  "+d.W+" × "+d.H)));
            var combo=new ComboBox{ItemsSource=new[]{"Auto","Full HD","QHD","4K","8K"},SelectedItem=opt.Quality,FontSize=15,MinHeight=35,Padding=new Thickness(9,6,9,6)};
            AutomationProperties.SetName(combo,"Resolução mínima");
            Field(displays,"Resolução mínima",combo,"Auto acompanha a tela. QHD corresponde a 2560 × 1440. A proporção mais próxima tem preferência.");
            var learning=Section("Seleção inteligente");
            var learn=Check(learning,"Aprender com favoritos e descartes",opt.Learn,"O cálculo de afinidade por tema e cor acontece neste computador.");
            var smart=Check(learning,"Considerar horário, dia da semana e estação",opt.Smart);
            var south=Check(learning,"Usar as estações do hemisfério sul",opt.South);
            var city=Input(opt.City,"Cidade para o clima");
            Field(learning,"Clima por cidade (opcional)",city,"Com o contexto ativado, a cidade e suas coordenadas são consultadas no Open-Meteo a cada hora. Deixe vazio para desligar.");
            Add(learning,Btn("Dados meteorológicos por Open-Meteo",()=>Desktop.Open("https://open-meteo.com/"),"\uE8A7",false,Base));
            var archive=Section("Armazenamento");
            Add(archive,Text("A reserva mantém até 10 imagens. Os favoritos e as últimas 60 imagens não favoritas ficam no disco. O registro de uso evita repetições.",14,Muted),0,12);
            Add(archive,Btn("Abrir pasta de imagens",()=>Process.Start("explorer.exe","\""+store.Cache+"\""),"\uE8B7"));
            commit=()=>{
                Options.Schedule(times.Text);
                opt.MinimizeToTray=minimize.IsChecked==true;
                opt.Cadencia=cadencia.IsChecked==true;
                opt.Times=times.Text.Trim();opt.Quality=(string)combo.SelectedItem;opt.Different=different.IsChecked==true;
                opt.Learn=learn.IsChecked==true;opt.Smart=smart.IsChecked==true;opt.South=south.IsChecked==true;opt.City=city.Text.Trim();
                if(login.IsChecked!=Desktop.Startup)Desktop.Startup=login.IsChecked==true;
            };
        }
        var buttonsRow=Row();Add(buttonsRow,Btn("Salvar alterações",save,"\uE73E",true),0,0,10);
        Add(buttonsRow,Btn("Cancelar",()=>{if(page==2)ClearDraft();Navigate(0);}));Add(body,buttonsRow,3,12);
    }
}
}
