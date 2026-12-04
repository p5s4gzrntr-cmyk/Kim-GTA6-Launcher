using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Reflection;

internal static class ReleaseChecks {
    static void Require(bool ok,string description) { if(!ok)throw new InvalidDataException(description); }
    static void CheckDarnerPicture(string root, string home, string game) {
        string profile = Path.Combine(home, "profiles", Runtime.NvidiaProfile);
        string original = Path.Combine(profile, "darner-settings.txt");
        var plan = Runtime.Plan(root, Runtime.Darner, game, TrainerMode.FurrVI, home);
        string old = "# F1\r\nDARNER_MENU_CONSOLE=series-x\r\nDARNER_MENU_RES=1440\r\nDARNER_MENU_FRAMEGEN=6\r\nDARNER_MENU_DLSS=dlaa\r\n";
        string previousHome=Path.Combine(home,"old drive");
        NativePanels.WriteText(Path.Combine(previousHome,"profiles",Runtime.NvidiaProfile,"darner-settings.txt"),old);
        Runtime.ImportDarnerPreferences(home,Path.Combine(home,"clean Windows profile"),new[]{previousHome});
        Require(File.ReadAllText(original)==old,"更换数据盘后找回原版 F1 设置");
        NativePanels.WriteText(Path.Combine(profile, "bindings.ini"), "[keyboard]\r\n");
        DarnerPicture.Configure(plan, profile, null);
        string modHome = plan.EnvironmentVariables["DARNER_HOME"];
        string modSettings = Path.Combine(modHome, "darner-settings.txt");
        var lines = File.ReadAllLines(modSettings);
        Require(modHome == Path.Combine(profile, "furrvi") && plan.EnvironmentVariables["VICTORY_HOME"] == modHome, "独立修改器配置");
        Require(lines.Contains("DARNER_MENU_CONSOLE=series-x") && lines.Contains("DARNER_MENU_RES=4k") && lines.Contains("DARNER_FULLSCREEN=1") && lines.Contains("DARNER_MENU_FRAMEGEN=6") &&
            lines.Contains("DARNER_MENU_DLSS=dlaa") && File.Exists(Path.Combine(modHome, "bindings.ini")), "1440p 兼容设置");
        var off = Runtime.Plan(root, Runtime.Darner, game, TrainerMode.Off, home);
        Require(off.EnvironmentVariables["DARNER_HOME"] == profile && File.ReadAllText(original) == old, "原版 1440p 配置");
        Require(plan.EnvironmentVariables["DARNER_CACHE_DIR"] == off.EnvironmentVariables["DARNER_CACHE_DIR"] &&
            plan.EnvironmentVariables["DARNER_DATA_DIR"] == off.EnvironmentVariables["DARNER_DATA_DIR"], "共享着色器缓存和存档");
        const string fourK = "DARNER_MENU_CONSOLE=series-x\nDARNER_MENU_RES=4k\nDARNER_MENU_FPS=60\n";
        NativePanels.WriteText(modSettings, fourK);
        DarnerPicture.Configure(plan, profile, null);
        Require(File.ReadAllText(modSettings) == fourK, "保留已兼容的 F1 设置");
        NativePanels.WriteText(modSettings, "DARNER_MENU_CONSOLE=series-s\nDARNER_MENU_S_OUT=1440\n");
        DarnerPicture.Configure(plan, profile, null);
        Require(File.ReadAllLines(modSettings).Contains("DARNER_MENU_S_OUT="), "Series S 标准输出");
        string fresh = Path.Combine(home, "fresh-profile");
        DarnerPicture.Configure(plan, fresh, null);
        Require(File.ReadAllLines(Path.Combine(fresh, "furrvi", "darner-settings.txt")).Contains("DARNER_MENU_CONSOLE=series-s"), "首次运行");
    }
    internal static int Run(string home,string report) {
        try {
            var notes=new List<string>();
            string root=Runtime.Prepare(home);
            Require(Runtime.Projects.SequenceEqual(new[]{"Darner","XSEmu","ReVIctory","AmericasLauncher"}),"运行项目版本清单");
            Require(DataLocation.Normalize(Path.GetPathRoot(home)).EndsWith("Kim-GTA6"),"不能直接解包到盘符根目录");
            string folder=Path.Combine(home,"中文 路径","游戏");Directory.CreateDirectory(folder);
            string game=Path.Combine(folder,GameLocation.FileName);File.WriteAllText(game,"测试");
            CheckDarnerPicture(root,home,game);
            FurrMenu.Send(game,false);
            string command=Path.Combine(folder,"kim-furrvi-menu.request");
            string click=File.ReadAllText(command);
            Require(click.Length==33 && click.StartsWith("O"),"菜单按钮请求");
            FurrMenu.Send(game,true);
            string shortcut=File.ReadAllText(command);
            Require(shortcut.Length==33 && shortcut.StartsWith("K") && click.Substring(1)!=shortcut.Substring(1),"F4 菜单请求");
            foreach (char action in "UDLREB") {
                FurrMenu.Send(game,action);
                string receipt=File.ReadAllText(Path.Combine(folder,"kim-furrvi-menu.request"));
                Require(receipt.Length==33 && receipt[0]==action,"FurrVI 方向键与确认");
            }
            var json=new JavaScriptSerializer();
            string local=Path.Combine(home,"local"), cfg=Path.Combine(local,"AmericasLauncher","config.json");
            NativePanels.WriteText(cfg,"{\"ExistingPreference\":\"preserved\",\"Language\":\"it\"}");
            foreach (string id in Runtime.Projects) {
                var modes=Runtime.Modes(id);
                Require(modes.SequenceEqual(id==Runtime.Xsemu ? new[]{TrainerMode.Off} : new[]{TrainerMode.Off,TrainerMode.FurrVI}),"修改器列表 "+id);
                foreach (var mode in modes) {
                    string profile=Path.Combine(home,"profiles",Runtime.ProfileFor(id));
                    var plan=Runtime.Plan(root,id,game,mode,home);
                    string target=Runtime.GameFor(game,mode);
                    Require(File.Exists(plan.FileName) && Path.GetFullPath(plan.FileName).StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"运行器 "+id);
                    Require(plan.EnvironmentVariables["VICTORY_CACHE_DIR"]==Path.Combine(profile,"cache"),"缓存目录 "+id);
                    if(id==Runtime.Darner) Require(plan.Arguments=="play "+Runtime.Quote(target),"Darner 标题路径");
                    if(Runtime.HasSettingsPanel(id))NativePanels.Configure(root,id,plan,profile,target,local,mode==TrainerMode.FurrVI);
                    if(id==Runtime.ReVictory) {
                        var lines=File.ReadAllLines(Path.Combine(profile,"local","revictory","launcher.txt"));
                        Require(lines.Contains("exe="+target),"ReVIctory 原面板标题路径");
                    }
                    if(id==Runtime.Americas) {
                        var values=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(cfg));
                        Require((string)values["GameExe"]==target && (string)values["CustomCacheDir"]==Path.Combine(profile,"cache"),"Americas 缓存与游戏参数");
                        Require((string)values["ExistingPreference"]=="preserved" && (string)values["Language"]=="it","原有 Americas 选项");
                        if(mode==TrainerMode.FurrVI)Require(Convert.ToString(values["SelectedRunnerId"]).StartsWith("kim-darner-"),"Americas 本地引擎配置");
                    }
                    if(id==Runtime.Xsemu)Require(File.Exists(Path.Combine(plan.EnvironmentVariables["XSEMU_RUNNERS_DIR"],"darner","app","darner.exe")),"XSEmu 离线引擎");
                    notes.Add(id+" "+Runtime.Release(id).Tag+" / "+mode+" / "+Path.GetFileName(plan.FileName));
                }
            }
            Require(File.Exists(Path.Combine(root,"FurrVI","viper_trainer.dll")) && File.Exists(Path.Combine(root,"FurrVI","viper-patch.exe")),"FurrVI");
            foreach(string retired in new[]{"VIper","Mandy","Foxhound","VIctory-AMD","shvi"})
                Require(!Directory.Exists(Path.Combine(root,retired)),"旧组件 "+retired);
            var images=Assembly.GetExecutingAssembly().GetManifestResourceNames();

            Require(!images.Any(n=>n.StartsWith("kim.group",StringComparison.OrdinalIgnoreCase)),"公开版群资源");

            File.WriteAllLines(report,notes,Encoding.UTF8);return 0;
        } catch(Exception ex) { File.WriteAllText(report,ex.ToString(),Encoding.UTF8);return 1; }
    }
}
