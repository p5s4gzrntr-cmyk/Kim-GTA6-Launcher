using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

internal enum LarpConsole { Follow, SeriesX, SeriesS }
internal enum LarpWindow { Follow, Borderless, Windowed }
internal enum VodkaWarmup { Fast, Balanced, Full }
internal enum LarpMods { Off, Kerosene, Menyoo, KeroseneAndMenyoo, MenyooOnline }

internal sealed class LarpLaunchOptions {
    internal LarpConsole Console;
    internal LarpWindow Window;
    // 0 follows the in-game setting. -1 uses the engine's options.ini.
    internal int FrameRate;
    internal string Resolution;
    internal string Upscaler;
    internal VodkaWarmup Warmup = VodkaWarmup.Fast;
    internal static string WarmupLabel(VodkaWarmup mode) {
        switch (mode) {
            case VodkaWarmup.Fast: return "快速启动";
            case VodkaWarmup.Balanced: return "均衡预热";
            case VodkaWarmup.Full: return "完整预热";
            default: throw new ArgumentOutOfRangeException("mode");
        }
    }
    internal LarpMods Mods;
    internal bool Kerosene { get { return Mods == LarpMods.Kerosene || Mods == LarpMods.KeroseneAndMenyoo; } }
    internal bool Online { get { return Mods == LarpMods.MenyooOnline; } }
    internal bool Menyoo { get { return Online || Mods == LarpMods.Menyoo || Mods == LarpMods.KeroseneAndMenyoo; } }

    internal static string ModLabel(LarpMods mods) {
        switch (mods) {
            case LarpMods.Kerosene: return "KERO 0.12.1 中文 · F4";
            case LarpMods.Menyoo: return "Menyoo 中文单机版 · Insert";
            case LarpMods.MenyooOnline: return "Menyoo 中文联机版 · Insert";
            case LarpMods.KeroseneAndMenyoo: return "KERO F4 + Menyoo Insert";
            default: return "修改器关闭";
        }
    }
}

internal sealed class LarpSession {
    const int DeviceRemoved = unchecked((int)0x887A0005);
    const int DeviceHung = unchecked((int)0x887A0006);
    static readonly Regex ConsoleLine = new Regex(@"^console\s+Xbox (Series [XS])\b");
    static readonly Regex ResolutionLine = new Regex(@"^resolution\s+the title's output size this run:\s*(\d+)x(\d+)\b");
    static readonly Regex WindowLine = new Regex(@"display mode:.*\bmode=(borderless|windowed)\b");
    static readonly Regex HeapLine = new Regex(@"shader heap:\s*(\d+)\s*MiB");
    static readonly Regex PipelineLine = new Regex(@"\((\d+) being made\)");
    static readonly Regex EffectiveRate = new Regex(@"(?:^|[\s,:])frame_rate[= ](30|40|60)\b");

    readonly string modHint;
    string console, resolution, window;
    int? cap;
    int? remaining;
    bool ready;
    bool windowMeasured;
    bool emptyManifest;
    static readonly Regex EmptyTitle = new Regex(@"^title\s+00000000,\s*storage\s+.*\(0 MB\)\s*$", RegexOptions.IgnoreCase);

    internal LarpSession(LarpLaunchOptions options, string configuredRate) {
        modHint = options.Mods == LarpMods.Off ? "" : " · " + LarpLaunchOptions.ModLabel(options.Mods);
        int rate;
        if (Int32.TryParse(configuredRate, out rate)) cap = rate;
    }

    internal int? HeapMiB { get; private set; }

    internal void SetWindowStyle(bool hasCaption) {
        window = hasCaption ? "窗口" : "无边框";
        windowMeasured = true;
    }

    internal string Picture {
        get {
            var parts = new List<string>();
            if (console != null) parts.Add(console);
            if (resolution != null) parts.Add(resolution);
            if (window != null) parts.Add(window);
            if (cap.HasValue) parts.Add("上限 " + cap.Value + " FPS");
            return String.Join(" · ", parts);
        }
    }

    internal string Observe(string line) {
        if (line.StartsWith("title ", StringComparison.OrdinalIgnoreCase))
            emptyManifest = EmptyTitle.IsMatch(line);
        var match = ConsoleLine.Match(line);
        if (match.Success) console = match.Groups[1].Value;
        match = ResolutionLine.Match(line);
        if (match.Success) resolution = match.Groups[1].Value + "×" + match.Groups[2].Value;
        if (!windowMeasured) {
            match = WindowLine.Match(line);
            if (match.Success) window = match.Groups[1].Value == "borderless" ? "无边框全屏" : "窗口";
            else if (window == null && line.Contains("swap chain: presenting to a window")) window = "窗口";
        }
        if (line.StartsWith("settings ", StringComparison.Ordinal)) {
            match = EffectiveRate.Match(line);
            int rate;
            if (match.Success && Int32.TryParse(match.Groups[1].Value, out rate)) cap = rate;
        }
        match = HeapLine.Match(line);
        int value;
        if (match.Success && Int32.TryParse(match.Groups[1].Value, out value)) HeapMiB = value;

        if (!ready && line.Contains("every queued one is made, the title gets its input")) {
            ready = true;
            return "管线已就绪，可以操作" + modHint;
        }
        if (!ready) {
            match = PipelineLine.Match(line);
            if (match.Success && Int32.TryParse(match.Groups[1].Value, out value) && value != remaining) {
                remaining = value;
                return value == 0 ? "管线已编译，等待游戏就绪…" :
                    "正在编译管线 · 剩余 " + value.ToString("N0", CultureInfo.InvariantCulture);
            }
        }
        return null;
    }

    internal LarpExit Finish(int code, string logPath) {
        string reason;
        if (code == 0) reason = "游戏已正常退出";
        else if (emptyManifest && code == unchecked((int)0x80000003))
            reason = "游戏 ID 和配额为零，请检查 MicrosoftGame.config";
        else if (code == DeviceRemoved) reason = "Direct3D 设备丢失 · 0x887A0005";
        else if (code == DeviceHung) reason = "Direct3D 设备停止响应 · 0x887A0006";
        else if (code == unchecked((int)0xC0000005)) reason = "游戏访问冲突 · 0xC0000005";
        else reason = "游戏异常退出 · 0x" + code.ToString("X8");
        return new LarpExit { Code = code, Reason = reason, LogPath = logPath,
            HeapMiB = HeapMiB, DeviceFailure = code == DeviceRemoved || code == DeviceHung };
    }
}

internal sealed class LarpExit {
    internal int Code;
    internal string Reason, LogPath;
    internal bool DeviceFailure;
    internal int? HeapMiB;
}
