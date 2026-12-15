using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class NeuralModel {
    internal const string Name = "nvngx_dlssnr.dll";
    internal const string Url = "https://github.com/NVIDIAGameWorks/rtx-remix/releases/download/remix-1.6.1/rtx-remix-for-x64-games-release-remix-1.6.1.zip";
    // Pin the signed x64 model shipped by NVIDIA RTX Remix 1.6.1. The rest of the ZIP is never installed.
    const string Digest = "2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F";
    const long Length = 266424944;

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateHardLink(string newName, string existing, IntPtr reserved);

    internal static string ModelPath(string root, LarpMods mods) {
        return Path.Combine(LarpRuntime.Vodka.RuntimeFolder(root, mods), "dlss", Name);
    }

    internal static string Settings(string root) {
        return Path.Combine(LarpRuntime.Vodka.Data(root), "7952987A", "settings.ini");
    }

    static readonly Regex Picture = new Regex(@"(?im)^[ \t]*\[picture\][ \t]*\r?$");
    static readonly Regex Section = new Regex(@"(?m)^[ \t]*\[");
    internal static string Edit(string ini, string value, out string previous) {
        if (value != "on" && value != "off") throw new ArgumentException("DLSS 5 开关值错误");
        string nl = ini.Contains("\n") && !ini.Contains("\r\n") ? "\n" : "\r\n";
        var picture = Picture.Match(ini);
        previous = "default";
        if (!picture.Success) return "[picture]" + nl + "neural_rendering = " + value + nl + nl + ini;
        int start = picture.Index + picture.Length;
        if (start == ini.Length) return ini + nl + "neural_rendering = " + value + nl;
        start++;
        var following = Section.Match(ini, start);
        string body = ini.Substring(start, (following.Success ? following.Index : ini.Length) - start);
        var key = Regex.Match(body, @"(?im)^[ \t]*neural_rendering[ \t]*=[ \t]*([^\s;#]+)");
        if (!key.Success) return ini.Insert(start, "neural_rendering = " + value + nl);
        previous = key.Groups[1].Value;
        int pos = start + key.Groups[1].Index;
        return ini.Remove(pos, previous.Length).Insert(pos, value);
    }

    internal static bool Enabled(string root) {
        string path = Settings(root), value;
        if (!File.Exists(path)) return false;
        Edit(File.ReadAllText(path), "on", out value);
        return value.Equals("on", StringComparison.OrdinalIgnoreCase);
    }

    static void SetEnabled(string root, bool enable) {
        string path = Settings(root), old;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        bool exists = File.Exists(path);
        string before = exists ? File.ReadAllText(path, new UTF8Encoding(false,true)) : "";
        if (!exists && !enable) return;
        string after = Edit(before, enable ? "on" : "off", out old);
        if (after == before) return;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllText(temp, after, new UTF8Encoding(false));
            if (exists) {
                if (File.ReadAllText(path) != before) throw new IOException("设置已变化，请重新打开 DLSS 5。");
                string backup = path + ".before-dlss5.bak";
                File.Replace(temp, path, File.Exists(backup) ? null : backup);
            } else File.Move(temp, path);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static void Verify(string file) {
        using (var stream = File.OpenRead(file))
        using (var sha = SHA256.Create()) {
            if (stream.Length != Length || BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") != Digest)
                throw new InvalidDataException("文件与 NVIDIA RTX Remix 1.6.1 x64 官方模型不匹配。");
            using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file))) {
                if (cert.GetNameInfo(X509NameType.SimpleName, false) != "NVIDIA Corporation")
                    throw new InvalidDataException("模型签名者不匹配。");
            }
        }
    }

    internal const string Bundled = "kim:embedded-nr";
    static void ExtractModel(string source, string temp) {
        if (source==Bundled || Path.GetExtension(source).Equals(".zip", StringComparison.OrdinalIgnoreCase)) {
            using (Stream input = source==Bundled ? typeof(NeuralModel).Assembly.GetManifestResourceStream("neural-model.zip") : File.OpenRead(source))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) {
                if(source==Bundled) {
                    foreach(string name in new[]{"RTX-Remix-LICENSE.txt","NVIDIA-RTX-SDK-LICENSE.txt"}) {
                        var notice=zip.GetEntry(name);
                        if(notice==null || notice.Length>131072 || notice.Length==0)throw new InvalidDataException("内置许可文件缺失。");
                        string dest=Path.Combine(Path.GetDirectoryName(temp),name);
                        if(!File.Exists(dest))using(var src=notice.Open())using(var dst=File.Open(dest,FileMode.CreateNew,FileAccess.Write))src.CopyTo(dst);
                    }
                }
                var entry = zip.GetEntry(Name);
                if (entry == null || entry.Length != Length) throw new InvalidDataException("请选择 RTX Remix 1.6.1 的 x64 ZIP。");
                using (var stream = entry.Open())
                using (var output = File.Create(temp)) {
                    byte[] buffer = new byte[131072];
                    int n;
                    while ((n = stream.Read(buffer,0,buffer.Length)) > 0) {
                        if (output.Length + n > Length) throw new InvalidDataException("文件过大。");
                        output.Write(buffer,0,n);
                    }
                }
            }
        } else {
            if (new FileInfo(source).Length != Length) throw new InvalidDataException("请选择官方 x64 模型文件。");
            File.Copy(source, temp);
        }
        Verify(temp);
    }

    internal static void Apply(string root, string source, bool enable) {
        LarpRuntime.WithIdleProfile(root, delegate {
            LarpRuntime.EnsureGameClosed();
            Install(root,source,enable);
            return true;
        });
    }

    // Used only within the idle profile lock or an isolated self-test directory.
    internal static void Install(string root,string source,bool enable) {
            if (!enable) { SetEnabled(root,false); return; }
            string main = ModelPath(root, LarpMods.Off);
            Directory.CreateDirectory(Path.GetDirectoryName(main));
            string temp = main + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                if (!String.IsNullOrEmpty(source)) ExtractModel(source, temp);
                string verified = File.Exists(temp) ? temp : main;
                foreach (LarpMods mode in Enum.GetValues(typeof(LarpMods))) {
                    string existing = ModelPath(root, mode);
                    if (File.Exists(existing)) {
                        Verify(existing);
                        if (!File.Exists(verified)) verified = existing;
                    }
                }
                if (!File.Exists(verified)) throw new FileNotFoundException("请先下载或导入 NVIDIA 模型。");
                if (!File.Exists(main) && verified == temp) File.Move(temp, main);
                foreach (LarpMods mode in Enum.GetValues(typeof(LarpMods))) {
                    string dst = ModelPath(root, mode);
                    if (File.Exists(dst)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    string original = File.Exists(main) ? main : verified;
                    if (!CreateHardLink(dst, original, IntPtr.Zero)) {
                        string part = dst + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try { File.Copy(original, part); Verify(part); File.Move(part, dst); }
                        finally { if (File.Exists(part)) File.Delete(part); }
                    }
                }
                SetEnabled(root,true);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

internal sealed class NeuralDialog : Form {
    readonly string root;
    readonly Label state = new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft };
    readonly Button offline = new ActionKey("离线安装并开启","spark","hero");
    readonly Button download = new ActionKey("官方下载并开启");
    readonly Button import = new ActionKey("导入文件并开启","folder","normal");
    readonly Button enable = new ActionKey("开启","","accent");
    readonly Button disable = new ActionKey("关闭功能","","normal");
    readonly Button cancel = new ActionKey("取消下载") { Enabled=false };
    WebClient client;
    bool running;
    internal NeuralDialog(string data) {
        root = data;
        Text = "Vodka · DLSS 5 神经渲染（实验性）";
        Font = new Font("Microsoft YaHei UI",10);
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Bg;
        ForeColor = Color.White;
        ClientSize = new Size(610,310);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        var layout = new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(15), ColumnCount=1, RowCount=4 };
        foreach (int h in new[] { 112,62,52,52 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        Controls.Add(layout);
        layout.Controls.Add(new Label { Dock=DockStyle.Fill, Text="内置 NVIDIA 签名模型，可直接离线安装。\n适用 Windows 和 RTX 50 系列，需开启 DLSS、FSR 或 XeSS。\n开启会额外占用显存。进游戏按 F10 查看效果或关闭。\n也可导入 RTX Remix 1.6.1 x64 的 ZIP 或 DLL。" },0,0);
        layout.Controls.Add(state,0,1);
        var actions = new FlowLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty };
        var toggles = new FlowLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty };
        layout.Controls.Add(actions,0,2);
        layout.Controls.Add(toggles,0,3);
        foreach (var button in new[] {offline,import,download,enable,disable,cancel}) {
            button.FlatStyle=FlatStyle.Flat;
            button.FlatAppearance.BorderSize=0;
            button.BackColor=Color.FromArgb(57,70,84);
            button.Width=button==import ? 205 : button==offline ? 190 : button==download ? 155 : 140;
            button.Height=42;
            (button==enable || button==disable || button==cancel ? toggles : actions).Controls.Add(button);
        }
        state.ForeColor=Color.PaleTurquoise;
        offline.Click += async delegate { await Run(NeuralModel.Bundled,true,false); };
        download.Click += async delegate { await Run(null,true,true); };
        cancel.Click += delegate { if(client!=null) client.CancelAsync(); };
        enable.Click += async delegate { await Run(null,true,false); };
        disable.Click += async delegate { await Run(null,false,false); };
        import.Click += async delegate {
            using (var pick = new OpenFileDialog { Filter="RTX Remix 1.6.1 x64|*.zip;nvngx_dlssnr.dll" })
                if (pick.ShowDialog(this)==DialogResult.OK) await Run(pick.FileName,true,false);
        };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (!running) return;
            e.Cancel=true;
            if (client!=null) client.CancelAsync();
        };
        UpdateState();
    }
    void UpdateState() {
        bool found=false;
        foreach(LarpMods mode in Enum.GetValues(typeof(LarpMods))) found |= File.Exists(NeuralModel.ModelPath(root,mode));
        enable.Enabled=found;
        state.Text=(found ? "已找到模型文件" : "模型未安装") + "  ·  当前设置为" + (NeuralModel.Enabled(root) ? "开启" : "关闭") + "。四种修改器组合共用开关。";
    }
    async Task Run(string source, bool on, bool online) {
        if (running) return;
        bool wasInstalled=enable.Enabled;
        running=true;
        offline.Enabled=download.Enabled=enable.Enabled=import.Enabled=disable.Enabled=false;
        string tmp=null;
        try {
            LarpRuntime.EnsureGameClosed();
            if (online) {
                Directory.CreateDirectory(root);
                tmp=Path.Combine(root,"Kim-RTX-"+Guid.NewGuid().ToString("N")+".zip");
                using (client=new WebClient()) {
                    client.Headers[HttpRequestHeader.UserAgent]="Kim-GTA6-Launcher";
                    client.DownloadProgressChanged += delegate(object sender,DownloadProgressChangedEventArgs e) {
                        if(cancel.Enabled) state.Text="正在下载 NVIDIA 官方包   "+(e.BytesReceived/1048576)+" / 531 MiB";
                    };
                    state.Text="正在连接 NVIDIA 官方发布页…";
                    cancel.Enabled=true;
                    await client.DownloadFileTaskAsync(new Uri(NeuralModel.Url),tmp);
                    cancel.Enabled=false;
                }
                client=null;
                source=tmp;
            }
            state.Text=source==NeuralModel.Bundled ? "正在解压、校验并安装内置模型…" : on ? "正在核对模型 SHA-256 和签名者，并配置四种启动方式…" : "正在关闭…";
            await Task.Run(()=>NeuralModel.Apply(root,source,on));
            UpdateState();
            state.Text=on ? "已配置开启。下次进游戏后，在 F10 查看是否显示 Active at。" : "已关闭神经渲染，保留模型文件。";
        } catch(Exception ex) {
            state.Text=ex is OperationCanceledException ? "下载已取消。" : ex.Message + (online ? " 可改用本地导入。" : "");
        } finally {
            client=null;
            running=cancel.Enabled=false;
            offline.Enabled=download.Enabled=import.Enabled=disable.Enabled=true;
            enable.Enabled=wasInstalled || enable.Enabled;
            if(tmp!=null) try { File.Delete(tmp); } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
    }
}
