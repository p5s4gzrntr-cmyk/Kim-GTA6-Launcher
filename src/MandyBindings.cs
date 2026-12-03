using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

// The public package imports the compatible ScriptHook build from a local installation.
internal sealed class MandyBindings {
    const string Core = "shvi_core.dll";
    const string Crossmap = "crossmap/gta6_xbox_1.0.2.1.json";
    const string Natives = "natives/1794606036.json";
    const string CoreHash = "75b7952e9cdbc1bfe1d2700f6c723c8264ebf47e3d25ba3839758a6d0a80fc26";
    const string CrossmapHash = "2cea92be48f074454c81225ef5b680352301b21ec1c1d504c2425687e2616592";
    const string NativesHash = "4cf36d398780c4bc669eb61cebbcdf2d92eb7c75423119fa1d4561264198f4f7";
    internal readonly string Folder;
    readonly string core, tables;

    MandyBindings(string folder, string library, string data) {
        Folder = folder; core = library; tables = data;
    }

    static bool Matches(string file, string expected) {
        if (!File.Exists(file)) return false;
        using (var stream = File.OpenRead(file))
        using (var hash = SHA256.Create())
            return String.Equals(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
    }

    internal static MandyBindings Resolve(string selected) {
        if (String.IsNullOrWhiteSpace(selected) || !Directory.Exists(selected)) return null;
        try {
            string folder = Path.GetFullPath(selected);
            string name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar));
            string parent = (name.Equals("shvi", StringComparison.OrdinalIgnoreCase) || name.Equals("Mandy", StringComparison.OrdinalIgnoreCase))
                ? Path.GetDirectoryName(folder.TrimEnd(Path.DirectorySeparatorChar)) : null;
            foreach (string root in new[] {folder, parent}.Where(s => !String.IsNullOrEmpty(s))) {
                foreach (string data in new[] {Path.Combine(root, "shvi"), root}) {
                    if (!File.Exists(Path.Combine(data, Natives)) || !File.Exists(Path.Combine(data, Crossmap))) continue;
                    foreach (string file in new[] {Path.Combine(root, "Mandy", Core), Path.Combine(data, Core)}) {
                        if (Matches(file, CoreHash) && Matches(Path.Combine(data, Natives), NativesHash) &&
                            Matches(Path.Combine(data, Crossmap), CrossmapHash)) return new MandyBindings(root, file, data);
                    }
                }
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        return null;
    }

    internal static MandyBindings FindInstalled(string home, string preferred) {
        var installed = Resolve(preferred);
        if (installed != null) return installed;
        string versions = Path.Combine(home, "versions");
        try {
            if (Directory.Exists(versions)) {
                foreach (string folder in Directory.GetDirectories(versions).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)) {
                    installed = Resolve(folder);
                    if (installed != null) return installed;
                }
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        return null;
    }

    internal void CopyTo(string destination) {
        foreach (string name in new[] {Core, Crossmap, Natives}) {
            string target = Path.Combine(destination, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(name == Core ? core : Path.Combine(tables, name), target);
            string expected = name == Core ? CoreHash : name == Crossmap ? CrossmapHash : NativesHash;
            if (!Matches(target, expected)) throw new InvalidDataException("本地 ScriptHook 组件已变更，请重新选择兼容安装目录。");
        }
    }
}
