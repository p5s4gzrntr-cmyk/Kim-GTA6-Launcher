using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

internal static class LaunchLogTests {
    static void Check(bool ok,string message){
        if(!ok)throw new Exception(message);
    }

    static void WithWriteDenied(string dir,Action check){
        var info=Directory.CreateDirectory(dir);
        byte[] original=info.GetAccessControl(AccessControlSections.Access).GetSecurityDescriptorBinaryForm();
        var restricted=info.GetAccessControl(AccessControlSections.Access);
        using(var user=WindowsIdentity.GetCurrent()){
            restricted.AddAccessRule(new FileSystemAccessRule(user.User,
                FileSystemRights.CreateFiles|FileSystemRights.CreateDirectories,AccessControlType.Deny));
        }
        info.SetAccessControl(restricted);
        try{
            bool denied=false;
            try{File.WriteAllText(Path.Combine(dir,"probe"),"probe");}
            catch(UnauthorizedAccessException){denied=true;}
            Check(denied,"Expected a real Windows access-denied error in the test directory");
            check();
        }finally{
            var restored=new DirectorySecurity();
            restored.SetSecurityDescriptorBinaryForm(original,AccessControlSections.Access);
            info.SetAccessControl(restored);
        }
    }

    static void CheckRunner(string root,string id,string home,string game,string log,string expected){
        var start=Runtime.Plan(root,id,game,TrainerMode.Off,new Hardware(),home);
        string data=start.EnvironmentVariables["VICTORY_DATA_DIR"];
        string cache=start.EnvironmentVariables["VICTORY_CACHE_DIR"];
        Runtime.ApplyLaunchLog(start,id,log);
        Check(start.FileName==Path.Combine(root,id,expected),"Wrong runner: "+start.FileName);
        Check(start.EnvironmentVariables["PORTPILOT_LAUNCH_LOG"]==(log ?? String.Empty),"Wrong launch log");
        Check(start.EnvironmentVariables["PORTPILOT_SHVI"]==null && !start.Arguments.Contains(".viper"),"Trainer enabled");
        Check(start.EnvironmentVariables["VICTORY_HOME"]==Path.Combine(home,"profiles",Runtime.NvidiaProfile)
            && start.EnvironmentVariables["VICTORY_DATA_DIR"]==data && start.EnvironmentVariables["VICTORY_CACHE_DIR"]==cache,
            "Changing the log location changed the profile");
    }


    static void CheckAmdViper(string root,string id,string game,Hardware card,string home) {
        var modes=Runtime.Modes(id);
        Check(modes.Length==2 && modes[0]==TrainerMode.Off && modes[1]==TrainerMode.VIper,"AMD menu choices: "+id);
        var stock=Runtime.Plan(root,id,game,TrainerMode.Off,card,home);
        var mod=Runtime.Plan(root,id,game,TrainerMode.VIper,card,home);
        string copy=Path.ChangeExtension(game,".kim-zh.viper");
        Check(mod.FileName==stock.FileName && mod.WorkingDirectory==stock.WorkingDirectory
            && mod.Arguments==stock.Arguments.Replace(Runtime.Quote(game),Runtime.Quote(copy))
            && mod.Arguments.Contains(Runtime.Quote(copy)),"AMD VIper must open the copy with the stock CLI: "+id);
        foreach(string key in new[]{"VICTORY_GAME_DIR","VICTORY_HOME","VICTORY_DATA_DIR","VICTORY_CACHE_DIR","VICTORY_FIDELITYFX_DIR"})
            Check(mod.EnvironmentVariables[key]==stock.EnvironmentVariables[key],"AMD VIper changed "+key+" on "+id);
        Check(mod.EnvironmentVariables["PORTPILOT_SHVI"]==null && !mod.Arguments.Contains("--dlss"),"AMD VIper inherited NVIDIA options");
        try{Runtime.Plan(root,id,game,TrainerMode.ScriptHook,card,home);throw new Exception("Unsupported AMD ScriptHook accepted");}
        catch(ArgumentException){}
    }

