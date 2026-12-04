using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static class NativePanels {
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    internal static void WriteText(string file, string contents) {
        string folder = Path.GetDirectoryName(file);
        Directory.CreateDirectory(folder);
        string staged = Path.Combine(folder,"kim-"+Guid.NewGuid().ToString("N")+".tmp");
        try {
            File.WriteAllText(staged,contents,Utf8);
            if (File.Exists(file)) File.Replace(staged,file,null);
            else File.Move(staged,file);
        } finally { if (File.Exists(staged)) File.Delete(staged); }
    }
    static void ReplaceExeSetting(string file, string game) {
        if (String.IsNullOrEmpty(game)) return;
        var lines=File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
        lines.RemoveAll(l=>l.StartsWith("exe=",StringComparison.Ordinal));
        lines.Add("exe="+game);
        WriteText(file,String.Join("\n",lines)+"\n");
    }
    static void CopyEngine(string root, string destination) {
        Directory.CreateDirectory(destination);
        foreach(string relative in new[]{"darner.exe", @"D3D12\D3D12Core.dll"}) {
            string source=Path.Combine(root,"Darner",relative), target=Path.Combine(destination,relative);
            if (File.Exists(target)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.Copy(source,tmp);
                try { File.Move(tmp,target); } catch(IOException) { if (!File.Exists(target)) throw; }
            } finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
    static string FileHash(string path) {
        using(var hash=SHA256.Create())
        using(var stream=File.OpenRead(path))
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }

    static void SyncXsemuDarner(string root, string folder, string record, JavaScriptSerializer json) {
        const string source = "https://git.gtahub.st/TrustNo1/Darner";
        const string previousHash = "e99924b159925d6c61676a056c018a64cca6b74a3d08da768a59607f31966332";
        string app = Path.Combine(folder,"app"), target = Path.Combine(app,"darner.exe");
        string tag = Runtime.Release(Runtime.Darner).Tag;
        string bundled = Runtime.Executable(root,Runtime.Darner);
        string hash = FileHash(bundled);
        if (File.Exists(record)) {
            var saved = json.Deserialize<Dictionary<string,object>>(File.ReadAllText(record));
            object from, version, tracked;
            if (saved==null || !saved.TryGetValue("source",out from) || !source.Equals(from)
                    || !saved.TryGetValue("version",out version)) return;
            if (Convert.ToString(version)==tag && File.Exists(target)) return;
            string old = saved.TryGetValue("kimManagedSha256",out tracked) ? Convert.ToString(tracked) :
                (Convert.ToString(version)=="v2026.12.03.01" ? previousHash : null);
            if (old==null) return;
            if (File.Exists(target)) {
                string current=FileHash(target);
                if (current!=hash && current!=old) return;
                if (current!=hash) {
                    string tmp=Path.Combine(app,"darner-"+Guid.NewGuid().ToString("N")+".tmp");
                    try { File.Copy(bundled,tmp); File.Replace(tmp,target,null); }
                    finally { if(File.Exists(tmp)) File.Delete(tmp); }
                }
            }
        }
        CopyEngine(root,app);
        WriteText(record,json.Serialize(new {version=tag, executable="darner.exe", source=source,
            installedAt=DateTime.UtcNow.ToString("o"), kimManagedSha256=hash}));
    }

    static void SeedXsemu(string root, ProcessStartInfo plan, string game) {
        string runners=plan.EnvironmentVariables["XSEMU_RUNNERS_DIR"];
        string folder=Path.Combine(runners,"darner"), record=Path.Combine(folder,"runner.json");
        var json=new JavaScriptSerializer();
        SyncXsemuDarner(root,folder,record,json);
        string ini=Path.Combine(plan.EnvironmentVariables["XSEMU_LAUNCHER_DATA"],"settings.ini");
        if (!File.Exists(ini)) {
            string library=String.IsNullOrEmpty(game)?"":"[library]\nfolders=\""+Path.GetDirectoryName(game).Replace('\\','/')+"\"\n";
            WriteText(ini,library+"[runners]\ndefault=darner\n");
        }
    }
    static void SeedAmericas(string root, ProcessStartInfo plan, string profile, string game, string local, bool furrvi) {
        string config=Path.Combine(local,"AmericasLauncher","config.json");
        var json=new JavaScriptSerializer();
        var values=File.Exists(config) ? json.Deserialize<Dictionary<string,object>>(File.ReadAllText(config,Encoding.UTF8)) :
            new Dictionary<string,object>();
        if(values==null) throw new InvalidDataException("Americas Launcher 配置无法读取："+config);
        bool first=!File.Exists(config);
        string runners=Path.Combine(profile,"runners");
        values["CustomRunnersDir"]=runners;
        values["CustomCacheDir"]=Path.Combine(profile,"cache");
        if(!values.ContainsKey("Language") || first) values["Language"]="zh-Hans";
        string managedId="kim-darner-"+Runtime.Release(Runtime.Darner).Tag.Substring(1).Replace('.','-');
        string installed=Path.Combine(runners,"sources",managedId);
        CopyEngine(root,installed);
        if(first || furrvi || (Convert.ToString(values.ContainsKey("SelectedRunnerId") ? values["SelectedRunnerId"] : "").StartsWith("kim-darner-")))
            values["SelectedRunnerId"]=managedId;
        string previousKim = Path.Combine(runners,"sources","kim-darner-2026-12-03-01");
        string selectedFolder = values.ContainsKey("NvidiaFolder") ? Convert.ToString(values["NvidiaFolder"]) : "";
        if(first || String.IsNullOrEmpty(selectedFolder) || String.Equals(selectedFolder,previousKim,StringComparison.OrdinalIgnoreCase)) {
            values["NvidiaFolder"]=installed;
            values["NvidiaTag"]=Runtime.Release(Runtime.Darner).Tag;
        }
        if (!String.IsNullOrEmpty(game)) {
            values["GameFolder"]=Path.GetDirectoryName(game);
            values["GameExe"]=game;
        }
        WriteText(config,json.Serialize(values));
    }
    internal static void Configure(string root,string id,ProcessStartInfo plan,string profile,string game,string local,bool furrvi) {
        using(var gate=new Mutex(false,@"Local\Kim-Native-Panel-"+id)) {
            try { if(!gate.WaitOne(TimeSpan.FromSeconds(30))) throw new IOException("项目设置正在使用中。"); }
            catch(AbandonedMutexException){}
            try {
                if (id==Runtime.ReVictory) {
                    string file=Path.Combine(plan.EnvironmentVariables["LOCALAPPDATA"],"revictory","launcher.txt");
                    string native=Path.Combine(local,"revictory");
                    if(!File.Exists(file)) foreach (string name in new[]{"launcher.txt","overlay.txt"}) {
                        string source=Path.Combine(native,name), dest=Path.Combine(Path.GetDirectoryName(file),name);
                        if(File.Exists(source) && !File.Exists(dest)) {Directory.CreateDirectory(Path.GetDirectoryName(file));File.Copy(source,dest);}
                    }
                    ReplaceExeSetting(file,game);
                } else if(id==Runtime.Xsemu) SeedXsemu(root,plan,game);
                else if(id==Runtime.Americas) SeedAmericas(root,plan,profile,game,local,furrvi);
            } finally {gate.ReleaseMutex();}
        }
    }
}
