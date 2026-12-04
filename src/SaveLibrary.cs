using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

internal static class SaveLibrary {
    const string TitleId = "7952987A";
    const string UserId = "0009000000000001";
    const string ServiceId = "00000000-0000-0000-0000-00007952987a";
    const string Data = "Save Game Data";
    const string Header = "Save Game Header";
    static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    internal sealed class Result {
        internal string Root, Summary;
    }
    sealed class Slot {
        internal string Root, Name, Display;
        internal Dictionary<string,string> Blobs;
        internal DateTime Saved, NativeTime;
        internal bool Current, Xcl;
        internal bool Story { get { return Name.StartsWith("SARC", StringComparison.Ordinal); } }
    }
    // The CLR still enforces MAX_PATH in some Windows installations. Only the I/O
    // boundary uses extended paths; normal paths are passed to the game and UI.
    internal static string Native(string path) {
        if (path.Length < 210 || path.StartsWith(@"\\?\")) return path;
        if (path.StartsWith(@"\\")) return @"\\?\UNC\"+path.Substring(2);
        if (path.Length>2 && path[1]==':') return @"\\?\"+path;
        return path;
    }
    static string DisplayPath(string path) {
        if(path.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase)) return @"\\"+path.Substring(8);
        return path.StartsWith(@"\\?\") ? path.Substring(4) : path;
    }
    static bool Normal(string path) {
        return (File.GetAttributes(Native(path)) & FileAttributes.ReparsePoint) == 0;
    }
    static string[] Directories(string path) {
        try { return Directory.GetDirectories(Native(path)).Select(DisplayPath).Where(Normal).OrderBy(s => s, Paths).ToArray(); }
        catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }
    static bool Relevant(string name) {
        return name == "Player" || name == "SettingsProfileSettings" ||
            (name.Length == 8 && name.StartsWith("SARC", StringComparison.Ordinal) &&
             name.Skip(4).All(c => c >= '0' && c <= '9'));
    }
    static string Provider(string root) {
        return Path.Combine(root, TitleId, "saves", UserId, ServiceId);
    }
    static string XclTitle(string game) {
        DirectoryInfo dir = new FileInfo(game).Directory;
        DirectoryInfo initial = dir;
        for (int depth = 0; dir != null && depth < 6; depth++, dir = dir.Parent) {
            string config = Path.Combine(dir.FullName, "MicrosoftGame.config");
            if (!File.Exists(config)) continue;
            try { using (var xml = XmlReader.Create(config, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit })) {
                while (xml.Read()) if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "Identity") {
                    string name = xml.GetAttribute("Name");
                    if (!String.IsNullOrEmpty(name)) return SafeTitle(name);
                }
            }} catch (XmlException) {} catch (IOException) {} catch (UnauthorizedAccessException) {}
            return SafeTitle(dir.Name);
        }
        return SafeTitle(initial.Name);
    }
    static string SafeTitle(string name) {
        if (String.IsNullOrEmpty(name)) return "title";
        string value = new String(name.Select(c => Char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_').ToArray());
        return value=="." || value==".." ? "title" : value;
    }
    internal static IEnumerable<string> ProfileRoots(string home) {
        foreach (string profile in Directories(Path.Combine(home, "profiles"))) {
            yield return Path.Combine(profile, "data");
            if (Paths.Equals(Path.GetFileName(profile),"XSEmu")) yield return Path.Combine(profile, "runners", "darner", "data");
            foreach (string set in Directories(Path.Combine(profile, "save-sets")))
                if (Path.GetFileName(set).StartsWith("game-", StringComparison.OrdinalIgnoreCase)) yield return set;
            // Each Mandy session writes actual game saves to a separate working copy.
            foreach (string session in Directories(Path.Combine(profile, "mandy-runs"))) {
                Guid runId;
                if (!Guid.TryParseExact(Path.GetFileName(session), "N", out runId)) continue;
                string data = Path.Combine(session, "data");
                if (Directory.Exists(Native(data)) && Normal(data)) yield return data;
            }
        }
    }
    static IEnumerable<string> Discover(string home, string game, string original, IEnumerable<string> previousHomes) {
        var roots = new List<string> { original };
        foreach (string location in new[]{home}.Concat(previousHomes ?? Enumerable.Empty<string>()).Distinct(Paths))
            roots.AddRange(ProfileRoots(location));
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        roots.Add(Path.Combine(local, "XCL"));
        roots.Add(Path.Combine(local, "darner", "data"));
        roots.Add(Path.Combine(local, "revictory", "data"));
        roots.Add(Path.Combine(local, "victory", "data"));
        roots.Add(Environment.GetEnvironmentVariable("DARNER_DATA_DIR"));
        roots.Add(Environment.GetEnvironmentVariable("VICTORY_DATA_DIR"));
        roots.Add(Environment.GetEnvironmentVariable("XCL_DATA_ROOT"));
        var bases = new List<string> { Path.GetDirectoryName(game), AppDomain.CurrentDomain.BaseDirectory };
        foreach (var dir in Directories(local).Where(IsProjectDirectory)) bases.Add(dir);
        foreach (var drive in DriveInfo.GetDrives()) {
            try {
                if (!drive.IsReady || (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)) continue;
                bases.AddRange(Directories(drive.RootDirectory.FullName).Where(IsProjectDirectory));
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        foreach (string parent in bases.Distinct(Paths)) {
            foreach (string folder in new[]{parent}.Concat(Directories(parent).Where(IsProjectDirectory))) {
                roots.Add(folder);
                roots.Add(Path.Combine(folder, "data"));
                roots.Add(Path.Combine(folder, "savedata"));
            }
        }
        return roots.Where(p => !String.IsNullOrWhiteSpace(p) && Directory.Exists(p)).Select(Path.GetFullPath).Distinct(Paths);
    }
    static bool IsProjectDirectory(string path) {
        string n = Path.GetFileName(path).ToLowerInvariant();
        return new[]{"gta6","gta 6","grand theft auto","victory","nvidia-","cool_fox","belobug","el1xr","kelvaroq","侠盗"}.Any(n.Contains);
    }
    static string[] Fields(string file) {
        var fields = new List<string>();
        using (var r = new BinaryReader(File.OpenRead(Native(file)), new UTF8Encoding(false, true))) {
            if (r.BaseStream.Length > 65536) throw new InvalidDataException();
            while (r.BaseStream.Position < r.BaseStream.Length) {
                uint n = r.ReadUInt32();
                if (n > r.BaseStream.Length - r.BaseStream.Position || n > 8192) throw new InvalidDataException();
                fields.Add(new UTF8Encoding(false, true).GetString(r.ReadBytes((int)n)));
            }
        }
        return fields.ToArray();
    }
    static uint Word(BinaryReader r, long offset) { r.BaseStream.Position = offset; return r.ReadUInt32(); }
    static Slot Read(string dir, string name, string root, bool versioned, bool xcl) {
        try {
            var blobs = new Dictionary<string,string>(StringComparer.Ordinal);
            string display = name, stamp;
            if (versioned) {
                stamp = Path.Combine(dir, "manifest");
                string[] names = Fields(stamp);
                if (names.Length < 4 || names[0] != name) return null;
                display = names[1];
                for (int i = 2; i < names.Length; i++) blobs.Add(names[i], Path.Combine(dir,(i-2).ToString()));
            } else {
                string blobDir = xcl ? Path.Combine(dir,"b") : dir;
                foreach (string file in Directory.GetFiles(Native(blobDir)).Select(DisplayPath)) {
                    string leaf = Path.GetFileName(file);
                    if (leaf.StartsWith(".") || leaf.StartsWith("~")) continue;
                    blobs.Add(Uri.UnescapeDataString(leaf),file);
                }
                stamp = Path.Combine(dir,xcl ? "display" : ".display");
                if (File.Exists(Native(stamp))) display = File.ReadAllText(Native(stamp));
                else stamp = dir;
                if (xcl) stamp=dir;
            }
            if (!blobs.ContainsKey(Data) || !blobs.ContainsKey(Header) || blobs.Values.Any(p => !File.Exists(Native(p)) || !Normal(p))) return null;
            using (var d = new BinaryReader(File.OpenRead(Native(blobs[Data]))))
            using (var h = new BinaryReader(File.OpenRead(Native(blobs[Header])))) {
                // ASAV's payload and companion header independently record the same save time.
                if (d.BaseStream.Length < 36 || h.BaseStream.Length < 20 || Word(d,0) != 0x56415341 ||
                    Word(h,4) != d.BaseStream.Length) return null;
                uint timestamp = Word(d,32);
                if (timestamp == 0 || Word(h,16) != timestamp) return null;
                return new Slot { Name=name, Root=root, Display=display, Blobs=blobs, Xcl=xcl,
                    Saved=Epoch.AddSeconds(timestamp), NativeTime=File.GetLastWriteTimeUtc(Native(stamp)) };
            }
        } catch(IOException) { return null; } catch(InvalidDataException) { return null; }
          catch(UnauthorizedAccessException) { return null; } catch(ArgumentException) { return null; }
    }
    static long Version(string path) {
        string n = Path.GetFileName(path);
        long value;
        return n.Length > 1 && n[0] == 'v' && n.Skip(1).All(c => c >= '0' && c <= '9') &&
            Int64.TryParse(n.Substring(1), out value) ? value : -1;
    }
    static IEnumerable<Slot> ReadRoot(string root, string title, bool xcl) {
        string provider = xcl ? Path.Combine(root,title,"gamesave",ServiceId) : Provider(root);
        foreach (string dir in Directories(provider)) {
            string leaf = Path.GetFileName(dir);
            string name = leaf.Split('~')[0];
            if (!Relevant(name)) continue;
            if (xcl || leaf == name) {
                var flat = Read(dir,name,root,false,xcl);
                if (flat != null) { flat.Current = xcl; yield return flat; }
                continue;
            }
            if (!Paths.Equals(leaf,ContainerName(name))) continue;
            bool first = true;
            foreach (string version in Directories(dir).Where(p => Version(p) >= 0).OrderByDescending(Version)) {
                var slot = Read(version,name,root,true,false);
                if (slot != null) { slot.Current=first; yield return slot; break; }
                first=false;
            }
        }
    }
    static string ContainerName(string name) {
        ulong hash = 0xcbf29ce484222325UL;
        foreach (byte c in Encoding.UTF8.GetBytes(name)) hash=unchecked((hash ^ c)*0x100000001b3UL);
        return name+"~"+hash.ToString("x16");
    }
    static void CopySlot(Slot slot, string root, string title, bool xcl) {
        string container = xcl ? Path.Combine(root,title,"gamesave",ServiceId,slot.Name) : Path.Combine(Provider(root), ContainerName(slot.Name));
        string files = Path.Combine(container,xcl ? "b" : "v1");
        Directory.CreateDirectory(Native(files));
        var names = slot.Blobs.Keys.OrderBy(n=>n,StringComparer.Ordinal).ToArray();
        for(int i=0; i<names.Length; i++) {
            string name = names[i];
            string file = xcl ? Uri.EscapeDataString(name).Replace("%20"," ") : i.ToString();
            // Xbox accepts broader blob names than Windows. The two game blobs are plain filenames.
            if(file=="." || file==".." || file!=Path.GetFileName(file)) throw new InvalidDataException("存档文件名无效");
            File.Copy(Native(slot.Blobs[name]), Native(Path.Combine(files,file)));
        }
        if (xcl) {
            File.WriteAllText(Native(Path.Combine(container,"display")),slot.Display,new UTF8Encoding(false));
            Directory.SetLastWriteTimeUtc(Native(container),slot.Saved);
        } else {
            string manifest = Path.Combine(files,"manifest");
            using(var w=new BinaryWriter(File.Create(Native(manifest)))) {
                foreach(string value in new[]{slot.Name,slot.Display}.Concat(names)) {
                    byte[] data=Encoding.UTF8.GetBytes(value); w.Write(data.Length); w.Write(data);
                }
            }
            File.SetLastWriteTimeUtc(Native(manifest),slot.Saved);
        }
        var copied = Read(xcl ? container : files,slot.Name,root,!xcl,xcl);
        if (copied==null || copied.Saved!=slot.Saved) throw new IOException("存档在读取期间发生变化，请再点一次启动。");
    }
    internal static Result Prepare(string home,string id,string game,string original,Action<string> log,IEnumerable<string> previousHomes=null) {
        if(id=="XCL") {
            string configured=Environment.GetEnvironmentVariable("XCL_DATA_ROOT");
            original=String.IsNullOrEmpty(configured) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XCL") : configured;
        }
        using(var guard=new Mutex(false,@"Local\PortPilot-SaveSelection-"+id)) {
            try { if(!guard.WaitOne(TimeSpan.FromMinutes(1))) throw new IOException("另一份启动器仍在读取存档。"); }
            catch(AbandonedMutexException) {}
            try { return Select(home,id,XclTitle(game),original,Discover(home,game,original,previousHomes),log); }
            finally { guard.ReleaseMutex(); }
        }
    }
    internal static Result Select(string home,string id,string title,string original,IEnumerable<string> roots,Action<string> log) {
        bool xcl = id == "XCL";
        string sets = Path.GetFullPath(Path.Combine(home,"profiles",id,"save-sets"));
        var all = roots.Distinct(Paths).SelectMany(r=>ReadRoot(r,title,false).Concat(ReadRoot(r,title,true))).ToList();
        Func<Slot,bool> own = s=>s.Xcl==xcl && (Paths.Equals(s.Root,original) || Paths.Equals(Path.GetDirectoryName(s.Root),sets));
        var ordered = all.OrderByDescending(s=>s.Saved).ThenByDescending(own).ThenBy(s=>s.Root,Paths).ThenBy(s=>s.Name,StringComparer.Ordinal).ToList();
        var stories = ordered.Where(s=>s.Story).ToList();
        if (stories.Count==0) { log("未找到完整的剧情存档，使用项目默认目录。"); return null; }
        Slot latest = stories[0];
        var chosen = stories.GroupBy(s=>s.Name).Select(g=>g.First()).ToList();
        foreach(string name in new[]{"Player","SettingsProfileSettings"}) {
            var matches=ordered.Where(s=>s.Name==name);
            var extra=name=="Player" ? matches.FirstOrDefault(s=>Paths.Equals(s.Root,latest.Root)) :
                matches.FirstOrDefault(own);
            extra=extra ?? matches.FirstOrDefault();
            if(extra!=null) chosen.Add(extra);
        }
        string root=null;
        foreach(var group in all.Where(s=>s.Current && s.Xcl==xcl && Paths.Equals(Path.GetDirectoryName(s.Root),sets)).GroupBy(s=>s.Root,Paths)
            .OrderByDescending(g=>Paths.Equals(g.Key,latest.Root)).ThenBy(g=>g.Key,Paths)) {
            var native=group.Where(s=>s.Story).OrderByDescending(s=>s.NativeTime).FirstOrDefault();
            if(native!=null && native.Name==latest.Name && chosen.All(w=>group.Any(s=>s.Name==w.Name && s.Saved==w.Saved))) {
                root=group.Key; break;
            }
        }
        if(root==null) {
            Directory.CreateDirectory(sets);
            string key=Guid.NewGuid().ToString("N");
            string staged=Path.Combine(sets,"pending-"+key);
            string published=Path.Combine(sets,"game-"+key);
            Directory.CreateDirectory(staged);
            try {
                foreach(Slot slot in chosen) CopySlot(slot,staged,title,xcl);
                // Keep this project's video settings when importing a different project's story.
                string settings=xcl ? Path.Combine(title,"xcl.toml") : Path.Combine(TitleId,"storage","settings","settings.xml");
                var settingsRoot=new[]{original}.Concat(all.Where(own).OrderByDescending(s=>s.Saved).Select(s=>s.Root)).
                    Concat(new[]{latest.Root}).FirstOrDefault(r=>File.Exists(Path.Combine(r,settings)));
                if(settingsRoot!=null) {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(staged,settings)));
                    File.Copy(Path.Combine(settingsRoot,settings),Path.Combine(staged,settings));
                }
                Directory.Move(staged,published);
            } finally {
                if (Paths.Equals(Path.GetDirectoryName(Path.GetFullPath(staged)),sets) && Directory.Exists(staged) && Normal(staged)) Directory.Delete(staged,true);
            }
            root=published;
        }
        string summary=latest.Name+" · "+latest.Saved.ToLocalTime().ToString("MM-dd HH:mm:ss");
        log("自动读档 "+summary+"；识别 "+stories.Count+" 份剧情存档，"+chosen.Count(s=>s.Story)+" 个槽位。来源 "+latest.Root+"；运行目录 "+root);
        return new Result { Root=root, Summary=summary };
    }
}
