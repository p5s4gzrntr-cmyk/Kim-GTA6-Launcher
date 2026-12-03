using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;

internal static class ViperCopy {
    internal const string Extension = ".kim-viper019-cn.viper";

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool MoveFileEx(string source, string destination, uint flags);

    static string Digest(string file) {
        using (var hash = SHA256.Create())
        using (var stream = File.OpenRead(file))
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static void Publish(string staged, string destination, bool replace) {
        if (!MoveFileEx(staged, destination, replace ? 9u : 8u))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "无法保存 VIper 副本或校验记录：" + destination);
    }

    internal static void Prepare(string root, string game) {
        game = Path.GetFullPath(game);
        if (!GameLocation.IsGame(game)) throw new FileNotFoundException("请选择原始 game_scarlett_master.exe。",game);
        string folder = Path.GetDirectoryName(game);
        string dest = Path.ChangeExtension(game, Extension);
        string receipt = dest + ".kim";
        string component = Path.Combine(root, "VIper");
        string guard;
        using (var hash = SHA256.Create())
            guard = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(game.ToUpperInvariant()))).Replace("-", "");
        using (var gate = new Mutex(false, @"Local\Kim-VIper-" + guard)) {
            try { if (!gate.WaitOne(TimeSpan.FromMinutes(5))) throw new IOException("另一份启动器正在准备此游戏的 VIper 副本。"); }
            catch (AbandonedMutexException) { }
            try {
                string key = Digest(game) + " " + Digest(Path.Combine(component,"viper.exe")) + " "
                    + Digest(Path.Combine(component,"viper_trainer.dll")) + " " + Digest(Path.Combine(component,"viper_trainer.toml"));
                string[] previous = File.Exists(receipt) ? File.ReadAllLines(receipt) : new string[0];
                string before = File.Exists(dest) ? Digest(dest) : null;
                if (previous.Length == 2 && previous[0] == key && previous[1] == before) return;
                string stage = Path.Combine(folder, ".kim-viper-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stage);
                try {
                    string input = Path.Combine(stage, GameLocation.FileName);
                    File.Copy(game, input);
                    string mods = Path.Combine(stage, "mods");
                    Directory.CreateDirectory(mods);
                    foreach (string name in new[] { "viper_trainer.dll", "viper_trainer.toml" })
                        File.Copy(Path.Combine(component, name), Path.Combine(mods, name));
                    var args = new ProcessStartInfo(Path.Combine(component, "viper.exe"), "patch " + Runtime.Quote(input)) {
                        WorkingDirectory=stage, UseShellExecute=false, CreateNoWindow=true, RedirectStandardError=true
                    };
                    using (var tool = Process.Start(args)) {
                        string error = tool.StandardError.ReadToEnd();
                        tool.WaitForExit();
                        if (tool.ExitCode != 0) throw new IOException("VIper 生成副本失败。" + error.Trim());
                    }
                    string result = Path.ChangeExtension(input, ".viper");
                    string after = Digest(result);
                    if (before != after) {
                        if (before != null && (previous.Length != 2 || before != previous[1]))
                            throw new IOException("同名游戏副本已由其他程序更改，请在游戏目录保留或重命名它后重试：" + dest);
                        Publish(result, dest, before != null);
                    }
                    string note = Path.Combine(stage, "receipt.txt");
                    File.WriteAllLines(note, new[] { key, after }, new UTF8Encoding(false));
                    Publish(note, receipt, File.Exists(receipt));
                } finally {
                    if (String.Equals(Path.GetDirectoryName(Path.GetFullPath(stage)), folder, StringComparison.OrdinalIgnoreCase)
                        && (File.GetAttributes(stage) & FileAttributes.ReparsePoint) == 0) Directory.Delete(stage, true);
                }
            } finally { gate.ReleaseMutex(); }
        }
    }
}
