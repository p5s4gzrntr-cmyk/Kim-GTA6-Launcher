using System;
using System.IO;
using System.Linq;
using System.Text;

internal static class SaveLibraryTests {
    const string Title = "RockstarGamesInc.28872443D20A7";
    const string Service = "00000000-0000-0000-0000-00007952987a";
    static string Provider(string root) {
        return Path.Combine(root, "7952987A", "saves", "0009000000000001", Service);
    }
    static string Write(string root,string name,uint seconds,int layout,int version) {
        ulong hash=0xcbf29ce484222325UL;
        foreach (byte c in Encoding.UTF8.GetBytes(name)) hash=unchecked((hash^c)*0x100000001b3UL);
        string dir=layout==2 ? Path.Combine(root,Title,"gamesave",Service,name,"b") :
            layout==1 ? Path.Combine(Provider(root),name) : Path.Combine(Provider(root),name+"~"+hash.ToString("x16"),"v"+version);
        string ioDir=SaveLibrary.Native(dir);
        Directory.CreateDirectory(ioDir);
        byte[] d=new byte[120],h=new byte[296];
        Encoding.ASCII.GetBytes("ASAV").CopyTo(d,0); BitConverter.GetBytes(seconds).CopyTo(d,32);
        BitConverter.GetBytes(d.Length).CopyTo(h,4); BitConverter.GetBytes(seconds).CopyTo(h,16);
        // Modern fixtures intentionally use header-first order in the manifest.
        File.WriteAllBytes(Path.Combine(ioDir,layout==0?"1":"Save Game Data"),d);
        File.WriteAllBytes(Path.Combine(ioDir,layout==0?"0":"Save Game Header"),h);
        if(layout==0) using(var w=new BinaryWriter(File.Create(Path.Combine(ioDir,"manifest")))) {
            foreach(string entry in new[]{name,name,"Save Game Header","Save Game Data"}) {
                byte[] b=Encoding.UTF8.GetBytes(entry); w.Write(b.Length); w.Write(b);
            }
        }
        return dir;
    }
    static void Check(bool ok,string message) {
        if(!ok)throw new Exception(message);
        Console.WriteLine("OK "+message);
    }
    public static int Main(string[] args) {
        try { return Run(args); }
        catch (Exception ex) {
            Console.Error.WriteLine(ex.GetType().FullName);
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }
    static int Run(string[] args) {
        string h=Directory.CreateDirectory(Path.Combine(args[0],"test-"+Guid.NewGuid().ToString("N"))).FullName;
        string old=Path.Combine(h,"profiles","VIctory","data"), imported=Path.Combine(h,"old-port"), other=Path.Combine(h,"xcl");
        var roots=new[]{old,imported,other};
        Action<string> log=s=>Console.WriteLine(s);
        Check(SaveLibrary.Select(h,"VIctory",Title,old,roots,log)==null,"empty library");
        var a=Write(old,"SARC0015",1700000000,0,1);
        File.SetLastWriteTimeUtc(Path.Combine(a,"manifest"),new DateTime(2033,1,1));
        Write(old,"Player",1900000000,0,5);
        Write(old,"SettingsProfileSettings",1901000000,0,5);
        var b=Write(imported,"SARC0000",1750000000,1,1);
        var x=Write(other,"SARC0002",1720000000,2,1);
        byte[] original=File.ReadAllBytes(Path.Combine(b,"Save Game Data"));
        var result=SaveLibrary.Select(h,"VIctory",Title,old,roots,log);
        Check(result.Summary.StartsWith("SARC0000"),"embedded time wins over copied mtime and profile metadata");
        Check(Directory.GetDirectories(Provider(result.Root),"SARC*").Length==3,"legacy and XCL slots included");
        Check(File.ReadAllBytes(Path.Combine(b,"Save Game Data")).SequenceEqual(original),"original progress preserved");
        var amdData=Path.Combine(h,"profiles","VIctory-AMD","data");
        var amd=SaveLibrary.Select(h,"VIctory-AMD",Title,amdData,new[]{result.Root},log);
        Check(amd!=null && amd.Root.StartsWith(Path.Combine(h,"profiles","VIctory-AMD","save-sets")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
            && amd.Summary.StartsWith("SARC0000"),"AMD reuses the latest story slot in its own save set");
        var again=SaveLibrary.Select(h,"VIctory",Title,old,roots.Concat(new[]{result.Root}),log);
        Check(again.Root==result.Root,"no new working copy when the existing library matches");
        string broken=Write(result.Root,"SARC0000",1850000000,0,2);
        File.WriteAllBytes(SaveLibrary.Native(Path.Combine(broken,"1")),new byte[4]);
        var recovered=SaveLibrary.Select(h,"VIctory",Title,old,roots.Concat(new[]{result.Root}),log);
        Check(recovered.Root!=result.Root && recovered.Summary.StartsWith("SARC0000"),"unreadable latest version falls back to intact save");
        var asXcl=SaveLibrary.Select(h,"XCL",Title,Path.Combine(h,"empty"),roots.Concat(new[]{recovered.Root}),log);
        string xclFolder=Path.Combine(asXcl.Root,Title,"gamesave",Service,"SARC0000","b");
        Check(File.ReadAllBytes(SaveLibrary.Native(Path.Combine(xclFolder,"Save Game Data"))).SequenceEqual(original),"XCL-compatible output preserves full payload");
        Check(File.Exists(Path.Combine(x,"Save Game Header")),"XCL source retained");
        var xAgain=SaveLibrary.Select(h,"XCL",Title,Path.Combine(h,"empty"),roots.Concat(new[]{asXcl.Root}),log);
        Check(xAgain.Root==asXcl.Root,"XCL reuses its working set");
        // At 20:00 a normal session is saved. At 23:00 the player saves twice in a Mandy session.
        string previousHome=Path.Combine(h,"old drive"), currentHome=Path.Combine(h,"new drive");
        string profile=Path.Combine(previousHome,"profiles","VIctory-NVIDIA");
        string seed=Path.Combine(profile,"data");
        string mandy=Path.Combine(profile,"mandy-runs",Guid.NewGuid().ToString("N"),"data");
        const uint evening=1796299200;
        Write(seed,"SARC0001",evening,0,1);
        Write(mandy,"SARC0001",evening,0,1);
        Write(mandy,"SARC0001",evening+10800,0,2);
        Write(mandy,"SARC0002",evening+10860,0,1);
        string invalid=Write(mandy,"SARC0002",evening+20000,0,2);
        File.WriteAllBytes(SaveLibrary.Native(Path.Combine(invalid,"1")),new byte[4]);
        var discovery=SaveLibrary.ProfileRoots(previousHome).Concat(SaveLibrary.ProfileRoots(currentHome));
        var resume=SaveLibrary.Select(currentHome,"Darner",Title,seed,discovery,log);
        Check(resume!=null && resume.Summary.StartsWith("SARC0002") &&
            Directory.Exists(Path.Combine(profile,"mandy-runs")),"find latest complete save in old Mandy sessions after changing drive");
        var restored=Directory.GetDirectories(SaveLibrary.Native(Provider(resume.Root)), "SARC0002*").Single();
        Check(BitConverter.ToUInt32(File.ReadAllBytes(Path.Combine(restored,"v1","0")),32)==evening+10860,
            "11pm manual save wins over 8pm and an incomplete newer write");
        var restart=SaveLibrary.Select(currentHome,"Darner",Title,seed,discovery,log);
        Check(restart.Root==resume.Root,"second reboot keeps the recovered progress");
        Write(resume.Root,"SARC0001",evening+86400,0,2);
        var next=SaveLibrary.Select(currentHome,"Darner",Title,seed,discovery,log);
        Check(next.Summary.StartsWith("SARC0001") && next.Root==resume.Root,
            "a newer normal session takes precedence over the previous Mandy session");
        return 0;
    }
}
