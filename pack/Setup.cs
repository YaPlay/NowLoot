using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;

class Setup {
    static void Link(string root,string file,string label){
        var shellType=Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell=Activator.CreateInstance(shellType);
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),label+".lnk");
        dynamic link=shell.CreateShortcut(path);
        link.TargetPath=Path.Combine(root,file);
        link.WorkingDirectory=root;
        link.Save();
    }
    [STAThread] static int Main(string[] args){
        bool test=args.Length==1&&args[0]=="--test";
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NowLoot");
        if(test)root=Path.Combine(Path.GetTempPath(),"NowLoot-test-"+Guid.NewGuid());
        var current=Path.Combine(root,"current");
        var previous=Path.Combine(root,"previous");
        var stage=Path.Combine(root,"stage-"+Guid.NewGuid());
        bool ru=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
        if(!test&&MessageBox.Show((ru?"Закройте NowLoot. Установить в ":"Close NowLoot. Install to ")+current+"?","NowLoot",MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
        try{
            Directory.CreateDirectory(stage);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("portable"))
            using(var archive=new ZipArchive(stream)){
                foreach(var entry in archive.Entries){
                    if(entry.Name!=entry.FullName||entry.Name.Contains(":"))throw new InvalidDataException();
                    entry.ExtractToFile(Path.Combine(stage,entry.Name));
                }
            }
            if(!File.Exists(Path.Combine(stage,"NowLoot.exe")))throw new InvalidDataException();
            if(test){
                Directory.CreateDirectory(current);
                File.WriteAllText(Path.Combine(current,"NowLoot.exe"),"old");
            }
            if(Directory.Exists(previous))Directory.Move(previous,Path.Combine(root,"archive-"+Guid.NewGuid()));
            if(Directory.Exists(current))Directory.Move(current,previous);
            try{Directory.Move(stage,current);}
            catch{if(Directory.Exists(previous))Directory.Move(previous,current);throw;}
            if(test){
                if(File.ReadAllText(Path.Combine(previous,"NowLoot.exe"))!="old")return 2;
                Console.WriteLine(root);
                return 0;
            }
            Link(current,"NowLoot.exe","NowLoot");
            if(Directory.Exists(previous))Link(previous,"NowLoot.exe","NowLoot - Rollback");
            MessageBox.Show(ru?"Готово. Откройте NowLoot через меню Пуск.":"Installed. Open NowLoot from Start.","NowLoot");
            return 0;
        }catch(Exception e){
            if(!test)MessageBox.Show(e.Message,"NowLoot");
            else Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
