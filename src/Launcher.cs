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
[assembly:System.Reflection.AssemblyVersion("1.5.0.0")]
internal sealed class Launcher : Form {
    readonly Hardware hw=new Hardware();readonly ComboBox projects=new ComboBox();readonly ComboBox game=new ComboBox();int searchId;
    readonly ComboBox trainer=new ComboBox();readonly Label status=new Label();readonly Button launch=new Button();
    readonly LinkLabel openLog=new LinkLabel();string currentLog;int launchNumber;
    readonly Dictionary<string,TrainerMode> mods=new Dictionary<string,TrainerMode>();
    string scriptHookHome, amdDeployment, foxhoundDeployment;
    readonly LinkLabel deploymentLink=new LinkLabel{Text="本地项目…",AutoSize=true,Anchor=AnchorStyles.Right,LinkColor=Color.PaleTurquoise};
    string Selected{get{return projects.SelectedIndex<1?hw.Recommended:Runtime.Projects[projects.SelectedIndex-1];}}
    static Label TextLine(string s, int pt, bool bold){return new Label{Text=s,Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Microsoft YaHei UI",pt,bold?FontStyle.Bold:FontStyle.Regular)};}
    public Launcher(){
        Text="Kim-GTA6启动器";Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(22,28,35);ForeColor=Color.White;ClientSize=new Size(660,424);MinimumSize=new Size(655,460);StartPosition=FormStartPosition.CenterScreen;
        var pane=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(26,16,26,20),ColumnCount=2,RowCount=10};
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pane.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,164));
        foreach(int h in new[]{48,30,48,30,38,30,38,40,30,44})pane.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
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
        var projectHeader=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        projectHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        projectHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));projectHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        projectHeader.Controls.Add(TextLine("运行项目",10,true),0,0);
        projectHeader.Controls.Add(deploymentLink,1,0);deploymentLink.LinkClicked+=delegate{ChooseDeployment();};
        var mandy=new LinkLabel{Text="曼迪换装…",AutoSize=true,Anchor=AnchorStyles.Right,LinkColor=Color.PaleTurquoise};
        mandy.LinkClicked+=delegate{using(var dialog=new MandyDialog())dialog.ShowDialog(this);};
        projectHeader.Controls.Add(mandy,2,0);full(projectHeader,5);
        projects.Dock=DockStyle.Fill;projects.DropDownStyle=ComboBoxStyle.DropDownList;projects.FlatStyle=FlatStyle.Flat;projects.BackColor=Color.FromArgb(43,54,66);projects.ForeColor=Color.White;projects.Items.Add("自动推荐   ·   "+Runtime.ProjectName(hw.Recommended));
        projects.Items.AddRange(Runtime.Projects.Select(Runtime.ProjectName).ToArray());full(projects,6);
        trainer.DropDownStyle=ComboBoxStyle.DropDownList;trainer.FlatStyle=FlatStyle.Flat;trainer.BackColor=Color.FromArgb(43,54,66);trainer.ForeColor=Color.White;
        trainer.Dock=DockStyle.Fill;full(trainer,7);
        var feedback=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Margin=Padding.Empty};
        feedback.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));feedback.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;status.ForeColor=Color.LightSteelBlue;feedback.Controls.Add(status,0,0);
        openLog.Text="查看启动日志";openLog.Visible=false;openLog.AutoSize=true;openLog.Anchor=AnchorStyles.Right;openLog.LinkColor=Color.LightSteelBlue;feedback.Controls.Add(openLog,1,0);full(feedback,8);
        openLog.LinkClicked+=delegate{
            try{if(File.Exists(currentLog))Process.Start(new ProcessStartInfo("notepad.exe",Runtime.Quote(currentLog)){UseShellExecute=false}).Dispose();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
        };
        launch.Text="启动游戏";launch.Dock=DockStyle.Fill;Style(launch,true);full(launch,9);
        using(var k=Registry.CurrentUser.OpenSubKey(@"Software\PortPilot")){
            if(k!=null){
                amdDeployment=Convert.ToString(k.GetValue("AmdDeployment",""));
                foxhoundDeployment=Convert.ToString(k.GetValue("FoxhoundDeployment",""));
            }
            if(k!=null)scriptHookHome=Convert.ToString(k.GetValue("ScriptHookFolder",""));
            if(k!=null){game.Text=Convert.ToString(k.GetValue("Game",""));foreach(string id in Runtime.Projects){int mode;int.TryParse(Convert.ToString(k.GetValue("Mod-"+id,"0")),out mode);mods[id]=Enum.IsDefined(typeof(TrainerMode),mode)?(TrainerMode)mode:TrainerMode.Off;}}
            string project=k==null ? "" : Convert.ToString(k.GetValue("Project",""));
            if(project=="Buns-Menu"){
                project=Runtime.NvidiaProfile;
                mods[project]=TrainerMode.Off;
            }
            projects.SelectedIndex=Array.IndexOf(Runtime.Projects,project)+1;
        }
        Shown+=async delegate{if(!GameLocation.IsGame(game.Text))await FindGame(null);};
        projects.SelectedIndexChanged+=delegate{RefreshProject();};
        trainer.SelectedIndexChanged+=delegate{if(trainer.SelectedIndex>=0){mods[Selected]=Runtime.Modes(Selected)[trainer.SelectedIndex];ShowMode();}};
        RefreshProject();
        launch.Click+=async delegate{
            string entered=game.Text.Trim().Trim('"');
            if(!Runtime.HasSettingsPanel(Selected) && Directory.Exists(entered)){await FindGame(entered);entered=game.Text.Trim();}
            if(!Runtime.HasSettingsPanel(Selected) && !GameLocation.IsGame(entered)){status.Text="请选择一份游戏本体，或点击「选文件夹」。";return;}
            searchId++;
            var id=Selected;var useMod=Runtime.Modes(Selected)[trainer.SelectedIndex];var path=entered;
            string local=DeploymentFor(id);
            int attempt=++launchNumber;
            string log=null, saveSummary=null;
            try{
                launch.Enabled=false;status.Text=Runtime.HasSettingsPanel(id)?"正在打开 "+id+" 原项目设置…":"正在准备 "+id+" …";
                log=Runtime.NewLaunchLog(id,useMod,Runtime.Home);currentLog=log;openLog.Visible=log!=null;
                string root=Runtime.HasSettingsPanel(id) && !String.IsNullOrEmpty(local) && useMod==TrainerMode.Off
                    ? null : await Task.Run(()=>Runtime.Prepare(Runtime.Home));
                if(useMod==TrainerMode.ScriptHook && !ChooseScriptHook())return;
                DateTime startedUtc=DateTime.UtcNow;
                using(var proc=await Task.Run(()=>Runtime.Start(root,id,path,useMod,hw,log,s=>saveSummary=s,scriptHookHome,local))){
                    SaveSettings();
                    if(IsDisposed||Disposing)return;
                    if(Runtime.HasSettingsPanel(id)){
                        status.Text="已打开 "+Runtime.ProjectName(id)+" 设置面板，在面板中点 Play 开始游戏。";
                        return;
                    }
                    status.Text=id+" 正在启动…"+(saveSummary==null?"":"  ·  "+saveSummary);launch.Enabled=true;
                    if(id==Runtime.Broadside)status.Text="已打开 Broadside 设置窗口 · Enter 启动，C 调设置，P 先预编译";
                    await WatchGame(proc,id,log,attempt,saveSummary,startedUtc);
                }
            }catch(Exception ex){
                Runtime.AppendLog(log,ex.Message);
                if(attempt==launchNumber && !IsDisposed && !Disposing){status.Text="启动失败";MessageBox.Show(this,ex.Message,Text);}
            }finally{if(attempt==launchNumber && !IsDisposed && !Disposing)launch.Enabled=true;}
        };
        FormClosed+=delegate{SaveSettings();};
    }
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
    bool ChooseScriptHook(){
        if(Runtime.HasScriptHook(scriptHookHome))return true;
        using(var dlg=new FolderBrowserDialog{Description="选择你已安装的兼容 ScriptHook VI 的 shvi 文件夹",ShowNewFolderButton=false}){
            if(dlg.ShowDialog(this)!=DialogResult.OK){status.Text="已取消启动。";return false;}
            scriptHookHome=Runtime.ResolveScriptHook(dlg.SelectedPath);
        }
        if(scriptHookHome==null){status.Text="请检查所选文件夹中的 shvi_core.dll 和 plugins\\trainer.asi。";return false;}
        using(var k=Registry.CurrentUser.CreateSubKey(@"Software\PortPilot"))k.SetValue("ScriptHookFolder",scriptHookHome);
        return true;
    }
    static string ModeName(TrainerMode mode){
        switch(mode){
            case TrainerMode.ScriptHook:return "ScriptHook VI   ·   F4   ·   导入本地中文菜单";
            case TrainerMode.VIper:return "VIper 0.2.8 中文菜单   ·   F4";
            default:return "修改器关闭";
        }
    }
    string DeploymentFor(string id){
        if(id==Runtime.Foxhound)return foxhoundDeployment;
        return id==Runtime.AmdProfile ? amdDeployment : null;
    }
    void ChooseDeployment(){
        string id=Selected;
        bool fox=id==Runtime.Foxhound;
        string files=fox ? "Foxhound.exe 和 victory.exe" : "jaxe.exe 和 jaxe.ps1，或旧版 victory.exe 和 VIctory.ps1";
        string local=DeploymentFor(id);
        var menu=new ContextMenuStrip();
        var choose=menu.Items.Add("选择已部署的 "+id+" 目录…");
        var bundled=menu.Items.Add(fox ? "使用内置 "+Runtime.ProjectName(id) : "使用内置 jaxe 12.01.1");
        bundled.Enabled=!String.IsNullOrEmpty(local);
        choose.Click+=delegate{
            using(var dialog=new FolderBrowserDialog{Description="选择含 "+files+" 的 "+id+" 安装目录",ShowNewFolderButton=false}){
                if(Directory.Exists(local))dialog.SelectedPath=local;
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(!(fox ? FoxhoundPanel.IsDeployment(dialog.SelectedPath) : AmdPanel.IsDeployment(dialog.SelectedPath))){
                    MessageBox.Show(this,"请选择原项目的安装目录，里面应有 "+files+"。",Text);return;
                }
                SetDeployment(id,dialog.SelectedPath);
            }
        };
        bundled.Click+=delegate{SetDeployment(id,"");};
        menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
        menu.Show(deploymentLink,0,deploymentLink.Height);
    }
    void SetDeployment(string id,string path){
        bool fox=id==Runtime.Foxhound;
        if(fox)foxhoundDeployment=path;else amdDeployment=path;
        using(var k=Registry.CurrentUser.CreateSubKey(@"Software\PortPilot"))k.SetValue(fox?"FoxhoundDeployment":"AmdDeployment",path);
        ShowMode();
    }
    void RefreshProject(){
        deploymentLink.Visible=Runtime.HasSettingsPanel(Selected);
        launch.Text=Runtime.HasSettingsPanel(Selected) ? "打开项目设置" : "启动游戏";
        TrainerMode saved;mods.TryGetValue(Selected,out saved);var available=Runtime.Modes(Selected);
        trainer.Items.Clear();foreach(var mode in available)trainer.Items.Add(ModeName(mode));
        trainer.Enabled=available.Length>1;
        trainer.SelectedIndex=Math.Max(0,Array.IndexOf(available,saved));ShowMode();
    }
    void ShowMode(){
        if(trainer.SelectedIndex<0)return;
        var mode=Runtime.Modes(Selected)[trainer.SelectedIndex];
        string trainerHint=mode==TrainerMode.VIper ? "F4 打开中文 VIper · " : "";
        if(Selected==Runtime.Foxhound){
            status.Text=trainerHint+(String.IsNullOrEmpty(foxhoundDeployment) ? "Foxhound 原版面板 · 可选择画质、存档配置和缓存目录" : "本地项目 · "+foxhoundDeployment);
            return;
        }
        if(Selected==Runtime.AmdProfile){
            status.Text=trainerHint+(String.IsNullOrEmpty(amdDeployment) ? "内置 jaxe 12.01.1 · 画质、帧生成和着色器预热在启动前设置" : "本地项目 · "+amdDeployment);
            return;
        }
        if(Selected==Runtime.Hydra){status.Text=trainerHint+"Hydra 16.1 · F1 调画质 · 4 GB 及以下显存使用轻量预设";return;}
        if(Selected==Runtime.Broadside){status.Text=trainerHint+"Broadside 原版面板 · Enter 启动，C 调设置，P 先预编译";return;}
        if(Selected==Runtime.DexNom){status.Text=trainerHint+"DexNom RayTime · Series X · 默认关闭光线追踪";return;}
        if(Selected==Runtime.Xen){status.Text=trainerHint+"RAZDA4A XEN · Series S · 8 GB 显存使用低显存预设 · F3 查看帧率";return;}
        status.Text="NVIDIA "+Runtime.Release(Selected).Tag+(mode==TrainerMode.Off?" · 修改器关闭":" · F4 打开修改器")+" · F1 调整画质";
    }
    void SaveSettings(){using(var k=Registry.CurrentUser.CreateSubKey(@"Software\PortPilot")){k.SetValue("Game",game.Text);k.SetValue("Project",projects.SelectedIndex==0?"":Selected);foreach(var pair in mods)k.SetValue("Mod-"+pair.Key,((int)pair.Value).ToString());}}
    static void Style(Button b,bool accent){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=accent?Color.FromArgb(132,223,204):Color.FromArgb(57,70,84);b.ForeColor=accent?Color.FromArgb(15,44,40):Color.White;}
    [STAThread] public static int Main(string[] args){
        if(args.Length==4 && args[0]=="--amd-title")return AmdPanel.PrepareTitle(args[1],args[2],args[3]);
        if(args.Length==3 && args[0]=="--verify"){try{
            var root=Runtime.Prepare(Path.GetFullPath(args[1]));var hw=new Hardware();var lines=new List<string>{hw.Gpu,hw.Cpu,hw.Recommended};
            string fixture=Path.Combine(Path.GetFullPath(args[1]),"external-plugin-"+Guid.NewGuid().ToString("N"));
            string shvi=Path.Combine(fixture,"shvi");
            Directory.CreateDirectory(Path.Combine(shvi,"plugins"));
            try{
            File.WriteAllBytes(Path.Combine(shvi,"shvi_core.dll"),new byte[0]);
            if(Runtime.HasScriptHook(fixture))throw new InvalidDataException("Incomplete ScriptHook accepted");
            File.WriteAllBytes(Path.Combine(shvi,"plugins","trainer.asi"),new byte[0]);
            if(Runtime.ResolveScriptHook(shvi)!=fixture || Runtime.ResolveScriptHook(fixture)!=fixture)throw new InvalidDataException("ScriptHook folder");
            if(Runtime.HasScriptHook(root))throw new InvalidDataException("Public package contains a bundled ScriptHook");
            try{
                Runtime.Plan(root,"VIctory-NVIDIA",@"C:\示例 游戏\game_scarlett_master.exe",TrainerMode.ScriptHook,hw,args[1]);
                throw new InvalidDataException("Missing external ScriptHook was accepted");
            }catch(FileNotFoundException){}
            string exported=Path.Combine(fixture,MandyRuntime.Source);
            File.WriteAllText(exported,"replace this test file");
            MandyRuntime.ExportSource(exported);
            if(!File.ReadAllBytes(exported).SequenceEqual(File.ReadAllBytes(MandyRuntime.SourcePath(root))))
                throw new InvalidDataException("Project Mandy source export differs from the original");
            if(MandyRuntime.StartedProcessId(@"{""ok"":true,""result"":{""pid"":123}}")!=123)
                throw new InvalidDataException("Project Mandy launch result");
            bool refused=false;
            try{MandyRuntime.StartedProcessId(@"{""ok"":false,""error"":""fixture""}");}catch(InvalidDataException){refused=true;}
            if(!refused)throw new InvalidDataException("Project Mandy reported a successful start on an error");
            string mandy=MandyRuntime.BundledCheckout(root,args[1]);
            if(!MandyRuntime.HasEntry(mandy) || MandyRuntime.BundledCheckout(root,args[1])!=mandy ||
               MandyRuntime.CheckProfile(Path.Combine(fixture,"missing.json"))==null)
                throw new InvalidDataException("Project Mandy source or missing-environment check failed");
            string badProfile=Path.Combine(fixture,"wrong.json");
            File.WriteAllText(badProfile,"{}");
            if(MandyRuntime.CheckProfile(badProfile)==null || !MandyRuntime.UsesStockLayout(MandyRuntime.ProfileDefault))
                throw new InvalidDataException("Project Mandy accepted an incomplete profile");
            foreach(var id in Runtime.Projects){foreach(TrainerMode mode in Runtime.Modes(id)){bool on=mode==TrainerMode.ScriptHook;
                var p=Runtime.Plan(root,id,@"C:\示例 游戏\game_scarlett_master.exe",mode,hw,args[1],fixture);
                if(Runtime.UsesReleaseScript(id)){
                    string title=@"C:\示例 游戏\game_scarlett_master.exe";
                    if(mode==TrainerMode.VIper)title=Path.ChangeExtension(title,".kim-zh.viper");
                    string script=id==Runtime.Hydra && hw.Video>0 && hw.VramGiB<=4?"kim-play-4gb.cmd":"kim-play.cmd";
                    if(p.WorkingDirectory!=Path.Combine(root,id) || p.FileName!=Path.Combine(Environment.SystemDirectory,"cmd.exe")
                        || p.Arguments!=@"/d /v:off /c .\"+script || p.EnvironmentVariables["KIM_GAME_TITLE"]!=title
                        || !File.Exists(Path.Combine(p.WorkingDirectory,script))
                        || !File.Exists(Path.Combine(p.WorkingDirectory,"D3D12","D3D12Core.dll")))
                        throw new InvalidDataException("External game or Agility selection: "+id+" "+mode);
                    lines.Add(id+" mod="+mode+" "+script+" "+title);
                    continue;
                }
                if(id==Runtime.Foxhound){
                    string title=@"C:\示例 游戏\game_scarlett_master.exe";
                    if(mode==TrainerMode.VIper)title=Path.ChangeExtension(title,".kim-zh.viper");
                    if(!File.Exists(p.FileName) || p.FileName!=Path.Combine(root,id,"Foxhound.exe")
                        || p.WorkingDirectory!=Path.Combine(root,id) || p.Arguments!="--game "+Runtime.Quote(title))
                        throw new InvalidDataException("Foxhound settings panel: "+mode);
                    lines.Add(id+" mod="+mode+" "+Path.GetFileName(p.FileName)+" "+p.Arguments);
                    continue;
                }
                if(id==Runtime.AmdProfile){
                    if(!File.Exists(p.FileName) || !p.Arguments.Contains("-File ") || p.Arguments.Contains("-NoGui")
                        || p.EnvironmentVariables["KIM_AMD_TRAINER"]!=mode.ToString()
                        || p.EnvironmentVariables["KIM_AMD_STATE"]!=Path.Combine(args[1],"profiles",id))
                        throw new InvalidDataException("AMD settings panel: "+mode);
                    lines.Add(id+" mod="+mode+" "+Path.GetFileName(p.FileName)+" "+p.Arguments);
                    continue;
                }
                if(!File.Exists(p.FileName)||(p.EnvironmentVariables["PORTPILOT_SHVI"]=="1")!=on ||
                    (p.EnvironmentVariables["PORTPILOT_PLUGIN_HOME"]!=null)!=on)throw new InvalidDataException(id);
                if(on && p.EnvironmentVariables["PORTPILOT_PLUGIN_HOME"]!=fixture)throw new InvalidDataException("External ScriptHook path");
                var runner = Runtime.IsNvidia(id) && mode!=TrainerMode.Off ? "victory-trainer.exe" : id==Runtime.Xen ? "RAZDA4A_XEN.exe" : "victory.exe";
                string prefix = Runtime.IsNvidia(id) ? "play " : id==Runtime.DexNom ? "run " : "run --console series-s ";
                if(p.FileName!=Path.Combine(root,id,runner) || !p.Arguments.StartsWith(prefix,StringComparison.Ordinal) ||
                   p.EnvironmentVariables["VICTORY_HOME"]!=Path.Combine(args[1],"profiles",Runtime.ProfileFor(id)))
                    throw new InvalidDataException(id+" runner or save profile selection");
                bool viper=mode==TrainerMode.VIper;
                if(p.Arguments.Contains(".kim-zh.viper")!=viper ||
                   p.Arguments.Contains("--series-s --dlss off --framegen 2 --fg-type dlss")!=(viper && Runtime.IsNvidia(id)) ||
                   !File.Exists(Path.Combine(root,"VIper","portpilot-viper.exe")))
                    throw new InvalidDataException("VIper selection: "+id);
                lines.Add(id+" mod="+mode+" "+Path.GetFileName(p.FileName)+" "+p.Arguments);
            }}File.WriteAllLines(args[2],lines,Encoding.UTF8);return 0;
            }finally{Directory.Delete(fixture,true);}
        }catch(Exception ex){File.WriteAllText(args[2],ex.ToString());return 1;}}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var form=new Launcher();
        if(args.Length==1 && args[0]=="--play-saved"){
            form.Shown+=delegate{if(Runtime.HasSettingsPanel(form.Selected) || GameLocation.IsGame(form.game.Text))form.BeginInvoke(new Action(form.launch.PerformClick));};
        }
        Application.Run(form);return 0;
    }
}
