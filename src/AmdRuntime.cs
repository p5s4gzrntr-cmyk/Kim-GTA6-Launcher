using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

internal static class AmdRuntime {
    internal static void Configure(ProcessStartInfo start, string game, Hardware hardware) {
        int vram = (int)Math.Round(hardware.VramGiB);
        int ram = (int)Math.Round(hardware.Ram / 1073741824.0);
        int threads = Math.Min(24, Math.Max(1, hardware.Threads));
        var sections = new HashSet<string>(StringComparer.Ordinal) {
            "base", "cpu-" + threads.ToString(CultureInfo.InvariantCulture)
        };
        if (vram < 12) sections.Add("vram-low");
        else if (vram < 16) sections.Add("vram-medium");
        if (ram < 24) sections.Add("ram-low");
        if (!hardware.SupportedRadeon) sections.Add("gpu-other");

        // This table comes from the pinned upstream Get-Tier function and its defaults.
        ApplyPreset(start, sections);
        start.EnvironmentVariables.Remove("VICTORY_STREAMLINE_DIR");
        start.EnvironmentVariables["VICTORY_FIDELITYFX_DIR"] = Path.Combine(start.WorkingDirectory, "fidelityfx");
        start.EnvironmentVariables["VICTORY_LOG"] = "info";
        start.Arguments = "run --console series-s " + Runtime.Quote(game) + " --execute";
    }

    static void ApplyPreset(ProcessStartInfo start, HashSet<string> sections) {
        bool useSection = false;
        string preset = Path.Combine(start.WorkingDirectory, "kim-defaults.ini");
        foreach (string line in File.ReadLines(preset)) {
            if (line.StartsWith("[", StringComparison.Ordinal)) {
                useSection = sections.Contains(line.Substring(1, line.Length - 2));
                continue;
            }
            if (useSection) {
                int separator = line.IndexOf('=');
                start.EnvironmentVariables[line.Substring(0, separator)] = line.Substring(separator + 1);
            }
        }
    }

    internal static void ConfigureRanked(ProcessStartInfo start, string project, string game, Hardware hardware) {
        var sections = new HashSet<string>(StringComparer.Ordinal) { "base" };
        if (project == Runtime.Xen && hardware.Video > 0 && Math.Round(hardware.VramGiB) <= 8)
            sections.Add("safe");
        ApplyPreset(start, sections);
        start.EnvironmentVariables.Remove("VICTORY_STREAMLINE_DIR");
        start.EnvironmentVariables.Remove("VICTORY_FIDELITYFX_DIR");
        if (project == Runtime.Xen) {
            start.EnvironmentVariables["VICTORY_FIDELITYFX_DIR"] = Path.Combine(start.WorkingDirectory, "fidelityfx");
            start.Arguments = "run --console series-s " + Runtime.Quote(game) + " --execute";
        } else {
            start.Arguments = "run " + Runtime.Quote(game) + " --execute --console series-x";
        }
    }

    internal static void WarmShaders(ProcessStartInfo game, string gameFile, string log, int threads) {
        var helper = new ProcessStartInfo(game.FileName) {
            WorkingDirectory = game.WorkingDirectory, UseShellExecute = false, CreateNoWindow = true
        };
        var env = helper.EnvironmentVariables;
        env.Clear();
        foreach (string key in game.EnvironmentVariables.Keys) env[key] = game.EnvironmentVariables[key];
        env.Remove("VICTORY_FRAME_TIMES_FILE");

        // Both editions share a shader cache. Only one may precompile it at a time.
        using (var guard = new Mutex(false, @"Local\PortPilot-AMD-ShaderWarmup")) {
            try { guard.WaitOne(); } catch (AbandonedMutexException) { }
            try {
                string archive = Path.Combine(Path.GetDirectoryName(gameFile), "shaders.rpf");
                helper.Arguments = "shaders " + Runtime.Quote(archive) + " " + Runtime.Quote(gameFile);
                RunPreparation(helper, log, "shaders", "1/2 翻译着色器");
                int jobs = Math.Max(2, (int)Math.Round(threads * 2.0 / 3.0));
                helper.Arguments = "warm --jobs " + jobs.ToString(CultureInfo.InvariantCulture);
                RunPreparation(helper, log, "warm", "2/2 预热已记录的图形管线");
            } finally { guard.ReleaseMutex(); }
        }
    }

    static void RunPreparation(ProcessStartInfo helper, string log, string stage, string label) {
        Runtime.AppendLog(log, "AMD " + label);
        if (!String.IsNullOrEmpty(log))
            helper.EnvironmentVariables["VICTORY_LOG_FILE"] = Path.ChangeExtension(log, stage + ".log");
        using (var child = Process.Start(helper)) {
            child.WaitForExit();
            if (child.ExitCode != 0)
                Runtime.AppendLog(log, "AMD " + label + " 退出码 " + child.ExitCode + "，按原版流程继续启动。");
        }
    }
}
