using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using Microsoft.Win32;

static class Setup {
    const string Name="Wallpaper Mood";
    static string Folder(Environment.SpecialFolder key){return Environment.GetFolderPath(key);}
    static readonly string root=Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),"Programs","WallpaperMood");
    static readonly string destination=Path.Combine(root,"WallpaperMood.exe");
    static readonly string start=Path.Combine(Folder(Environment.SpecialFolder.Programs),Name+".lnk");
    static readonly string login=Path.Combine(Folder(Environment.SpecialFolder.Startup),Name+".lnk");
    static void Shortcut(string file,string args){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(file);link.TargetPath=destination;link.WorkingDirectory=root;link.Arguments=args;link.IconLocation=destination+",0";link.Save();
    }
    static void Guard(){
        EventWaitHandle signal;
        if(EventWaitHandle.TryOpenExisting(@"Local\WallpaperMood_83D41524",out signal)){
            signal.Dispose();throw new IOException("Escolha Sair no ícone do Wallpaper Mood perto do relógio e tente novamente.");
        }
    }
    static void Install(bool startup,bool launch=true){
        Guard();Directory.CreateDirectory(root);
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("app"))
        using(var file=File.Create(destination+".new"))input.CopyTo(file);
        if(File.Exists(destination))File.Replace(destination+".new",destination,null);
        else File.Move(destination+".new",destination);
        Shortcut(start,"");
        if(startup)Shortcut(login,"--login");else File.Delete(login);
        if(launch)Process.Start(destination);
    }
    static void Uninstall(){
        Guard();File.Delete(login);File.Delete(start);File.Delete(destination);
        if(Directory.Exists(root) && Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root);
    }
    static Button ButtonFor(string text,int x,bool accent){
        var b=new Button{Text=text,Location=new Point(x,235),Size=new Size(144,42),FlatStyle=FlatStyle.Flat,BackColor=accent?Color.FromArgb(196,245,151):Color.FromArgb(54,58,64),ForeColor=accent?Color.Black:Color.White};
        b.FlatAppearance.BorderSize=0;return b;
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==1 && args[0]=="--install-login"){
            try{Install(true,false);}
            catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;}
            return;
        }
        Application.EnableVisualStyles();
        bool installed=File.Exists(destination);
        var form=new Form{Text=Name,Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),StartPosition=FormStartPosition.CenterScreen,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=Color.FromArgb(24,27,31),ForeColor=Color.White,
            Font=new Font("Segoe UI",10),ClientSize=new Size(548,302),AutoScaleMode=AutoScaleMode.Dpi};
        form.Controls.Add(new Label{Text=Name,Font=new Font("Segoe UI",21,FontStyle.Bold),Location=new Point(24,20),Size=new Size(480,48)});
        form.Controls.Add(new Label{Text="Instalação para sua conta do Windows, com atalho no menu Iniciar. A primeira imagem só será aplicada quando você escolher ou ao entrar novamente no Windows com a troca automática ativa.",Location=new Point(28,80),Size=new Size(494,88)});
        var automatic=new CheckBox{Text="Trocar o papel de parede ao entrar no Windows",Location=new Point(28,166),Size=new Size(490,40),Checked=!installed || File.Exists(login)};
        form.Controls.Add(automatic);
        var install=ButtonFor(installed?"Atualizar":"Instalar e abrir",374,true);
        install.Click+=(s,e)=>{try{Install(automatic.Checked);form.Close();}catch(Exception ex){MessageBox.Show(ex.Message,Name);}};
        var close=ButtonFor("Cancelar",220,false);close.Click+=(s,e)=>form.Close();
        form.Controls.Add(install);form.Controls.Add(close);form.CancelButton=close;
        if(installed){
            var remove=ButtonFor("Desinstalar",26,false);
            remove.Click+=(s,e)=>{
                if(MessageBox.Show("Remover o aplicativo e os atalhos? As preferências, o histórico e as imagens serão mantidos.",Name,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                try{Uninstall();form.Close();}catch(Exception ex){MessageBox.Show(ex.Message,Name);}
            };
            form.Controls.Add(remove);
        }
        Application.Run(form);
    }
}
