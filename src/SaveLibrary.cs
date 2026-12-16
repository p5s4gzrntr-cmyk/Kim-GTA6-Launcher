using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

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

    internal sealed class LarpSavePreview {
        internal string Text, Source, ImportDescription, ImportSource, ImportKey;
    }

    static IEnumerable<string> LarpSources(string home, string game, string destination) {
        var homes = new List<string> { home };
        using (var older = Registry.CurrentUser.OpenSubKey(@"Software\PortPilot")) {
            if (older != null) {
                homes.Add(older.GetValue("DataDirectory") as string);
                homes.AddRange(older.GetValue("PreviousDataDirectories") as string[] ?? new string[0]);
            }
        }
        homes.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PortPilot"));
        var existingHomes = homes.Where(p => !String.IsNullOrWhiteSpace(p) && Path.IsPathRooted(p)).Distinct(Paths);
        return Discover(home, game, destination, existingHomes)
            .Concat(existingHomes.SelectMany(folder => Directories(Path.Combine(folder, "LarpCity", "profiles"))
                .Select(profile => Path.Combine(profile, "data"))))
            .Concat(existingHomes.Select(folder => Path.Combine(folder,"LARP-AMD","profile","data")))
            .Concat(existingHomes.SelectMany(folder => LarpRuntime.Choices.Select(runtime=>runtime.Data(folder))))
            .Concat(new[] {Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "larp", "data")});
    }

    static string Describe(Slot slot) {
        return slot.Name + " · " + slot.Saved.ToLocalTime().ToString("MM-dd HH:mm:ss");
    }

    static Slot LocalLarpStory(string destination) {
        return ReadRoot(destination, "", false).Where(slot => slot.Story).OrderByDescending(slot => slot.Saved).FirstOrDefault();
    }

    static bool HasLarpProviderFiles(string destination) {
        string active = Native(Provider(destination));
        return Directory.Exists(active) && Directory.EnumerateFileSystemEntries(active).Any();
    }

    static List<Slot> AvailableLarpSlots(string destination, IEnumerable<string> sources) {
        return sources.Where(root => !String.IsNullOrWhiteSpace(root) && Directory.Exists(Native(root)))
            .Select(Path.GetFullPath).Where(root => !Paths.Equals(root, destination)).Distinct(Paths)
            .SelectMany(root => ReadRoot(root, "", false)).ToList();
    }

    static Slot LatestStory(IEnumerable<Slot> slots) {
        return slots.Where(slot => slot.Story).OrderByDescending(slot => slot.Saved)
            .ThenBy(slot => slot.Root, Paths).FirstOrDefault();
    }

    static string ImportKey(Slot slot) {
        return slot.Root + "|" + slot.Name + "|" + slot.Saved.Ticks;
    }

    internal static LarpSavePreview PreviewLarp(string home, string game, string destination) {
        return DescribeLarpProfile(destination, LarpSources(home, game, destination));
    }

    internal static LarpSavePreview DescribeLarpProfile(string destination, IEnumerable<string> sources) {
        destination = Path.GetFullPath(destination);
        Slot local = LocalLarpStory(destination);
        if (local != null) return new LarpSavePreview { Text = "本地剧情存档 · " + Describe(local), Source = local.Root };
        bool blocked = HasLarpProviderFiles(destination);
        Slot latest = LatestStory(AvailableLarpSlots(destination, sources));
        if (latest == null) return new LarpSavePreview {
            Text = blocked ? "现有目录里找不到完整剧情档" : "未找到可用剧情档",
            Source = destination
        };
        return new LarpSavePreview {
            Text = (blocked ? "可手动导入 · " : "启动时会导入 · ") + Describe(latest),
            Source = latest.Root,
            ImportKey = ImportKey(latest),
            ImportSource = latest.Root,
            ImportDescription = Describe(latest)
        };
    }

    internal static void PrepareLarpProfile(string home, string game, string destination, Action<string> log) {
        ImportLarpProfile(destination, LarpSources(home, game, destination), log);
    }

    internal static string RecoverLarpProfile(string home, string game, string destination, string confirmed) {
        if (String.IsNullOrEmpty(confirmed)) throw new ArgumentException("请重新选择要导入的旧存档。");
        string result = null;
        ImportLarpProfile(destination, LarpSources(home, game, destination), message => result = message, confirmed);
        return result;
    }

    internal static void ImportLarpProfile(string destination, IEnumerable<string> sources, Action<string> log, string confirmed = null) {
        destination = Path.GetFullPath(destination);
        string active = Provider(destination);
        var local = LocalLarpStory(destination);
        if (local != null) {
            if (confirmed != null) throw new IOException("这个目录已经有完整剧情存档，请重新查看存档预览。");
            log("本地存档 " + Describe(local));
            return;
        }
        if (confirmed == null && HasLarpProviderFiles(destination)) {
            log("现有目录里找不到完整剧情档。可在 Kim 中选择「导入旧档」。位置 " + active);
            return;
        }

        var slots = AvailableLarpSlots(destination, sources);
        var latest = LatestStory(slots);
        if (confirmed != null && (latest == null || !Paths.Equals(confirmed, ImportKey(latest))))
            throw new IOException("可导入的旧存档发生了变化，请核对新的槽位和时间后再导入。");
        if (latest == null) {
            log("没有找到可导入的完整旧剧情存档，使用当前项目目录。");
            return;
        }
        // Copy one profile's latest revision of each slot and its context.
        // Mixing unrelated providers can bring over another playthrough's Player state.
        var chosen = slots.Where(slot => Paths.Equals(slot.Root, latest.Root)).OrderByDescending(slot => slot.Saved)
            .ThenByDescending(slot => slot.Current).GroupBy(slot => slot.Name).Select(group => group.First()).ToArray();
        string parent = Path.GetDirectoryName(destination);
        string staged = Path.Combine(parent, ".save-import-" + Guid.NewGuid().ToString("N"));
        string backup = null;
        try {
            Directory.CreateDirectory(Native(staged));
            foreach (var slot in chosen) CopySlot(slot, staged, "", false);
            string storage = Path.Combine(TitleId, "storage");
            CopyMissingStorage(Path.Combine(latest.Root, storage), Path.Combine(destination, storage));
            Directory.CreateDirectory(Native(Path.GetDirectoryName(active)));
            if (Directory.Exists(Native(active))) {
                if (!Normal(active)) throw new IOException("现有存档目录指向另一个位置。");
                if (HasLarpProviderFiles(destination) && confirmed != null) {
                    if (LocalLarpStory(destination) != null) throw new IOException("检测到新的本地存档，导入已取消。");
                    string backups = Path.Combine(parent, "save-backups");
                    Directory.CreateDirectory(Native(backups));
                    backup = Path.Combine(backups, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                    Directory.Move(Native(active), Native(backup));
                } else {
                    Directory.Delete(Native(active), false);
                }
            }
            try {
                Directory.Move(Native(Provider(staged)), Native(active));
            } catch {
                if (backup != null && !Directory.Exists(Native(active)))
                    Directory.Move(Native(backup), Native(active));
                throw;
            }
        } finally {
            if (Paths.Equals(Path.GetDirectoryName(Path.GetFullPath(staged)), parent)
                && Directory.Exists(Native(staged)) && Normal(staged)) Directory.Delete(Native(staged), true);
        }
        log("已导入旧版存档 " + Describe(latest) + "（" + chosen.Count(slot => slot.Story) + " 个剧情槽位）"
            + (backup == null ? "" : " · 原目录备份 " + backup));
    }

    static void CopyMissingStorage(string source, string destination) {
        if (!Directory.Exists(Native(source)) || !Normal(source)) return;
        Directory.CreateDirectory(Native(destination));
        if (!Normal(destination)) throw new IOException("存档目录指向另一个位置，无法自动合并。");
        foreach (string path in Directory.GetFiles(Native(source)).Select(DisplayPath).Where(Normal)) {
            string target = Path.Combine(destination, Path.GetFileName(path));
            if (File.Exists(Native(target))) continue;
            string partial = target + ".kim-" + Guid.NewGuid().ToString("N");
            try {
                File.Copy(Native(path), Native(partial));
                if (!File.Exists(Native(target))) File.Move(Native(partial), Native(target));
            } finally {
                if (File.Exists(Native(partial))) File.Delete(Native(partial));
            }
        }
        foreach (string subdirectory in Directories(source))
            CopyMissingStorage(subdirectory, Path.Combine(destination, Path.GetFileName(subdirectory)));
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
