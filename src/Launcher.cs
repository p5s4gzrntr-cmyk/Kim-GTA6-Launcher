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
[assembly:System.Reflection.AssemblyVersion("1.1.1.0")]
internal sealed class Launcher : Form {
    readonly Hardware hw=new Hardware();readonly ComboBox projects=new ComboBox();readonly ComboBox game=new ComboBox();int searchId;
    readonly ComboBox trainer=new ComboBox();readonly Label status=new Label();readonly Button launch=new Button();
    readonly LinkLabel openLog=new LinkLabel();string currentLog;int launchNumber;
    readonly Dictionary<string,TrainerMode> mods=new Dictionary<string,TrainerMode>();
    string scriptHookHome;
    string Selected{get{return projects.SelectedIndex<1?hw.Recommended:Runtime.Projects[projects.SelectedIndex-1];}}
    static Label TextLine(string s, int pt, bool bold){return new Label{Text=s,Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Microsoft YaHei UI",pt,bold?FontStyle.Bold:FontStyle.Regular)};}
    public Launcher(){
        Text="Kim-GTA6启动器";Font=new Font("Microsoft YaHei UI",10);AutoScaleMode=AutoScaleMode.Dpi;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Color.FromArgb(22,28,35);ForeColor=Color.White;ClientSize=new Size(660,424);MinimumSize=new Size(655,460);StartPosition=FormStartPosition.CenterScreen;
        var pane=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(26,16,26,20),ColumnCount=2,RowCount=11};
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pane.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,164));
        foreach(int h in new[]{48,30,48,30,38,30,38,40,30,44})pane.RowStyles.Add(new RowStyle(SizeType.Absolute,h));pane.RowStyles.Add(new RowStyle(SizeType.Percent,100));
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
        full(TextLine("运行项目",10,true),5);projects.Dock=DockStyle.Fill;projects.DropDownStyle=ComboBoxStyle.DropDownList;projects.FlatStyle=FlatStyle.Flat;projects.BackColor=Color.FromArgb(43,54,66);projects.ForeColor=Color.White;projects.Items.Add("自动推荐   ·   "+hw.Recommended);
        projects.Items.AddRange(Runtime.Projects);full(projects,6);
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
            if(k!=null)scriptHookHome=Convert.ToString(k.GetValue("ScriptHookFolder",""));
            if(k!=null){game.Text=Convert.ToString(k.GetValue("Game",""));foreach(string id in Runtime.Projects){int mode;int.TryParse(Convert.ToString(k.GetValue("Mod-"+id,"0")),out mode);mods[id]=Enum.IsDefined(typeof(TrainerMode),mode)?(TrainerMode)mode:TrainerMode.Off;}}
            int selection=k==null?0:Array.IndexOf(Runtime.Projects,Convert.ToString(k.GetValue("Project","")))+1;projects.SelectedIndex=selection;
        }
        Shown+=async delegate{if(!GameLocation.IsGame(game.Text))await FindGame(null);};
        projects.SelectedIndexChanged+=delegate{RefreshProject();};
        trainer.SelectedIndexChanged+=delegate{if(trainer.SelectedIndex>=0){mods[Selected]=Runtime.Modes(Selected)[trainer.SelectedIndex];ShowMode();}};
        RefreshProject();
        launch.Click+=async delegate{
            string entered=game.Text.Trim().Trim('"');
            if(Directory.Exists(entered)){await FindGame(entered);entered=game.Text.Trim();}
            if(!GameLocation.IsGame(entered)){status.Text="请选择一份游戏本体，或点击「选文件夹」。";return;}
            searchId++;
            var id=Selected;var useMod=Runtime.Modes(Selected)[trainer.SelectedIndex];var path=entered;
            if(useMod==TrainerMode.ScriptHook && !ChooseScriptHook())return;
            int attempt=++launchNumber;
            string log=null, saveSummary=null;
            try{
                launch.Enabled=false;status.Text="正在准备 "+id+" …";
                log=Runtime.NewLaunchLog(id,useMod);currentLog=log;openLog.Visible=true;
                string root=await Task.Run(()=>Runtime.Prepare(Runtime.Home));
                using(var proc=await Task.Run(()=>Runtime.Start(root,id,path,useMod,hw,log,s=>saveSummary=s,scriptHookHome))){
                    SaveSettings();
                    if(IsDisposed||Disposing)return;
                    status.Text=id+" 正在启动…"+(saveSummary==null?"":"  ·  "+saveSummary);launch.Enabled=true;
                    await WatchGame(proc,id,log,attempt,saveSummary);
                }
            }catch(Exception ex){
                Runtime.AppendLog(log,ex.Message);
                if(attempt==launchNumber && !IsDisposed && !Disposing){status.Text="启动失败";MessageBox.Show(this,ex.Message,Text);}
            }finally{if(attempt==launchNumber && !IsDisposed && !Disposing)launch.Enabled=true;}
        };
        FormClosed+=delegate{SaveSettings();};
    }
    async Task WatchGame(Process proc,string id,string log,int attempt,string saveSummary){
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
            status.Text=code==0?id+" 启动进程已结束":id+" 运行失败，退出码 "+number+" · 详见日志";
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
    static readonly string[] ModNames={"修改器关闭","ScriptHook VI（从本机导入）   ·   F4","VIper 0.2.8 中文菜单   ·   F4","El1xr 原生中文菜单   ·   F8"};
    void RefreshProject(){
        TrainerMode saved;mods.TryGetValue(Selected,out saved);var available=Runtime.Modes(Selected);
        trainer.Items.Clear();foreach(var mode in available)trainer.Items.Add(ModNames[(int)mode]);
        trainer.SelectedIndex=Math.Max(0,Array.IndexOf(available,saved));ShowMode();
    }
    void ShowMode(){status.Text=Selected=="XCL"?"XCL 属于实验性后端，实玩场景与菜单兼容性有待验证。":
        trainer.SelectedIndex==2 && Selected=="VIctory-NVIDIA"?"NVIDIA "+Build.NvidiaTag+" · F4 修改器 · F1 画质和帧生成":
        trainer.SelectedIndex==2 && Runtime.UsesViperProfile(Selected,TrainerMode.VIper)?"VIper 兼容模式 · Series S · DLSS 和帧生成关闭":
        trainer.SelectedIndex==2?"F4 打开 VIper 菜单":"修改器选择按项目保存。";}
    void SaveSettings(){using(var k=Registry.CurrentUser.CreateSubKey(@"Software\PortPilot")){k.SetValue("Game",game.Text);k.SetValue("Project",projects.SelectedIndex==0?"":Selected);foreach(var pair in mods)k.SetValue("Mod-"+pair.Key,((int)pair.Value).ToString());}}
    static void Style(Button b,bool accent){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=accent?Color.FromArgb(132,223,204):Color.FromArgb(57,70,84);b.ForeColor=accent?Color.FromArgb(15,44,40):Color.White;}
    [STAThread] public static int Main(string[] args){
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
            foreach(var id in Runtime.Projects){foreach(TrainerMode mode in Runtime.Modes(id)){bool on=mode==TrainerMode.ScriptHook;
                var p=Runtime.Plan(root,id,@"C:\示例 游戏\game_scarlett_master.exe",mode,hw,args[1],fixture);
                if(!File.Exists(p.FileName)||(p.EnvironmentVariables["PORTPILOT_SHVI"]=="1")!=on ||
                    (p.EnvironmentVariables["PORTPILOT_PLUGIN_HOME"]!=null)!=on)throw new InvalidDataException(id);
                string relative=id=="Kelvaroq"?"Kelvaroq/native/kelvaroq-engine.exe":id=="DexNom"?"DexNom/victory.exe":Runtime.Relative(id);
                if(!File.Exists(Runtime.PathUnder(root,relative)))throw new FileNotFoundException(relative);
                if(on && p.EnvironmentVariables["PORTPILOT_PLUGIN_HOME"]!=fixture)throw new InvalidDataException("External ScriptHook path");
                if(mode==TrainerMode.VIper && (!File.Exists(Path.Combine(root,"VIper","portpilot-viper.exe")) || !p.Arguments.Contains(".viper")))throw new InvalidDataException("VIper "+id);
                if(id=="El1xr" && (p.EnvironmentVariables["VICTORY_MOD_MENU"]=="1")!=(mode==TrainerMode.El1xr))throw new InvalidDataException("F8 mode");
                if(p.Arguments.Contains("--series-s --dlss off")!=Runtime.UsesViperProfile(id,mode))throw new InvalidDataException("VIper 图形配置："+id);
                if(p.Arguments.Contains("--framegen 2 --fg-type dlss")!=(mode==TrainerMode.VIper && id=="VIctory-NVIDIA"))throw new InvalidDataException("NVIDIA 帧生成配置："+id);
                lines.Add(id+" mod="+mode+" "+Path.GetFileName(p.FileName)+" "+p.Arguments);
            }}File.WriteAllLines(args[2],lines,Encoding.UTF8);return 0;
            }finally{Directory.Delete(fixture,true);}
        }catch(Exception ex){File.WriteAllText(args[2],ex.ToString());return 1;}}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var form=new Launcher();
        if(args.Length==1 && args[0]=="--play-saved"){
            form.Shown+=delegate{if(GameLocation.IsGame(form.game.Text))form.BeginInvoke(new Action(form.launch.PerformClick));};
        }
        Application.Run(form);return 0;
    }
}
