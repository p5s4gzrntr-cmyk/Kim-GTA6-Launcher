using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;
using System.Text;
using System.Threading;
internal enum TrainerMode { Off=0, ScriptHook=1, VIper=2, ProjectMandy=3 }
internal sealed class RuntimeRelease {
    internal readonly string Project, Tag, Commit;
    internal RuntimeRelease(string project,string tag,string commit){Project=project; Tag=tag; Commit=commit;}
}
internal static class Runtime {
    internal const string NvidiaProfile="VIctory-NVIDIA";
    internal static readonly string[] Projects=Build.Releases.Select(r=>r.Project).ToArray();
    internal const string Hydra="VIctory-Hydra", Broadside="Broadside-RT";
    internal static bool UsesReleaseScript(string id){return id==Hydra;}
    internal const string Foxhound="Foxhound";
    internal static bool HasSettingsPanel(string id){return id==AmdProfile || id==Foxhound;}
    internal const string AmdProfile="VIctory-AMD";
    internal const string Darner = "Darner";
    internal const string DexNom = "DexNom-RayTime";
    internal const string Xen = "RAZDA4A-XEN";
    internal static bool IsNvidia(string id){return id==NvidiaProfile;}
    internal static string ProfileFor(string id){return IsNvidia(id) || id==Darner ? NvidiaProfile : id;}
    internal static RuntimeRelease Release(string id){return Array.Find(Build.Releases,r=>r.Project==id);}
    internal static string ProjectName(string id){
        var release=Release(id);
        if(release==null)return id;
        if(id==Darner)return "N 卡 · Darner "+release.Tag+"（原 VIctory-NVIDIA）";
        if(IsNvidia(id))return "N 卡 · VIctory-NVIDIA "+release.Tag.TrimStart('v');
        if(id==Foxhound)return "Foxhound "+release.Tag;
        if(id==Hydra)return "N / A 卡 · VIctory-Hydra 16.1";
        if(id==AmdProfile)return "AMD · jaxe "+release.Tag.TrimStart('v');
        if(id==Xen)return "AMD · RAZDA4A ENGINE "+release.Tag;
        return "AMD · "+id+" "+release.Tag.TrimStart('v');
    }
    internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PortPilot");
    internal static TrainerMode[] Modes(string id){
        if(Release(id)==null)throw new ArgumentException("未知的运行版本。");
        var options = new[]{TrainerMode.Off,TrainerMode.VIper};
        return MandyAddon.Supports(id) ? options.Concat(new[]{TrainerMode.ProjectMandy}).ToArray() : options;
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
    internal static void ApplyLaunchLog(ProcessStartInfo start,string id,string log){
        // The matching local host can also start with a redirected or unavailable log.
        if(id==Xen){
            if(!String.IsNullOrEmpty(log)){
                start.EnvironmentVariables["VICTORY_LOG_FILE"]=Path.ChangeExtension(log,"amd.log");
                start.EnvironmentVariables["VICTORY_FRAME_TIMES_FILE"]=Path.ChangeExtension(log,"frames.csv");
            }
        } else if(IsNvidia(id) && Path.GetFileName(start.FileName)=="victory.exe"){
            string usual=Path.Combine(start.EnvironmentVariables["VICTORY_HOME"],"logs");
            if(log==null || !String.Equals(Path.GetDirectoryName(log),usual,StringComparison.OrdinalIgnoreCase))
                start.FileName=Path.Combine(Path.GetDirectoryName(start.FileName),"victory-trainer.exe");
        }
        start.EnvironmentVariables["PORTPILOT_LAUNCH_LOG"]=log ?? String.Empty;
    }
    internal static ProcessStartInfo Plan(string root,string id,string game,TrainerMode mod,Hardware hw,string home,string scriptHookHome=null,string deployment=null){
        if(!Modes(id).Contains(mod))throw new ArgumentException("此项目不支持所选菜单。");
        if(mod==TrainerMode.ProjectMandy)return MandyAddon.Plan(root,id,game,hw,home,scriptHookHome);
        if(id==Foxhound){var fox=FoxhoundPanel.Plan(root,deployment,game,mod);OfflineRuntimes.Configure(fox,root);return fox;}
        if(id==AmdProfile){var amd=AmdPanel.Plan(root,deployment,game,mod,home);OfflineRuntimes.Configure(amd,root);return amd;}
        string runner = id==Xen ? "RAZDA4A_XEN.exe" : id==Darner ? "darner.exe" : "victory.exe";
        if(IsNvidia(id) && mod!=TrainerMode.Off)runner="victory-trainer.exe";
        var engine=PathUnder(root,id+"/"+runner);
        var dir=Path.GetDirectoryName(game);
        if(mod==TrainerMode.VIper)game=Path.ChangeExtension(game,ViperCopy.Extension);
        string args="play "+Quote(game);
        if(IsNvidia(id) && mod==TrainerMode.VIper)args+=" --series-s --dlss off --framegen 2 --fg-type dlss";
        var p=new ProcessStartInfo(engine,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(engine)};
        var env=p.EnvironmentVariables;
        foreach(var key in env.Keys.Cast<string>().Where(k=>k.StartsWith("VICTORY_",StringComparison.OrdinalIgnoreCase)||k.StartsWith("PORTPILOT_",StringComparison.OrdinalIgnoreCase)).ToArray())env.Remove(key);
        foreach(string key in new[]{"VICTORY_STREAMLINE_DIR","VICTORY_FIDELITYFX_DIR"}){
            string sdk=Environment.GetEnvironmentVariable(key);if(!String.IsNullOrEmpty(sdk)&&Path.IsPathRooted(sdk)&&Directory.Exists(sdk))env[key]=sdk;
        }
        string dx=Path.Combine(root,"dxc");
        env["PATH"]=Path.Combine(root,"crt")+";"+dx+";"+env["PATH"];
        env["VICTORY_DXIL"]=Path.Combine(dx,"dxil.dll");
        env["VICTORY_PC_DXC"]=Path.Combine(dx,"dxc.exe");
        string profile=Path.Combine(home,"profiles",ProfileFor(id));
        env["VICTORY_HOME"]=profile;env["VICTORY_CACHE_DIR"]=Path.Combine(profile,"cache");env["VICTORY_DATA_DIR"]=Path.Combine(profile,"data");env["VICTORY_GAME_DIR"]=dir;
        if(UsesReleaseScript(id)){
            bool lowMemory=id==Hydra && hw.Video>0 && hw.Video<=4UL*1024*1024*1024;
            string script=lowMemory?"kim-play-4gb.cmd":"kim-play.cmd";
            p.FileName=Path.Combine(Environment.SystemDirectory,"cmd.exe");
            p.Arguments=@"/d /v:off /c .\"+script;
            p.CreateNoWindow=id==Hydra;
            env["KIM_GAME_TITLE"]=game;
            if(id==Hydra){
                env["VICTORY_RUNNER"]=engine;
                env["VICTORY_MENU_FILE"]=Path.Combine(profile,"victory-settings.txt");
                string fsr=Path.Combine(root,AmdProfile,"fidelityfx");
                if(env["VICTORY_FIDELITYFX_DIR"]==null && File.Exists(Path.Combine(fsr,"amd_fidelityfx_framegeneration_dx12.dll")))env["VICTORY_FIDELITYFX_DIR"]=fsr;
            }
        }
        if(id==Xen)AmdRuntime.ConfigureRanked(p,id,game,hw);
        OfflineRuntimes.Configure(p,root);
        if (id == Darner) {
            foreach (string key in new[] {"HOME","CACHE_DIR","DATA_DIR","GAME_DIR","DXIL","PC_DXC","STREAMLINE_DIR","FIDELITYFX_DIR"})
                env["DARNER_"+key] = env["VICTORY_"+key];
            // Darner's documented opt-in applies only to the copy created by VIper.
            if (mod == TrainerMode.VIper) env["DARNER_ALLOW_MODDED"]="1";
            else env.Remove("DARNER_ALLOW_MODDED");
        }
        return p;
    }
    internal static Process Start(string root,string id,string game,TrainerMode mod,Hardware hw,string logFile,Action<string> selectedSave,string scriptHookHome,string deployment=null){
        if(id==Darner)ImportDarnerPreferences(Home);
        if(mod==TrainerMode.ProjectMandy)return MandyAddon.Start(root,id,game,hw,Home,logFile,selectedSave,deployment,scriptHookHome);
        if(HasSettingsPanel(id)){
            if(id==Foxhound){
                string ini=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"foxhound","launcher.ini");
                game=FoxhoundPanel.ResolveGame(game,mod,ini);
            }
            var panel=Plan(root,id,game,mod,hw,Home,scriptHookHome,deployment);
            if(id==Foxhound)FoxhoundPanel.UseBundledStreamline(panel,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"foxhound","launcher.ini"),logFile);
            if(id==Foxhound && mod==TrainerMode.VIper)PrepareViper(root,game);
            AppendLog(logFile,"打开 "+id+" 项目设置 · "+panel.WorkingDirectory);
            return Process.Start(panel);
        }
        if(!File.Exists(game)||!Path.GetFileName(game).Equals("game_scarlett_master.exe",StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException("请选择游戏目录中的 game_scarlett_master.exe。");
        var p=Plan(root,id,Path.GetFullPath(game),mod,hw,Home,scriptHookHome);
        var save=SaveLibrary.Prepare(Home,ProfileFor(id),Path.GetFullPath(game),p.EnvironmentVariables["VICTORY_DATA_DIR"],s=>AppendLog(logFile,s));
        if(save!=null){
            p.EnvironmentVariables["VICTORY_DATA_DIR"]=save.Root;
            if(id==Darner)p.EnvironmentVariables["DARNER_DATA_DIR"]=save.Root;
            selectedSave(save.Summary);
        }
        ApplyLaunchLog(p,id,logFile);
        AppendLog(logFile,"启动器 "+Build.VersionTag+"  ·  组件 "+Build.Id+"  ·  "+hw.Gpu);
        AppendLog(logFile,p.FileName+" "+p.Arguments);
        var release=Release(id);
        AppendLog(logFile,ProfileFor(id)+" "+release.Tag+" · "+release.Commit);
        if(mod==TrainerMode.VIper)AppendLog(logFile,IsNvidia(id)
            ? "VIper 从 F1 读取输出分辨率、DLSS 模式和 NVIDIA 帧生成倍数。"
            : "使用所选运行器打开 VIper 游戏副本，进游戏后按 F4 打开中文菜单。");
        foreach(var key in new[]{"VICTORY_CACHE_DIR","VICTORY_DATA_DIR"})Directory.CreateDirectory(p.EnvironmentVariables[key]);
        if(mod==TrainerMode.VIper)PrepareViper(root,game);
        return Process.Start(p);
    }
    internal static void PrepareViper(string root,string game) { ViperCopy.Prepare(root,game); }

    internal static void ImportDarnerPreferences(string home,string nativeDirectory=null) {
        string dir = Path.Combine(home,"profiles",NvidiaProfile);
        string target = Path.Combine(dir,"darner-settings.txt");
        if (File.Exists(target)) return;
        string native = Path.Combine(nativeDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"darner"),"darner-settings.txt");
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
