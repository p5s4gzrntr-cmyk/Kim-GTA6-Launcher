using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Linq;
using System.Text;
using System.Threading;
internal enum TrainerMode { Off=0, ScriptHook=1, VIper=2 }
internal sealed class RuntimeRelease {
    internal readonly string Project, Tag, Commit;
    internal RuntimeRelease(string project,string tag,string commit){Project=project; Tag=tag; Commit=commit;}
}
internal static class Runtime {
    internal const string NvidiaProfile="VIctory-NVIDIA";
    internal static readonly string[] Projects=Build.Releases.Select(r=>r.Project).ToArray();
    internal const string Hydra="VIctory-Hydra", Broadside="Broadside-RT";
    internal static bool UsesReleaseScript(string id){return id==Hydra || id==Broadside;}
    internal const string Foxhound="Foxhound";
    internal static bool HasSettingsPanel(string id){return id==AmdProfile || id==Foxhound;}
    internal const string AmdProfile="VIctory-AMD";
    internal const string NvidiaCurrent = "VIctory-NVIDIA-11.30.03";
    internal const string DexNom = "DexNom-RayTime";
    internal const string Xen = "RAZDA4A-XEN";
    internal static bool IsNvidia(string id){return id==NvidiaProfile || id==NvidiaCurrent;}
    internal static string ProfileFor(string id){return IsNvidia(id)?NvidiaProfile:id;}
    internal static RuntimeRelease Release(string id){return Array.Find(Build.Releases,r=>r.Project==id);}
    internal static string ProjectName(string id){
        var release=Release(id);
        if(release==null)return id;
        if(IsNvidia(id))return "N 卡 · VIctory-NVIDIA "+release.Tag.TrimStart('v');
        if(id==Foxhound)return "Foxhound "+release.Tag;
        if(id==Hydra)return "N / A 卡 · VIctory-Hydra 16.1";
        if(id==Broadside)return "N 卡 · Broadside-RT test 14";
        if(id==AmdProfile)return "AMD · jaxe "+release.Tag.TrimStart('v');
        if(id==Xen)return "AMD · RAZDA4A ENGINE "+release.Tag;
        if(id==DexNom)return "AMD · DexNom "+release.Tag;
        return "AMD · "+id+" "+release.Tag.TrimStart('v');
    }
    internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PortPilot");
    internal static TrainerMode[] Modes(string id){
        if(Release(id)==null)throw new ArgumentException("未知的运行版本。");
        return IsNvidia(id) ? new[]{TrainerMode.Off,TrainerMode.ScriptHook,TrainerMode.VIper} : new[]{TrainerMode.Off,TrainerMode.VIper};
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
    internal static bool HasScriptHook(string home){
        if(String.IsNullOrWhiteSpace(home)||!Path.IsPathRooted(home))return false;
        var folder=Path.Combine(home,"shvi");
        return File.Exists(Path.Combine(folder,"shvi_core.dll")) &&
            File.Exists(Path.Combine(folder,"plugins","trainer.asi"));
    }
    internal static string ResolveScriptHook(string folder){
        if(String.IsNullOrWhiteSpace(folder))return null;
        var full=Path.GetFullPath(folder);
        if(HasScriptHook(full))return full;
        var parent=Directory.GetParent(full);
        return parent!=null && String.Equals(Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar)),"shvi",StringComparison.OrdinalIgnoreCase)
            && HasScriptHook(parent.FullName)?parent.FullName:null;
    }
    internal static ProcessStartInfo Plan(string root,string id,string game,TrainerMode mod,Hardware hw,string home,string scriptHookHome=null,string deployment=null){
        if(!Modes(id).Contains(mod))throw new ArgumentException("此项目不支持所选菜单。");
        if(id==Foxhound)return FoxhoundPanel.Plan(root,deployment,game,mod);
        if(id==AmdProfile)return AmdPanel.Plan(root,deployment,game,mod,home);
        string runner = id==Xen ? "RAZDA4A_XEN.exe" : "victory.exe";
        if(IsNvidia(id) && mod!=TrainerMode.Off)runner="victory-trainer.exe";
        var engine=PathUnder(root,id+"/"+runner);
        var dir=Path.GetDirectoryName(game);
        if(mod==TrainerMode.VIper)game=Path.ChangeExtension(game,".kim-zh.viper");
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
            if(id==Broadside && mod==TrainerMode.VIper)env["VICTORY_ALLOW_MODDED"]="1";
            if(id==Hydra){
                env["VICTORY_RUNNER"]=engine;
                env["VICTORY_MENU_FILE"]=Path.Combine(profile,"victory-settings.txt");
                string fsr=Path.Combine(root,AmdProfile,"fidelityfx");
                if(env["VICTORY_FIDELITYFX_DIR"]==null && File.Exists(Path.Combine(fsr,"amd_fidelityfx_framegeneration_dx12.dll")))env["VICTORY_FIDELITYFX_DIR"]=fsr;
            }
        }
        if(id==DexNom || id==Xen)AmdRuntime.ConfigureRanked(p,id,game,hw);
        if(mod==TrainerMode.ScriptHook){
            if(!HasScriptHook(scriptHookHome))throw new FileNotFoundException("请选择包含 shvi_core.dll 和 plugins\\trainer.asi 的本地 shvi 文件夹。");
            env["PORTPILOT_SHVI"]="1";env["PORTPILOT_PLUGIN_HOME"]=scriptHookHome;
        }
        return p;
    }
    internal static Process Start(string root,string id,string game,TrainerMode mod,Hardware hw,string logFile,Action<string> selectedSave,string scriptHookHome,string deployment=null){
        if(HasSettingsPanel(id)){
            if(id==Foxhound){
                string ini=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"foxhound","launcher.ini");
                game=FoxhoundPanel.ResolveGame(game,mod,ini);
            }
            var panel=Plan(root,id,game,mod,hw,Home,scriptHookHome,deployment);
            if(id==Foxhound && mod==TrainerMode.VIper)PrepareViper(root,game);
            AppendLog(logFile,"打开 "+id+" 项目设置 · "+panel.WorkingDirectory);
            return Process.Start(panel);
        }
        if(!File.Exists(game)||!Path.GetFileName(game).Equals("game_scarlett_master.exe",StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException("请选择游戏目录中的 game_scarlett_master.exe。");
        var p=Plan(root,id,Path.GetFullPath(game),mod,hw,Home,scriptHookHome);
        var save=SaveLibrary.Prepare(Home,ProfileFor(id),Path.GetFullPath(game),p.EnvironmentVariables["VICTORY_DATA_DIR"],s=>AppendLog(logFile,s));
        if(save!=null){
            p.EnvironmentVariables["VICTORY_DATA_DIR"]=save.Root;
            selectedSave(save.Summary);
        }
        ApplyLaunchLog(p,id,logFile);
        AppendLog(logFile,"启动器 "+Assembly.GetExecutingAssembly().GetName().Version.ToString(3)+"  ·  组件 "+Build.Id+"  ·  "+hw.Gpu);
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
    internal static void PrepareViper(string root,string game){
        var patcher=new ProcessStartInfo(Path.Combine(root,"VIper","portpilot-viper.exe"),"patch "+Quote(Path.GetFullPath(game))){
            WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(game)),UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
        string name;
        using(var hash=SHA256.Create())name=Hex(hash.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(game).ToUpperInvariant())));
        using(var fileLock=new Mutex(false,@"Local\PortPilot-VIper-"+name)){
            try{if(!fileLock.WaitOne(TimeSpan.FromMinutes(3)))throw new IOException("另一份启动器正在生成修改版副本。");}catch(AbandonedMutexException){}
            try{
                using(var patch=Process.Start(patcher)){
                    string reason=patch.StandardError.ReadToEnd();patch.WaitForExit();
                    if(patch.ExitCode!=0 || !File.Exists(Path.ChangeExtension(game,".kim-zh.viper")))
                        throw new InvalidOperationException("VIper 未能生成本体副本。"+reason.Trim());
                }
            }finally{fileLock.ReleaseMutex();}
        }
    }
}
