using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal static class AmdPanel {
    internal static bool IsDeployment(string folder) {
        return !String.IsNullOrWhiteSpace(folder) && Path.IsPathRooted(folder)
            && (IsJaxe(folder) || (File.Exists(Path.Combine(folder,"victory.exe")) && File.Exists(Path.Combine(folder,"VIctory.ps1"))));
    }
    static bool IsJaxe(string folder) {
        return File.Exists(Path.Combine(folder,"jaxe.exe")) && File.Exists(Path.Combine(folder,"jaxe.ps1"));
    }

    static string PanelScript(string home,string resource) {
        byte[] bytes;
        using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using(var buffer=new MemoryStream()){source.CopyTo(buffer);bytes=buffer.ToArray();}
        string id;
        using(var hash=SHA256.Create())id=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
        var dir=Directory.CreateDirectory(Path.Combine(home,"panels")).FullName;
        var path=Path.Combine(dir,"VIctory-AMD-"+id+".ps1");
        if(File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(bytes))return path;
        var staged=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        try {
            File.WriteAllBytes(staged,bytes);
            try{if(File.Exists(path))File.Replace(staged,path,null);else File.Move(staged,path);}
            catch(IOException){if(!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))throw;}
            return path;
        }finally{if(File.Exists(staged))File.Delete(staged);}
    }

    internal static ProcessStartInfo Plan(string components,string deployment,string game,TrainerMode mode,string home) {
        bool local=!String.IsNullOrEmpty(deployment);
        string engine=local ? deployment : Path.Combine(components,Runtime.AmdProfile);
        if(!IsDeployment(engine))throw new DirectoryNotFoundException("找不到 jaxe 或 VIctory-AMD 的运行器和同名设置脚本。请重新选择原项目目录，或切回内置项目。");
        bool jaxe=IsJaxe(engine);
        string original=Path.Combine(engine,jaxe?"jaxe.ps1":"VIctory.ps1");
        if(local && mode==TrainerMode.Off){
            string cmd=Path.Combine(engine,jaxe?"jaxe Launcher.cmd":"VIctory Launcher.cmd");
            if(File.Exists(cmd))return new ProcessStartInfo(cmd){WorkingDirectory=engine,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden};
            return Powershell(original,engine);
        }
        string resource=jaxe ? "kim-jaxe-panel.ps1" : "kim-amd-panel.ps1";
        if(local){
            using(var input=File.OpenRead(original))
            using(var hash=SHA256.Create()){
                string actual=BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
                if(jaxe && String.Equals(actual,Build.LegacyJaxePanelHash,StringComparison.OrdinalIgnoreCase))
                    resource="kim-jaxe-legacy-panel.ps1";
                else if(!String.Equals(actual,jaxe?Build.JaxePanelHash:Build.AmdPanelHash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("该本地设置面板的版本尚未验证。选择「修改器关闭」可使用原面板，也可以在内置 jaxe 中选择 VIper。");
            }
        }
        string state=local ? engine : Path.Combine(home,"profiles",Runtime.AmdProfile);
        Directory.CreateDirectory(state);
        var start=Powershell(PanelScript(home,resource),engine);
        var env=start.EnvironmentVariables;
        env["KIM_AMD_STATE"]=state;env["KIM_AMD_ENGINE"]=engine;
        env["KIM_AMD_GAME"]=!String.IsNullOrWhiteSpace(game) && Path.IsPathRooted(game) && File.Exists(game) ? Path.GetDirectoryName(game) : "";
        env["KIM_AMD_TRAINER"]=mode.ToString();env["KIM_AMD_SCOPE"]=local ? "local" : "managed";
        env["KIM_AMD_LAUNCHER"]=Assembly.GetExecutingAssembly().Location;
        env["PATH"]=Path.Combine(components,"crt")+";"+Path.Combine(components,"dxc")+";"+env["PATH"];
        return start;
    }

    static ProcessStartInfo Powershell(string script,string engine) {
        string shell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        return new ProcessStartInfo(shell,"-NoLogo -NoProfile -STA -ExecutionPolicy RemoteSigned -File "+Runtime.Quote(script)){
            WorkingDirectory=engine,UseShellExecute=false,CreateNoWindow=true
        };
    }

    internal static int PrepareTitle(string game,string trainer,string scope) {
        try {
            if(!Path.IsPathRooted(game) || !GameLocation.IsGame(game) || (scope!="local" && scope!="managed")
                || (trainer!="Off" && trainer!="VIper"))throw new ArgumentException("请选择有效的游戏本体。");
            if(trainer=="VIper")Runtime.PrepareViper(Runtime.Prepare(Runtime.Home),game);
            string data="";
            if(scope=="managed"){
                string original=Path.Combine(Runtime.Home,"profiles",Runtime.AmdProfile,"data");
                var save=SaveLibrary.Prepare(Runtime.Home,Runtime.AmdProfile,game,original,delegate{});
                data=save==null ? original : save.Root;
            }
            Console.WriteLine("OK|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(data)));
            return 0;
        } catch(Exception ex) {
            Console.WriteLine("ERR|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(ex.Message)));
            return 1;
        }
    }
}
