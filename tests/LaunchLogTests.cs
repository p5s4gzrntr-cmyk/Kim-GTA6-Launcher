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

    static void CheckAmd(string root,string home,string temp) {
        var card=new Hardware{Vendor=0x1002,Gpu="AMD Radeon RX 7600",Video=8UL<<30};
        string id=Runtime.AmdProfile;
        string local=Directory.CreateDirectory(Path.Combine(temp,"已有部署 & 设置")).FullName;
        var ini=Path.Combine(local,"victory.ini");
        File.WriteAllText(ini,"Precompile=Off");
        foreach(var name in new[]{"victory.exe","VIctory Launcher.cmd","VIctory.ps1"})File.WriteAllText(Path.Combine(local,name),"fixture");
        var native=Runtime.Plan(null,id,"",TrainerMode.Off,card,home,null,local);
        Check(native.FileName==Path.Combine(local,"VIctory Launcher.cmd") && native.WorkingDirectory==local
            && native.UseShellExecute && native.Arguments=="","Local deployment must use its own launcher");
        File.WriteAllText(native.FileName,"@echo off\r\ncd > kim-native-started.txt\r\n",System.Text.Encoding.ASCII);
        using(var child=Process.Start(native)){
            Check(child!=null && child.WaitForExit(10000) && child.ExitCode==0,"Local launcher did not start");
        }
        Check(File.Exists(Path.Combine(local,"kim-native-started.txt")),"Local launcher used the wrong working directory");
        Check(File.ReadAllText(ini)=="Precompile=Off" && !Directory.Exists(Path.Combine(local,"cache")),"Local preferences changed");
        try {Runtime.Plan(null,id,"",TrainerMode.Off,card,home,null,local+"-gone");throw new Exception("Missing deployment accepted");}
        catch(DirectoryNotFoundException){}
        foreach(var mode in new[]{TrainerMode.Off,TrainerMode.VIper}){
            var plan=Runtime.Plan(root,id,"",mode,card,home);
            Check(plan.EnvironmentVariables["KIM_AMD_STATE"]==Path.Combine(home,"profiles",id)
                && plan.EnvironmentVariables["KIM_AMD_ENGINE"]==Path.Combine(root,id)
                && plan.EnvironmentVariables["KIM_AMD_TRAINER"]==mode.ToString()
                && plan.EnvironmentVariables["KIM_AMD_SCOPE"]=="managed","Managed AMD panel mode");
            Check(plan.FileName.EndsWith("powershell.exe",StringComparison.OrdinalIgnoreCase) && !plan.Arguments.Contains("-NoGui")
                && !plan.Arguments.Contains("--execute"),"Opening settings must not start game or preheat");
        }
        try{Runtime.Plan(root,id,"",TrainerMode.ScriptHook,card,home);throw new Exception("Unsupported AMD menu");}
        catch(ArgumentException){}
        try{Runtime.Plan(root,id,"",TrainerMode.VIper,card,home,null,local);throw new Exception("Mismatched local panel accepted for VIper");}
        catch(InvalidOperationException){}
        File.Copy(Path.Combine(root,id,"VIctory.ps1"),Path.Combine(local,"VIctory.ps1"),true);
        var mod=Runtime.Plan(root,id,"",TrainerMode.VIper,card,home,null,local);
        Check(mod.EnvironmentVariables["KIM_AMD_STATE"]==local && mod.WorkingDirectory==local && mod.EnvironmentVariables["KIM_AMD_SCOPE"]=="local","VIper must reuse local installation");
        Check(card.Recommended==Runtime.DexNom,"Radeon recommendation");
        card.Vendor=0x10de;card.Gpu="NVIDIA GeForce RTX 5070 Ti";
        Check(card.Recommended==Runtime.NvidiaCurrent,"GeForce recommendation");
        Console.WriteLine("OK AMD native launcher, local installs, preserved preferences and original save paths");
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
    static void CheckFoxhound(string root,string fixture) {
        const string id=Runtime.Foxhound;
        string gameDir=Directory.CreateDirectory(Path.Combine(fixture,"new 游戏 & test")).FullName;
        string game=Path.Combine(gameDir,GameLocation.FileName);
        string modded=Path.ChangeExtension(game,".kim-zh.viper");
        string ini=Path.Combine(gameDir,"launcher.ini");
        File.WriteAllText(game,"fixture");
        var card=new Hardware();
        var off=Runtime.Plan(root,id,game,TrainerMode.Off,card,fixture);
        var on=Runtime.Plan(root,id,game,TrainerMode.VIper,card,fixture);
        Check(Runtime.HasSettingsPanel(id) && off.FileName==Path.Combine(root,id,"Foxhound.exe"),"Foxhound stock panel");
        Check(!on.UseShellExecute && on.WorkingDirectory==Path.Combine(root,id) && on.Arguments=="--game "+Runtime.Quote(modded),"VIper panel path");
        Check(off.Arguments=="--game "+Runtime.Quote(game),"Unmodified title path");
        Check(off.EnvironmentVariables["VICTORY_CACHE_DIR"]==Environment.GetEnvironmentVariable("VICTORY_CACHE_DIR"),"Foxhound owns cache location");
        Check(FoxhoundPanel.ResolveGame(gameDir,TrainerMode.VIper,ini)==game,"Choose original game folder");
        Check(FoxhoundPanel.ResolveGame("",TrainerMode.Off,ini)=="","First-run settings without a game");
        string stored="cache_dir=preserve\r\ngame_exe=old\r\ngame_exe="+modded.Replace("\\","\\\\")+"\r\n";
        File.WriteAllText(ini,stored);
        Check(FoxhoundPanel.ResolveGame("",TrainerMode.Off,ini)==game,"Switch back from saved VIper path");
        Check(FoxhoundPanel.ResolveGame("",TrainerMode.VIper,ini)==game,"Reuse original sibling for VIper");
        Check(File.ReadAllText(ini)==stored,"Resolving a title must not rewrite Foxhound's settings");
        File.WriteAllText(ini,"game_exe="+game.Replace("\\","\\\\"));
        Check(FoxhoundPanel.ResolveGame("",TrainerMode.Off,ini)=="","Let the standalone panel read its saved title");
        Check(FoxhoundPanel.ResolveGame("",TrainerMode.VIper,ini)==game,"Use standalone original for VIper");
        string local=Directory.CreateDirectory(Path.Combine(fixture,"local Foxhound")).FullName;
        File.WriteAllText(Path.Combine(local,"Foxhound.exe"),"fixture");
        Check(!FoxhoundPanel.IsDeployment(local),"Incomplete deployment rejected");
        File.WriteAllText(Path.Combine(local,"victory.exe"),"fixture");
        var panel=Runtime.Plan(null,id,"",TrainerMode.Off,card,fixture,null,local);
        Check(panel.WorkingDirectory==local && panel.FileName==Path.Combine(local,"Foxhound.exe") && panel.Arguments=="","Existing install without unpack or forced options");
        bool stale=false,unsupported=false;
        File.WriteAllText(ini,stored);File.Delete(game);
        try{FoxhoundPanel.ResolveGame("",TrainerMode.Off,ini);}catch(FileNotFoundException){stale=true;}
        try{Runtime.Plan(root,id,"",TrainerMode.ScriptHook,card,fixture);}catch(ArgumentException){unsupported=true;}
        Check(stale && unsupported,"Missing original or unsupported trainer must not launch");
        Console.WriteLine("OK Foxhound bundled and local native panels, VIper selection and switching off");
    }
    public static void Main(string[] args){
        string receipt=Environment.GetEnvironmentVariable("KIM_TEST_AMD_RECEIPT");
        if(receipt!=null && args.Length==4 && args[0]=="--amd-title"){
            File.WriteAllLines(receipt,new[]{args[1],args[2],args[3]});
            string data=args[3]=="local" ? "" : Environment.GetEnvironmentVariable("KIM_TEST_AMD_DATA");
            Console.WriteLine("OK|"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(data)));
            return;
        }
        string fixture=Directory.CreateDirectory(Path.Combine(args[0],"log-test-"+Guid.NewGuid().ToString("N"))).FullName;
        string home=Path.Combine(fixture,"user"), temp=Path.Combine(fixture,"temp");
        CheckAmd(args[1],home,temp);
        CheckRankedRadeon(args[1],home);
        CheckFoxhound(args[1],fixture);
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
