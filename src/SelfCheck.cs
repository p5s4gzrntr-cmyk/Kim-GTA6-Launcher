using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

internal static class SelfCheck {
    internal static int Run(string output) {
        if (Directory.Exists(output) || File.Exists(output)) return 2;
        Directory.CreateDirectory(output);
        var lines = new List<string>();
        try {
            string game = Path.Combine(output, "路径带空格 Game", GameLocation.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(game));
            File.WriteAllText(game, "Path fixture only. The game is not executed.");
            var resources = Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(name => name.EndsWith(".zip")).OrderBy(name => name).ToArray();
            Assert(new HashSet<string>(resources).SetEquals(new[]{"kerosene-larp.zip","larp-amd-473.zip","larp-amd.zip","larp-nvidia.zip","menyoo-online.zip","menyoo-story.zip","neural-model.zip","vodka-runtimes.zip","vodka-win64.zip"}),"embedded packages");
            string oldNr;
            string sample = "[picture]\r\nframe_generation = 2x\r\n[untested]\r\nother = true\r\n";
            string enabled = NeuralModel.Edit(sample, "on", out oldNr);
            Assert(enabled == "[picture]\r\nneural_rendering = on\r\nframe_generation = 2x\r\n[untested]\r\nother = true\r\n" &&
                NeuralModel.Edit(enabled, "off", out oldNr) == enabled.Replace(" = on"," = off") && oldNr == "on",
                "DLSS 5 edits preserve picture and unrelated settings");
            bool invalid = false;
            try { NeuralModel.Verify(game); } catch (InvalidDataException) { invalid=true; }
            Assert(invalid, "Wrong model rejected");
            invalid=false;
            try { FrameWarp.Install(output,game); } catch (InvalidDataException) { invalid=true; }
            Assert(invalid && !File.Exists(FrameWarp.CacheFile(output)), "Reject invalid latewarp without cache");
            FrameWarp.Deploy(output,output);
            Assert(!File.Exists(Path.Combine(output,"dlss",FrameWarp.Name)), "Optional latewarp stays absent");
            lines.Add("Frame Warp wrong file rejected, optional deployment skipped.");
            lines.Add("DLSS 5 settings, existing options and invalid model checks passed.");
            string nrRoot=Path.Combine(output,"离线安装 NR");
            string ini=NeuralModel.Settings(nrRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(ini));
            File.WriteAllText(ini,sample);
            NeuralModel.Install(nrRoot,NeuralModel.Bundled,true);
            Assert(NeuralModel.Enabled(nrRoot) && File.ReadAllText(ini)==enabled, "offline enable");
            foreach(LarpMods mode in Enum.GetValues(typeof(LarpMods)))NeuralModel.Verify(NeuralModel.ModelPath(nrRoot,mode));
            string model=NeuralModel.ModelPath(nrRoot,LarpMods.Off);
            Assert(File.Exists(Path.Combine(Path.GetDirectoryName(model),"RTX-Remix-LICENSE.txt")) && File.Exists(Path.Combine(Path.GetDirectoryName(model),"NVIDIA-RTX-SDK-LICENSE.txt")), "bundled notices");
            NeuralModel.Install(nrRoot,null,false);
            Assert(!NeuralModel.Enabled(nrRoot) && File.Exists(model), "disable without removal");
            NeuralModel.Install(nrRoot,null,true);
            Assert(NeuralModel.Enabled(nrRoot) && File.ReadAllText(ini+".before-dlss5.bak")==sample,"reenable and backup");
            lines.Add("Embedded DLSS 5 offline install passed: signature, hash, 5 modes, notices, toggle, backup.");
            var data = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var runtime in new[] { LarpRuntime.Nvidia, LarpRuntime.Amd }) {
                Assert(!resources.Contains("riptide-larp.zip"), "Retired trainer excluded");
                var original = new LarpLaunchOptions { Console = LarpConsole.SeriesX, FrameRate = 0 };
                string previous = Path.Combine(output, "LarpCity", "runtime", "1.3.1", runtime.Id, "Larp");
                Directory.CreateDirectory(previous);
                File.WriteAllText(Path.Combine(previous, "options.ini"), "frame_rate=30");
                File.WriteAllText(Path.Combine(previous, "controls.ini"), "profile=previous");
                var early = runtime.Prepare(output, game, new LarpLaunchOptions { Mods = LarpMods.Menyoo, FrameRate = -1 });
                Assert(early.EnvironmentVariables["LARP_FRAME_RATE"] == "30" &&
                    File.ReadAllText(early.EnvironmentVariables["LARP_CONTROLS_INI"]) == "profile=previous", "Upgrade with Menyoo selected first");
                var off = runtime.Prepare(output, game, original);
                string working = off.WorkingDirectory;
                string mods = Path.Combine(working, "mods");
                Assert(!File.Exists(Path.Combine(mods, "Kerosene.asi")), runtime + " optional plugin is not installed when disabled");
                Assert(off.Arguments == "run \"" + game + "\" --execute --console series-x -- -skipToIIS", runtime + " Series X command");
                Assert(off.EnvironmentVariables["LARP_FRAME_RATE"] == null && off.EnvironmentVariables["LARP_DISPLAY_MODE"] == null,
                    runtime + " follows the in-game frame rate and window settings by default");
                Assert(off.EnvironmentVariables["LARP_RESOLUTION"] == null, runtime + " follows the original resolution");
                Assert(off.EnvironmentVariables["LARP_NO_MODS"] == "1", runtime + " native loader is disabled");
                Assert(off.EnvironmentVariables["LARP_LANGUAGE"] == "zh-CN", "LarpCity Chinese interface");
                Assert(off.EnvironmentVariables["LARP_LAZY_PIPELINES"] == null &&
                    off.EnvironmentVariables["LARP_LAZY_DRAWN_REPLAY"] == null, "LarpCity keeps its own pipeline policy");
                string profile = off.EnvironmentVariables["LARP_DATA_DIR"];
                Assert(data.Add(profile) && Directory.Exists(profile), runtime + " distinct profile");
                Assert(Directory.Exists(off.EnvironmentVariables["LARP_CACHE_DIR"]), runtime + " shader cache");
                string expected = runtime == LarpRuntime.Nvidia
                    ? LarpRuntime.NvidiaExecutableSha
                    : "82357EACF2A2C56CA0DA674718EE200EE2D2AF29C8525CAE67DB0310588E87CB";
                using (var sha = SHA256.Create())
                using (var binary = File.OpenRead(off.FileName))
                    Assert(BitConverter.ToString(sha.ComputeHash(binary)).Replace("-", "") == expected, runtime + " original executable SHA-256");

                File.WriteAllText(Path.Combine(working, "options.ini"), "frame_rate=40\nstream_budget=3000\nfsr_fg_version=3.1\n");
                var modded = new LarpLaunchOptions { Console = LarpConsole.SeriesS, FrameRate = -1, Window = LarpWindow.Borderless, Mods = LarpMods.Kerosene };
                var on = runtime.Prepare(output, game, modded);
                Assert(on.Arguments == "run \"" + game + "\" --execute --console series-s --stream-budget 3000 -- -skipToIIS", runtime + " Series S command");
                Assert(on.EnvironmentVariables["LARP_FRAME_RATE"] == "40", runtime + " respects installed options");
                Assert(on.EnvironmentVariables["LARP_DISPLAY_MODE"] == "borderless", runtime + " applies the requested borderless mode");
                Assert(on.EnvironmentVariables["LARP_FSR_FG_VERSION"] == (runtime == LarpRuntime.Amd ? "3.1" : null),
                    runtime + " applies supported FSR settings");
                Assert(on.EnvironmentVariables["LARP_NO_MODS"] == null, runtime + " native mod loader is enabled");
                Assert(File.Exists(Path.Combine(mods, "ViceHook.dll")) && File.Exists(Path.Combine(mods, "Kerosene.asi")), runtime + " native plugin files");
                Assert(File.Exists(Path.Combine(working, "bin", "SDL3.dll")), runtime + " official SDL3 controller library");
                using (var sha = SHA256.Create())
                using (var trainer = File.OpenRead(Path.Combine(mods, "Kerosene.asi")))
                    Assert(BitConverter.ToString(sha.ComputeHash(trainer)).Replace("-", "") ==
                        "890F474DED258485E4139F3BFD365BCB40F4C0C8F64C4BE839FADC48B7EEB65A", runtime + " official 0.12.1-alpha Kerosene executable");
                Assert(!File.Exists(Path.Combine(working, "bin", "xinput1_4.dll")), runtime + " uses the native loader only");
                string modFolder = Path.Combine(mods, "Kerosene");
                Assert(File.ReadAllText(Path.Combine(modFolder, "locales", "zh-CN.ini")).Contains("显示速度表"), runtime + " Chinese speedometer menu");
                string locale=File.ReadAllText(Path.Combine(modFolder,"locales","zh-CN.ini"));
                Assert(locale.Contains("爆炸落地") && locale.Contains("身体图层"),"KERO 0.12.1 Chinese labels");
                string settings = Path.Combine(modFolder, "settings.ini");
                Assert(File.ReadAllText(settings).Trim() == "language=zh-CN", runtime + " initial Chinese preference");
                File.WriteAllText(settings, "language=en-US");
                File.WriteAllText(Path.Combine(profile, "save-marker.test"), "existing");
                off = runtime.Prepare(output, game, original);
                Assert(off.EnvironmentVariables["LARP_NO_MODS"] == "1", runtime + " can disable the loader after installing the mod");
                var follow = runtime.Prepare(output, game, new LarpLaunchOptions {
                    Console = LarpConsole.Follow, FrameRate = 30, Window = LarpWindow.Windowed, Mods = LarpMods.Kerosene });
                Assert(!follow.Arguments.Contains("--console") && follow.EnvironmentVariables["LARP_FRAME_RATE"] == "30"
                    && follow.EnvironmentVariables["LARP_DISPLAY_MODE"] == "windowed", runtime + " follows console and forwards the explicit frame and window options");
                Assert(File.ReadAllText(settings) == "language=en-US" && File.Exists(Path.Combine(profile, "save-marker.test")),
                    runtime + " preserves settings and profile when switched off and back on");
                VerifyModPresets(runtime, output, game, off);
                lines.Add(runtime + " passed extraction, native plugin layout, toggle, profiles and Series X/S launch options.");
            }
            lines.Add("Menyoo Story and Chaos, combined Kerosene + Menyoo, isolated layouts verified.");
            foreach(var extra in new[]{LarpRuntime.LarpAmd}){
                var start=extra.Prepare(output,game,new LarpLaunchOptions{Console=LarpConsole.SeriesS,FrameRate=40,Window=LarpWindow.Borderless,Resolution="2560x1440",Upscaler="fsr"});
                var env=start.EnvironmentVariables;
                string pre=extra.Prefix;
                Assert(data.Add(env[pre+"DATA_DIR"]) && env[pre+"DATA_DIR"]==extra.Data(output) && env[pre+"CACHE_DIR"]==extra.Cache(output),"Independent profiles");
                Assert(start.Arguments.Contains("--execute --console series-s") && env[pre+"FRAME_RATE"]=="40" && env[pre+"RESOLUTION"]=="2560x1440" && env[pre+"UPSCALER"]=="fsr","Settings");
                Assert(File.Exists(Path.Combine(env[pre+"DLSS_PATH"],"nvngx_dlss.dll"))&&File.Exists(Path.Combine(env[pre+"FSR_PATH"],"amd_fidelityfx_loader_dx12.dll")),"Offline libraries");
                Assert(!Directory.Exists(Path.Combine(start.WorkingDirectory,"mods"))||!File.Exists(Path.Combine(start.WorkingDirectory,"mods","Kerosene.asi")),"Clean default");
                if(extra.SupportsMods){
                    var both=extra.Prepare(output,game,new LarpLaunchOptions{Mods=LarpMods.KeroseneAndMenyoo,Console=LarpConsole.SeriesX});
                    Assert(both.EnvironmentVariables[pre+"DATA_DIR"]==env[pre+"DATA_DIR"] && both.WorkingDirectory!=start.WorkingDirectory,"isolated variant");
                    CheckMenyoo(both.WorkingDirectory);
                    Assert(File.Exists(Path.Combine(both.WorkingDirectory,"mods","Kerosene.asi")),"KERO");
                }
                lines.Add(extra+" passed CLI setup, runtime extraction, options and isolated folders.");
            }
            VerifyVodka(output, game, data);
            lines.Add("Vodka fast default, balanced and full warmup across all five trainer selections verified.");
            lines.Add("Vodka v" + LarpRuntime.VodkaVersion + " passed Chinese F10 build, 182 shader files, binding recovery, 1440p, DLSS/XeSS/FSR options, and isolated Kerosene, Menyoo and combined deployment.");
            foreach (var runtime in LarpRuntime.Choices) {
                VerifyOnline(runtime,output,game);
                lines.Add(runtime+" Menyoo Both, Chinese co-op, hotkey, isolation, config retention and recovery passed.");
            }
            VerifySession(output);
            lines.Add("Actual picture, pipeline progress, and device-removal diagnostics verified.");
            VerifySaveRecovery(output);
            lines.Add("Save preview, automatic import, guarded recovery, and save backup verified.");
            File.WriteAllLines(Path.Combine(output, "result.txt"), lines);
            return 0;
        } catch (Exception error) {
            lines.Add(error.ToString());
            File.WriteAllLines(Path.Combine(output, "result.txt"), lines);
            return 1;
        }
    }

    static void VerifyOnline(LarpRuntime runtime, string root, string game) {
        var options=new LarpLaunchOptions { Mods=LarpMods.MenyooOnline, FrameRate=60 };
        var run=runtime.Prepare(root,game,options);
        string folder=run.WorkingDirectory;
        foreach(LarpMods other in Enum.GetValues(typeof(LarpMods)))
            if(other!=options.Mods)Assert(!String.Equals(folder,runtime.RuntimeFolder(root,other),StringComparison.OrdinalIgnoreCase),"online isolation");
        Assert(run.EnvironmentVariables["LARP_NO_MODS"]==null && run.EnvironmentVariables["LARP_DATA_DIR"]==runtime.Data(root)
            && run.EnvironmentVariables["LARP_CACHE_DIR"]==runtime.Cache(root),"online shares game data only");
        Assert(!options.Kerosene && options.Menyoo && options.Online,"online selection");
        string stuff=Path.Combine(folder,"menyooStuff"), dll=Path.Combine(folder,"mods","MenyooDX12.dll");
        string config=Path.Combine(stuff,"menyooConfig.ini");
        string zh=File.ReadAllText(Path.Combine(stuff,"languages","zh-CN.json"));
        Assert(zh.Contains("创建剧情合作") && zh.Contains("创建自由漫游") && zh.Contains("输入代码加入"),"online translation");
        Assert(File.ReadAllText(config).Contains("language = zh-CN") && File.ReadAllText(config).Contains("open_key = 45"),"online defaults");
        Assert(File.Exists(dll) && !File.Exists(Path.Combine(folder,"mods","Kerosene.asi")) &&
            !File.Exists(Path.Combine(stuff,"plugins","menyoo_chaos_pack.dll")),"online single loader");
        File.AppendAllText(config,"\r\n; keep-online");
        File.WriteAllText(dll,"test fixture");
        runtime.Prepare(root,game,options);
        using (var sha=SHA256.Create())
        using (var stream=File.OpenRead(dll))
            Assert(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")=="F26B7E431375057DF3685FBFA74C0CA4DD6A23FB100988C230C007DA40AEC37A","Both hash");
        Assert(File.ReadAllText(config).EndsWith("; keep-online"),"online config retained");
    }

    static void CheckMenyoo(string folder) {
        string stuff = Path.Combine(folder, "menyooStuff");
        Assert(File.ReadAllText(Path.Combine(stuff, "menyooConfig.ini")).Contains("[ui]\r\nlanguage = zh-CN") &&
            File.ReadAllText(Path.Combine(stuff, "menyooConfig.ini")).Contains("open_key = 45") &&
            File.ReadAllText(Path.Combine(stuff, "languages", "zh-CN.json")).Contains("简体中文"), "Menyoo Insert and zh-CN");
        using (var sha = SHA256.Create())
        using (var dll = File.OpenRead(Path.Combine(folder, "mods", "MenyooDX12.dll")))
            Assert(BitConverter.ToString(sha.ComputeHash(dll)).Replace("-", "") ==
                "2A08331ACC1A1DA055B4D341D97436B323B4482EA46641C839F0ADA070FF8B28", "Menyoo 4.3.0 trainer binary");
    }

    static void VerifyVodka(string output, string game, HashSet<string> existingProfiles) {
        var runtime = LarpRuntime.Vodka;
        string previousCache = Path.Combine(output, "Vodka", "profile", "cache");
        Directory.CreateDirectory(previousCache);
        string probe = Path.Combine(previousCache, "kim-upgrade-check");
        File.WriteAllText(probe, "previous");
        Assert(LarpRuntime.Choices.SequenceEqual(new[] { runtime,LarpRuntime.LarpAmd,LarpRuntime.Nvidia,LarpRuntime.Amd }),
            "Two stable projects and two LarpCity preview builds");
        var start = runtime.Prepare(output, game, new LarpLaunchOptions {
            Console = LarpConsole.SeriesX, FrameRate = 40, Resolution = "2560x1440", Window = LarpWindow.Borderless });
        Assert(start.Arguments == "run \"" + game + "\" --execute --console series-x" &&
            start.EnvironmentVariables["LARP_RESOLUTION"] == "2560x1440", "Vodka forwards 1440p for Series X");
        start = runtime.Prepare(output, game, new LarpLaunchOptions {
            Console = LarpConsole.SeriesS, FrameRate = 40, Window = LarpWindow.Borderless });
        Assert(start.Arguments == "run \"" + game + "\" --execute --console series-s", "Vodka original Series S command");
        Assert(start.EnvironmentVariables["LARP_FRAME_RATE"] == "40" && start.EnvironmentVariables["LARP_DISPLAY_MODE"] == "borderless",
            "Vodka applies explicit window mode and frame rate");
        string data = start.EnvironmentVariables["LARP_DATA_DIR"];
        string cache = start.EnvironmentVariables["LARP_CACHE_DIR"];
        Assert(existingProfiles.Add(data) && Directory.Exists(data) && Directory.Exists(cache), "Vodka isolated data and cache");
        Assert(start.EnvironmentVariables["LARP_NO_MODS"] == "1" && !Directory.Exists(Path.Combine(start.WorkingDirectory, "mods")),
            "Vodka stock startup");
        Assert(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(start.FileName)).Contains("VODKA-BUILD-ID:v0.7.5-kim-f10-zh;"),
            "Vodka runs the expected localized build");
        string shaderFolder = Path.Combine(start.WorkingDirectory, "shader-replace");
        using (var embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream("vodka-win64.zip"))
        using (var zip = new ZipArchive(embedded, ZipArchiveMode.Read))
        using (var sha = SHA256.Create()) {
            using (var bundledBinary = zip.GetEntry("vodka.exe").Open())
            using (var installedBinary = File.OpenRead(start.FileName))
                Assert(sha.ComputeHash(bundledBinary).SequenceEqual(sha.ComputeHash(installedBinary)), "Vodka localized executable extracts intact");
            var shaders = zip.Entries.Where(entry => entry.Name.Length > 0 &&
                entry.FullName.StartsWith("shader-replace/", StringComparison.Ordinal)).ToArray();
            Assert(shaders.Length == 182, "Vodka 0.7.5 includes all replacement shaders and direct binding files");
            foreach (var entry in shaders) {
                string file = Path.Combine(shaderFolder, entry.FullName.Substring("shader-replace/".Length));
                using (var source = entry.Open())
                using (var installed = File.OpenRead(file))
                    Assert(sha.ComputeHash(source).SequenceEqual(sha.ComputeHash(installed)), "Vodka shader " + entry.FullName);
            }
        }
        Assert(File.Exists(Path.Combine(start.WorkingDirectory, "D3D12", "D3D12Core.dll")) &&
            File.Exists(Path.Combine(start.EnvironmentVariables["LARP_DLSS_PATH"], "nvngx_dlss.dll")) &&
            File.Exists(Path.Combine(start.EnvironmentVariables["LARP_STREAMLINE_DIR"], "nvngx_dlssg.dll")), "Vodka offline graphics libraries");

        string binding = Path.Combine(shaderFolder, "940c2635dc1312f4.compute.tsrvs");
        byte[] expectedBinding = File.ReadAllBytes(binding);
        File.Delete(binding);
        runtime.Prepare(output, game, new LarpLaunchOptions());
        Assert(File.ReadAllBytes(binding).SequenceEqual(expectedBinding), "Missing direct bindings repaired on warm start");
        string marker = Path.Combine(start.WorkingDirectory, ".kim-runtime-ready");
        string shader = Path.Combine(shaderFolder, "002e93a6cc2aa355.compute.dxil");
        File.WriteAllText(marker, LarpRuntime.VodkaVersion + "-shaders");
        File.WriteAllText(Path.Combine(data, "existing-save.test"), "preserve");
        string xessFolder = start.EnvironmentVariables["LARP_XESS_PATH"];
        string xessLibrary = Path.Combine(xessFolder, "libxess.dll");
        Assert(File.Exists(Path.Combine(xessFolder, "libxess_fg.dll")) && File.Exists(Path.Combine(xessFolder, "libxell.dll")) &&
            File.Exists(Path.Combine(xessFolder, "LICENSE.txt")), "Vodka offline XeSS runtime and license");
        using (var sha = SHA256.Create())
        using (var xess = File.OpenRead(xessLibrary))
            Assert(BitConverter.ToString(sha.ComputeHash(xess)).Replace("-", "") ==
                "251659DD84A3E84DE67C886A4186E01F3ECA49B00641906FE38BB6B807E5D5B7", "Vodka Intel XeSS 3.0.2 DLL");
        var follow = runtime.Prepare(output, game, new LarpLaunchOptions { FrameRate = -1 });
        Assert(File.Exists(shader) && File.ReadAllText(marker) == LarpRuntime.VodkaVersion + "-f10-zh" &&
            File.ReadAllText(Path.Combine(data, "existing-save.test")) == "preserve",
            "Vodka refreshes an existing install without replacing existing data");
        Assert(follow.Arguments == "run \"" + game + "\" --execute" &&
            follow.EnvironmentVariables["LARP_FRAME_RATE"] == null && follow.EnvironmentVariables["LARP_DISPLAY_MODE"] == null &&
            follow.EnvironmentVariables["LARP_RESOLUTION"] == null && follow.EnvironmentVariables["LARP_UPSCALER"] == null,
            "Vodka follows its own settings without launcher overrides");
        follow.Arguments = "config";
        using (var process = System.Diagnostics.Process.Start(follow)) {
            string config = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert(process.ExitCode == 0 && config.Contains(data) && config.Contains(cache), "Vodka reads the intended data and cache paths");
        }

        File.Delete(xessLibrary);
        var chooseXess = runtime.Prepare(output, game, new LarpLaunchOptions { Upscaler = "xess" });
        Assert(File.Exists(xessLibrary) && chooseXess.EnvironmentVariables["LARP_UPSCALER"] == "xess" &&
            chooseXess.EnvironmentVariables["LARP_XESS_PATH"] == xessFolder,
            "Vodka upgrades the already installed runtime with XeSS and forwards the selected algorithm");
        var modified = runtime.Prepare(output, game, new LarpLaunchOptions {
            Mods = LarpMods.Kerosene, Console = LarpConsole.SeriesX, Resolution = "2560x1440", Upscaler = "dlss" });
        string modFolder = Path.Combine(modified.WorkingDirectory, "mods");
        string loader = Path.Combine(modified.WorkingDirectory, "xinput1_4.dll");
        string locale = Path.Combine(modFolder, "Kerosene", "locales", "zh-CN.ini");
        string preferences = Path.Combine(modFolder, "Kerosene", "settings.ini");
        Assert(modified.WorkingDirectory != start.WorkingDirectory && File.Exists(loader) &&
            File.Exists(Path.Combine(modified.WorkingDirectory, "SDL3.dll")) &&
            File.Exists(Path.Combine(modFolder, "ViceHook.dll")) && File.Exists(Path.Combine(modFolder, "Kerosene.asi")),
            "Vodka Kerosene follows the official loader layout in an isolated runtime");
        Assert(File.ReadAllText(locale).Contains("显示速度表") && File.ReadAllText(preferences).Trim() == "language=zh-CN" &&
            LarpLaunchOptions.ModLabel(LarpMods.Kerosene).Contains("F4"), "Vodka Kerosene has the Chinese locale and correct hotkey");
        Assert(modified.EnvironmentVariables["LARP_NO_MODS"] == null &&
            modified.EnvironmentVariables["LARP_DATA_DIR"] == data && modified.EnvironmentVariables["LARP_CACHE_DIR"] == cache &&
            modified.EnvironmentVariables["LARP_RESOLUTION"] == "2560x1440" &&
            modified.EnvironmentVariables["LARP_UPSCALER"] == "dlss", "Vodka Kerosene keeps the selected picture and shares progress and cache");
        foreach (var preset in new[] { LarpMods.Menyoo, LarpMods.KeroseneAndMenyoo }) {
            string oldFolder = Path.Combine(output, "Vodka", "runtime", "variants", LarpRuntime.PreviousVodkaVersion,
                preset == LarpMods.Menyoo ? "menyoo" : "kerosene-menyoo");
            Directory.CreateDirectory(Path.Combine(oldFolder, "menyooStuff"));
            File.WriteAllText(Path.Combine(oldFolder, "menyooStuff", "menyooConfig.ini"),
                "[settings]\r\nopen_key = 45\r\n[ui]\r\nlanguage = zh-CN\r\n; previous " + preset);
            File.WriteAllText(Path.Combine(oldFolder, "bindings.ini"), "example=previous");
            File.WriteAllText(Path.Combine(oldFolder, "settings.ini"), "frame_rate=40");
            File.WriteAllText(Path.Combine(oldFolder, "old.dll"), "unrelated");
            if (preset == LarpMods.KeroseneAndMenyoo) {
                Directory.CreateDirectory(Path.Combine(oldFolder, "mods", "Kerosene"));
                File.WriteAllText(Path.Combine(oldFolder, "mods", "Kerosene", "settings.ini"), "language=zh-CN\r\n; combined");
            }
            var test = runtime.Prepare(output, game, new LarpLaunchOptions { Mods = preset, Upscaler = "fsr", Resolution = "3440x1440" });
            CheckMenyoo(test.WorkingDirectory);
            bool both = preset == LarpMods.KeroseneAndMenyoo;
            string migrated = test.WorkingDirectory;
            Assert(File.ReadAllText(Path.Combine(migrated, "menyooStuff", "menyooConfig.ini")).EndsWith("; previous " + preset) &&
                File.ReadAllText(Path.Combine(migrated, "bindings.ini")) == "example=previous" &&
                File.ReadAllText(Path.Combine(migrated, "settings.ini")) == "frame_rate=40" &&
                !File.Exists(Path.Combine(migrated, "old.dll")) &&
                (!both || File.ReadAllText(Path.Combine(migrated, "mods", "Kerosene", "settings.ini")).EndsWith("; combined")),
                "Matching Vodka variant preferences migrate independently");
            File.WriteAllText(Path.Combine(migrated, "settings.ini"), "frame_rate=60");
            runtime.Prepare(output, game, new LarpLaunchOptions { Mods = preset });
            Assert(File.ReadAllText(Path.Combine(migrated, "settings.ini")) == "frame_rate=60", "New settings win on relaunch");
            Assert(test.WorkingDirectory != modified.WorkingDirectory && test.WorkingDirectory != start.WorkingDirectory &&
                File.Exists(Path.Combine(test.WorkingDirectory, "mods", "Kerosene.asi")) == both &&
                File.Exists(Path.Combine(test.WorkingDirectory, "xinput1_4.dll")) == both &&
                test.EnvironmentVariables["LARP_NO_MODS"] == null && test.EnvironmentVariables["LARP_DATA_DIR"] == data &&
                test.EnvironmentVariables["LARP_CACHE_DIR"] == cache && test.EnvironmentVariables["LARP_UPSCALER"] == "fsr" &&
                test.EnvironmentVariables["LARP_RESOLUTION"] == "3440x1440" &&
                File.Exists(Path.Combine(test.EnvironmentVariables["LARP_FSR_PATH"], "amd_fidelityfx_upscaler_dx12.dll")), "Vodka FSR and mod isolation");
        }
        File.WriteAllText(preferences, "language=en-US");
        var disabled = runtime.Prepare(output, game, new LarpLaunchOptions());
        Assert(disabled.WorkingDirectory == follow.WorkingDirectory &&
            !File.Exists(Path.Combine(disabled.WorkingDirectory, "xinput1_4.dll")) &&
            disabled.EnvironmentVariables["LARP_NO_MODS"] == "1", "Vodka disabling Kerosene uses the stock executable folder");
        runtime.Prepare(output, game, new LarpLaunchOptions { Mods = LarpMods.Kerosene });
        Assert(File.ReadAllText(preferences) == "language=en-US", "Vodka Kerosene preserves the player's subsequent preferences");
        Assert(start.EnvironmentVariables["LARP_LAZY_PIPELINES"] == "1" &&
            start.EnvironmentVariables["LARP_LAZY_DRAWN_REPLAY"] == "0", "Vodka defaults to fast startup");
        foreach (VodkaWarmup mode in Enum.GetValues(typeof(VodkaWarmup))) {
            foreach (LarpMods mods in Enum.GetValues(typeof(LarpMods))) {
                var run = runtime.Prepare(output, game, new LarpLaunchOptions { Mods = mods, Warmup = mode });
                Assert(run.EnvironmentVariables["LARP_LAZY_PIPELINES"] == (mode == VodkaWarmup.Full ? "0" : "1") &&
                    run.EnvironmentVariables["LARP_LAZY_DRAWN_REPLAY"] == (mode == VodkaWarmup.Balanced ? "1" : "0") &&
                    run.EnvironmentVariables["LARP_NO_MODS"] == (mods == LarpMods.Off ? "1" : null) &&
                    run.EnvironmentVariables["LARP_CACHE_DIR"] == cache && run.EnvironmentVariables["LARP_DATA_DIR"] == data,
                    "Vodka mode and profile: " + mode + " / " + mods);
            }
        }
        Assert(cache == previousCache && File.ReadAllText(probe) == "previous", "Vodka update keeps the existing cache");
        string formerSettings = Path.Combine(LarpRuntime.VodkaKeroseneFolder(output, LarpRuntime.PreviousVodkaVersion),
            "mods", "Kerosene", "settings.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(formerSettings));
        File.Copy(preferences, formerSettings);
        File.Delete(preferences);
        runtime.Prepare(output, game, new LarpLaunchOptions { Mods = LarpMods.Kerosene });
        Assert(File.ReadAllText(preferences) == "language=en-US", "Vodka Kerosene migrates preferences across runtime versions");
    }

    static void VerifySession(string output) {
        var startup = new LarpSession(new LarpLaunchOptions(), null);
        startup.Observe("title          00000000, storage test path (0 MB)");
        int breakpoint = unchecked((int)0x80000003);
        Assert(startup.Finish(breakpoint,"log").Reason.Contains("MicrosoftGame.config") &&
            !startup.Finish(0,"log").Reason.Contains("MicrosoftGame.config"), "Manifest diagnostic");
        startup.Observe("title          7952987A, storage test path (0 MB)");
        Assert(!startup.Finish(breakpoint,"log").Reason.Contains("MicrosoftGame.config"), "Valid title ID");
        startup.Observe("title          00000000, storage test path (64 MB)");
        Assert(!startup.Finish(breakpoint,"log").Reason.Contains("MicrosoftGame.config"), "Valid quota");
        var session = new LarpSession(new LarpLaunchOptions { Mods = LarpMods.Kerosene }, null);
        session.Observe("console        Xbox Series X");
        session.Observe("settings       title options: language=zh-CN; fixed by the environment: frame_rate=60 (LARP_FRAME_RATE)");
        session.Observe("resolution     the title's output size this run: 2560x1440 from settings.ini");
        session.Observe("INFO larp_gpu::host: swap chain: presenting to a window width=2560 height=1440");
        session.Observe("INFO larp_gpu::host: display mode: borderless fullscreen queued on window thread mode=borderless");
        Assert(session.Picture == "Series X · 2560×1440 · 无边框全屏 · 上限 60 FPS", "Picture derived from engine logs");
        session.SetWindowStyle(true);
        session.Observe("INFO larp_gpu::host: display mode: borderless fullscreen queued on window thread mode=borderless");
        Assert(session.Picture == "Series X · 2560×1440 · 窗口 · 上限 60 FPS", "Window readback takes precedence over a queued mode");
        Assert(session.Observe("70.7 fps; no host pipeline (58583 being made)").Contains("58,583"), "Pipeline counter");
        Assert(session.Observe("Pipelines (0 being made)").Contains("等待"), "Zero queue is distinct from input ready");
        Assert(session.Observe("pipelines: every queued one is made, the title gets its input").Contains("可以操作"), "Input ready");
        Assert(session.Observe("Pipelines (42 being made)") == null, "Late streaming does not reset startup progress");
        const string heap = "nvidia         shader heap: 512 MiB, the driver's default";
        session.Observe(heap);
        var exit = session.Finish(-2005270523, "play.log");
        Assert(exit.DeviceFailure && exit.HeapMiB == 512 && exit.Reason.Contains("0x887A0005"), "D3D12 device-loss diagnosis");
        string folder = LarpRuntime.Nvidia.Logs(output);
        File.WriteAllLines(Path.Combine(folder, "play-20261211-000000-000.log"), new[] { heap, "Exit -2005270523" });
        Assert(LarpRuntime.Nvidia.LatestRun(output).DeviceFailure, "Crash diagnosis on launcher reopen");
    }

    static void VerifyModPresets(LarpRuntime runtime, string output, string game, System.Diagnostics.ProcessStartInfo canonical) {
        File.WriteAllText(Path.Combine(canonical.WorkingDirectory, "controls.ini"), "profile=classic");
        foreach (var choice in new[] { LarpMods.Menyoo, LarpMods.KeroseneAndMenyoo }) {
            var options = new LarpLaunchOptions { Mods = choice, FrameRate = -1 };
            var setup = runtime.Prepare(output, game, options);
            string larp = setup.WorkingDirectory;
            string mods = Path.Combine(larp, "mods");
            Assert(larp != canonical.WorkingDirectory, choice + " runs in its own runtime folder");
            Assert(setup.EnvironmentVariables["LARP_DATA_DIR"] == canonical.EnvironmentVariables["LARP_DATA_DIR"]
                && setup.EnvironmentVariables["LARP_CACHE_DIR"] == canonical.EnvironmentVariables["LARP_CACHE_DIR"],
                choice + " reuses the save and cache");
            Assert(setup.EnvironmentVariables["LARP_CONTROLS_INI"] == Path.Combine(canonical.WorkingDirectory, "controls.ini")
                && setup.EnvironmentVariables["LARP_FRAME_RATE"] == "40", choice + " reuses input and options");
            Assert(setup.EnvironmentVariables["LARP_NO_MODS"] == null && !File.Exists(Path.Combine(larp, "bin", "dxgi.dll"))
                && !File.Exists(Path.Combine(larp, "bin", "xinput1_4.dll")), choice + " uses LarpCity's original mod loading");
            Assert(File.Exists(Path.Combine(mods, "Kerosene.asi")) == (choice == LarpMods.KeroseneAndMenyoo),
                choice + " Kerosene isolation");

            string config = Path.Combine(larp, "menyooStuff", "menyooConfig.ini");
            Assert(File.Exists(Path.Combine(mods, "MenyooDX12.dll"))
                && File.Exists(Path.Combine(larp, "menyooStuff", "plugins", "menyoo_chaos_pack.dll"))
                && File.ReadAllText(config).Contains("open_key = 45")
                && !File.Exists(Path.Combine(mods, "Riptide.asi")), choice + " Story-only payload and Insert hotkey");
            CheckMenyoo(larp);
            File.AppendAllText(config, "\n; keep the user's configuration");
            runtime.Prepare(output, game, options);
            Assert(File.ReadAllText(config).Contains("; keep the user's configuration"), choice + " keeps custom Menyoo settings");
            if (choice == LarpMods.KeroseneAndMenyoo) {
                string seeded = Path.Combine(mods, "Kerosene", "settings.ini");
                Assert(File.ReadAllText(seeded) == "language=en-US", "Combined launch starts with existing Kerosene preferences");
            }
        }
        Assert(!File.Exists(Path.Combine(canonical.WorkingDirectory, "mods", "MenyooDX12.dll"))
            && !File.Exists(Path.Combine(canonical.WorkingDirectory, "mods", "Riptide.asi")), "Existing Kerosene-only install stays isolated");
    }

    const string SaveProvider = @"7952987A\saves\0009000000000001\00000000-0000-0000-0000-00007952987a";
    const string SaveSlot = @"SARC0015~f3ad35e1a05a7da0\v1";

    static void VerifySaveRecovery(string output) {
        string old = Path.Combine(output, "old-save");
        string slot = Path.Combine(old, SaveProvider, SaveSlot);
        Directory.CreateDirectory(slot);
        byte[] payload = new byte[120];
        byte[] header = new byte[24];
        byte[] timestamp = BitConverter.GetBytes(1796970525u);
        BitConverter.GetBytes(0x56415341u).CopyTo(payload, 0);
        BitConverter.GetBytes(payload.Length).CopyTo(header, 4);
        timestamp.CopyTo(payload, 32);
        timestamp.CopyTo(header, 16);
        using (var manifest = new BinaryWriter(File.Create(Path.Combine(slot, "manifest")))) {
            foreach (string name in new[] { "SARC0015", "checkpoint", "Save Game Data", "Save Game Header" }) {
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(name);
                manifest.Write(bytes.Length);
                manifest.Write(bytes);
            }
        }
        File.WriteAllBytes(Path.Combine(slot, "0"), payload);
        File.WriteAllBytes(Path.Combine(slot, "1"), header);
        string titleStorage = Path.Combine(old, @"7952987A\storage");
        Directory.CreateDirectory(titleStorage);
        File.WriteAllText(Path.Combine(titleStorage, "context.test"), "context");
        string[] candidates = { old };
        string clean = Path.Combine(output, "clean-save");
        string blocked = Path.Combine(output, "blocked-save");
        string provider = Path.Combine(blocked, SaveProvider);
        Directory.CreateDirectory(provider);
        string marker = Path.Combine(provider, "incomplete.test");
        File.WriteAllText(marker, "keep");
        string message = null;
        Action<string> log = value => message = value;

        var preview = SaveLibrary.DescribeLarpProfile(clean, candidates);
        Assert(preview.Text.StartsWith("启动时会导入 · SARC0015") && preview.Source == old, "Preview of an automatic import");
        SaveLibrary.ImportLarpProfile(clean, candidates, log);
        Assert(message.StartsWith("已导入旧版存档 SARC0015") && File.Exists(Path.Combine(clean, @"7952987A\storage\context.test")),
            "Auto-import uses the exact Larp directory and copies its storage");
        Assert(SaveLibrary.DescribeLarpProfile(clean, candidates).Text.StartsWith("本地剧情存档"), "Local story takes precedence");

        SaveLibrary.ImportLarpProfile(blocked, candidates, log);
        Assert(File.Exists(marker) && !Directory.Exists(Path.Combine(provider, SaveSlot)), "Automatic import preserves incomplete files");
        preview = SaveLibrary.DescribeLarpProfile(blocked, candidates);
        Assert(preview.Text.StartsWith("可手动导入 · SARC0015") && preview.ImportDescription.Contains("SARC0015"),
            "Manual recovery identifies the proposed old slot");
        try {
            SaveLibrary.ImportLarpProfile(blocked, candidates, log, preview.ImportKey + "-stale");
            throw new InvalidOperationException("Stale confirmation was accepted");
        } catch (IOException) { }
        Assert(File.Exists(marker), "Stale preview cannot change the existing profile");
        SaveLibrary.ImportLarpProfile(blocked, candidates, log, preview.ImportKey);
        Assert(Directory.GetFiles(Path.Combine(output, "save-backups"), "incomplete.test", SearchOption.AllDirectories).Length == 1,
            "Existing incomplete files are backed up");
        Assert(File.ReadAllBytes(Path.Combine(provider, SaveSlot, "0")).SequenceEqual(payload), "Imported save payload");
        Assert(File.ReadAllBytes(Path.Combine(slot, "0")).SequenceEqual(payload), "Original save payload");
    }

    static void Assert(bool passed, string operation) {
        if (!passed) throw new InvalidOperationException(operation);
    }
}
