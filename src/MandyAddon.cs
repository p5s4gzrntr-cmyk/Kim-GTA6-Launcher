using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal static class MandyAddon {
    internal const string TitleSha = "e95020b2fa4a721db3df59fdecf75621730ac559d8835252f6c3b658d5a08993";
    internal static bool Supports(string id) {
        return Runtime.IsNvidia(id) || id == Runtime.Darner || id == Runtime.Hydra || id == Runtime.Foxhound;
    }

    static string Digest(string path) {
        using (var stream = File.OpenRead(path))
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    internal static ProcessStartInfo Plan(string root, string id, string game, Hardware hw, string home, string run) {
        if (!Supports(id) || String.IsNullOrEmpty(run)) throw new ArgumentException("此项目没有曼迪换装接口。");
        string addon = Path.Combine(root, "Mandy");
        var plan = Runtime.Plan(root, id, game, TrainerMode.Off, hw, home);
        if (Runtime.IsNvidia(id)) {
            plan.FileName = Path.Combine(root, id, "victory-trainer.exe");
            plan.EnvironmentVariables["PORTPILOT_SHVI"] = "1";
        }
        if (id == Runtime.Foxhound) {
            plan.FileName = Path.Combine(addon, "Foxhound.exe");
            plan.WorkingDirectory = addon;
            plan.Arguments = "--game " + Runtime.Quote(game) + " --play";
            plan.EnvironmentVariables["KIM_PROJECT_MANDY"] = "1";
        }
        if (id == Runtime.Darner) {
            plan.FileName = Path.Combine(addon, "darner.exe");
            plan.WorkingDirectory = addon;
            plan.EnvironmentVariables["KIM_PROJECT_MANDY"] = "1";
        }
        var env = plan.EnvironmentVariables;
        env["KIM_MANDY_FONT"] = Path.Combine(addon, "KimMandySC.ttf");
        foreach (var key in env.Keys.Cast<string>().Where(k =>
            k.StartsWith("PROJECT_MANDY_", StringComparison.OrdinalIgnoreCase) ||
            k.StartsWith("SHVI_", StringComparison.OrdinalIgnoreCase)).ToArray()) env.Remove(key);
        env["PORTPILOT_PLUGIN_HOME"] = run;
        env["SHVI_HOME"] = Path.Combine(run, "shvi");
        env["PATH"] = env["SHVI_HOME"] + ";" + env["PATH"];
        env["PROJECT_MANDY_HOST_LOG"] = Path.Combine(run, "host.log");
        env["PROJECT_MANDY_EXPERIMENTAL"] = "1";
        env["PROJECT_MANDY_AUTO_FULL_OUTFIT"] = "0";
        env["PROJECT_MANDY_APPEARANCE"] = "observe";
        env["VICTORY_DATA_DIR"] = Path.Combine(run, "data");
        if (id == Runtime.Darner) env["DARNER_DATA_DIR"] = env["VICTORY_DATA_DIR"];
        if (id == Runtime.Foxhound) env["KIM_MANDY_SAVE_COPY"] = env["VICTORY_DATA_DIR"];
        if (id == Runtime.Hydra) env["VICTORY_LOAD_DLLS"] = Path.Combine(env["SHVI_HOME"], "shvi_core.dll");
        return plan;
    }

    static void CopyTree(string source, string target) {
        if (!Directory.Exists(SaveLibrary.Native(source))) return;
        if ((File.GetAttributes(SaveLibrary.Native(source)) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("存档或插件目录包含重定向路径：" + source);
        Directory.CreateDirectory(SaveLibrary.Native(target));
        foreach (var path in Directory.GetFileSystemEntries(SaveLibrary.Native(source))) {
            var flags = File.GetAttributes(path);
            if ((flags & FileAttributes.ReparsePoint) != 0) throw new IOException("无法复制重定向项：" + path);
            string name = Path.GetFileName(path);
            if ((flags & FileAttributes.Directory) != 0) CopyTree(Path.Combine(source, name), Path.Combine(target, name));
            else File.Copy(path, SaveLibrary.Native(Path.Combine(target, name)));
        }
    }

    static string FoxhoundData() {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string ini = Path.Combine(local, "foxhound", "launcher.ini");
        string profile = File.Exists(ini) ? File.ReadLines(ini).LastOrDefault(l => l.StartsWith("profile=", StringComparison.Ordinal)) : null;
        string suffix = profile == "profile=2" || profile == "profile=3" || profile == "profile=4" ? "-profile" + profile.Substring(8) : "";
        return Path.Combine(local, "victory", "data" + suffix);
    }

    static void VerifyFoxhound(string root, string deployment) {
        if (String.IsNullOrWhiteSpace(deployment)) return;
        foreach (var name in new[] { "Foxhound.exe", "victory.exe" }) {
            string file = Path.Combine(deployment, name);
            if (!File.Exists(file) || Digest(file) != Digest(Path.Combine(root, Runtime.Foxhound, name)))
                throw new InvalidDataException("曼迪适配的是 Foxhound 0.8.2。请选择内置项目或相同版本的本地部署。");
        }
    }

    internal static Process Start(string root, string id, string game, Hardware hw, string home, string log,
        Action<string> selectedSave, string deployment, string bindingsFolder) {
        if (id == Runtime.Foxhound) {
            VerifyFoxhound(root, deployment);
            string ini = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "foxhound", "launcher.ini");
            game = FoxhoundPanel.ResolveGame(game, TrainerMode.ProjectMandy, ini);
        }
        if (!GameLocation.IsGame(game)) throw new FileNotFoundException("请选择原始 game_scarlett_master.exe。");
        string source = id == Runtime.Foxhound ? FoxhoundData() : Path.Combine(home, "profiles", Runtime.ProfileFor(id), "data");
        var save = SaveLibrary.Prepare(home, Runtime.ProfileFor(id), game, source, msg => Runtime.AppendLog(log, msg));
        if (save != null) source = save.Root;
        selectedSave(save == null ? "使用本机独立存档目录" : save.Summary + "（副本）");
        return LaunchSaveCopy(root, id, game, hw, home, log, source, bindingsFolder);
    }

    internal static Process LaunchSaveCopy(string root, string id, string game, Hardware hw,
        string home, string log, string source, string bindingsFolder) {
        var bindings = MandyBindings.Resolve(bindingsFolder);
        if (bindings == null) throw new FileNotFoundException("请选择带有曼迪兼容核心和 1.0.2.1 接口表的本地 ScriptHook 安装目录。");
        if (!GameLocation.IsGame(game)) throw new FileNotFoundException("请选择原始 game_scarlett_master.exe。");
        game = Path.GetFullPath(game);
        if (Digest(game) != TitleSha) throw new InvalidDataException("这份游戏本体与 Project Mandy 预览版支持的 1.0.2.1 原始文件不匹配。");
        string profile = Runtime.ProfileFor(id);
        string run = Path.Combine(home, "profiles", profile, "mandy-runs", Guid.NewGuid().ToString("N"));
        string addon = Path.Combine(root, "Mandy");
        string shvi = Path.Combine(run, "shvi");
        string binaries = Path.Combine(shvi, "plugins");
        Directory.CreateDirectory(binaries);
        bindings.CopyTo(shvi);
        File.Copy(Path.Combine(addon, "ProjectMandyHost.dll"), Path.Combine(shvi, "ProjectMandyHost.dll"));
        File.Copy(Path.Combine(addon, "project_mandy.asi"), Path.Combine(binaries, Runtime.IsNvidia(id) ? "trainer.asi" : "project_mandy.asi"));
        string data = Path.Combine(run, "data");
        Directory.CreateDirectory(data);
        CopyTree(Path.Combine(source, "7952987A", "saves"), Path.Combine(data, "7952987A", "saves"));
        var plan = Plan(root, id, game, hw, home, run);
        if (id == Runtime.Foxhound)
            FoxhoundPanel.UseBundledStreamline(plan, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "foxhound", "launcher.ini"), log);
        Runtime.ApplyLaunchLog(plan, id, log);
        string renderer = id == Runtime.Foxhound ? Path.Combine(addon, "victory.exe") :
            id == Runtime.Hydra ? Path.Combine(root, id, "victory.exe") : plan.FileName;
        var config = new Dictionary<string,string> {
            { "project", id }, { "renderer", renderer }, { "game", game }, { "data", data }
        };
        string configFile = Path.Combine(run, "session.json");
        File.WriteAllText(configFile, new JavaScriptSerializer().Serialize(config), new UTF8Encoding(false));
        string python = Path.Combine(addon, "python", "python.exe");
        string watch = Path.Combine(addon, "tools", "kim_session.py");
        if (!File.Exists(python) || !File.Exists(watch)) throw new FileNotFoundException("缺少随包的曼迪资格验证组件。");
        Runtime.AppendLog(log, Runtime.ProjectName(id) + " · Project Mandy · F4 → 角色 → 使用曼迪全套造型");
        Runtime.AppendLog(log, "存档副本和验证记录 " + run);
        Runtime.AppendLog(log, plan.FileName + " " + plan.Arguments);
        var process = Process.Start(plan);
        long created;
        try { created = process.StartTime.ToUniversalTime().ToFileTimeUtc(); }
        catch (InvalidOperationException) { created = 0; }
        using (Process.Start(new ProcessStartInfo(python, "-I -B " + Runtime.Quote(watch) + " " + Runtime.Quote(configFile)
            + " " + process.Id + " " + created) { WorkingDirectory = run, UseShellExecute = false, CreateNoWindow = true })) {}
        return process;
    }
}