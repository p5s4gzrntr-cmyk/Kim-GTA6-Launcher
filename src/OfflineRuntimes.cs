using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

internal static class OfflineRuntimes {
    internal static readonly string[] NvidiaFiles = {
        "sl.interposer.dll", "sl.common.dll", "sl.dlss.dll", "sl.dlss_g.dll", "sl.reflex.dll", "sl.pcl.dll",
        "nvngx_dlss.dll", "nvngx_dlssg.dll"
    };
    static bool Complete(string dir, string[] files) {
        return !String.IsNullOrWhiteSpace(dir) && Path.IsPathRooted(dir) && files.All(f => File.Exists(Path.Combine(dir,f)));
    }
    internal static bool HasNvidia(string dir) { return Complete(dir, NvidiaFiles); }
    internal static void Configure(ProcessStartInfo plan, string root) {
        if (String.IsNullOrWhiteSpace(root)) return;
        var env = plan.EnvironmentVariables;
        string nv = Path.Combine(root, "offline", "nvidia", "Streamline", "bin", "x64");
        if (!Complete(env["VICTORY_STREAMLINE_DIR"], NvidiaFiles) && Complete(nv, NvidiaFiles))
            env["VICTORY_STREAMLINE_DIR"] = nv;
        string[] fsr = {"amd_fidelityfx_framegeneration_dx12.dll", "amd_fidelityfx_loader_dx12.dll"};
        string amd = Path.Combine(root, Runtime.AmdProfile, "fidelityfx");
        if (!Complete(env["VICTORY_FIDELITYFX_DIR"], fsr) && Complete(amd, fsr))
            env["VICTORY_FIDELITYFX_DIR"] = amd;
    }

    // The Agility SDK is located relative to the owning executable by the Windows loader.
    internal static void InstallAppLocalFiles(string root) {
        string core = Path.Combine(root, "offline", "Agility-1.614.1", "D3D12Core.dll");
        foreach (string id in new[]{ Runtime.Foxhound, Runtime.Darner, "Mandy" }) {
            string dir = Path.Combine(root, id, "D3D12");
            Directory.CreateDirectory(dir);
            string dest = Path.Combine(dir,"D3D12Core.dll");
            if (!File.Exists(dest)) File.Copy(core, dest);
            if (id == Runtime.Foxhound || id == "Mandy") {
                // Foxhound's own settings panel rebuilds its environment. Its GPU backend
                // also looks next to the selected renderer for the shared AMD runtime.
                string amd = Path.Combine(root, Runtime.AmdProfile, "fidelityfx");
                string local = Path.Combine(root, id, "fidelityfx");
                Directory.CreateDirectory(local);
                foreach (string name in new[] {"amd_fidelityfx_loader_dx12.dll", "amd_fidelityfx_framegeneration_dx12.dll",
                    "AMD-FidelityFX-SDK-LICENSE.md"}) {
                    string file = Path.Combine(local, name);
                    if (!File.Exists(file)) File.Copy(Path.Combine(amd, name), file);
                }
            }
        }
    }
}