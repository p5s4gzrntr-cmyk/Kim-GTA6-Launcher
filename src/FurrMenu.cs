using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class FurrMenu : IDisposable {
    const int F4 = 0x73;
    static readonly Keys[] NavKeys = { Keys.Up, Keys.W, Keys.Down, Keys.S, Keys.Left, Keys.Right, Keys.Enter, Keys.Escape, Keys.Back, Keys.NumPad0, Keys.NumPad5 };
    const string NavActions = "UUDDLREBXBE";
    readonly Timer poll = new Timer { Interval = 30 };
    readonly Queue<char> queued = new Queue<char>();
    readonly bool[] held = new bool[NavKeys.Length];
    readonly ContextMenuStrip actions = new ContextMenuStrip();
    string gamePath, launchLog, statePath;
    int gameProcess;
    bool f4Down, menuOpen;
    DateTime attached, nextStateCheck, nextCommand;
    internal readonly LinkLabel Button = new LinkLabel {
        Text = "打开 F4 菜单", Visible = false, AutoSize = true,
        Anchor = AnchorStyles.Right, LinkColor = Color.PaleTurquoise
    };

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    internal FurrMenu() {
        Button.LinkClicked += delegate { NotifyGame('O'); };
        Button.ContextMenuStrip = actions;
        string[] labels = { "打开菜单", "上移", "下移", "向左", "向右", "确认", "返回" };
        const string commands = "OUDLREB";
        for (int i = 0; i < labels.Length; i++) {
            char command = commands[i];
            actions.Items.Add(labels[i],null,delegate { NotifyGame(command); });
        }
        poll.Tick += Poll;
    }

    void Poll(object sender, EventArgs args) {
        uint foreground;
        GetWindowThreadProcessId(GetForegroundWindow(), out foreground);
        if (foreground != (uint)gameProcess) {
            f4Down = false;
            ResetNavigation();
            return;
        }

        DateTime now = DateTime.UtcNow;
        bool down = (GetAsyncKeyState(F4) & 0x8000) != 0;
        if (down && !f4Down && Control.ModifierKeys == Keys.None) NotifyGame('K');
        f4Down = down;
        if (now >= nextStateCheck) {
            nextStateCheck = now.AddMilliseconds(150);
            menuOpen = IsMenuOpen();
        }
        if (!menuOpen || Control.ModifierKeys != Keys.None) {
            ResetNavigation();
            return;
        }
        // Only the displayed menu's navigation shortcuts in its own game window.
        for (int i = 0; i < NavKeys.Length; i++) {
            down = (GetAsyncKeyState((int)NavKeys[i]) & 0x8000) != 0;
            if (down && !held[i] && queued.Count < 12) queued.Enqueue(NavActions[i]);
            held[i] = down;
        }
        if (queued.Count != 0 && now >= nextCommand) {
            NotifyGame(queued.Dequeue());
            nextCommand = now.AddMilliseconds(100);
        }
    }

    bool IsMenuOpen() {
        try {
            var info = new FileInfo(statePath);
            if (!info.Exists || info.Length > 64 || info.LastWriteTimeUtc < attached) return false;
            using (var reader = new StreamReader(statePath)) return reader.Read() == '1';
        } catch (IOException) { return false; }
          catch (UnauthorizedAccessException) { return false; }
    }

    void ResetNavigation() {
        queued.Clear();
        Array.Clear(held,0,held.Length);
    }

    internal void Attach(string game, int directProcess, string log) {
        Detach();
        gamePath = game;
        statePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(game)), "kim-furrvi-menu.state");
        launchLog = log;
        gameProcess = directProcess;
        attached = DateTime.UtcNow.AddSeconds(-2);
        Button.Visible = true;
        if (directProcess > 0) poll.Start();
    }

    internal void Detach() {
        poll.Stop();
        Button.Visible = false;
        f4Down = menuOpen = false;
        gameProcess = 0;
        gamePath = statePath = null;
        ResetNavigation();
    }

    internal static void Send(string game, bool keyboard) { Send(game, keyboard ? 'K' : 'O'); }

    internal static void Send(string game, char command) {
        if ("OKUDLREBX".IndexOf(command) < 0) throw new ArgumentOutOfRangeException("command");
        if (!GameLocation.IsGame(game)) throw new FileNotFoundException("找不到选择的游戏文件。", game);
        string request = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(game)), "kim-furrvi-menu.request");
        NativePanels.WriteText(request, command + Guid.NewGuid().ToString("N"));
    }

    void NotifyGame(char command) {
        try {
            Send(gamePath, command);
            if (command == 'K') Runtime.AppendLog(launchLog,"已将游戏窗口的 F4 交给 FurrVI");
            else if (command == 'O') Runtime.AppendLog(launchLog,"已请求 FurrVI 打开菜单");
        } catch (Exception ex) {
            Runtime.AppendLog(launchLog,"无法发送 FurrVI 菜单请求 · " + ex.Message);
            if (command == 'O') MessageBox.Show(Button,ex.Message,"打开 F4 菜单");
        }
    }

    public void Dispose() { poll.Dispose(); actions.Dispose(); }
}
