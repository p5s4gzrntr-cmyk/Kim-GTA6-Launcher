using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyTitle("Kim-GTA6启动器")]
[assembly:System.Reflection.AssemblyDescription("游戏项目选择与启动")]
[assembly:System.Reflection.AssemblyProduct("Kim-GTA6启动器")]
internal sealed class Launcher : Form {
    readonly Hardware hw=new Hardware();readonly ComboBox projects=new ComboBox();readonly ComboBox game=new ComboBox();int searchId;
    readonly ComboBox trainer=new ComboBox();readonly Label status=new Label();readonly Button launch=new Button();
    readonly LinkLabel modPicture = new LinkLabel { Text = "FurrVI 画面…", AutoSize = true, Anchor = AnchorStyles.Right, LinkColor = Color.PaleTurquoise };
    readonly FurrMenu furrMenu=new FurrMenu();
    readonly LinkLabel openLog=new LinkLabel();string currentLog;int launchNumber;
    readonly Dictionary<string,TrainerMode> mods=new Dictionary<string,TrainerMode>();
    readonly LinkLabel dataFolder=new LinkLabel{AutoEllipsis=true,Dock=DockStyle.Fill,LinkColor=Color.PaleTurquoise,TextAlign=ContentAlignment.MiddleLeft};
    string Selected{get{return projects.SelectedIndex<1?hw.Recommended:Runtime.Projects[projects.SelectedIndex-1];}}
    static Label TextLine(string s, int pt, bool bold){return new Label{Text=s,Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Microsoft YaHei UI",pt,bold?FontStyle.Bold:FontStyle.Regular)};}
    public Launcher(){
        Text="Kim-GTA6启动器 "+Build.VersionTag;Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(22,28,35);ForeColor=Color.White;ClientSize=new Size(660,464);MinimumSize=new Size(655,502);StartPosition=FormStartPosition.CenterScreen;
        var pane=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(26,16,26,20),ColumnCount=2,RowCount=11};
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pane.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,164));
        foreach(int h in new[]{48,30,48,30,38,30,38,40,30,32,44})pane.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        Controls.Add(pane);Action<Control,int> full=(c,row)=>{pane.Controls.Add(c,0,row);pane.SetColumnSpan(c,2);};
        full(TextLine(Text,24,true),0);
        full(TextLine(hw.Gpu+"   ·   "+hw.VramGiB.ToString("0.#")+" GiB 显存    /    "+(hw.Ram/1073741824.0).ToString("0")+" GiB 内存",10,false),1);
        full(TextLine(hw.Cpu+"\n"+hw.Reason,9,false),2);
        full(TextLine("游戏文件",10,true),3);game.Dock=DockStyle.Fill;game.BackColor=Color.FromArgb(43,54,66);game.ForeColor=Color.White;game.FlatStyle=FlatStyle.Flat;game.DropDownWidth=800;pane.Controls.Add(game,0,4);
        var picks=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1};
        picks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));picks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        var browse=new Button{Text="选 EXE",Dock=DockStyle.Fill};var directory=new Button{Text="选文件夹",Dock=DockStyle.Fill};Style(browse,false);Style(directory,false);
        picks.Controls.Add(directory,0,0);picks.Controls.Add(browse,1,0);pane.Controls.Add(picks,1,4);
        game.TextUpdate+=delegate{searchId++;};game.SelectionChangeCommitted+=delegate{searchId++;};
        browse.Click+=delegate{searchId++;using(var dlg=new OpenFileDialog{Filter="游戏本体|game_scarlett_master.exe",CheckFileExists=true}){if(dlg.ShowDialog(this)==DialogResult.OK)game.Text=dlg.FileName;}};
        directory.Click+=async delegate{searchId++;using(var dlg=new FolderBrowserDialog{Description="选择游戏本体所在的文件夹，也可以选择它的上一级",ShowNewFolderButton=false}){
            if(dlg.ShowDialog(this)==DialogResult.OK)await FindGame(dlg.SelectedPath);
        }};
        pane.Controls.Add(TextLine("运行项目",10,true),0,5);
        pane.Controls.Add(modPicture,1,5);
        var pictureChoices = new ContextMenuStrip();
        pictureChoices.Items.Add("Series X · 适配屏幕（标准 4K 画面）",null,delegate { SetModPicture(true); });
        pictureChoices.Items.Add("Series S · 标准 1080p 画面",null,delegate { SetModPicture(false); });
        modPicture.LinkClicked += delegate { pictureChoices.Show(modPicture,0,modPicture.Height); };
        FormClosed += delegate { pictureChoices.Dispose(); };
        projects.Dock=DockStyle.Fill;projects.DropDownStyle=ComboBoxStyle.DropDownList;projects.FlatStyle=FlatStyle.Flat;projects.BackColor=Color.FromArgb(43,54,66);projects.ForeColor=Color.White;projects.Items.Add("自动推荐   ·   "+Runtime.ProjectName(hw.Recommended));
        projects.Items.AddRange(Runtime.Projects.Select(Runtime.ProjectName).ToArray());full(projects,6);
        trainer.DropDownStyle=ComboBoxStyle.DropDownList;trainer.FlatStyle=FlatStyle.Flat;trainer.BackColor=Color.FromArgb(43,54,66);trainer.ForeColor=Color.White;
        trainer.Dock=DockStyle.Fill;full(trainer,7);
        var feedback=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=Padding.Empty};
        feedback.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));feedback.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;status.ForeColor=Color.LightSteelBlue;feedback.Controls.Add(status,0,0);
        openLog.Text="查看启动日志";openLog.Visible=false;openLog.AutoSize=true;openLog.Anchor=AnchorStyles.Right;openLog.LinkColor=Color.LightSteelBlue;feedback.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        feedback.Controls.Add(furrMenu.Button,1,0);
        feedback.Controls.Add(openLog,2,0);full(feedback,8);
        openLog.LinkClicked+=delegate{
            try{if(File.Exists(currentLog))Process.Start(new ProcessStartInfo("notepad.exe",Runtime.Quote(currentLog)){UseShellExecute=false}).Dispose();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
        };
        dataFolder.Text="数据目录  "+DataLocation.Current+"  ·  更改…";
        dataFolder.LinkClicked+=delegate{
            using(var dlg=new FolderBrowserDialog{Description="选择组件、着色器缓存和存档副本的存放目录",ShowNewFolderButton=true,SelectedPath=DataLocation.Current}){
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                try{DataLocation.Select(dlg.SelectedPath);dataFolder.Text="数据目录  "+DataLocation.Current+"  ·  更改…";status.Text="下次启动将使用所选目录。";}
                catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
            }
        };
        full(dataFolder,9);
        launch.Text="启动游戏";launch.Dock=DockStyle.Fill;Style(launch,true);full(launch,10);
        using(var k=Registry.CurrentUser.OpenSubKey(@"Software\PortPilot")){
            if(k!=null){game.Text=Convert.ToString(k.GetValue("Game",""));foreach(string id in Runtime.Projects){int mode;int.TryParse(Convert.ToString(k.GetValue("Mod-"+id,"0")),out mode);mods[id]=Enum.IsDefined(typeof(TrainerMode),mode)?(TrainerMode)mode:TrainerMode.Off;}}
            string project=k==null ? "" : Convert.ToString(k.GetValue("Project",""));
            if(project==Runtime.NvidiaProfile || project=="VIctory-NVIDIA-11.30.03")project=Runtime.Darner;
            projects.SelectedIndex=Array.IndexOf(Runtime.Projects,project)+1;
        }
        Shown+=async delegate{if(!GameLocation.IsGame(game.Text))await FindGame(null);};
        projects.SelectedIndexChanged+=delegate{RefreshProject();};
        trainer.SelectedIndexChanged+=delegate{if(trainer.SelectedIndex>=0){mods[Selected]=Runtime.Modes(Selected)[trainer.SelectedIndex];ShowMode();}};
        RefreshProject();
        launch.Click+=async delegate{
            string entered=game.Text.Trim().Trim('"');
            if(!Runtime.HasSettingsPanel(Selected) && Directory.Exists(entered)){await FindGame(entered);entered=game.Text.Trim();}
            if((!Runtime.HasSettingsPanel(Selected) || trainer.SelectedIndex>0) && !GameLocation.IsGame(entered)){status.Text="请选择一份游戏本体，或点击「选文件夹」。";return;}
            searchId++;
            var id=Selected;var useMod=Runtime.Modes(Selected)[trainer.SelectedIndex];var path=entered;
            string home=DataLocation.Current;
            int attempt=++launchNumber;
            furrMenu.Detach();
            string log=null, saveSummary=null;
            try{
                launch.Enabled=false;dataFolder.Enabled=false;status.Text=Runtime.HasSettingsPanel(id)?"正在打开 "+id+" 原项目设置…":"正在准备 "+id+" …";
                log=Runtime.NewLaunchLog(id,useMod,home);currentLog=log;openLog.Visible=log!=null;
                string root=await Task.Run(()=>Runtime.Prepare(home));
                DateTime startedUtc=DateTime.UtcNow;
                using(var proc=await Task.Run(()=>Runtime.Start(root,id,path,useMod,home,log,s=>saveSummary=s))){
                    SaveSettings();
                    if(IsDisposed||Disposing)return;
                    if(useMod==TrainerMode.FurrVI) furrMenu.Attach(path,id==Runtime.Darner ? proc.Id : 0,log);
                    if(Runtime.HasSettingsPanel(id)){
                        status.Text="已打开 "+Runtime.ProjectName(id)+" 设置面板，在面板中点 Play 开始游戏。";
                        return;
                    }
                    status.Text=id+" 正在启动…"+(saveSummary==null?"":"  ·  "+saveSummary);launch.Enabled=true;
                    try { await WatchGame(proc,id,log,attempt,saveSummary,startedUtc); }
                    finally { if(attempt==launchNumber && !IsDisposed && !Disposing) furrMenu.Detach(); }
                }
            }catch(Exception ex){
                Runtime.AppendLog(log,ex.Message);
                if(attempt==launchNumber && !IsDisposed && !Disposing){status.Text="启动失败";MessageBox.Show(this,ex.Message,Text);}
            }finally{if(attempt==launchNumber && !IsDisposed && !Disposing){launch.Enabled=true;dataFolder.Enabled=true;}}
        };
        FormClosed+=delegate{furrMenu.Dispose();SaveSettings();};
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr handle);

    async Task WatchGame(Process proc,string id,string log,int attempt,string saveSummary,DateTime startedUtc){
        bool sawWindow=false;
        Runtime.AppendLog(log,"运行器进程 "+proc.Id);
        while(!proc.HasExited){
            if(IsDisposed||Disposing)return;
            if(!sawWindow){
                string caption;
                try{proc.Refresh();caption=proc.MainWindowTitle;}
                catch(InvalidOperationException){if(proc.HasExited)break;throw;}
                if(caption.StartsWith("Americas",StringComparison.OrdinalIgnoreCase)){
                    sawWindow=true;Runtime.AppendLog(log,"游戏窗口 "+caption);
                    if(attempt==launchNumber)status.Text=id+(saveSummary==null?" 游戏窗口已打开":"  ·  存档 "+saveSummary);
                }
            }
            await Task.Delay(sawWindow?1500:350);
        }
        int code=proc.ExitCode;
        string number=code<0?"0x"+unchecked((uint)code).ToString("X8"):code.ToString();
        Runtime.AppendLog(log,"进程 "+proc.Id+" 已结束，退出码 "+number);
        if(attempt==launchNumber && !IsDisposed && !Disposing){
            status.Text=code==0?id+" 启动进程已结束":id+(code==CrashReport.AccessViolation?" 内存访问异常 ":" 运行失败，退出码 ")+number+(log==null?"":" · 详见日志");
        }
        if(code==CrashReport.AccessViolation && log!=null){
            Runtime.AppendLog(log,"运行器发生内存访问异常，正在匹配 Windows 崩溃记录。");
            int pid=proc.Id;
            string exe=proc.StartInfo.FileName;
            await Task.Run(()=>CrashReport.Append(log,pid,exe,startedUtc));
        }
    }
    async Task FindGame(string folder){
        int generation=++searchId;status.Text="正在查找游戏本体…";
        try{
            var hits=await Task.Run(()=>folder==null?GameLocation.Auto():GameLocation.FromFolder(folder));
            if(IsDisposed||generation!=searchId)return;
            game.Items.Clear();game.Items.AddRange(hits);
            if(hits.Length==1){game.SelectedIndex=0;status.Text="已找到游戏本体。";}
            else if(hits.Length>1){game.Text="";status.Text="找到 "+hits.Length+" 份本体，请从游戏文件下拉框选择。";game.Focus();game.DroppedDown=true;}
            else{if(folder!=null)game.Text="";status.Text="未找到本体，可以选游戏文件夹或直接选 EXE。";}
        }catch(Exception ex){if(!IsDisposed && generation==searchId)status.Text="查找失败："+ex.Message;}
    }
    static string ModeName(TrainerMode mode){return mode==TrainerMode.FurrVI?"FurrVI 中文修改器   ·   F4":"修改器关闭";}
    void RefreshProject(){
        TrainerMode saved;mods.TryGetValue(Selected,out saved);var choices=Runtime.Modes(Selected);
        trainer.Items.Clear();foreach(var mode in choices)trainer.Items.Add(ModeName(mode));
        trainer.Enabled=choices.Length>1;trainer.SelectedIndex=Math.Max(0,Array.IndexOf(choices,saved));ShowMode();
    }
    void SetModPicture(bool useX) {
        try {
            DarnerPicture.Configure(null, Path.Combine(DataLocation.Current,"profiles",Runtime.NvidiaProfile),null,useX);
            status.Text = useX ? "下次启动使用 Series X 标准 4K 画面，适配当前桌面分辨率。" : "下次启动使用 Series S 标准 1080p 画面。";
        } catch (Exception e) { MessageBox.Show(this,e.Message,"FurrVI 画面"); }
    }
    void ShowMode(){
        if(trainer.SelectedIndex<0)return;
        modPicture.Visible = Selected == Runtime.Darner && Runtime.Modes(Selected)[trainer.SelectedIndex] == TrainerMode.FurrVI;
        launch.Text=Runtime.HasSettingsPanel(Selected)?"打开项目面板":"启动游戏";
        if(Runtime.Modes(Selected)[trainer.SelectedIndex]==TrainerMode.FurrVI){
            status.Text=Selected==Runtime.Americas?"在面板选 Kim Darner · F4 → 玩家 → 切换模型":Selected==Runtime.Darner?"FurrVI 使用独立画面设置 · F4 → 玩家 → 切换模型":"F4 → 玩家 → 切换模型 → 曼迪";
        }else if(Selected==Runtime.Xsemu)status.Text="使用原版项目面板和游戏库 · 可在 Runners 选择内置 Darner";
        else if(Selected==Runtime.Darner)status.Text="进游戏按 F1 调整画质和帧生成";
        else status.Text="使用项目原有的启动设置";
    }
    void SaveSettings(){using(var k=Registry.CurrentUser.CreateSubKey(@"Software\PortPilot")){k.SetValue("Game",game.Text);k.SetValue("Project",projects.SelectedIndex==0?"":Selected);foreach(var pair in mods)k.SetValue("Mod-"+pair.Key,((int)pair.Value).ToString());}}
    static void Style(Button b,bool accent){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=accent?Color.FromArgb(132,223,204):Color.FromArgb(57,70,84);b.ForeColor=accent?Color.FromArgb(15,44,40):Color.White;}
    [STAThread] public static int Main(string[] args){
        if(args.Length==2 && args[0]=="--furrvi-menu") {
            string[] names = {"up","down","left","right","confirm","back"};
            int index=Array.IndexOf(names,args[1]);
            if(index<0) return 2;
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\PortPilot")) {
                try { FurrMenu.Send(key==null?null:key.GetValue("Game") as string,"UDLREB"[index]);return 0; }
                catch(IOException) {return 1;} catch(UnauthorizedAccessException) {return 1;}
            }
        }
        if(args.Length==1 && args[0]=="--open-furrvi-menu") {
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\PortPilot")) {
                try { FurrMenu.Send(key==null ? null : key.GetValue("Game") as string,false);return 0; }
                catch(IOException) {return 1;} catch(UnauthorizedAccessException) {return 1;}
            }
        }
        if(args.Length==3 && args[0]=="--verify")return ReleaseChecks.Run(args[1],args[2]);
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var form=new Launcher();
        if(args.Length==1 && args[0]=="--play-saved"){
            form.Shown+=delegate{if(Runtime.HasSettingsPanel(form.Selected) || GameLocation.IsGame(form.game.Text))form.BeginInvoke(new Action(form.launch.PerformClick));};
        }
        Application.Run(form);return 0;
    }
}
