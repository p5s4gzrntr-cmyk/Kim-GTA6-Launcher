using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Kim-GTA6 启动器")]
[assembly: AssemblyProduct("Kim-GTA6 启动器")]
[assembly: AssemblyVersion("2.0.2.0")]
[assembly: AssemblyFileVersion("2.0.2.0")]

internal sealed class Launcher : Form {
    const string TitleText = "Kim-GTA6 启动器 v2.0.2";
    const string Prefs = @"Software\KimGTA6\LarpCity";
    static readonly int[] RateValues = { 0, -1, 30, 40, 60 };
    static readonly string[] VodkaResolutions = { null, "1280x720", "1664x936", "1920x1080", "2560x1440", "3840x2160", "3440x1440" };
    static readonly string[] VodkaUpscalers = { null, "dlss", "xess", "fsr" };
    static readonly LarpMods[] LarpModChoices = LarpLaunchOptions.StandardMods;
    static readonly LarpMods[] VodkaModChoices = LarpModChoices;
    readonly Hardware hardware = new Hardware();
    string dataFolder;
    string logFolder;
    LarpExit lastExit;
    SaveLibrary.LarpSavePreview savePreview;
    int previewGeneration;
    string previewGamePath;
    bool busy;
    string currentTask;
    readonly System.Collections.Generic.Dictionary<string,int> modPrefs = new System.Collections.Generic.Dictionary<string,int>();
    int vodkaModIndex;

