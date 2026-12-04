using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class FurrMenu : IDisposable {
    const int F4 = 0x73;
    readonly Timer poll = new Timer { Interval = 35 };
    string gamePath, launchLog;
    int gameProcess;
    bool wasDown;
    internal readonly LinkLabel Button = new LinkLabel {
        Text = "打开 F4 菜单", Visible = false, AutoSize = true,
        Anchor = AnchorStyles.Right, LinkColor = System.Drawing.Color.PaleTurquoise
    };

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    internal FurrMenu() {
        Button.LinkClicked += delegate { NotifyGame(false); };
        poll.Tick += delegate {
            uint foreground;
            GetWindowThreadProcessId(GetForegroundWindow(), out foreground);
            if (foreground != (uint)gameProcess) { wasDown = false; return; }
            // Only the menu shortcut of this game's foreground window is sampled.
            bool down = (GetAsyncKeyState(F4) & 0x8000) != 0;
            if (down && !wasDown) NotifyGame(true);
            wasDown = down;
        };
    }

    internal void Attach(string game, int directProcess, string log) {
        Detach();
        gamePath = game;
        launchLog = log;
        gameProcess = directProcess;
        Button.Visible = true;
        if (directProcess > 0) poll.Start();
    }

    internal void Detach() {
        poll.Stop();
        Button.Visible = false;
        wasDown = false;
        gameProcess = 0;
        gamePath = null;
    }

    internal static void Send(string game, bool keyboard) {
        if (!GameLocation.IsGame(game)) throw new FileNotFoundException("找不到选择的游戏文件。", game);
        string request = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(game)), "kim-furrvi-menu.request");
        NativePanels.WriteText(request, (keyboard ? "K" : "O") + Guid.NewGuid().ToString("N"));
    }

    void NotifyGame(bool keyboard) {
        try {
            Send(gamePath, keyboard);
            Runtime.AppendLog(launchLog, keyboard ? "已将游戏窗口的 F4 交给 FurrVI" : "已请求 FurrVI 打开菜单");
        } catch (Exception ex) {
            Runtime.AppendLog(launchLog, "无法发送 FurrVI 菜单请求 · " + ex.Message);
            if (!keyboard) MessageBox.Show(Button, ex.Message, "打开 FurrVI 菜单");
        }
    }

    public void Dispose() { poll.Dispose(); }
}
