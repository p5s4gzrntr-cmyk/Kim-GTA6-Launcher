using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

internal static class DataLocation {
    const string Key = @"Software\PortPilot";
    internal static string Default { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PortPilot"); } }

    internal static string Current {
        get { using (var key = Registry.CurrentUser.OpenSubKey(Key)) {
            string stored = key == null ? null : key.GetValue("DataDirectory") as string;
            return String.IsNullOrWhiteSpace(stored) ? Default : stored;
        } }
    }
    internal static string[] Previous {
        get { using (var key = Registry.CurrentUser.OpenSubKey(Key)) {
            var values = key == null ? null : key.GetValue("PreviousDataDirectories") as string[];
            return (values ?? new string[0]).Concat(new[]{Default}).Where(p=>!String.IsNullOrWhiteSpace(p) && Directory.Exists(p))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        } }
    }
    internal static string Normalize(string path) {
        if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new IOException("请选择绝对路径。");
        string full = Path.GetFullPath(path);
        string root = Path.GetPathRoot(full);
        if (String.Equals(full.TrimEnd('\\','/'), root.TrimEnd('\\','/'), StringComparison.OrdinalIgnoreCase))
            return Path.Combine(root,"Kim-GTA6");
        return full.TrimEnd('\\','/');
    }
    internal static void Select(string directory) {
        string target = Normalize(directory);
        Directory.CreateDirectory(target);
        string probe = Path.Combine(target, ".kim-write-" + Guid.NewGuid().ToString("N"));
        using (new FileStream(probe, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose)) {}
        var history = Previous.Concat(new[]{Current}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        using(var key=Registry.CurrentUser.CreateSubKey(Key)) {
            key.SetValue("PreviousDataDirectories",history,RegistryValueKind.MultiString);
            key.SetValue("DataDirectory",target);
        }
    }
}