    readonly Field game = new Field(), projects = new Field(), console = new Field(), rate = new Field(), resolution = new Field(),
        windowMode = new Field(), mod = new Field(), upscaler = new Field(), warmup = new Field();
    readonly ActionKey dataLink = new ActionKey("更改"),logLink = new ActionKey("日志","file","link"),importLink=new ActionKey("导入旧档"),
        warpLink=new ActionKey("帧变形"),repairLink=new ActionKey("着色器堆","chip"),nrLink = new ActionKey("DLSS 5","spark","accent"),play=new ActionKey("启动游戏","play","hero");
    readonly Label status=new Label(),picture=new Label(),save=new Label(),dataName=new Label(),stateName=new StatusTag();
    readonly ToolTip hints = new ToolTip {AutoPopDelay=16000,InitialDelay=350};
    Label warmupTitle;
    ActionKey currentHome;
    ActionKey chooseFolder,chooseExe;
    float scale;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        try{int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);}catch(DllNotFoundException){}
    }
    T Put<T>(Control owner,T c,int x,int y,int width,int height,float size=14,bool bold=false) where T:Control{
        c.Font=Theme.Face(size,bold);
        c.SetBounds(Theme.U(x),Theme.U(y),Theme.U(width),Theme.U(height));owner.Controls.Add(c);
        var label=c as Label;
        if(label!=null){label.TextAlign=ContentAlignment.MiddleLeft;label.UseMnemonic=false;label.AutoEllipsis=true;}
        return c;
    }
    Label Line(Control c,string text,int x,int y,int w,int h,float size,Color color,bool bold=false) {
        return Put(c,new Label {Text=text,ForeColor=color},x,y,w,h,size,bold);
    }
    void Head(Control owner,string text,string icon,int x,int y){
        var b=Put(owner,new Panel(),x,y,24,28);
        b.Paint+=(o,e)=>Theme.Icon(e.Graphics,icon,0,Theme.U(3),Theme.U(22),Theme.Accent);
        Line(owner,text,x+32,y,100,28,18,Theme.Text,true);
    }
    void Info(Control owner,string title,string icon,Label value,int y){
        var badge=Put(owner,new Panel(),20,y+3,38,38);
        badge.Paint+=(o,e)=>{
            Theme.Box(e.Graphics,new RectangleF(1,1,badge.Width-2,badge.Height-2),Theme.U(10),Theme.Hex(0x203048),Color.Transparent);
            Theme.Icon(e.Graphics,icon,Theme.U(9),Theme.U(9),Theme.U(20),Theme.Hex(0xA9C9F0));
        };
        Line(owner,title,70,y-3,138,21,13,Theme.Muted);
        Put(owner,value,70,y+18,245,title=="实际画面"?44:25,14);
        value.ForeColor=Theme.Text;value.TextAlign=ContentAlignment.TopLeft;
    }
    void Picker(Control owner,Field c,string caption,int x,int y,int width,params object[] values){
        Put(owner,c,x,y,width,40,14);c.AccessibleName=caption;c.Items.AddRange(values);
    }
    void Source(int x,string title,string url) {
        var key=Put(this,new ActionKey(title,"open","link"),x,615,90,36,13);
        key.Click+=delegate{Open(url);};
    }
    void UpdateBadge(){
        string message=status.Text;
        bool warning=message.Contains("失败") || message.Contains("异常") || message.Contains("丢失") || message.Contains("没有找到");
        bool ready=!busy && GameLocation.IsGame(GamePath());
        stateName.Text=warning?"需要检查":busy?currentTask:ready?"就绪":"待选择";
        stateName.ForeColor=warning?Theme.Rose:busy||ready?Theme.Accent:Theme.Muted;
        stateName.BackColor=warning?Theme.Hex(0x402538):busy||ready?Theme.Hex(0x173A3E):Theme.Well;
        if(!String.IsNullOrEmpty(message))hints.SetToolTip(status,message);
        status.ForeColor=warning?Theme.Rose:Theme.Muted;
    }
    internal Launcher() {
        Text=TitleText;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Min(g.DpiX/96f,Math.Min((work.Width-30)/974f,(work.Height-65)/662f));
        Theme.Scale=Math.Max(.72f,scale);
        Font=Theme.Face(14);
        ClientSize=new Size(Theme.U(974),Theme.U(662));
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Theme.Bg;ForeColor=Theme.Text;
        DoubleBuffered=true;
        SuspendLayout();
        Put(this,new Horizon(hardware.Gpu+"    ·    "+hardware.VramGiB.ToString("0.#")+" GiB 显存"),0,0,974,155);
        var left=Put(this,new Surface{Divider=278},24,155,576,450);
        var right=Put(this,new Surface{Divider=263},616,155,334,316);
        Head(left,"启动配置","sliders",22,16);
        Line(left,"游戏文件",22,52,150,22,14,Theme.Muted);
        Picker(left,game,"游戏文件",21,78,350);game.EditPath();
        chooseFolder=Put(left,new ActionKey("文件夹","folder"),379,78,96,40);
        chooseExe=Put(left,new ActionKey("EXE","file"),483,78,72,40);
        Line(left,"运行项目",22,127,150,22,14,Theme.Muted);
        Line(left,"主机模式",360,127,150,22,14,Theme.Muted);
        Picker(left,projects,"运行项目",21,152,326,LarpRuntime.Choices);
        Picker(left,console,"主机模式",359,152,196,"沿用游戏设置","Series X","Series S");
        Line(left,"修改器",22,201,150,22,14,Theme.Muted);
        warmupTitle=Line(left,"管线预热",360,201,160,22,14,Theme.Muted);
        Picker(left,mod,"修改器",21,226,326);
        Picker(left,warmup,"管线预热",359,226,196);
        foreach(VodkaWarmup mode in Enum.GetValues(typeof(VodkaWarmup)))warmup.Items.Add(LarpLaunchOptions.WarmupLabel(mode));
        hints.SetToolTip(warmup,"从 0.7.6 升级时需要重建一次着色器和管线，请保留原缓存。快速启动按需编译。均衡预热会预先编译实际使用过的管线，完整预热处理历史清单。");
        Head(left,"画面设置","display",22,293);
        Put(left,warpLink,156,290,90,35,13);
        warpLink.Click += async delegate { await InstallFrameWarp(); };
        hints.SetToolTip(warpLink,"安装或检查 NVIDIA Reflex 2 帧变形运行库，进游戏按 F10 开启。");
        Put(left,nrLink,254,290,182,35,13,true);
        Put(left,repairLink,444,290,111,35,13);
        hints.SetToolTip(nrLink,"管理实验性 DLSS 5 神经渲染模型和开关。");
        nrLink.Click+=delegate {
            if(busy || projects.SelectedItem!=LarpRuntime.Vodka)return;
            try{using(var dlg=new NeuralDialog(dataFolder))dlg.ShowDialog(this);ShowNeuralSetting();}catch(Exception ex){ShowStatus(ex.Message);}
        };
        Picker(left,resolution,"输出分辨率",21,337,260);
        resolution.Caption="分辨率";
        foreach(string size in VodkaResolutions)resolution.Items.Add(size==null?"沿用游戏":size.Replace('x','×'));
        Picker(left,upscaler,"上采样技术",293,337,262,"沿用 F10","NVIDIA DLSS","Intel XeSS","AMD FSR");upscaler.Caption="上采样";
        Picker(left,rate,"帧率上限",21,389,260,"沿用游戏","沿用项目","30 FPS","40 FPS","60 FPS");rate.Caption="帧率上限";
        Picker(left,windowMode,"窗口模式",293,389,262,"沿用游戏","无边框全屏","窗口模式");windowMode.Caption="窗口模式";
        hints.SetToolTip(upscaler,"可在游戏内按 F10 调整画质档位和帧生成。");
        hints.SetToolTip(resolution,"下次启动游戏生效。");
        Head(right,"运行状态","pulse",21,16);
        Put(right,stateName,232,17,80,26,13,true);stateName.TextAlign=ContentAlignment.MiddleCenter;
        Info(right,"剧情存档","save",save,64);
        Info(right,"实际画面","display",picture,128);
        Info(right,"数据目录","folder",dataName,206);
        Put(right,importLink,231,52,82,29,12);
        Put(right,dataLink,247,197,66,29,12);
        Put(right,status,20,268,217,43,13);
        Put(right,logLink,245,273,70,33,13);
        Put(this,play,616,485,334,64,20,true);
        var guide=Put(this,new ActionKey("使用说明","file"),616,561,161,44,14);
        var updates=Put(this,new ActionKey("检查更新","open"),789,561,161,44,14);
        guide.Click+=delegate{Open("https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/blob/v2.0.2/README.md");};
        updates.Click+=delegate{Open("https://github.com/p5s4gzrntr-cmyk/Kim-GTA6-Launcher/releases/latest");};
        Line(this,"项目主页",29,615,78,36,13,Theme.Muted);
        currentHome=Put(this,new ActionKey("运行项目","open","link"),105,615,165,36,13);
        currentHome.Click+=delegate{Open(((LarpRuntime)projects.SelectedItem).ProjectUrl);};
        Source(283,"KERO",LarpRuntime.ModUrl);
        Source(373,"Menyoo","https://github.com/joeplenty/menyoo-dx12/releases/tag/v4.3.1");
        var keys=Line(this,"",481,615,464,36,13,Theme.Muted);
        keys.TextAlign=ContentAlignment.MiddleRight;
        mod.SelectedIndexChanged+=delegate{
            var engine=projects.SelectedItem as LarpRuntime;
            if(engine==null)return;
            string hotkeys="F10  画面设置";
            if(mod.SelectedIndex==(int)LarpMods.BogdyMenu)hotkeys+="      F4  Bogdy Menu";
            if(mod.SelectedIndex==1)hotkeys+="      F4  KERO";
            if(mod.SelectedIndex==(int)LarpMods.Menyoo)hotkeys+="      Insert  Menyoo";
            keys.Text=hotkeys.Trim();
        };
        save.TextChanged+=delegate{save.AccessibleDescription=save.Text;};
        status.TextChanged+=delegate{UpdateBadge();};
        picture.TextChanged+=delegate{hints.SetToolTip(picture,picture.Text);};
        game.TextChanged+=delegate{hints.SetToolTip(game,game.Text);};
        ResumeLayout(false);
        LoadPreferences(hardware.Vendor == 0x1002 ? LarpRuntime.Bogdy : LarpRuntime.Vodka);
        UpdateProjectOptions();
        mod.SelectedIndexChanged += delegate {
            if (!mod.Enabled || mod.SelectedIndex < 0) return;
            if (((LarpRuntime)projects.SelectedItem).IsVodka) vodkaModIndex = mod.SelectedIndex;
            else modPrefs[((LarpRuntime)projects.SelectedItem).Id]=mod.SelectedIndex;
            ShowNeuralSetting();
        };
        UpdateFolder();
        Shown += async delegate { await RefreshSavePreview(true); };
        projects.SelectedIndexChanged += async delegate {
            UpdateProjectOptions();
            UpdateFolder();
            await RefreshSavePreview(true);
        };
        game.SelectedIndexChanged += async delegate {
            if(game.SelectedIndex>=0 && !String.Equals(GamePath(), previewGamePath, StringComparison.OrdinalIgnoreCase))await RefreshSavePreview(false);
        };
        game.Validated += async delegate {
            if (!String.Equals(GamePath(), previewGamePath, StringComparison.OrdinalIgnoreCase)) await RefreshSavePreview(false);
        };
        chooseFolder.Click += delegate { PickGameFolder(); };
        chooseExe.Click += async delegate { PickGameExe(); await RefreshSavePreview(false); };
        dataLink.Click += async delegate { if (PickDataFolder()) await RefreshSavePreview(true); };
        logLink.Click += delegate {
            if (lastExit != null && File.Exists(lastExit.LogPath)) Open(lastExit.LogPath);
            else if (Directory.Exists(logFolder)) Open(logFolder);
        };
        importLink.Click += async delegate { await ImportSave(); };
        repairLink.Click += async delegate { await RepairHeap(); };
        play.Click += async delegate { await Launch(); };
        Disposed += delegate { hints.Dispose(); };
        FormClosing += delegate(object sender, FormClosingEventArgs evt) {
            if (busy) {
                evt.Cancel = true;
                status.Text = "请等待操作完成或先退出游戏，再关闭 Kim。";
                return;
            }
            SavePreferences();
        };
    }

    void LoadPreferences(LarpRuntime recommended) {
        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kim-GTA6");
        string choice = recommended.Id;
        using (var previous = Registry.CurrentUser.OpenSubKey(@"Software\PortPilot"))
        using (var settings = Registry.CurrentUser.OpenSubKey(Prefs)) {
            game.Text = Read(settings, "Game", Read(previous, "Game", ""));
            dataFolder = Read(settings, "DataDirectory", Read(previous, "DataDirectory", fallback));
            if (!Path.IsPathRooted(dataFolder)) dataFolder = fallback;
            choice = Read(settings,"LarpBuild196",Read(settings,"LarpBuild",choice));
            if(Read(settings,"LarpBuild196","")=="" && (choice=="nvidia"||choice=="amd"))choice=recommended.Id;
            string oldConsole = Read(settings, "SeriesS", "");
            int fallbackConsole = oldConsole == "1" ? (int)LarpConsole.SeriesS :
                oldConsole == "0" ? (int)LarpConsole.SeriesX : (int)LarpConsole.Follow;
            console.SelectedIndex = SavedIndex(settings, "ConsoleMode", fallbackConsole, console.Items.Count);
            rate.SelectedIndex = SavedIndex(settings, "FrameRateChoice", oldConsole.Length > 0 ? 1 : 0, rate.Items.Count);
            resolution.SelectedIndex = SavedIndex(settings, "VodkaResolutionChoice", 0, resolution.Items.Count);
            warmup.SelectedIndex = SavedIndex(settings, "VodkaWarmupMode", (int)VodkaWarmup.Fast, warmup.Items.Count);
            foreach(var runner in LarpRuntime.Choices)
                scales[runner.Id]=SavedIndex(settings,runner.IsVodka?"VodkaUpscalerChoice":"Upscaler-"+runner.Id,0,4);
            windowMode.SelectedIndex = SavedIndex(settings, "WindowMode", 0, windowMode.Items.Count);
            foreach(var runtime in LarpRuntime.Choices)
                modPrefs[runtime.Id]=SavedIndex(settings,"Mod201-"+runtime.Id,0,LarpModChoices.Length+(runtime==LarpRuntime.Bogdy?1:0));
            vodkaModIndex = SavedIndex(settings, "VodkaModMode201", 0, VodkaModChoices.Length);
        }
        projects.SelectedItem = Array.Find(LarpRuntime.Choices, runtime => runtime.Id == choice) ?? recommended;
    }

    static string Read(RegistryKey key, string name, string fallback) {
        return key == null ? fallback : Convert.ToString(key.GetValue(name, fallback));
    }

    static int SavedIndex(RegistryKey key, string name, int fallback, int count) {
        int index;
        return Int32.TryParse(Read(key, name, ""), out index) && index >= 0 && index < count ? index : fallback;
    }

    void SavePreferences() {
        try {
            using (var settings = Registry.CurrentUser.CreateSubKey(Prefs)) {
                settings.SetValue("Game", game.Text);
                settings.SetValue("DataDirectory", dataFolder);
                settings.SetValue("LarpBuild196", ((LarpRuntime)projects.SelectedItem).Id);
                settings.SetValue("ConsoleMode", console.SelectedIndex);
                settings.SetValue("FrameRateChoice", rate.SelectedIndex);
                settings.SetValue("VodkaResolutionChoice", resolution.SelectedIndex);
                scales[activeSettings.Id]=UpscalerIndex();
                foreach(var item in scales)settings.SetValue(item.Key=="vodka"?"VodkaUpscalerChoice":"Upscaler-"+item.Key,item.Value);
                settings.SetValue("VodkaWarmupMode", warmup.SelectedIndex);
                settings.SetValue("WindowMode", windowMode.SelectedIndex);
                foreach(var pair in modPrefs)settings.SetValue("Mod201-"+pair.Key,pair.Value);
                settings.SetValue("VodkaModMode201", vodkaModIndex);
            }
        } catch (UnauthorizedAccessException) { status.Text = "系统拒绝写入启动器设置。"; }
    }

    void ShowNeuralSetting() {
        if(projects.SelectedItem!=LarpRuntime.Vodka || mod.SelectedIndex<0 || dataFolder==null)return;
        string setting;
        warpLink.Text=FrameWarp.Valid(FrameWarp.CacheFile(dataFolder))?"帧变形 ✓":"帧变形";
        try {
            bool installed=File.Exists(NeuralModel.ModelPath(dataFolder,VodkaModChoices[mod.SelectedIndex]));
            setting=!installed?(NeuralModel.Enabled(dataFolder)?"启动时安装":"内置可安装"):NeuralModel.Enabled(dataFolder)?"设置为开":"设置为关";
        } catch(IOException){setting="查看设置";}
          catch(UnauthorizedAccessException){setting="查看设置";}
          catch(ArgumentException){setting="查看设置";}
        nrLink.Text=busy && currentTask=="运行中"?"DLSS 5 · 按 F10":"DLSS 5 · "+setting;
        hints.SetToolTip(nrLink,"内置 RTX 50 系列签名模型，点击即可离线安装。进游戏按 F10 查看实际效果。");
    }

    void UpdateFolder() {
        ShowNeuralSetting();
        dataName.Text = dataFolder;
        string description=dataFolder+"\n此目录含存档、配置、日志和缓存，请勿整体删除。\n当前项目的缓存目录  "+((LarpRuntime)projects.SelectedItem).Cache(dataFolder);
        hints.SetToolTip(dataName,description);
        hints.SetToolTip(dataLink,description+"\n更改目录不会自动搬移原有文件。");
        hints.SetToolTip(warmupTitle,"Vodka 预热缓存  "+LarpRuntime.Vodka.Cache(dataFolder));
        logFolder = ((LarpRuntime)projects.SelectedItem).Logs(dataFolder);
        logLink.Visible = Directory.Exists(logFolder);
        picture.Text = "启动后读取";
        lastExit = null;
        repairLink.Visible = hardware.Vendor == 0x10DE && ((LarpRuntime)projects.SelectedItem).SupportsNvidiaHeap;
        hints.SetToolTip(repairLink, "为所选运行项目应用 NVIDIA 着色器堆配置。");
        importLink.Visible = false;
        save.Text = "";
        ShowStatus(GameLocation.IsGame(GamePath())?"等待启动":"请选择游戏文件");
        UpdateBadge();
    }

    void PickGameFolder() {
        using (var dialog = new FolderBrowserDialog { ShowNewFolderButton = false, Description = "选择游戏文件夹" }) {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string[] matches = GameLocation.FromFolder(dialog.SelectedPath);
            if (matches.Length == 0) { status.Text = "该目录中没有找到 game_scarlett_master.exe。"; return; }
            game.SelectedIndex=-1;
            game.Items.Clear();
            game.Items.AddRange(matches);
            game.SelectedIndex = 0;
        }
    }

    void PickGameExe() {
        using (var dialog = new OpenFileDialog { Filter = "游戏程序|game_scarlett_master.exe", CheckFileExists = true }) {
            if (dialog.ShowDialog(this) == DialogResult.OK) game.Text = dialog.FileName;
        }
    }

    bool PickDataFolder() {
        if (busy) return false;
        using (var dialog = new FolderBrowserDialog { SelectedPath = dataFolder, Description = "选择 Kim 数据目录" }) {
            if (dialog.ShowDialog(this) != DialogResult.OK) return false;
            dataFolder = dialog.SelectedPath;
            UpdateFolder();
            return true;
        }
    }

    void Open(string target) {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception error) { status.Text = error.Message; }
    }

    string GamePath() {
        string target = Environment.ExpandEnvironmentVariables(game.Text.Trim().Trim('"'));
        if (Directory.Exists(target)) target = Path.Combine(target, GameLocation.FileName);
        return target;
    }

    void ShowStatus(string text) {
        status.Text = text;
        hints.SetToolTip(status, text);
    }

    LarpRuntime activeSettings;
    readonly System.Collections.Generic.Dictionary<string,int> scales = new System.Collections.Generic.Dictionary<string,int>();
    static int[] ScaleOptions(LarpRuntime app) {
        return app==LarpRuntime.Bogdy ? new[]{0,3} : app==LarpRuntime.Rdna ? new[]{0,2,3} : new[]{0,1,2,3};
    }
    int UpscalerIndex(){return upscaler.SelectedIndex<0?0:ScaleOptions(activeSettings)[upscaler.SelectedIndex];}
    void SwitchUpscaler(LarpRuntime runtime) {
        if(activeSettings==runtime)return;
        if(activeSettings!=null)scales[activeSettings.Id]=UpscalerIndex();
        activeSettings=runtime;
        int[] codes=ScaleOptions(runtime);
        string[] labels={"沿用 F10","NVIDIA DLSS","Intel XeSS","AMD FSR"};
        upscaler.SelectedIndex=-1;
        upscaler.Items.Clear();
        foreach(int code in codes)upscaler.Items.Add(labels[code]);
        upscaler.SelectedIndex=Math.Max(0,Array.IndexOf(codes,scales[runtime.Id]));
    }

    void UpdateProjectOptions() {
        var runtime=(LarpRuntime)projects.SelectedItem;
        bool vodka=runtime.IsVodka;
        currentHome.Text=runtime==LarpRuntime.Bogdy?"VIctory-Bogdy":vodka?"Vodka":"Vodka-RDNA";
        SwitchUpscaler(runtime);
        warmupTitle.Visible=vodka;
        hints.SetToolTip(projects,runtime==LarpRuntime.Bogdy?"推荐 AMD。NVIDIA 为实验支持，首次管线编译可能耗时较长。":vodka?"推荐 NVIDIA，AMD 为实验支持。":"AMD Radeon 预发布版，首次使用请备份存档。");
        mod.Width=Theme.U(vodka ? 326:534);
        rate.Top=windowMode.Top=Theme.U(runtime.SupportsPicture ? 389:342);
        upscaler.Visible = runtime.SupportsPicture;
        warmup.Visible = vodka;
        nrLink.Visible = vodka; warpLink.Visible = vodka && hardware.Vendor == 0x10DE;
        mod.Enabled = false;
        mod.SuspendLayout();
        try {
            mod.SelectedIndex = -1;
            mod.Items.Clear();
            foreach(LarpMods mode in LarpModChoices)
                mod.Items.Add(LarpLaunchOptions.ModLabel(mode)+(mode==LarpMods.Menyoo || (mode==LarpMods.Kerosene && !vodka)?"（测试）":""));
            if(runtime==LarpRuntime.Bogdy)mod.Items.Add(LarpLaunchOptions.ModLabel(LarpMods.BogdyMenu)+"（测试）");
            mod.SelectedIndex = vodka ? vodkaModIndex : modPrefs[runtime.Id];
        } finally { mod.ResumeLayout(false); }
        mod.Enabled = !busy && runtime.SupportsMods;
        rate.Items[1]="项目默认";
        if(rate.SelectedIndex==1)rate.Text=(string)rate.Items[1];
        hints.SetToolTip(mod, "进入剧情后，Menyoo 按 Insert 打开单机和联机菜单。KERO 或 Bogdy Menu 按 F4。每次只启用一个。");
    }

    void SetBusy(bool running) { SetBusyWithTitle(running,"运行中"); }
    void SetBusyWithTitle(bool running,string taskName) {
        currentTask=taskName;
        busy = running;
        ShowNeuralSetting();
        play.Text = running ? taskName+"…" : "启动游戏";
        play.Glyph = running ? "pulse" : "play";
        UpdateBadge();
        chooseFolder.Enabled = chooseExe.Enabled = !running;
        play.Enabled = projects.Enabled = console.Enabled = dataLink.Enabled = !running;
        mod.Enabled = !running && ((LarpRuntime)projects.SelectedItem).SupportsMods;
        warpLink.Enabled = nrLink.Enabled = warmup.Enabled = rate.Enabled = resolution.Enabled = upscaler.Enabled = windowMode.Enabled = game.Enabled = importLink.Enabled = repairLink.Enabled = !running;
    }

    void ShowExit(LarpExit exit) {
        lastExit = exit;
        string heap = exit.DeviceFailure && exit.HeapMiB.HasValue ? " · 退出时着色器堆 " + exit.HeapMiB.Value + " MiB" : "";
        ShowStatus(exit.Reason + heap);
    }

    async Task RefreshSavePreview(bool readLastRun) {
        if (busy || IsDisposed) return;
        int generation = ++previewGeneration;
        var runtime = (LarpRuntime)projects.SelectedItem;
        string root = dataFolder;
        string target = GamePath();
        if(status.Text=="请选择游戏文件"||status.Text=="等待启动"||status.Text.StartsWith("请选择游戏文件夹")||status.Text.StartsWith("该目录中没有找到"))ShowStatus(GameLocation.IsGame(target)?"等待启动":"请选择游戏文件");
        UpdateBadge();
        previewGamePath = target;
        savePreview = null;
        importLink.Visible = false;
        save.Text = GameLocation.IsGame(target) ? "正在读取存档预览…" : "选择游戏后显示存档";
        hints.SetToolTip(save, "");
        if (!GameLocation.IsGame(target)) return;
        try {
            var result = await Task.Run(() => Tuple.Create(
                SaveLibrary.PreviewLarp(root, target, runtime.Data(root)),
                readLastRun ? runtime.LatestRun(root) : null));
            if (IsDisposed || busy || generation != previewGeneration) return;
            savePreview = result.Item1;
            save.Text = savePreview.Text.Replace("本地剧情存档 · ", "").Replace("LarpCity 本地存档 ", "");
            hints.SetToolTip(save, (save.Text+"\n"+savePreview.Source).Trim());
            importLink.Visible = savePreview.ImportKey != null;
            if (result.Item2 != null && result.Item2.Code != 0) ShowExit(result.Item2);
        } catch (Exception error) {
            if (IsDisposed || busy || generation != previewGeneration) return;
            save.Text = "存档预览读取失败";
            hints.SetToolTip(save, error.Message);
        }
    }

    async Task ImportSave() {
        var preview = savePreview;
        if (busy || preview == null || preview.ImportKey == null) return;
        var runtime = (LarpRuntime)projects.SelectedItem;
        string root = dataFolder;
        string target = GamePath();
        string note = "导入 " + preview.ImportDescription + "\n\n来源 " + preview.ImportSource +
            "\n目标 " + runtime.Data(root) + "\n\n如果目标有不完整的存档文件，Kim 会先备份原目录。";
        if (MessageBox.Show(this, note, "导入剧情存档", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        SetBusyWithTitle(true,"导入中");
        try {
            ShowStatus("正在导入剧情存档…");
            string result = await Task.Run(() => LarpRuntime.WithIdleProfile(root, () => {
                LarpRuntime.EnsureGameClosed();
                return SaveLibrary.RecoverLarpProfile(root, target, runtime.Data(root), preview.ImportKey);
            }));
            ShowStatus(result);
        } catch (Exception error) { ShowStatus(error.Message); }
        finally { SetBusy(false); }
        await RefreshSavePreview(false);
    }

    async Task InstallFrameWarp() {
        if (busy || projects.SelectedItem != LarpRuntime.Vodka || mod.SelectedIndex < 0) return;
        string root = dataFolder;
        string folder = LarpRuntime.Vodka.RuntimeFolder(root, VodkaModChoices[mod.SelectedIndex]);
        string source = null;
        bool ready = FrameWarp.Valid(FrameWarp.CacheFile(root));
        if (!ready) {
            var answer = MessageBox.Show(this,
                "Reflex 2 帧变形需要 RTX 显卡和上采样。此组件与 DLSS 5、普通补帧分开，安装后默认不改变画面设置。\n\n是  ·  从 Vodka 运行库下载 310.7（约 0.9 MB）\n否  ·  选择本地 nvngx_latewarp.dll\n取消  ·  返回",
                "安装帧变形运行库", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
            if (answer == DialogResult.Cancel) return;
            if (answer == DialogResult.No) {
                using (var dialog = new OpenFileDialog { Filter="NVIDIA 310.7|nvngx_latewarp.dll",CheckFileExists=true }) {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    source = dialog.FileName;
                }
            }
        }
        SetBusyWithTitle(true,"安装中");
        try {
            ShowStatus("正在校验帧变形运行库…");
            await Task.Run(() => { FrameWarp.Install(root,source); FrameWarp.Deploy(root,folder); });
            ShowStatus("帧变形 310.7 已就绪 · 进游戏按 F10 开启");
        } catch (Exception ex) { ShowStatus("帧变形安装失败 · " + ex.Message); }
        finally { SetBusy(false); ShowNeuralSetting(); }
    }


    async Task RepairHeap() {
        if (busy || !repairLink.Visible) return;
        string root = dataFolder;
        var runtime = (LarpRuntime)projects.SelectedItem;
        string description = "应用 Vodka 官方的 2 GB NVIDIA 着色器堆配置。";
        description += "\n\n请先退出游戏。Windows 会要求管理员确认，设置在下次启动时生效。";
        if (MessageBox.Show(this, description, "NVIDIA 着色器堆", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        SetBusyWithTitle(true,"设置中");
        try {
            ShowStatus("正在调整并检查 NVIDIA 着色器堆…");
            await Task.Run(() => runtime.ApplyVodkaNvidiaProfile(root));
            ShowStatus("Vodka 官方工具确认配置已应用 · 下次启动生效");
        } catch (Win32Exception error) {
            ShowStatus(error.NativeErrorCode == 1223 ? "已取消管理员确认" : error.Message);
        } catch (Exception error) { ShowStatus(error.Message); }
        finally { SetBusy(false); }
    }

    async Task Launch() {
        if (busy) return;
        string target = GamePath();
        if (!GameLocation.IsGame(target)) {
            status.Text = "请选择游戏文件夹或原版 game_scarlett_master.exe。";
            return;
        }
        var runtime = (LarpRuntime)projects.SelectedItem;
        string root = dataFolder;
        var selection = new LarpLaunchOptions {
            Console = (LarpConsole)console.SelectedIndex,
            FrameRate = RateValues[rate.SelectedIndex],
            Resolution = runtime.SupportsPicture ? VodkaResolutions[resolution.SelectedIndex] : null,
            Warmup = runtime.IsVodka ? (VodkaWarmup)warmup.SelectedIndex : VodkaWarmup.Full,
            Upscaler = runtime.SupportsPicture ? VodkaUpscalers[UpscalerIndex()] : null,
            Window = (LarpWindow)windowMode.SelectedIndex,
            Mods = (LarpMods)mod.SelectedIndex
        };
        SetBusy(true);
        lastExit = null;
        picture.Text = "正在读取…";
        SavePreferences();
        var progress = new Progress<string>(delegate(string message) {
            ShowStatus(message);
            logLink.Visible = Directory.Exists(logFolder);
        });
        var readback = new Progress<string>(message => {
            picture.Text = message;
            hints.SetToolTip(picture, picture.Text);
        });
        try {
            var exit = await Task.Run(() => runtime.Play(root, target, selection,
                ((IProgress<string>)progress).Report, ((IProgress<string>)readback).Report));
            ShowExit(exit);
        } catch (Exception error) {
            status.Text = "启动失败 · " + error.Message;
            MessageBox.Show(this, error.Message, TitleText, MessageBoxButtons.OK, MessageBoxIcon.Error);
        } finally {
            SetBusy(false);
            logLink.Visible = Directory.Exists(logFolder);
        }
        await RefreshSavePreview(false);
    }

    [STAThread]
    static int Main(string[] args) {
        AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
        AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
        if (args.Length == 2 && args[0] == "--verify-components") return SelfCheck.Run(args[1]);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new Launcher()) Application.Run(form);
        return 0;
    }
}
