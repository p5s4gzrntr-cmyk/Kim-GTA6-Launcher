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
    internal const string Version = "1.4-rc.1";
    internal const string VodkaVersion = "0.7.5";
    internal const string PreviousVodkaVersion = "0.7.4";
    internal const string ModVersion = "0.12.1-alpha";
    internal static readonly LarpRuntime Nvidia = new LarpRuntime("NVIDIA", "nvidia");
    internal static readonly LarpRuntime Amd = new LarpRuntime("AMD", "amd");
    internal static readonly LarpRuntime Vodka = new LarpRuntime("NVIDIA / AMD（实验性）", "vodka");
    internal static readonly LarpRuntime LarpAmd = new LarpRuntime("LARP-AMD 4.7.3","larp-amd");
    internal static readonly LarpRuntime[] Choices = { Vodka, LarpAmd, Nvidia, Amd };
    internal bool IsPreview { get { return this==Nvidia || this==Amd; } }
    internal bool SupportsMods { get { return true; } }
    internal bool SupportsPicture { get { return !IsPreview; } }
    internal string Prefix { get { return "LARP_"; } }
    internal string ProjectUrl {
        get {
            if(IsVodka)return VodkaUrl;
            if(this==LarpAmd)return "https://github.com/iceboerg00/larp-amd/releases/tag/amd-4.7.3";
            return ReleaseUrl;
        }
    }
    string CoreVersion { get { return "4.7.3"; } }
    string ProjectFolder { get { return "LARP-AMD"; } }
    internal string CoreHash {
        get {
            return "A2CB53AC29D8CCD6167BE4F5F1BC39F47744B49AA44A2E1FE1F23E19DD8F9ABE";
        }
    }

    ProcessStartInfo PrepareExtra(string root,string game,LarpLaunchOptions selection) {
        string folder=RuntimeFolder(root,selection.Mods);
        string bin=Path.Combine(folder,"bin");
        string exe=Path.Combine(bin,"larp.exe");
        string marker=Path.Combine(folder,".kim-ready-"+CoreVersion);
        string package="larp-amd-473.zip";
        if(!File.Exists(marker)||!File.Exists(exe)||!Directory.Exists(Path.Combine(bin,"shader-replace"))||
            !File.Exists(Path.Combine(bin,"D3D12","D3D12Core.dll"))||
            !File.Exists(Path.Combine(bin,"dlss","nvngx_dlss.dll"))||
            !File.Exists(Path.Combine(bin,"fsr","amd_fidelityfx_loader_dx12.dll"))||
            (this!=LarpAmd&&!File.Exists(Path.Combine(bin,"streamline","sl.common.dll")))||
            (!File.Exists(Path.Combine(bin,"xess","libxess.dll")))){
            Extract(package,"",folder);
            // Preserve each project's own D3D12, SDL, AMD and NVIDIA files when supplied.
            if(this!=LarpAmd)foreach(string lib in new[]{"dlss","fsr","streamline"})
                Extract("vodka-runtimes.zip",lib+"/",Path.Combine(bin,lib));
            Extract("vodka-runtimes.zip","xess/",Path.Combine(bin,"xess"));
            if(!Directory.Exists(Path.Combine(bin,"shader-replace"))||!File.Exists(exe))throw new InvalidDataException(Vendor+" 缺少运行文件。");
            using(var sha=SHA256.Create())
            using(var stream=File.OpenRead(exe))
                if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=CoreHash)throw new InvalidDataException(Vendor+" 主程序校验失败。");
            File.WriteAllText(marker,CoreHash);
        }
        if(selection.Kerosene)InstallKerosene(folder,RuntimeFolder(root));
        if(selection.Menyoo)InstallMenyoo(folder, selection.Online);
        string args=LaunchArguments(game,selection.Console);
        if(this==LarpAmd)args+=" -- -skipToIIS";
        string rate=selection.FrameRate>0?selection.FrameRate.ToString(CultureInfo.InvariantCulture):null;
        var start=CreateLaunch(root,exe,args,folder,rate,selection.Window);
        var env=start.EnvironmentVariables;
        string prefix=Prefix;
        env[prefix+"DLSS_PATH"]=Path.Combine(bin,"dlss");
        env[prefix+"FSR_PATH"]=Path.Combine(bin,"fsr");
        if(this!=LarpAmd)env[prefix+"STREAMLINE_DIR"]=Path.Combine(bin,"streamline");
        env[prefix+"XESS_PATH"]=Path.Combine(bin,"xess");
        if(this==LarpAmd)env["LARP_LANGUAGE"]="zh-CN";
        if(selection.Resolution!=null)env[prefix+"RESOLUTION"]=selection.Resolution;
        if(selection.Upscaler!=null)env[prefix+"UPSCALER"]=selection.Upscaler;
        if(selection.Mods==LarpMods.Off && SupportsMods)env[prefix+"NO_MODS"]="1";
        return start;
    }

    internal const string ReleaseUrl = "https://github.com/larpcity/larp/releases/tag/v1.4-rc.1";
    internal const string ModUrl = "https://github.com/ACDevkit/Kerosene/releases/tag/v" + ModVersion;
    internal const string VodkaUrl = "https://github.com/skuza-oss/vodka/releases/tag/v" + VodkaVersion;
    internal const string MenyooUrl = "https://github.com/joeplenty/menyoo-dx12/releases/tag/v4.3.0";
    internal const string NvidiaExecutableSha = "E3A956E4AA90B1059EB6BA79C0AF3EA16AB7E2195807A9386B4594464E4DC174";

    internal string Vendor { get; private set; }
    internal string Id { get; private set; }
    internal bool IsVodka { get { return this == Vodka; } }
    internal bool SupportsNvidiaHeap { get { return this == Nvidia || IsVodka; } }

    LarpRuntime(string vendor, string id) { Vendor = vendor; Id = id; }
    public override string ToString() { return IsPreview ? "LarpCity "+Version+" · "+Vendor+"（测试版）" : IsVodka ? "Vodka v"+VodkaVersion+" · "+Vendor : Vendor; }

    internal string RuntimeFolder(string root) {
        if (IsVodka) return Path.Combine(root, "Vodka", "runtime", VodkaVersion);
        if(!IsPreview)return Path.Combine(root,ProjectFolder,"runtime",CoreVersion);
        return Path.Combine(root, "LarpCity", "runtime", Version, Id, "Larp");
    }

    internal string RuntimeFolder(string root, LarpMods mods) {
        string canonical = RuntimeFolder(root);
        if (IsVodka) {
            if (mods == LarpMods.Kerosene) return VodkaKeroseneFolder(root, VodkaVersion);
            if (mods == LarpMods.Off) return canonical;
            return Path.Combine(root, "Vodka", "runtime", "variants", VodkaVersion,
                mods == LarpMods.MenyooOnline ? "menyoo-mp" : mods == LarpMods.Menyoo ? "menyoo" : "kerosene-menyoo");
        }
        if(!IsPreview)return mods==LarpMods.Off?canonical:Path.Combine(canonical,"variants",mods.ToString());
        string variant;
        switch (mods) {
            case LarpMods.MenyooOnline: variant = "menyoo-mp"; break;
            case LarpMods.Menyoo: variant = "menyoo"; break;
            case LarpMods.KeroseneAndMenyoo: variant = "kerosene-menyoo"; break;
            default: return canonical;
        }
        return Path.Combine(Path.GetDirectoryName(canonical), "variants", variant, "Larp");
    }

    internal static string VodkaKeroseneFolder(string root, string version) {
        return Path.Combine(root, "Vodka", "runtime", "variants", version, "kerosene");
    }

    string Profile(string root) {
        if(IsPreview)return Path.Combine(root,"LarpCity","profiles",Version+"-"+Id);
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
        if (IsVodka) return PrepareVodka(root, game, selection);
        if(!IsPreview)return PrepareExtra(root,game,selection);
        string originalLarp = RuntimeFolder(root);
        string larp = RuntimeFolder(root, selection.Mods);
        string bin = Path.Combine(larp, "bin");
        string executable = Path.Combine(bin, "larp.exe");
        EnsureLarpFiles(larp, executable);
        // Seed only user-edited preferences. Never copy libraries or caches from the previous runtime.
        string previous = Path.Combine(root, "LarpCity", "runtime", "1.3.1", Id, "Larp");
        string migration = Path.Combine(originalLarp, ".kim-imported-preferences");
        if (!File.Exists(migration) && Directory.Exists(previous)) {
            Directory.CreateDirectory(originalLarp);
            foreach (var name in new[] { "options.ini", "controls.ini" }) {
                string old = Path.Combine(previous, name);
                string current = Path.Combine(originalLarp, name);
                if (File.Exists(old) && (!File.Exists(current) || IsStockOption(current)))
                    File.Copy(old, current, true);
            }
            File.WriteAllText(migration, Version);
        }
        if (selection.Kerosene) InstallKerosene(larp,
            File.Exists(Path.Combine(originalLarp, "mods", "Kerosene", "settings.ini")) ? originalLarp : previous);
        if (selection.Menyoo) InstallMenyoo(larp, selection.Online);

        string configuration = Path.Combine(originalLarp, "options.ini");
        var options = ReadOptions(File.Exists(configuration) ? configuration : Path.Combine(larp, "options.ini"));
        string rate = selection.FrameRate == -1 ? Value(options, "frame_rate", "60") :
            selection.FrameRate == 0 ? null : selection.FrameRate.ToString(CultureInfo.InvariantCulture);
        string budget = Value(options, "stream_budget", "default");
        string fsr = this == Amd ? Value(options, "fsr_fg_version", "default") : "default";
        if (rate != null && rate != "30" && rate != "40" && rate != "60")
            throw new InvalidDataException("options.ini 的 frame_rate 应为 30、40 或 60。");
        if (budget != "default" && !Regex.IsMatch(budget, @"\A[1-9][0-9]{0,6}\z"))
            throw new InvalidDataException("options.ini 的 stream_budget 应为 default 或正整数。");
        if (fsr != "default" && !Regex.IsMatch(fsr, @"\A[0-9]+(\.[0-9]+){0,2}\z"))
            throw new InvalidDataException("options.ini 的 fsr_fg_version 应为 default 或版本号。");

        string arguments = LaunchArguments(game, selection.Console);
        if (budget != "default") arguments += " --stream-budget " + budget;
        arguments += " -- -skipToIIS";
        var start = CreateLaunch(root, executable, arguments, larp, rate, selection.Window);
        start.EnvironmentVariables["LARP_LANGUAGE"] = "zh-CN";
        start.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
        start.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
        start.EnvironmentVariables["LARP_DS_TRIGGERS"] = "1";
        start.EnvironmentVariables["LARP_PROMPTS"] = "auto";
        string controls = Path.Combine(originalLarp, "controls.ini");
        if (larp != originalLarp && File.Exists(controls)) start.EnvironmentVariables["LARP_CONTROLS_INI"] = controls;
        if (fsr != "default") start.EnvironmentVariables["LARP_FSR_FG_VERSION"] = fsr;
        if (selection.Mods == LarpMods.Off) start.EnvironmentVariables["LARP_NO_MODS"] = "1";
        return start;
    }

    ProcessStartInfo PrepareVodka(string root, string game, LarpLaunchOptions selection) {
        string folder = RuntimeFolder(root, selection.Mods);
        string executable = Path.Combine(folder, "vodka.exe");
        EnsureVodkaFiles(folder, executable);
        Func<string, string> priorLayout = version => selection.Mods == LarpMods.Off
            ? Path.Combine(root, "Vodka", "runtime", version)
            : Path.Combine(root, "Vodka", "runtime", "variants", version, Path.GetFileName(folder));
        string previous = priorLayout(PreviousVodkaVersion);
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.3");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.2");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.1");
        if (!Directory.Exists(previous)) previous = priorLayout("0.7.0");
        // Carry forward only preferences from the matching layout, never old binaries.
        SeedVodkaPreference(previous, folder, "bindings.ini");
        SeedVodkaPreference(previous, folder, "settings.ini");
        if (selection.Menyoo)
            SeedVodkaPreference(previous, folder, Path.Combine("menyooStuff", "menyooConfig.ini"));
        if (selection.Menyoo) InstallMenyoo(folder, selection.Online);
        if (selection.Kerosene) {
            string currentKero = VodkaKeroseneFolder(root, VodkaVersion);
            string prior = File.Exists(Path.Combine(currentKero, "mods", "Kerosene", "settings.ini"))
                ? currentKero : VodkaKeroseneFolder(root, PreviousVodkaVersion);
            if (File.Exists(Path.Combine(previous, "mods", "Kerosene", "settings.ini")))
                prior = previous;
            else if (!File.Exists(Path.Combine(prior, "mods", "Kerosene", "settings.ini")))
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

    bool IsStockOption(string path) {
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("larp-" + Id + ".zip"))
        using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) {
            var entry = zip.GetEntry("Larp/" + Path.GetFileName(path));
            if (entry == null) return false;
            using (var stock = entry.Open())
            using (var current = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(stock)) == Convert.ToBase64String(sha.ComputeHash(current));
        }
    }

    void EnsureLarpFiles(string folder, string executable) {
        string marker = Path.Combine(folder, ".kim-runtime-ready");
        if (File.Exists(marker) && File.Exists(executable)) return;
        Extract("larp-" + Id + ".zip", "Larp/", folder);
        if (!File.Exists(executable)) throw new FileNotFoundException("完整包中找不到 larp.exe。", executable);
        File.WriteAllText(marker, Version);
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
        } else if (HasVodkaBindings(shaders) && File.Exists(Path.Combine(shaders, "002e93a6cc2aa355.compute.dxil"))) {
            return;
        }
        Extract("vodka-win64.zip", "shader-replace/", shaders);
        if (!HasVodkaBindings(shaders) || !File.Exists(Path.Combine(shaders, "002e93a6cc2aa355.compute.dxil")))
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
            if (key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)) inherited.Add(key);
        foreach (string key in inherited) start.EnvironmentVariables.Remove(key);
        var env=start.EnvironmentVariables;
        env[Prefix+"CACHE_DIR"]=cache;
        env[Prefix+"DATA_DIR"]=data;
        if(rate!=null)env[Prefix+"FRAME_RATE"]=rate;
        if(window==LarpWindow.Borderless)env[Prefix+"DISPLAY_MODE"]="borderless";
        if(window==LarpWindow.Windowed)env[Prefix+"DISPLAY_MODE"]="windowed";
        return start;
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
            File.WriteAllText(marker, ModVersion);
        }
        string controllerFolder = vodka ? larp : Path.Combine(larp, "bin");
        if (!File.Exists(Path.Combine(controllerFolder, "SDL3.dll")))
            Extract("kerosene-larp.zip", "sdl3/", controllerFolder, "SDL3.dll");
        string settings = Path.Combine(mods, "Kerosene", "settings.ini");
        if (!File.Exists(settings)) {
            string prior = Path.Combine(originalLarp, "mods", "Kerosene", "settings.ini");
            if (File.Exists(prior)) File.Copy(prior, settings);
            else File.WriteAllText(settings, "language=zh-CN\r\n", new UTF8Encoding(false));
        }
    }

    const string OnlineHash = "F26B7E431375057DF3685FBFA74C0CA4DD6A23FB100988C230C007DA40AEC37A";
    static bool ValidOnlineCore(string file) {
        if (!File.Exists(file)) return false;
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") == OnlineHash;
    }

    static void InstallMenyoo(string larp, bool online) {
        string marker = Path.Combine(larp, online ? ".kim-menyoo-mp-4.3.0" : ".kim-menyoo-4.3.0");
        string core = Path.Combine(larp, "mods", "MenyooDX12.dll");
        string addon = Path.Combine(larp, "menyooStuff", "plugins", "menyoo_chaos_pack.dll");
        string config = Path.Combine(larp, "menyooStuff", "menyooConfig.ini");
        if (!File.Exists(marker) || (online ? !ValidOnlineCore(core) : !File.Exists(core) || !File.Exists(addon)) || !File.Exists(config)
            || !File.Exists(Path.Combine(larp, "menyooStuff", "languages", "zh-CN.json"))) {
            bool seedHotkey = !File.Exists(config);
            Extract(online ? "menyoo-online.zip" : "menyoo-story.zip", "", larp);
            if (online && !ValidOnlineCore(core)) throw new InvalidDataException("Menyoo 联机组件校验失败。");
            if (seedHotkey) {
                string stock = File.ReadAllText(config);
                string customized = Regex.Replace(stock, @"(?im)^([ \t]*open_key[ \t]*=[ \t]*)118\b",
                    match => match.Groups[1].Value + "45");
                if (stock == customized) throw new InvalidDataException("Menyoo 配置缺少预期的菜单键。");
                customized += "\r\n[ui]\r\nlanguage = zh-CN\r\n";
                File.WriteAllText(config, customized, new UTF8Encoding(false));
            }
            File.WriteAllText(marker, "4.3.0");
        }
    }

    static string Value(Dictionary<string,string> options, string key, string fallback) {
        string value;
        return options.TryGetValue(key, out value) ? value : fallback;
    }

    static Dictionary<string,string> ReadOptions(string path) {
        var options = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return options;
        foreach (string line in File.ReadLines(path)) {
            string setting = line.Split(';', '#')[0];
            int equals = setting.IndexOf('=');
            if (equals > 0) options[setting.Substring(0, equals).Trim()] = setting.Substring(equals + 1).Trim().ToLowerInvariant();
        }
        return options;
    }

    static void Extract(string resource, string prefix, string destination, string only = null) {
        string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) {
            if (input == null) throw new InvalidDataException("启动器缺少组件 " + resource);
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) {
                foreach (var entry in zip.Entries) {
                    if (entry.Name.Length == 0 || !entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string relative = entry.FullName.Substring(prefix.Length);
                    if (only != null && !String.Equals(relative, only, StringComparison.Ordinal)) continue;
                    string target = Path.GetFullPath(Path.Combine(root, relative));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("组件包含无效的文件路径。");
                    if (File.Exists(target) && (entry.Name == "options.ini" || entry.Name == "controls.ini" || entry.Name == "settings.ini" ||
                        entry.Name == "menyooConfig.ini")) continue;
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

    internal int RepairNvidiaShaderHeap(string root, LarpMods mods, int size) {
        if (this != Nvidia || (size != 1024 && size != 2048)) throw new ArgumentException("NVIDIA 着色器堆大小无效。");
        return WithIdleProfile(root, () => {
            EnsureGameClosed();
            string executable = Path.Combine(RuntimeFolder(root, mods), "bin", "larp.exe");
            EnsureLarpFiles(RuntimeFolder(root, mods), executable);
            using (var sha = SHA256.Create())
            using (var binary = File.OpenRead(executable)) {
                if (BitConverter.ToString(sha.ComputeHash(binary)).Replace("-", "") != NvidiaExecutableSha)
                    throw new InvalidDataException("未能核验官方 NVIDIA 运行器，驱动配置没有调整。");
            }
            RunElevatedProfileTool(executable, "nv-profile --mb " + size.ToString(CultureInfo.InvariantCulture));
            var read = new ProcessStartInfo(executable, "nv-profile") {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
            };
            using (var probe = Process.Start(read)) {
                string reply = probe.StandardOutput.ReadToEnd();
                probe.WaitForExit();
                var measured = Regex.Match(reply, @"shader heap\s+(\d+)\s+MiB", RegexOptions.IgnoreCase);
                int actual;
                if (probe.ExitCode != 0 || !measured.Success || !Int32.TryParse(measured.Groups[1].Value, out actual))
                    throw new IOException("配置工具已运行，但无法读取实际着色器堆大小。");
                return actual;
            }
        });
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
        foreach (string name in new[] { "larp", "vodka" }) {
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
