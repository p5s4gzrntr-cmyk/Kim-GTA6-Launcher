using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

// Darner reads and saves its F1 options in DARNER_HOME. The game data and shader
// cache have their own locations, so only the picture/settings home is isolated.
internal static class DarnerPicture {
    const string ConsoleKey = "DARNER_MENU_CONSOLE";
    const string SeriesXSize = "DARNER_MENU_RES";
    const string SeriesSOutput = "DARNER_MENU_S_OUT";
    static readonly string[] RetailSizeSwitches = { "DARNER_NATIVE_1440P", "DARNER_RENDER_1080P", "DARNER_NATIVE_4K" };

    static bool IsSetting(string line, string key) {
        int equal = line.IndexOf('=');
        return equal > 0 && line.Substring(0, equal).Trim() == key;
    }

    static string Get(List<string> lines, string key) {
        string line = lines.LastOrDefault(entry => IsSetting(entry, key));
        return line == null ? "" : line.Substring(line.IndexOf('=') + 1).Trim().Trim('"', (char)39, (char)96).Trim();
    }

    static void Set(List<string> lines, string key, string value) {
        lines.RemoveAll(line => IsSetting(line, key));
        lines.Add(key + "=" + value);
    }

    internal static void Configure(ProcessStartInfo plan, string profile, string log, bool? seriesXDisplay = null) {
        string home = Path.Combine(profile, "furrvi");
        string settings = Path.Combine(home, "darner-settings.txt");
        string original = Path.Combine(profile, "darner-settings.txt");
        using (var gate = new Mutex(false, @"Local\Kim-Darner-FurrVI-Picture")) {
            try { if (!gate.WaitOne(TimeSpan.FromSeconds(30))) throw new IOException("Darner 的 FurrVI 设置正在使用中。"); }
            catch (AbandonedMutexException) { }
            try {
                bool first = !File.Exists(settings);
                string input = first ? original : settings;
                var lines = File.Exists(input) ? File.ReadAllLines(input).ToList() : new List<string>();
                bool changed = false;
                string console = Get(lines, ConsoleKey);
                bool seriesS = console == "series-s";
                if (seriesXDisplay.HasValue) {
                    seriesS = !seriesXDisplay.Value;
                    Set(lines, ConsoleKey, seriesS ? "series-s" : "series-x");
                    if (!seriesS) {
                        Set(lines, SeriesXSize, "4k");
                        Set(lines, "DARNER_FULLSCREEN", "1");
                    }
                    changed = true;
                } else if (!seriesS && Get(lines, SeriesXSize) != "4k") {
                    // Use the stock Series X image when X was requested. The host
                    // presents it at the desktop size, including on 1440p displays.
                    if (console == "series-x") {
                        Set(lines, SeriesXSize, "4k");
                        Set(lines, "DARNER_FULLSCREEN", "1");
                    } else {
                        Set(lines, ConsoleKey, "series-s");
                        seriesS = true;
                    }
                    changed = true;
                }
                if (seriesS && Get(lines, SeriesSOutput) != "") {
                    Set(lines, SeriesSOutput, "");
                    changed = true;
                }
                foreach (string key in RetailSizeSwitches) {
                    if (Get(lines, key) != "1") continue;
                    Set(lines, key, "0");
                    changed = true;
                }
                if (first || changed)
                    NativePanels.WriteText(settings, String.Join(Environment.NewLine, lines) + Environment.NewLine);
                string bindings = Path.Combine(profile, "bindings.ini");
                string localBindings = Path.Combine(home, "bindings.ini");
                if (File.Exists(bindings) && !File.Exists(localBindings)) File.Copy(bindings, localBindings);
                if (plan == null) return;
                plan.EnvironmentVariables["DARNER_HOME"] = home;
                plan.EnvironmentVariables["VICTORY_HOME"] = home;
                Runtime.AppendLog(log, "FurrVI 独立画面设置 · " +
                    (seriesS ? "Series S 标准 1920×1080 输出" : "Series X 标准 3840×2160 画面") + " · " + settings);
            } finally { gate.ReleaseMutex(); }
        }
    }
}
