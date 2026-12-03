using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal static class MandyRuntime {
    internal const string Source = "ProjectMandy-v0.1.0-preview.1-portable-source.zip";
    internal const string SourceHash = "b2fc8966e8c91b6fd486381219c9e854ca7aacaedf7a562bc0d29acaf5b49342";
    const string EntryHash = "32b669b8d753098adeeadb2bb89aede12895b1ca5b2cd6efa5f3da897a4f0f35";
    internal static readonly string ProfileDefault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ProjectMandy","profiles","victory.json");

    static string Digest(Stream stream) {
        using (var hash=SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    internal static string SourcePath(string root) {
        string file=Path.Combine(root,"sources",Source);
        using(var stream=File.OpenRead(file))
            if(Digest(stream)!=SourceHash)throw new InvalidDataException("曼迪源码包校验失败。");
        return file;
    }
    internal static bool UsesStockLayout(string profile) {
        if(String.IsNullOrWhiteSpace(profile))return false;
        return String.Equals(Path.GetDirectoryName(Path.GetFullPath(profile)),Path.GetDirectoryName(ProfileDefault),StringComparison.OrdinalIgnoreCase);
    }
    internal static string BundledCheckout(string root,string home) {
        string archive=SourcePath(root);
        string parent=Path.Combine(home,"addons","ProjectMandy");
        Directory.CreateDirectory(parent);
        string dest=Path.Combine(parent,SourceHash.Substring(0,24));
        using(var guard=new System.Threading.Mutex(false,@"Local\Kim-ProjectMandy-"+SourceHash.Substring(0,24))){
            try{guard.WaitOne();}catch(System.Threading.AbandonedMutexException){}
            try{
                bool exists=Directory.Exists(dest);
                string work=exists?dest:Path.Combine(parent,"unpack-"+Guid.NewGuid().ToString("N"));
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                const string prefix="ProjectMandy-v0.1.0-preview.1-source/";
                try{
                    using(var stream=File.OpenRead(archive))
                    using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Read)){
                        foreach(var entry in zip.Entries){
                            if(!entry.FullName.StartsWith(prefix,StringComparison.Ordinal))throw new InvalidDataException("曼迪源码包目录异常。");
                            if(entry.FullName.EndsWith("/",StringComparison.Ordinal))continue;
                            string file=Runtime.PathUnder(work,entry.FullName.Substring(prefix.Length));
                            if(!names.Add(file))throw new InvalidDataException("曼迪源码包有重复文件。");
                            using(var input=entry.Open()){
                                if(exists){
                                    if(!File.Exists(file))throw new InvalidDataException("内置曼迪源码缓存不完整。");
                                    using(var saved=File.OpenRead(file))if(Digest(input)!=Digest(saved))
                                        throw new InvalidDataException("内置曼迪源码缓存已被修改。");
                                }else{
                                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                                    using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
                                }
                            }
                        }
                    }
                    if(exists && Directory.EnumerateFiles(work,"*",SearchOption.AllDirectories).Any(f=>!names.Contains(f)))
                        throw new InvalidDataException("内置曼迪源码缓存含有额外文件。");
                    if(!exists)Directory.Move(work,dest);
                }finally{if(!exists && Directory.Exists(work))Directory.Delete(work,true);}
                return dest;
            }finally{guard.ReleaseMutex();}
        }
    }
    internal static void ExportSource(string destination) {
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var payload=typeof(MandyRuntime).Assembly.GetManifestResourceStream("payload.zip"))
            using(var zip=new System.IO.Compression.ZipArchive(payload,System.IO.Compression.ZipArchiveMode.Read))
            using(var input=zip.GetEntry("sources/"+Source).Open())
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite)){
                input.CopyTo(file);
                file.Position=0;
                if(Digest(file)!=SourceHash)throw new InvalidDataException("导出源码时校验失败。");
            }
            if(File.Exists(destination))File.Replace(temp,destination,null);else File.Move(temp,destination);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string Entry(string install) { return Path.Combine(install,"tools","project_mandy.py"); }
    internal static bool HasEntry(string install) {
        if(String.IsNullOrWhiteSpace(install))return false;
        string path=Entry(install);
        if(!File.Exists(path) || new FileInfo(path).Length>256*1024)return false;
        // Git on Windows can check out the same source with CRLF instead of LF.
        var content=Encoding.UTF8.GetBytes(File.ReadAllText(path,Encoding.UTF8).Replace("\r\n","\n"));
        using(var stream=new MemoryStream(content)) { var hash=Digest(stream); return hash==EntryHash || hash=="3f08c98d99d13b0aa54af4f9c6cb9065646575ce7caf120afa934ab914299556"; }
    }
    static bool LocalFile(string path) {
        return !String.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path) && !path.StartsWith(@"\\",StringComparison.Ordinal) && File.Exists(path);
    }
    static object Member(IDictionary<string,object> fields,string key) {
        object value;
        return fields!=null && fields.TryGetValue(key,out value) ? value : null;
    }
    internal static string CheckProfile(string path) {
        if(!LocalFile(path))return "缺少专用配置。请选择已配好的 Project Mandy 环境中的 profiles\\victory.json。";
        if(new FileInfo(path).Length>4*1024*1024)return "所选文件过大，请选择 Project Mandy 的运行配置。";
        var json=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
        IDictionary<string,object> profile;
        try { profile=json.DeserializeObject(File.ReadAllText(path,Encoding.UTF8)) as IDictionary<string,object>; }
        catch(ArgumentException){return "配置文件不是有效的 JSON。";}catch(InvalidOperationException){return "配置文件格式无效。";}
        var command=Member(profile,"command") as object[];
        if(!Object.Equals(Member(profile,"host"),"victory") || !Object.Equals(Member(profile,"seed_runtime_verified"),true) ||
           command==null || command.Length==0) return "请选择由 Project Mandy 验证流程生成的 Victory 配置。";
        string app=command[0] as string;
        if(!LocalFile(app))return "配置引用的专用 VIctory 运行器不存在。";
        string hash=Member(profile,"app_sha256") as string;
        if(!Build.MandyHosts.Contains(hash,StringComparer.OrdinalIgnoreCase))
            return "此预览版支持作者公开验证的专用主机，或已在本机独立验证的 Kim NVIDIA 运行器。所选配置的主机版本不匹配。";
        var payloads=Member(profile,"payloads") as IDictionary<string,object>;
        var required=new Dictionary<string,string>{
            {"host_dll","ProjectMandyHost.dll"},{"trainer","project_mandy.asi"},
            {"core","ScriptHook 核心"},{"native_bindings","游戏版本接口表"}
        };
        foreach(var field in required){
            var item=Member(payloads,field.Key) as IDictionary<string,object>;
            if(!LocalFile(Member(item,"path") as string) || !(Member(item,"sha256") is string))
                return "配置缺少 "+field.Value+" 或它的校验记录。";
        }
        if(!LocalFile(Member(profile,"seed_receipt") as string) || !Directory.Exists(Member(profile,"seed_data") as string) ||
           !(Member(profile,"seed_receipt_sha256") is string)) return "配置引用的剧情存档副本或校验记录不完整。";
        return null;
    }
    internal static string FindPython() {
        var known=new List<string>();
        foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine}){
            using(var versions=hive.OpenSubKey(@"Software\Python\PythonCore")){
                if(versions==null)continue;
                foreach(string name in versions.GetSubKeyNames().OrderByDescending(n=>n,StringComparer.Ordinal)){
                    Version v;
                    if(!Version.TryParse(name.Split('-')[0],out v) || v < new Version(3,10))continue;
                    using(var key=versions.OpenSubKey(name+@"\InstallPath")){
                        if(key==null)continue;
                        string exe=key.GetValue("ExecutablePath") as string;
                        if(exe==null && key.GetValue(null) is string)exe=Path.Combine((string)key.GetValue(null),"python.exe");
                        if(LocalFile(exe))known.Add(exe);
                    }
                }
            }
        }
        known.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"py.exe"));
        known.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Python\Launcher\py.exe"));
        foreach(string part in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
            string dir=part.Trim().Trim('"');
            if(!Path.IsPathRooted(dir) || dir.EndsWith(@"\Microsoft\WindowsApps",StringComparison.OrdinalIgnoreCase))continue;
            known.Add(Path.Combine(dir,"python.exe"));
        }
        return known.FirstOrDefault(LocalFile)??"";
    }
    internal static ProcessStartInfo Python(string exe,string install,string profile) {
        string name=Path.GetFileName(exe);
        if(!LocalFile(exe) || !(String.Equals(name,"python.exe",StringComparison.OrdinalIgnoreCase) ||
                                  String.Equals(name,"py.exe",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("请选择 Python 3.10 或以上版本的 python.exe 或 py.exe。");
        string prefix=String.Equals(name,"py.exe",StringComparison.OrdinalIgnoreCase)?"-3 ":"";
        return new ProcessStartInfo(exe,prefix+"-E -B "+Runtime.Quote(Entry(install))+" launch --experimental --profile "+Runtime.Quote(profile)){
            UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=install, RedirectStandardOutput=true, RedirectStandardError=true};
    }
    internal static string Launch(string exe,string install,string profile) {
        string issue=CheckProfile(profile);if(issue!=null)throw new InvalidDataException(issue);
        if(String.IsNullOrWhiteSpace(install) && UsesStockLayout(profile))
            install=BundledCheckout(Runtime.Prepare(Runtime.Home),Runtime.Home);
        if(!HasEntry(install))throw new InvalidDataException("请选择含官方 tools\\project_mandy.py 的预览版安装目录。");
        var start=Python(exe,install,profile);
        var version=new ProcessStartInfo(start.FileName,(Path.GetFileName(exe).Equals("py.exe",StringComparison.OrdinalIgnoreCase)?"-3 ":"")+"-I -c \"import sys;sys.exit(0 if sys.version_info >= (3,10) else 1)\""){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=install};
        using(var check=Process.Start(version)){
            if(!check.WaitForExit(10000) || check.ExitCode!=0)throw new InvalidDataException("运行此预览版需要 Python 3.10 或以上版本。");
        }
        start.EnvironmentVariables["PYTHONDONTWRITEBYTECODE"]="1";
        using(var child=Process.Start(start)){
            var output=child.StandardOutput.ReadToEndAsync();var error=child.StandardError.ReadToEndAsync();
            child.WaitForExit();string stdout=output.GetAwaiter().GetResult();string stderr=error.GetAwaiter().GetResult();
            if(child.ExitCode!=0){
                string detail=(String.IsNullOrWhiteSpace(stderr)?stdout:stderr).Trim();
                if(detail.IndexOf("Another title is alive",StringComparison.OrdinalIgnoreCase)>=0)
                    throw new InvalidDataException("游戏正在运行。请先保存并正常退出，再启动曼迪专用环境。");
                throw new InvalidDataException("Project Mandy 启动失败。\n"+detail.Substring(0,Math.Min(detail.Length,1100)));
            }
            int pid=StartedProcessId(stdout);
            return "专用运行器已启动，PID "+pid+"。进入剧情按 F4 → Character（角色）→ Use Mandy（使用曼迪外观）。";
        }
    }
    internal static int StartedProcessId(string stdout) {
        var json=new JavaScriptSerializer();
        var result=json.DeserializeObject(stdout.Trim()) as IDictionary<string,object>;
        var details=Member(result,"result") as IDictionary<string,object>;
        int pid;
        if(!Object.Equals(Member(result,"ok"),true) || !Int32.TryParse(Convert.ToString(Member(details,"pid")),out pid) || pid<=0)
            throw new InvalidDataException("专用启动器已返回，尚未确认游戏进程。");
        return pid;
    }
}
