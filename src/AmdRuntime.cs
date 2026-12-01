using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

internal static class AmdRuntime {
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
}