    static void CheckAmd(string root, string home, string temp) {
        const string id = Runtime.AmdProfile;
        var card = new Hardware { Vendor=0x1002, Gpu="AMD Radeon RX 7600", Video=8UL<<30, Ram=16UL<<30, Threads=12 };
        string game = Path.Combine(home, "我的 游戏 & 进度", "game_scarlett_master.exe");
        Check(card.Recommended==Runtime.DexNom, "AMD catalogue");
        var plan = Runtime.Plan(root, id, game, TrainerMode.Off, card, home);
        string log = Runtime.NewLaunchLog(id, TrainerMode.Off, home, temp);
        Runtime.ApplyLaunchLog(plan, id, log);
        string profile = Path.Combine(home, "profiles", id);
        var env = plan.EnvironmentVariables;
        Check(plan.FileName==Path.Combine(root,id,"victory.exe") && plan.Arguments=="run --console series-s "+Runtime.Quote(game)+" --execute", "AMD execution command");
        Check(env["VICTORY_DATA_DIR"]==Path.Combine(profile,"data") && env["VICTORY_CACHE_DIR"]==Path.Combine(profile,"cache") &&
            env["VICTORY_FIDELITYFX_DIR"]==Path.Combine(root,id,"fidelityfx") && env["VICTORY_STREAMLINE_DIR"]==null, "AMD data, cache and FidelityFX isolation");
        Check(Path.GetDirectoryName(log)==Path.Combine(profile,"logs") && env["VICTORY_LOG_FILE"]==Path.ChangeExtension(log,"amd.log"), "AMD run log");
        Check(env["VICTORY_TEXTURE_MAX"]=="512" && env["VICTORY_FILE_PHYSICAL"]=="1" && env["VICTORY_PIPELINE_WORKERS"]=="3" &&
            env["VICTORY_SUBMIT_FRAMES"]=="1" && env["VICTORY_FIDELITYFX_FRAMEGEN"]=="0", "RX 7600 official preset");
        card.Gpu="Radeon RX 9070 XT"; card.Video=(ulong)(15.7*(1UL<<30)); card.Ram=32UL<<30;card.Threads=32;
        var high = Runtime.Plan(root,id,game,TrainerMode.Off,card,home).EnvironmentVariables;
        Check(card.Recommended==Runtime.DexNom && high["VICTORY_TEXTURE_MAX"]=="1024" && high["VICTORY_FILE_PHYSICAL"]=="0" &&
            high["VICTORY_DISPLAY_MODE"]=="2560x1440" && high["VICTORY_PIPELINE_WORKERS"]=="6", "RX 9070 XT official preset");
        card.Gpu="AMD Radeon(TM) Graphics";Check(!card.SupportedRadeon,"Integrated Radeon must not select the RX preset");
        card.Vendor=0x10de;card.Gpu="NVIDIA GeForce RTX 5070 Ti";Check(card.Recommended==Runtime.NvidiaCurrent,"RTX should select 30.03");
        CheckAmdViper(root,id,game,card,home);
        // The receipt uses the actual OS argument parser, without starting a GPU workload.
        string receipt=Path.Combine(home,"amd-warm-receipt.txt");
        plan.FileName=System.Reflection.Assembly.GetExecutingAssembly().Location;
        plan.EnvironmentVariables["KIM_TEST_AMD_RECEIPT"]=receipt;
        AmdRuntime.WarmShaders(plan,game,log,12);
        var calls=File.ReadAllLines(receipt);
        string prefix=Path.Combine(profile,"data")+"|";
        Check(calls.Length==2 && calls[0]==prefix+"shaders|"+Path.Combine(Path.GetDirectoryName(game),"shaders.rpf")+"|"+game &&
            calls[1]==prefix+"warm|--jobs|8", "AMD shader preflight order, quoting, worker count or save root");
        Console.WriteLine("OK AMD original CLI, Radeon/RTX recommendations, FPS preset, isolated saves and two preparation processes");
    }
    static void CheckRankedRadeon(string root, string home) {
        var card = new Hardware { Vendor=0x1002, Gpu="Radeon RX 7600", Video=8UL<<30 };
        string game=Path.Combine(home,"我的 游戏 & 进度","game_scarlett_master.exe");
        foreach (string id in new[]{Runtime.DexNom,Runtime.Xen}) {
            var plan=Runtime.Plan(root,id,game,TrainerMode.Off,card,home);
            var env=plan.EnvironmentVariables;
            string profile=Path.Combine(home,"profiles",id);
            Check(env["VICTORY_HOME"]==profile && env["VICTORY_DATA_DIR"]==Path.Combine(profile,"data")
                 && env["VICTORY_CACHE_DIR"]==Path.Combine(profile,"cache"),"Radeon project profiles must be isolated");
            string engine=plan.FileName;
            Runtime.ApplyLaunchLog(plan,id,null);
            Check(engine==plan.FileName,"A missing log must retain the original Radeon runner");
            if (id==Runtime.DexNom) {
                Check(plan.Arguments=="run "+Runtime.Quote(game)+" --execute --console series-x"
                    && env["VICTORY_RAY_TRACING"]=="0","RayTime official preset");
            } else {
                Check(plan.Arguments=="run --console series-s "+Runtime.Quote(game)+" --execute"
                    && Path.GetFileName(engine)=="RAZDA4A_XEN.exe" && env["VICTORY_TEXTURE_KEEP_PERCENT"]=="54"
                    && env["VICTORY_FIDELITYFX_DIR"]==Path.Combine(root,id,"fidelityfx")
                    && env["VICTORY_FIDELITYFX_FRAMEGEN"]=="0","XEN 8 GB native preset");
                card.Video=16UL<<30;
                var high=Runtime.Plan(root,id,game,TrainerMode.Off,card,home).EnvironmentVariables;
                Check(high["VICTORY_TEXTURE_KEEP_PERCENT"]==null && high["VICTORY_SUBMIT_FRAMES"]=="2"
                    && high["VICTORY_SEGMENT_TIGHT"]=="92","XEN balanced preset");
            }
            CheckAmdViper(root,id,game,card,home);
        }
        Console.WriteLine("OK two ranked Radeon engines, independent saves, native presets and missing-log fallback");
    }
    public static void Main(string[] args){
        string receipt=Environment.GetEnvironmentVariable("KIM_TEST_AMD_RECEIPT");
        if(receipt!=null && args.Length>0 && (args[0]=="shaders" || args[0]=="warm")){
            File.AppendAllLines(receipt,new[]{Environment.GetEnvironmentVariable("VICTORY_DATA_DIR")+"|"+String.Join("|",args)});
            return;
        }
        string fixture=Directory.CreateDirectory(Path.Combine(args[0],"log-test-"+Guid.NewGuid().ToString("N"))).FullName;
        string home=Path.Combine(fixture,"user"), temp=Path.Combine(fixture,"temp");
        CheckAmd(args[1],home,temp);
        CheckRankedRadeon(args[1],home);
        const string id="VIctory-NVIDIA";
        string primary=Path.Combine(home,"profiles",id,"logs");
        string alternate=Path.Combine(temp,"PortPilot","profiles",id,"logs");
        string game=Path.Combine(fixture,"game_scarlett_master.exe");
        string first=Runtime.NewLaunchLog(id,TrainerMode.Off,home,temp);
        Check(Path.GetDirectoryName(first)==primary && File.Exists(first),"Normal profile log");
        CheckRunner(args[1],id,home,game,first,"victory.exe");
        const string newer="VIctory-NVIDIA-11.30.03";
        string latestLog=Runtime.NewLaunchLog(newer,TrainerMode.Off,home,temp);
        Check(Path.GetDirectoryName(latestLog)==primary,"NVIDIA releases share the profile log directory");
        CheckRunner(args[1],newer,home,game,latestLog,"victory.exe");
        string format=new DriveInfo(Path.GetPathRoot(fixture)).DriveFormat;
        if(format=="NTFS" || format=="ReFS"){
            WithWriteDenied(primary,delegate{
                string log=Runtime.NewLaunchLog(id,TrainerMode.Off,home,temp);
                Check(Path.GetDirectoryName(log)==alternate && File.Exists(log),"Access denied fallback");
                Runtime.AppendLog(log,"test marker");
                Check(File.ReadAllText(log).Contains("test marker"),"Fallback log did not accept writes");
                CheckRunner(args[1],id,home,game,log,"victory-trainer.exe");
                string latestFallback=Runtime.NewLaunchLog(newer,TrainerMode.Off,home,temp);
                Check(Path.GetDirectoryName(latestFallback)==alternate,"New release uses fallback log");
                CheckRunner(args[1],newer,home,game,latestFallback,"victory-trainer.exe");
                WithWriteDenied(alternate,delegate{
                    string none=Runtime.NewLaunchLog(id,TrainerMode.Off,home,temp);
                    Check(none==null,"Both log directories refused writes");
                    Runtime.AppendLog(none,"optional");
                    CheckRunner(args[1],id,home,game,none,"victory-trainer.exe");
                });
            });
        }
        // A file named logs prevents directory creation, separately from a denied file write.
        string other=Path.Combine(fixture,"blocked");
        Directory.CreateDirectory(Path.Combine(other,"profiles",id));
        File.WriteAllText(Path.Combine(other,"profiles",id,"logs"),"retain me");
        string backup=Runtime.NewLaunchLog(id,TrainerMode.Off,other,temp);
        Check(File.Exists(backup) && Path.GetDirectoryName(backup)==alternate,"File occupying logs");
        Check(File.ReadAllText(Path.Combine(other,"profiles",id,"logs"))=="retain me","Replaced a user's file");
        Console.WriteLine("OK profile log, alternate log, optional logging, trainer-off runner and save paths");
        const string exe=@"C:\Apps\VIctory\victory.exe";
        string evt="<Event><EventData><Data Name='ProcessId'>0x2fe8</Data><Data Name='AppPath'>"+exe+
            "</Data><Data Name='ExceptionCode'>c0000005</Data><Data Name='ModuleName'>test.dll</Data>"+
            "<Data Name='FaultingOffset'>001234</Data></EventData></Event>";
        string match=CrashReport.Match(evt,12264,exe);
        Check(match!=null && match.Contains("test.dll") && match.Contains("0x001234"),"Fault name and offset");
        Check(CrashReport.Match(evt.Replace("0x2fe8","12264"),12264,exe)!=null,"Decimal PID");
        string legacy="<Event><EventData><Data>victory.exe</Data><Data/><Data/><Data>test.dll</Data><Data/><Data/>"+
            "<Data>c0000005</Data><Data>001234</Data><Data>2fe8</Data><Data/><Data>"+exe+"</Data></EventData></Event>";
        Check(CrashReport.Match(legacy,12264,exe)==match,"Legacy Windows event");
        Check(CrashReport.Match(evt,12265,exe)==null && CrashReport.Match(evt,12264,@"C:\Other\victory.exe")==null
            && CrashReport.Match(evt.Replace("c0000005","c000001d"),12264,exe)==null,"Unrelated crash was attributed to the game");
        Console.WriteLine("OK Windows crash event matched by process, image path and exception");
    }
}
