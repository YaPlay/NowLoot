using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;

class Setup {
    static bool ru=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
    static Form form;
    static Label message;
    static ProgressBar progress;
    static void Status(string text,int percent){
        if(form==null)return;
        message.Text=text; progress.Value=Math.Max(0,Math.Min(100,percent));
        Application.DoEvents();
    }
    static void Link(string root,string programs){
        Directory.CreateDirectory(programs);
        var shellType=Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell=Activator.CreateInstance(shellType);
        string path=Path.Combine(programs,"NowLoot.lnk");
        dynamic link=shell.CreateShortcut(path);
        link.TargetPath=Path.Combine(root,"NowLoot.exe");
        link.WorkingDirectory=root;
        link.Save();
        string old=Path.Combine(programs,"NowLoot - Rollback.lnk");
        if(File.Exists(old))File.Delete(old);
    }
    static void WaitForOld(int pid){
        if(pid<=0)return;
        try{
            using(var p=Process.GetProcessById(pid)){
                while(!p.WaitForExit(150)){
                    Application.DoEvents();
                }
            }
        }catch(ArgumentException){}
    }
    static void Install(string root,string programs,int pid,bool test,bool fail){
        string current=Path.Combine(root,"current"), previous=Path.Combine(root,"previous");
        string stage=Path.Combine(root,"stage-"+Guid.NewGuid().ToString("N"));
        bool moved=false, installed=false;
        Directory.CreateDirectory(root);
        try{
            Status(ru?"Распаковка обновления…":"Extracting update…",10);
            Directory.CreateDirectory(stage);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("portable"))
            using(var archive=new ZipArchive(stream)){
                int n=0;
                foreach(var entry in archive.Entries){
                    if(entry.Name!=entry.FullName||entry.Name.Contains(":")||entry.Name=="."||entry.Name=="..")throw new InvalidDataException();
                    entry.ExtractToFile(Path.Combine(stage,entry.Name));
                    Status(ru?"Распаковка обновления…":"Extracting update…",10+(++n*50/Math.Max(1,archive.Entries.Count)));
                }
            }
            if(!File.Exists(Path.Combine(stage,"NowLoot.exe")))throw new InvalidDataException("Missing NowLoot.exe");
            Status(ru?"Ожидание закрытия NowLoot…":"Waiting for NowLoot to close…",65);
            WaitForOld(pid);
            if(Directory.Exists(previous))Directory.Delete(previous,true);
            if(Directory.Exists(current)){Directory.Move(current,previous);moved=true;}
            if(fail)throw new IOException("Simulated installation failure");
            Directory.Move(stage,current); installed=true;
            Link(current,programs);
            if(!test){
                Status(ru?"Запуск NowLoot…":"Starting NowLoot…",90);
                var app=Process.Start(new ProcessStartInfo(Path.Combine(current,"NowLoot.exe")){WorkingDirectory=current,UseShellExecute=true});
                if(app==null)throw new IOException("Could not start NowLoot");
                if(app.WaitForExit(5000))throw new IOException("NowLoot exited during startup");
            }
            Status(ru?"Готово":"Done",100);
        }catch{
            if(installed&&Directory.Exists(current))Directory.Delete(current,true);
            if(moved&&Directory.Exists(previous)){
                Directory.Move(previous,current);
                try{Link(current,programs);}catch{}
            }
            if(!test&&File.Exists(Path.Combine(current,"NowLoot.exe")))try{
                WaitForOld(pid);
                Process.Start(new ProcessStartInfo(Path.Combine(current,"NowLoot.exe")){WorkingDirectory=current,UseShellExecute=true});
            }catch{}
            throw;
        }finally{
            if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
        }
    }
    [STAThread] static int Main(string[] args){
        bool test=Array.IndexOf(args,"--test")>=0, update=Array.IndexOf(args,"--update")>=0;
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NowLoot");
        if(test)root=Path.Combine(Path.GetTempPath(),"NowLoot-test-"+Guid.NewGuid());
        string programs=test?Path.Combine(root,"programs"):Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        int pid=0, idx=Array.IndexOf(args,"--wait-pid");
        if(idx>=0&&idx+1<args.Length)int.TryParse(args[idx+1],out pid);
        if(!test&&!update&&MessageBox.Show((ru?"Установить NowLoot?":"Install NowLoot?"),"NowLoot",MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
        var setupLock=new Mutex(false,"Local\\NowLootSetup");
        if(!setupLock.WaitOne(0)){setupLock.Dispose();return 1;}
        if(!test){
            Application.EnableVisualStyles();
            form=new Form{Text="NowLoot",Width=420,Height=140,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterScreen,ControlBox=false};
            message=new Label{Left=20,Top=15,Width=365,Height=25};
            progress=new ProgressBar{Left=20,Top=50,Width=365,Height=20};
            form.Controls.Add(message);form.Controls.Add(progress);form.Show();Application.DoEvents();
        }
        try{
            if(test){
                Install(root,programs,0,true,false);
                File.WriteAllText(Path.Combine(root,"data-test"),"settings");
                File.WriteAllText(Path.Combine(programs,"NowLoot - Rollback.lnk"),"old shortcut");
                Install(root,programs,0,true,false);
                if(!Directory.Exists(Path.Combine(root,"previous"))||File.ReadAllText(Path.Combine(root,"data-test"))!="settings")return 2;
                long size=new FileInfo(Path.Combine(root,"current","NowLoot.exe")).Length;
                try{Install(root,programs,0,true,true);return 3;}catch(IOException){}
                if(!File.Exists(Path.Combine(root,"current","NowLoot.exe"))||new FileInfo(Path.Combine(root,"current","NowLoot.exe")).Length!=size||File.ReadAllText(Path.Combine(root,"data-test"))!="settings"||Directory.GetFiles(programs,"*.lnk").Length!=1)return 4;
                return 0;
            }
            Install(root,programs,pid,false,false);
            return 0;
        }catch(Exception e){
            if(!test)MessageBox.Show((ru?"Обновление не удалось. Предыдущая версия восстановлена, если она была установлена.\n":"Update failed. The previous version was restored if one was installed.\n")+e.Message,"NowLoot");
            return 1;
        }finally{if(form!=null)form.Close();setupLock.ReleaseMutex();setupLock.Dispose();}
    }
}
