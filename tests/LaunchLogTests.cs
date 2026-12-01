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

    public static void Main(string[] args){
        string fixture=Directory.CreateDirectory(Path.Combine(args[0],"log-test-"+Guid.NewGuid().ToString("N"))).FullName;
        string home=Path.Combine(fixture,"user"), temp=Path.Combine(fixture,"temp");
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
