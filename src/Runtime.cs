using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;
using System.Text;
using System.Threading;
internal enum TrainerMode { Off=0, FurrVI=4 }
internal sealed class RuntimeRelease {
    internal readonly string Project, Tag, Commit;
    internal RuntimeRelease(string project,string tag,string commit){Project=project; Tag=tag; Commit=commit;}
}
internal static class Runtime {
    internal const string Darner="Darner", ReVictory="ReVIctory", Xsemu="XSEmu", Americas="AmericasLauncher";
    internal const string NvidiaProfile="VIctory-NVIDIA";
    internal static readonly string[] Projects=Build.Releases.Select(r=>r.Project).ToArray();
    internal static bool HasSettingsPanel(string id){return id==ReVictory || id==Americas || id==Xsemu;}
    internal static string ProfileFor(string id){return id==Darner ? NvidiaProfile : id;}
    internal static RuntimeRelease Release(string id){return Array.Find(Build.Releases,r=>r.Project==id);}
    internal static string ProjectName(string id){
        var r=Release(id);return r==null?id:(id==Americas?"Americas Launcher":id)+" "+r.Tag;
    }
    internal static string Home { get{return DataLocation.Current;} }
    internal static TrainerMode[] Modes(string id){
        if(Release(id)==null)throw new ArgumentException("未知运行项目。");
        return id==Xsemu ? new[]{TrainerMode.Off} : new[]{TrainerMode.Off,TrainerMode.FurrVI};
    }
    internal static string PathUnder(string root,string entry){
        var path=Path.GetFullPath(Path.Combine(root,entry));
        if(!path.StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(entry);
        return path;
    }
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
    internal static string Prepare(string home){
        var root=Path.Combine(home,"versions");Directory.CreateDirectory(root);
        var dest=Path.Combine(root,Build.Id);
        using(var mutex=new Mutex(false,@"Local\PortPilot-"+Build.Id)){
            try{if(!mutex.WaitOne(TimeSpan.FromMinutes(10)))throw new IOException("另一个启动器正在解包，请稍后再试。");}catch(AbandonedMutexException){}
            try{
                if(File.Exists(Path.Combine(dest,".complete")))return dest;
                string temp=Path.Combine(root,"unpack-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
                try{
                    using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                    using(var zip=new ZipArchive(input,ZipArchiveMode.Read))
                    using(var reader=new StreamReader(zip.GetEntry("files.sha256").Open(),Encoding.UTF8)){
                        string line;
                        while((line=reader.ReadLine())!=null){
                            var name=line.Substring(66);var file=PathUnder(temp,name);
                            Directory.CreateDirectory(Path.GetDirectoryName(file));
                            using(var hash=SHA256.Create())
                            using(var from=zip.GetEntry(name).Open())
                            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
                            using(var check=new CryptoStream(output,hash,CryptoStreamMode.Write)){
                                from.CopyTo(check);check.FlushFinalBlock();
                                if(Hex(hash.Hash)!=line.Substring(0,64))throw new InvalidDataException("校验失败 "+name);
                            }
                        }
                    }
                    OfflineRuntimes.InstallAppLocalFiles(temp);
                    File.WriteAllText(Path.Combine(temp,".complete"),Build.Id);
                    Directory.Move(temp,dest);return dest;
                }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
            }finally{mutex.ReleaseMutex();}
        }
    }
    internal static string Quote(string value){var s=new StringBuilder("\"");int slash=0;foreach(char c in value){if(c=='\\'){slash++;continue;}if(c=='"'){s.Append('\\',2*slash+1);s.Append(c);}else{s.Append('\\',slash);s.Append(c);}slash=0;}return s.Append('\\',2*slash).Append('"').ToString();}
    internal static string NewLaunchLog(string id,TrainerMode mode,string home,string tempRoot=null){
        string name="PortPilot-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")+".log";
        foreach(bool useTemp in new[]{false,true}){
            try{
                string root=useTemp ? Path.Combine(tempRoot ?? Path.GetTempPath(),"PortPilot") : home;
                string dir=Path.Combine(root,"profiles",ProfileFor(id),"logs");
                Directory.CreateDirectory(dir);
                string file=Path.Combine(dir,name);
                using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(true)))
                    writer.WriteLine("项目 "+id+"    修改器 "+mode);
                return file;
            }catch(IOException){} catch(UnauthorizedAccessException){} catch(System.Security.SecurityException){} catch(ArgumentException){}
        }
        return null;
    }
    internal static void AppendLog(string file,string message){
        if(String.IsNullOrEmpty(file))return;
        try { File.AppendAllText(file,DateTime.Now.ToString("HH:mm:ss")+"  "+message+Environment.NewLine); }
        catch(IOException){} catch(UnauthorizedAccessException){} catch(System.Security.SecurityException){}
    }
    internal static bool IsPatched(TrainerMode mode) { return mode==TrainerMode.FurrVI; }
    internal static string GameFor(string original,TrainerMode mode) {
        return IsPatched(mode) ? Path.ChangeExtension(original,ViperCopy.Extension) : original;
    }
    internal static string Executable(string root,string id) {
        if(id==Darner)return Path.Combine(root,id,"darner.exe");
        if(id==ReVictory)return Path.Combine(root,id,"victory.exe");
        if(id==Xsemu)return Path.Combine(root,id,@"XSEmuLauncher\bin\XSEmuLauncher.exe");
        if(id==Americas)return Path.Combine(root,id,"AmericasLauncher.exe");
        throw new ArgumentException("未知运行项目："+id);
    }
    internal static ProcessStartInfo Plan(string root,string id,string original,TrainerMode mode,string home) {
        if(!Modes(id).Contains(mode))throw new ArgumentException("所选项目无法从 Kim 指定修改器副本。");
        string engine=Executable(root,id);
        string game=String.IsNullOrEmpty(original) ? "" : GameFor(original,mode);
        string profile=Path.Combine(home,"profiles",ProfileFor(id));
        var plan=new ProcessStartInfo(engine,id==Darner?"play "+Quote(game):"") {
            WorkingDirectory=Path.GetDirectoryName(engine),UseShellExecute=false
        };
        var env=plan.EnvironmentVariables;
        string dxc=Path.Combine(root,"dxc");
        env["PATH"]=Path.Combine(root,"crt")+";"+dxc+";"+env["PATH"];
        env["VICTORY_DXIL"]=Path.Combine(dxc,"dxil.dll");
        env["VICTORY_PC_DXC"]=Path.Combine(dxc,"dxc.exe");
        env["VICTORY_HOME"]=profile;
        env["VICTORY_CACHE_DIR"]=Path.Combine(profile,"cache");
        env["VICTORY_DATA_DIR"]=Path.Combine(profile,"data");
        if (!String.IsNullOrEmpty(game)) env["VICTORY_GAME_DIR"]=Path.GetDirectoryName(game);
        OfflineRuntimes.Configure(plan,root);
        foreach (string key in new[]{"HOME","CACHE_DIR","DATA_DIR","GAME_DIR","DXIL","PC_DXC","STREAMLINE_DIR","FIDELITYFX_DIR"}) {
            string value=env["VICTORY_"+key]; if(!String.IsNullOrEmpty(value)) env["DARNER_"+key]=value;
        }
        if(id==ReVictory)env["LOCALAPPDATA"]=Path.Combine(profile,"local");
        if(id==Americas)env["DOTNET_BUNDLE_EXTRACT_BASE_DIR"]=Path.Combine(profile,"dotnet");
        if(id==Xsemu) {
            env["XSEMU_LAUNCHER_DATA"]=Path.Combine(profile,"launcher");
            env["XSEMU_RUNNERS_DIR"]=Path.Combine(profile,"runners");
            env["XCL_DATA_ROOT"]=Path.Combine(profile,"data");
            env["XCL_DXIL_CACHE"]=Path.Combine(profile,"cache");
        }
        return plan;
    }
    internal static Process Start(string root,string id,string original,TrainerMode mode,string home,string log,Action<string> selectedSave) {
        if(!GameLocation.IsGame(original) && (mode==TrainerMode.FurrVI || !HasSettingsPanel(id)))
            throw new FileNotFoundException("请选择原始 game_scarlett_master.exe。");
        string game=GameLocation.IsGame(original) ? Path.GetFullPath(original) : null;
        if(id==Darner)ImportDarnerPreferences(home);
        string profile=Path.Combine(home,"profiles",ProfileFor(id));
        var p=Plan(root,id,game,mode,home);
        if(IsPatched(mode)) {
            ViperCopy.Prepare(root,game);
            if(id==Darner || id==Americas) DarnerPicture.Configure(p,profile,log);
        }
        string native=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string data=p.EnvironmentVariables["VICTORY_DATA_DIR"];
        if(game!=null && id!=Xsemu) {
            var save=SaveLibrary.Prepare(home,ProfileFor(id),game,data,msg=>AppendLog(log,msg),DataLocation.Previous);
            if(save!=null){data=save.Root;selectedSave(save.Summary);}
        }
        p.EnvironmentVariables["VICTORY_DATA_DIR"]=data;
        p.EnvironmentVariables["DARNER_DATA_DIR"]=data;
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(p.EnvironmentVariables["VICTORY_CACHE_DIR"]);
        if(HasSettingsPanel(id))NativePanels.Configure(root,id,p,profile,game==null?null:GameFor(game,mode),native,IsPatched(mode));
        p.EnvironmentVariables["PORTPILOT_LAUNCH_LOG"]=log??"";
        AppendLog(log,"Kim "+Build.VersionTag+" · "+ProjectName(id)+" · "+mode);
        AppendLog(log,"运行目录 "+home+" · 存档 "+data);
        AppendLog(log,p.FileName+" "+p.Arguments);
        if(IsPatched(mode))AppendLog(log,"FurrVI 中文菜单 · F4 → 玩家 → 切换模型 → 曼迪");
        return Process.Start(p);
    }


    internal static void ImportDarnerPreferences(string home,string nativeDirectory=null,string[] olderHomes=null) {
        string dir = Path.Combine(home,"profiles",NvidiaProfile);
        string target = Path.Combine(dir,"darner-settings.txt");
        if (File.Exists(target)) return;
        string native = Path.Combine(nativeDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"darner"),"darner-settings.txt");
        var recent = (olderHomes ?? DataLocation.Previous)
            .Select(folder => Path.Combine(folder,"profiles",NvidiaProfile,"darner-settings.txt"))
            .Where(file => File.Exists(file) && !String.Equals(file,target,StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if (recent != null) native = recent;
        string previous = Path.Combine(dir,"victory-settings.txt");
        if (!File.Exists(native) && !File.Exists(previous)) return;
        Directory.CreateDirectory(dir);
        string temp = Path.Combine(dir,"darner-prefs-"+Guid.NewGuid().ToString("N")+".tmp");
        try {
            if (File.Exists(native)) File.Copy(native,temp);
            else {
                var settings = File.ReadAllLines(previous).Where(l => l.IndexOf('=')>0 &&
                    (l.StartsWith("VICTORY_MENU_",StringComparison.Ordinal) || l.StartsWith("VICTORY_PAD_",StringComparison.Ordinal)
                    || l.StartsWith("VICTORY_MOUSE_",StringComparison.Ordinal) || l.StartsWith("VICTORY_KBM_",StringComparison.Ordinal)))
                    .Select(l => "DARNER_"+l.Substring(8)).ToArray();
                if (settings.Length==0) return;
                File.WriteAllLines(temp,settings,new UTF8Encoding(false));
            }
            try { File.Move(temp,target); } catch(IOException) { if(!File.Exists(target))throw; }
        } finally { if(File.Exists(temp))File.Delete(temp); }
    }
}
