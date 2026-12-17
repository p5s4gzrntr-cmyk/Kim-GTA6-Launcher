using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal sealed class LarpRuntime {
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetWindowStyle(IntPtr window, int index);
    const int StyleIndex = -16;
    const int Caption = 0x00C00000;
    internal const string VodkaVersion = "0.7.7";
    internal const string PreviousVodkaVersion = "0.7.6";
    internal const string ModVersion = "0.13.0-alpha";
    internal static readonly LarpRuntime Vodka = new LarpRuntime("NVIDIA / AMD（实验性）", "vodka");
    internal static readonly LarpRuntime Bogdy = new LarpRuntime("VIctory-Bogdy 2.5.0 · AMD","bogdy");
    internal static readonly LarpRuntime Rdna = new LarpRuntime("Vodka-RDNA 1.4.2-pre.1 · 预发布","vodka-rdna");
    internal static readonly LarpRuntime[] Choices = { Bogdy, Vodka, Rdna };
    internal bool SupportsMods { get { return true; } }
    internal bool SupportsPicture { get { return true; } }
    internal string Prefix { get { return this==Bogdy ? "BOGDY_" : "LARP_"; } }
    internal string ProjectUrl {
        get {
            if(IsVodka)return VodkaUrl;
            return this==Bogdy ? "https://git.victorybogdy.com/victory-bogdy/victory-bogdy/releases/tag/v2.5.0" :
                "https://github.com/VGLALALA/vodka-rdna/releases/tag/v1.4.2-pre.1";
        }
    }
    string CoreVersion { get { return this==Bogdy ? "2.5.0":"1.4.2-pre.1"; } }
    string ProjectFolder { get { return this==Bogdy ? "VIctory-Bogdy":"Vodka-RDNA"; } }
    internal string CoreHash { get { return this==Bogdy ?
        "C65F9BD6954E8EB4E6E6829306CE56F2AEF4939E7F18E5D30E713796220A34AA" :
        "39ADF040EAE0671EE920671571EE80682B8C91A4A1F721ECEACB3ACB8F2CE8B0"; } }

    bool CorrectCore(string path) {
        if(!File.Exists(path)) return false;
        using(var sha=SHA256.Create())
        using(var stream=File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")==CoreHash;
    }

    static bool CheckShaderFiles(string folder,bool bogdy) {
        int count=0, amdCount=0;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(bogdy?"bogdy.zip":"vodka-win64.zip"))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)) {
            foreach(var item in zip.Entries) {
                if(item.Name.Length==0) continue;
                if(item.FullName.StartsWith("shader-replace/",StringComparison.Ordinal)) count++;
                else if(bogdy && item.FullName.StartsWith("shader-replace-amd/",StringComparison.Ordinal)) amdCount++;
                else continue;
                var file=new FileInfo(Path.Combine(folder,item.FullName));
                if(!file.Exists || file.Length!=item.Length) return false;
            }
        }
        return bogdy ? count==180 && amdCount==178 : count==183 && HasVodkaBindings(Path.Combine(folder,"shader-replace"));
    }

    void PrepareBranchFiles(string folder,string exe,bool native) {
        bool bogdy=this==Bogdy;
        string mark=Path.Combine(folder,".kim-ready");
        string build=CoreHash+(bogdy?"":"-"+VodkaVersion);
        string shaders=Path.Combine(folder,"shader-replace");
        bool ok=File.Exists(mark) && File.ReadAllText(mark)==build && CorrectCore(exe) &&
            CheckShaderFiles(folder,bogdy);
        foreach(var name in new[]{"D3D12/D3D12Core.dll","fsr/amd_fidelityfx_loader_dx12.dll","fsr/amd_fidelityfx_upscaler_dx12.dll",
            "fsr/amd_fidelityfx_framegeneration_dx12.dll","xess/libxess.dll","xess/libxess_fg.dll","xess/libxell.dll"})
            ok &= File.Exists(Path.Combine(folder,name));
        if(bogdy)ok &= File.Exists(Path.Combine(folder,"SDL3.dll"));
        if(!ok) {
            if(bogdy) {
                Extract("bogdy.zip","",folder);
            } else {
                Extract("rdna.zip","",folder,"vodka.exe");
                Extract("rdna.zip","",folder,"LICENSE");
                Extract("rdna.zip","licenses/",Path.Combine(folder,"licenses"));
                foreach(var name in new[]{"D3D12","fsr","xess"})
                    Extract("vodka-runtimes.zip",name+"/",Path.Combine(folder,name));
                Extract("vodka-win64.zip","shader-replace/",shaders);
            }
            if(!CorrectCore(exe) || !CheckShaderFiles(folder,bogdy))
                throw new InvalidDataException(Vendor+" 主程序或着色器校验失败。");
            File.WriteAllText(mark,build);
        }
        if(native) {
            var mods=Path.Combine(folder,"mods");
            if(!File.Exists(Path.Combine(mods,"ViceHook.dll")) || !File.Exists(Path.Combine(mods,"BogdyMenu.asi")))
                Extract("bogdy.zip","mods/",mods);
            var settings=Path.Combine(mods,"BogdyMenu","settings.ini");
            if(!File.Exists(settings)) File.WriteAllText(settings,"language=zh-CN\r\nmenu_key=F4\r\n",new UTF8Encoding(false));
        }
    }

    static void RadeonDefaults(System.Collections.Specialized.StringDictionary env, Hardware card) {
        env["BOGDY_HOST_MAX_WAVE"]="32";
        env["BOGDY_DSTORAGE_STAGING_MB"]="256";
        env["BOGDY_DSTORAGE_PRIORITY"]="above";
        env["BOGDY_THIN_BOOST"]="highest";
        env["BOGDY_THIN_REWRITE_BOOST"]="1";
        env["BOGDY_DSTORAGE_YIELD_MS"]="4";
        env["BOGDY_THIN_SLOW_MS"]="30";
        env["BOGDY_FSR_FG_PROXY"]="0";
        env["BOGDY_OPT_VIEW_MIRROR"]="1";
        env["BOGDY_OPT_RELEASE_HELD"]="1";
        env["BOGDY_FEED_QUEUES"]="1";
        env["BOGDY_CORE_THREADS"]="main";
        env["BOGDY_COLD_SKIP"]="1";
        env["BOGDY_FSR_FG_PACING_TUNING"]="1";
        if(Environment.ProcessorCount<=12)env["BOGDY_SUBRENDER_WORKERS"]="6";
        env["BOGDY_KEPT_MIPS_MB"]=card.VramGiB>=15?"2048":"1024";
        env["BOGDY_VRAM_TARGET_PCT"]="88";
        if(card.Ram>=15UL<<30) { env["BOGDY_KEEP_DRAWN_PIPELINES"]="1";env["BOGDY_PRELOAD_NO_DEPTH"]="all"; }
        if(card.Ram>=31UL<<30) { env["BOGDY_KEEP_QUAD"]="all";env["BOGDY_DSTORAGE_PREFETCH_MB"]="6144"; }
    }

    ProcessStartInfo PrepareExtra(string root,string game,LarpLaunchOptions selection) {
        bool bogdy=this==Bogdy;
        string folder=RuntimeFolder(root,selection.Mods);
        string exe=Path.Combine(folder,bogdy?"victory-amd.exe":"vodka.exe");
        PrepareBranchFiles(folder,exe,selection.Mods==LarpMods.BogdyMenu);
        var prior = Path.Combine(root,ProjectFolder,"runtime",bogdy?"2.4.0":"1.4.1-pre.4");
        if(selection.Mods!=LarpMods.Off)
            prior=Path.Combine(prior,"variants",selection.Mods==LarpMods.Menyoo?"menyoo431":selection.Mods.ToString());
        SeedVodkaPreference(prior,folder,"bindings.ini");
        SeedVodkaPreference(prior,folder,"settings.ini");
        if(selection.Mods==LarpMods.Menyoo) InstallMenu(folder,prior);
        if(selection.Kerosene)InstallKerosene(folder,prior,!bogdy);
        var console=selection.Console;
        if(console==LarpConsole.Follow) {
            console=LarpConsole.SeriesX;
            string ini=Path.Combine(Data(root),"7952987A","settings.ini");
            if(bogdy && File.Exists(ini) && Regex.IsMatch(File.ReadAllText(ini),@"(?im)^\s*picture_mode\s*=\s*series-s(?:-fsr)?\b"))
                console=LarpConsole.SeriesS;
        }
        string args=LaunchArguments(game,console);
        Hardware card=bogdy?new Hardware():null;
        if(bogdy) {
            if(card.Vendor==0x1002 && card.Video>0 && card.VramGiB<=8.5)
                args+=card.VramGiB<=6.5?" --stream-budget 2000":" --stream-budget 2500";
            args+=" -- -skipToIIS";
        }
        string rate=selection.FrameRate>0?selection.FrameRate.ToString(CultureInfo.InvariantCulture):null;
        var start=CreateLaunch(root,exe,args,folder,rate,selection.Window);
        var env=start.EnvironmentVariables;
        string prefix=Prefix;
        env[prefix+"FSR_PATH"]=Path.Combine(folder,"fsr");
        env[prefix+"XESS_PATH"]=Path.Combine(folder,"xess");
        if(bogdy) {
            env["BOGDY_GAME_DIR"]=Path.GetDirectoryName(Path.GetFullPath(game));
            env["BOGDY_LANGUAGE"]="zh-CN";
            if(card.Vendor==0x1002) RadeonDefaults(env,card);
        } else env["LARP_OVERLAY_LANG"]="zh-CN";
        if(selection.Resolution!=null)env[prefix+"RESOLUTION"]=selection.Resolution;
        if(selection.Upscaler!=null && (selection.Upscaler=="fsr" || (!bogdy && selection.Upscaler=="xess")))
            env[prefix+"UPSCALER"]=selection.Upscaler;
        if(selection.Mods==LarpMods.Off)env[prefix+"NO_MODS"]="1";

        return start;
    }


    internal const string ModUrl = "https://github.com/ACDevkit/Kerosene/releases/tag/v" + ModVersion;
    internal const string VodkaUrl = "https://github.com/skuza-oss/vodka/releases/tag/v" + VodkaVersion;
    internal string Vendor { get; private set; }
    internal string Id { get; private set; }
    internal bool IsVodka { get { return this == Vodka; } }
    internal bool SupportsNvidiaHeap { get { return IsVodka; } }

    LarpRuntime(string vendor, string id) { Vendor = vendor; Id = id; }
    public override string ToString() { return IsVodka ? "Vodka v"+VodkaVersion+" · "+Vendor : Vendor; }

    internal string RuntimeFolder(string root) {
        if (IsVodka) return Path.Combine(root, "Vodka", "runtime", VodkaVersion);
        return Path.Combine(root,ProjectFolder,"runtime",CoreVersion);
    }

    internal string RuntimeFolder(string root, LarpMods mods) {
        string canonical = RuntimeFolder(root);
        if(mods==LarpMods.Menyoo)
            return IsVodka ? Path.Combine(root,"Vodka","runtime","variants",VodkaVersion,"menyoo431")
                : Path.Combine(canonical,"variants","menyoo431");
        if (IsVodka) {
            if (mods == LarpMods.Kerosene) return VodkaKeroseneFolder(root, VodkaVersion);
            if (mods == LarpMods.Off) return canonical;
            throw new ArgumentOutOfRangeException("mods");
        }
        return mods==LarpMods.Off?canonical:Path.Combine(canonical,"variants",mods.ToString());
    }

    internal static string VodkaKeroseneFolder(string root, string version) {
        return Path.Combine(root, "Vodka", "runtime", "variants", version, "kerosene");
    }

    string Profile(string root) {
        return Path.Combine(root,IsVodka?"Vodka":ProjectFolder,"profile");
    }

    internal string Cache(string root) { return Path.Combine(Profile(root), "cache"); }
    internal string Logs(string root) { return Path.Combine(Profile(root), "logs"); }
    internal string Data(string root) { return Path.Combine(Profile(root), "data"); }

    internal LarpExit LatestRun(string root) {
        string folder = Logs(root);
        if (!Directory.Exists(folder)) return null;
        string mostRecent = null;
        foreach (string candidate in Directory.EnumerateFiles(folder, "play-*.log")) {
            if (StringComparer.Ordinal.Compare(candidate, mostRecent) > 0) mostRecent = candidate;
        }
        if (mostRecent == null) return null;
        var session = new LarpSession(new LarpLaunchOptions(), null);
        int? exit = null;
        using (var stream = File.Open(mostRecent, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream, Encoding.UTF8)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                if (line.StartsWith("nvidia ", StringComparison.Ordinal)) session.Observe(line);
                int code;
                if (line.StartsWith("Exit ", StringComparison.Ordinal) && Int32.TryParse(line.Substring(5), out code))
                    exit = code;
            }
        }
        return exit.HasValue ? session.Finish(exit.Value, mostRecent) : null;
    }

    internal ProcessStartInfo Prepare(string root, string game, LarpLaunchOptions selection) {
        if (!GameLocation.IsGame(game)) {
            throw new ArgumentException("请选择游戏文件夹或原版 game_scarlett_master.exe。");
        }
        if(selection.Mods==LarpMods.BogdyMenu && this!=Bogdy) throw new ArgumentException("此菜单仅适用于 Bogdy。");
        if (IsVodka) return PrepareVodka(root,game,selection);
        return PrepareExtra(root,game,selection);
    }

    ProcessStartInfo PrepareVodka(string root, string game, LarpLaunchOptions selection) {
        string folder = RuntimeFolder(root, selection.Mods);
        string executable = Path.Combine(folder, "vodka.exe");
        EnsureVodkaFiles(folder, executable);
        Func<string, string> priorLayout = version => selection.Mods == LarpMods.Off
            ? Path.Combine(root, "Vodka", "runtime", version)
            : Path.Combine(root, "Vodka", "runtime", "variants", version, Path.GetFileName(folder));
        string previous = priorLayout(PreviousVodkaVersion);
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.5");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.4");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.3");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.2");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.1");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.0");
        // Carry forward only preferences from the matching layout, never old binaries.
        SeedVodkaPreference(previous, folder, "bindings.ini");
        SeedVodkaPreference(previous, folder, "settings.ini");
        if(selection.Mods==LarpMods.Menyoo) InstallMenu(folder,previous);
        if (selection.Kerosene) {
            string currentKero = VodkaKeroseneFolder(root, VodkaVersion);
            string prior = File.Exists(Path.Combine(currentKero, "mods", "Kerosene", "settings.ini"))
                ? currentKero : VodkaKeroseneFolder(root, PreviousVodkaVersion);
            if (File.Exists(Path.Combine(previous, "mods", "Kerosene", "settings.ini")))
                prior = previous;
            else if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.7.5");
            if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.7.4");
            if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.7.3");
            if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.7.2");
            if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.7.1");
            if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.7.0");
            if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
                prior = VodkaKeroseneFolder(root, "0.5.5");
            InstallKerosene(folder, prior, true);
            string loader = Path.Combine(folder, "xinput1_4.dll");
            if (!File.Exists(loader)) Extract("kerosene-larp.zip", "bin/", folder, "xinput1_4.dll");
            if (!File.Exists(loader)) throw new FileNotFoundException("缺少 Vodka 的 Kerosene 加载组件。", loader);
        }
        string rate = selection.FrameRate > 0 ? selection.FrameRate.ToString(CultureInfo.InvariantCulture) : null;
        var start = CreateLaunch(root, executable, LaunchArguments(game, selection.Console), folder, rate, selection.Window);
        if (selection.Resolution != null) start.EnvironmentVariables["LARP_RESOLUTION"] = selection.Resolution;
        // Vodka reads these options once, before the first pipeline is created.
        start.EnvironmentVariables["LARP_LAZY_PIPELINES"] = selection.Warmup == VodkaWarmup.Full ? "0" : "1";
        start.EnvironmentVariables["LARP_LAZY_DRAWN_REPLAY"] = selection.Warmup == VodkaWarmup.Balanced ? "1" : "0";
        if (selection.Upscaler != null) start.EnvironmentVariables["LARP_UPSCALER"] = selection.Upscaler;
        start.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(folder, "dlss");
        start.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(folder, "fsr");
        start.EnvironmentVariables["LARP_STREAMLINE_DIR"] = Path.Combine(folder, "streamline");
        string xessFolder = Path.Combine(folder, "xess");
        if (!File.Exists(Path.Combine(xessFolder, "libxess.dll")) || !File.Exists(Path.Combine(xessFolder, "libxess_fg.dll")) ||
            !File.Exists(Path.Combine(xessFolder, "libxell.dll")) || !File.Exists(Path.Combine(xessFolder, "LICENSE.txt")))
            Extract("vodka-runtimes.zip", "xess/", xessFolder);
        start.EnvironmentVariables["LARP_XESS_PATH"] = xessFolder;
        if (selection.Mods == LarpMods.Off) start.EnvironmentVariables["LARP_NO_MODS"] = "1";
        try { FrameWarp.Deploy(root,folder); }
        catch (IOException ex) { Trace.TraceWarning("Optional Frame Warp: " + ex.Message); }
        catch (UnauthorizedAccessException ex) { Trace.TraceWarning("Optional Frame Warp: " + ex.Message); }
        string model=NeuralModel.ModelPath(root,selection.Mods);
        if(!File.Exists(model) && NeuralModel.Enabled(root))NeuralModel.Install(root,NeuralModel.Bundled,true);
        return start;
    }

    static void SeedVodkaPreference(string previous, string folder, string name) {
        string target = Path.Combine(folder, name);
        string source = Path.Combine(previous, name);
        if (File.Exists(target) || !File.Exists(source)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        File.Copy(source, target, false);
    }

    // Direct bindings are part of the replacement shader, even on a warm install.
    static bool HasVodkaBindings(string shaders) {
        foreach (string id in new[] { "2dc364df5d3278b8", "34fb51b8a0312e82", "940c2635dc1312f4", "f0c91b4d2578f5bf" })
            foreach (string ext in new[] { "dxil", "cbvs", "srvs", "tsrvs", "tuavs" }) {
                var file = new FileInfo(Path.Combine(shaders, id + ".compute." + ext));
                if (!file.Exists || file.Length == 0) return false;
            }
        return true;
    }

    static void EnsureVodkaFiles(string folder, string executable) {
        string marker = Path.Combine(folder, ".kim-runtime-ready");
        const string packageLayout = VodkaVersion + "-f10-zh";
        string shaders = Path.Combine(folder, "shader-replace");
        string[] required = { executable,
            Path.Combine(folder, "D3D12", "D3D12Core.dll"),
            Path.Combine(folder, "dlss", "nvngx_dlss.dll"),
            Path.Combine(folder, "fsr", "amd_fidelityfx_loader_dx12.dll"),
            Path.Combine(folder, "fsr", "amd_fidelityfx_framegeneration_dx12.dll"),
            Path.Combine(folder, "fsr", "amd_fidelityfx_upscaler_dx12.dll"),
            Path.Combine(folder, "streamline", "sl.interposer.dll"), Path.Combine(folder, "streamline", "sl.common.dll"),
            Path.Combine(folder, "streamline", "sl.dlss_g.dll"), Path.Combine(folder, "streamline", "sl.reflex.dll"),
            Path.Combine(folder, "streamline", "sl.pcl.dll"), Path.Combine(folder, "streamline", "nvngx_dlssg.dll") };
        if (!File.Exists(marker) || File.ReadAllText(marker) != packageLayout || Array.Exists(required, file => !File.Exists(file))) {
            Extract("vodka-win64.zip", "", folder, "vodka.exe");
            Extract("vodka-win64.zip", "", folder, "LICENSE");
            Extract("vodka-win64.zip", "licenses/", Path.Combine(folder, "licenses"));
            Extract("vodka-runtimes.zip", "", folder);
            if (Array.Exists(required, file => !File.Exists(file))) throw new InvalidDataException("Vodka 运行组件不完整。");
        } else if (CheckShaderFiles(folder,false)) {
            return;
        }
        Extract("vodka-win64.zip", "shader-replace/", shaders);
        if (!CheckShaderFiles(folder,false))
            throw new InvalidDataException("Vodka 着色器绑定文件不完整。");
        File.WriteAllText(marker, packageLayout);
    }

    static string LaunchArguments(string game, LarpConsole console) {
        string arguments = "run \"" + Path.GetFullPath(game) + "\" --execute";
        if (console == LarpConsole.SeriesX) arguments += " --console series-x";
        if (console == LarpConsole.SeriesS) arguments += " --console series-s";
        return arguments;
    }

    ProcessStartInfo CreateLaunch(string root, string executable, string arguments, string folder, string rate, LarpWindow window) {
        string cache = Cache(root);
        string data = Data(root);
        Directory.CreateDirectory(cache);
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(Logs(root));
        var start = new ProcessStartInfo(executable, arguments) {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        var inherited = new List<string>();
        foreach (string key in start.EnvironmentVariables.Keys)
            if (key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase) || key.StartsWith("BOGDY_", StringComparison.OrdinalIgnoreCase)) inherited.Add(key);
        foreach (string key in inherited) start.EnvironmentVariables.Remove(key);
        var env=start.EnvironmentVariables;
        env[Prefix+"CACHE_DIR"]=cache;
        env[Prefix+"DATA_DIR"]=data;
        if(rate!=null)env[Prefix+"FRAME_RATE"]=rate;
        if(window==LarpWindow.Borderless)env[Prefix+"DISPLAY_MODE"]="borderless";
        if(window==LarpWindow.Windowed)env[Prefix+"DISPLAY_MODE"]="windowed";
        return start;
    }

    // Copy data files only, once per install. Do not carry over native plugins or scripts.
    static void CopyUserFiles(string source,string dst,int depth) {
        if(depth>5 || !Directory.Exists(source) || String.Equals(source,dst,StringComparison.OrdinalIgnoreCase)) return;
        if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0 ||
            (Directory.Exists(dst) && (File.GetAttributes(dst)&FileAttributes.ReparsePoint)!=0))return;
        foreach(string file in Directory.EnumerateFiles(source)) {
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0 ||
                !Regex.IsMatch(file,@"\.(ini|json|txt|xml|csv|cfg)$",RegexOptions.IgnoreCase))continue;
            var target=Path.Combine(dst,Path.GetFileName(file));
            if(File.Exists(target))continue;
            Directory.CreateDirectory(dst);
            File.Copy(file,target,false);
        }
        foreach(string sub in Directory.EnumerateDirectories(source)) {
            string name=Path.GetFileName(sub);
            if(!Regex.IsMatch(name,"^(locales|plugins|scripts|cache|logs)$",RegexOptions.IgnoreCase))
                CopyUserFiles(sub,Path.Combine(dst,name),depth+1);
        }
    }

    static void InstallKerosene(string larp, string originalLarp, bool vodka = false) {
        string mods = Path.Combine(larp, "mods");
        string marker = Path.Combine(mods, ".kim-kerosene-" + ModVersion);
        if (!File.Exists(marker) || !File.Exists(Path.Combine(mods, "Kerosene.asi"))
            || !File.Exists(Path.Combine(mods, "ViceHook.dll"))
            || !File.Exists(Path.Combine(mods, "Kerosene", "locales", "zh-CN.ini"))) {
            Extract("kerosene-larp.zip", "mods/", mods);
            if (vodka) Extract("kerosene-larp.zip", "bin/", larp, "xinput1_4.dll");
            Extract("kerosene-larp.zip", "licenses/", Path.Combine(larp, "Kerosene-licenses"));
            CopyUserFiles(Path.Combine(originalLarp,"mods","Kerosene"),Path.Combine(mods,"Kerosene"),0);
            File.WriteAllText(marker, ModVersion);
        }
        if (vodka && !File.Exists(Path.Combine(larp,"xinput1_4.dll"))) throw new InvalidDataException("KERO 加载组件缺失，请检查防护记录。");
        string controllerFolder = larp;
        if (!File.Exists(Path.Combine(controllerFolder, "SDL3.dll")))
            Extract("kerosene-larp.zip", "sdl3/", controllerFolder, "SDL3.dll");
        string settings = Path.Combine(mods, "Kerosene", "settings.ini");
        if (!File.Exists(settings)) {
            string prior = Path.Combine(originalLarp, "mods", "Kerosene", "settings.ini");
            if (File.Exists(prior)) File.Copy(prior, settings);
            else File.WriteAllText(settings, "language=zh-CN\r\n", new UTF8Encoding(false));
        }
    }

    static bool MenuMatches(string file) {
        if(!File.Exists(file))return false;
        using(var sha=SHA256.Create())
        using(var stream=File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")=="01F2DDBAA677C048B7412E42AB86BE23CDDE111D6D088C0B5A028FF8E86C0676";
    }
    static void InstallMenu(string folder,string prior) {
        string core=Path.Combine(folder,"mods","MenyooDX12.dll");
        string stuff=Path.Combine(folder,"mods","menyooStuff");
        string sample=Path.Combine(stuff,"menyooConfig.example.ini");
        string config=Path.Combine(stuff,"menyooConfig.ini");
        string locale=Path.Combine(stuff,"languages","zh-CN.json");
        string marker=Path.Combine(folder,".kim-menu-431");
        if(File.Exists(core) && !MenuMatches(core))
            throw new InvalidDataException("Menyoo 组件校验失败，请先关闭修改器并检查防护记录。");
        if(!File.Exists(core) && File.Exists(marker))
            throw new InvalidDataException("Menyoo 组件缺失，请先关闭修改器并检查防护记录。");
        if(!File.Exists(marker) || !File.Exists(locale) || !File.Exists(sample)) {
            Extract("menyoo431.zip","",folder);
            if(!MenuMatches(core) || !File.Exists(locale) || !File.Exists(sample))
                throw new InvalidDataException("Menyoo 4.3.1 文件不完整。");
            File.WriteAllText(marker,"4.3.1");
        }
        SeedVodkaPreference(prior,folder,Path.Combine("mods","menyooStuff","menyooConfig.ini"));
        if(!File.Exists(config)) {
            string original=File.ReadAllText(sample);
            string cfg=Regex.Replace(original,@"(?im)^([ \t]*open_key[ \t]*=[ \t]*)118\b",m=>m.Groups[1].Value+"45");
            if(cfg==original)throw new InvalidDataException("Menyoo 未找到默认快捷键。");
            File.WriteAllText(config,cfg+"\r\n[ui]\r\nlanguage = zh-CN\r\n",new UTF8Encoding(false));
        }
    }

    static void Extract(string resource, string prefix, string destination, string only = null) {
        string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) {
            if (input == null) throw new InvalidDataException("启动器缺少组件 " + resource);
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) {
                foreach (var entry in zip.Entries) {
                    if(resource=="bogdy.zip" && prefix=="" && entry.FullName.StartsWith("mods/",StringComparison.OrdinalIgnoreCase)) continue;
                    if (entry.Name.Length == 0 || !entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string relative = entry.FullName.Substring(prefix.Length);
                    if (only != null && !String.Equals(relative, only, StringComparison.Ordinal)) continue;
                    string target = Path.GetFullPath(Path.Combine(root, relative));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("组件包含无效的文件路径。");
                    if (File.Exists(target) && (entry.Name == "options.ini" || entry.Name == "controls.ini" || entry.Name == "settings.ini")) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    string temp = Path.Combine(Path.GetDirectoryName(target),Path.GetRandomFileName());
                    target=SaveLibrary.Native(target);
                    temp=SaveLibrary.Native(temp);
                    try {
                        using (var source = entry.Open())
                        using (var output = new FileStream(temp,FileMode.CreateNew,FileAccess.Write)) source.CopyTo(output);
                        if (File.Exists(target)) File.Replace(temp, target, null);
                        else File.Move(temp, target);
                    } finally {
                        if (File.Exists(temp)) File.Delete(temp);
                    }
                }
            }
        }
    }

    internal LarpExit Play(string root, string game, LarpLaunchOptions selection,
            Action<string> report, Action<string> updatePicture) {
        return WithIdleProfile(root, () => {
            report("正在解包或检查运行组件…");
            var start = Prepare(root, game, selection);
            var session = new LarpSession(selection, start.EnvironmentVariables[Prefix+"FRAME_RATE"]);
            string logPath = Path.Combine(Logs(root), "play-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".log");
            using (var log = new StreamWriter(logPath, false, new UTF8Encoding(false)))
            using (var process = new Process()) {
                log.AutoFlush = true;
                log.WriteLine(ToString() + " · " + LarpLaunchOptions.ModLabel(selection.Mods));
                if (IsVodka)
                    log.WriteLine("Kim 管线 · " + LarpLaunchOptions.WarmupLabel(selection.Warmup) +
                        " · LARP_LAZY_PIPELINES=" + start.EnvironmentVariables["LARP_LAZY_PIPELINES"] +
                        " LARP_LAZY_DRAWN_REPLAY=" + start.EnvironmentVariables["LARP_LAZY_DRAWN_REPLAY"]);
                if (IsVodka && selection.Upscaler != null)
                    log.WriteLine("Kim 启动上采样 · " + (selection.Upscaler == "xess" ? "Intel XeSS" : selection.Upscaler == "fsr" ? "AMD FSR" : "NVIDIA DLSS"));
                report("正在检查剧情存档…");
                SaveLibrary.PrepareLarpProfile(root, game, Data(root),
                    message => { log.WriteLine(message); report(message); });
                process.StartInfo = start;
                string picture = null;
                var clock = Stopwatch.StartNew();
                long nextWindowRead = 0;
                DataReceivedEventHandler receive = delegate(object sender, DataReceivedEventArgs evt) {
                    if (evt.Data == null) return;
                    lock (log) {
                        log.WriteLine(evt.Data);
                        string progress = session.Observe(evt.Data);
                        if (clock.ElapsedMilliseconds >= nextWindowRead) {
                            nextWindowRead = clock.ElapsedMilliseconds + 1200;
                            ApplyWindowReadback(process, session);
                        }
                        string nextPicture = session.Picture;
                        if (picture != nextPicture && nextPicture.Length > 0) {
                            picture = nextPicture;
                            updatePicture(picture);
                        }
                        if (progress != null) report(progress);
                    }
                };
                process.OutputDataReceived += receive;
                process.ErrorDataReceived += receive;
                if (!process.Start()) throw new InvalidOperationException("无法启动 " + ToString() + "。");
                report("游戏进程已打开，等待读取画面和管线状态…");
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();
                log.WriteLine("Exit " + process.ExitCode);
                return session.Finish(process.ExitCode, logPath);
            }
        });
    }

    static void ApplyWindowReadback(Process process, LarpSession session) {
        try {
            process.Refresh();
            IntPtr window = process.MainWindowHandle;
            if (window == IntPtr.Zero) return;
            int style = GetWindowStyle(window, StyleIndex);
            if (style != 0) session.SetWindowStyle((style & Caption) == Caption);
        } catch (InvalidOperationException) {
            // An exit can race the last messages on stdout.
        } catch (System.ComponentModel.Win32Exception) {
            // Keep the information from the runtime log if Windows denies a read.
        }
    }

    internal void ApplyVodkaNvidiaProfile(string root) {
        if (!IsVodka) throw new InvalidOperationException("请先选择 Vodka。");
        WithIdleProfile(root, () => {
            EnsureGameClosed();
            string folder = RuntimeFolder(root);
            string executable = Path.Combine(folder, "vodka.exe");
            EnsureVodkaFiles(folder, executable);
            // Use the stock runtime folder, where Kim does not install Kerosene or its loader.
            if (File.Exists(Path.Combine(folder, "xinput1_4.dll")))
                throw new InvalidOperationException("Vodka 原版目录中有外部加载组件，无法在这里运行管理员工具。");
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("vodka-win64.zip"))
            using (var archive = new ZipArchive(resource, ZipArchiveMode.Read))
            using (var bundledFile = archive.GetEntry("vodka.exe").Open())
            using (var installedFile = File.OpenRead(executable))
            using (var sha = SHA256.Create()) {
                string bundled = BitConverter.ToString(sha.ComputeHash(bundledFile));
                string installed = BitConverter.ToString(sha.ComputeHash(installedFile));
                if (bundled != installed) throw new InvalidDataException("未能核验 Vodka 运行器，驱动配置没有调整。");
            }
            RunElevatedProfileTool(executable, "nvprofile");
            return true;
        });
    }

    static void RunElevatedProfileTool(string executable, string arguments) {
        var change = new ProcessStartInfo(executable, arguments) {
            UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(executable)
        };
        using (var elevated = Process.Start(change)) {
            if (elevated == null) throw new IOException("无法打开 NVIDIA 配置工具。");
            elevated.WaitForExit();
            if (elevated.ExitCode != 0) throw new IOException("NVIDIA 配置工具退出，代码 " + elevated.ExitCode);
        }
    }

    internal static void EnsureGameClosed() {
        foreach (string name in new[] { "larp", "vodka", "victory-amd" }) {
            var active = Process.GetProcessesByName(name);
            foreach (var process in active) process.Dispose();
            if (active.Length > 0) throw new InvalidOperationException("请先正常退出游戏。");
        }
    }

    internal static T WithIdleProfile<T>(string root, Func<T> action) {
        using (var lockFile = new Mutex(false, SessionName(root))) {
            bool held;
            try { held = lockFile.WaitOne(0); }
            catch (AbandonedMutexException) { held = true; }
            if (!held) throw new InvalidOperationException("这个 Kim 数据目录正在使用中。");
            try { return action(); }
            finally { lockFile.ReleaseMutex(); }
        }
    }

    static string SessionName(string root) {
        using (var sha = SHA256.Create()) {
            byte[] path = Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant());
            return @"Local\KimGTA6Larp-" + BitConverter.ToString(sha.ComputeHash(path)).Replace("-", "");
        }
    }
}
