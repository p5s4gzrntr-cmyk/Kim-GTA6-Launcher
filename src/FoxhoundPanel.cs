using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

internal static class FoxhoundPanel {
    internal static bool IsDeployment(string folder) {
        return !String.IsNullOrWhiteSpace(folder)
            && File.Exists(Path.Combine(folder, "Foxhound.exe"))
            && File.Exists(Path.Combine(folder, "victory.exe"));
    }

    internal static ProcessStartInfo Plan(string root, string deployment, string original, TrainerMode mode) {
        string folder = String.IsNullOrWhiteSpace(deployment)
            ? Runtime.PathUnder(root, Runtime.Foxhound) : Path.GetFullPath(deployment);
        if (!IsDeployment(folder))
            throw new DirectoryNotFoundException("Foxhound 目录应同时包含 Foxhound.exe 和 victory.exe。");
        string args = "";
        if (!String.IsNullOrWhiteSpace(original)) {
            string title = mode == TrainerMode.VIper ? Path.ChangeExtension(original, ViperCopy.Extension) : original;
            args = "--game " + Runtime.Quote(title);
        } else if (mode == TrainerMode.VIper) {
            throw new FileNotFoundException("使用中文 VIper 前，请先选择游戏本体 game_scarlett_master.exe。");
        }
        return new ProcessStartInfo(Path.Combine(folder, "Foxhound.exe"), args) {
            UseShellExecute = false, WorkingDirectory = folder
        };
    }

    // Foxhound also remembers the last --game value when launched outside Kim.
    // Recover its original sibling when switching off a previously selected VIper copy.
    internal static void UseBundledStreamline(ProcessStartInfo plan, string ini, string log = null) {
        string dir = plan.EnvironmentVariables["VICTORY_STREAMLINE_DIR"];
        if (!OfflineRuntimes.HasNvidia(dir)) return;
        const string key = "streamline_dir=";
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(ini));
            using (var stream = new FileStream(ini, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)) {
                string previous = null;
                using (var reader = new StreamReader(stream, Encoding.UTF8, true, 4096, true)) {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        if (line.StartsWith(key, StringComparison.Ordinal)) previous = DecodeValue(line.Substring(key.Length));
                }
                if (OfflineRuntimes.HasNvidia(previous)) return;
                bool separator = false;
                if (stream.Length != 0) {
                    stream.Seek(-1, SeekOrigin.End);
                    int last = stream.ReadByte();
                    separator = last != 10 && last != 13;
                }
                stream.Seek(0, SeekOrigin.End);
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true)) {
                    if (separator) writer.WriteLine();
                    writer.WriteLine(key + dir.Replace(@"\", @"\\"));
                }
            }
        } catch (UnauthorizedAccessException) {
            Runtime.AppendLog(log, "Foxhound 设置文件只读，沿用已有设置。");
        } catch (IOException e) {
            Runtime.AppendLog(log, "Foxhound 设置文件暂时无法写入，沿用已有设置。" + e.Message);
        }
    }

    internal static string ResolveGame(string selected, TrainerMode mode, string ini) {
        if (!String.IsNullOrWhiteSpace(selected)) {
            string game = Directory.Exists(selected) ? Path.Combine(selected, GameLocation.FileName) : selected;
            if (GameLocation.IsGame(game)) return Path.GetFullPath(game);
            throw new FileNotFoundException("找不到所选的游戏本体，请重新选择 game_scarlett_master.exe，或清空路径使用 Foxhound 的设置。");
        }
        string saved = "";
        if (File.Exists(ini)) {
            const string key = "game_exe=";
            string line = File.ReadLines(ini).LastOrDefault(value => value.StartsWith(key, StringComparison.Ordinal));
            if (line != null) saved = DecodeValue(line.Substring(key.Length));
        }
        if (new[] { ".kim-zh.viper", ViperCopy.Extension }.Any(ext => String.Equals(Path.GetFileName(saved), Path.ChangeExtension(GameLocation.FileName, ext), StringComparison.OrdinalIgnoreCase))) {
            string original = Path.Combine(Path.GetDirectoryName(saved) ?? "", GameLocation.FileName);
            if (GameLocation.IsGame(original)) return Path.GetFullPath(original);
            throw new FileNotFoundException("Foxhound 上次使用了 VIper 副本。请选择对应的原始 game_scarlett_master.exe。");
        }
        if (mode == TrainerMode.Off) return "";
        if (GameLocation.IsGame(saved)) return Path.GetFullPath(saved);
        throw new FileNotFoundException("使用中文 VIper 前，请先选择游戏本体 game_scarlett_master.exe。");
    }

    // Foxhound's launcher.ini escapes backslashes and line breaks in values.
    static string DecodeValue(string value) {
        var result = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++) {
            if (value[i] == '\\' && i + 1 < value.Length) {
                char next = value[++i];
                result.Append(next == 'n' ? '\n' : next);
            } else {
                result.Append(value[i]);
            }
        }
        return result.ToString();
    }
}
