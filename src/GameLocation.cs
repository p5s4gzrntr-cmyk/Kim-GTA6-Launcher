using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
internal static class GameLocation {
    internal const string FileName="game_scarlett_master.exe";
    static readonly HashSet<string> Skip=new HashSet<string>(new[]{"$RECYCLE.BIN","System Volume Information","Windows","AppData","node_modules","target","build","obj",".git","shader-cache","cache","versions","sources"},StringComparer.OrdinalIgnoreCase);
    internal static bool IsGame(string path){return !String.IsNullOrWhiteSpace(path)&&File.Exists(path)&&String.Equals(Path.GetFileName(path),FileName,StringComparison.OrdinalIgnoreCase);}
    static bool Named(string path){string n=Path.GetFileName(path).ToLowerInvariant();return n.Contains("gta")||n.Contains("grand theft auto")||n.Contains("americas")||n.Contains("本体")||n.Contains("侠盗")||n.Contains("游戏")||n=="games"||n=="xboxgames"||n=="steamlibrary";}
    static List<string> Children(string dir){
        var paths=new List<string>();try{
            foreach(var p in Directory.EnumerateDirectories(dir)){
                if(Skip.Contains(Path.GetFileName(p)))continue;
                try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)continue;}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
                paths.Add(p);if(paths.Count>=512)break;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        return paths;
    }
    static bool HasArchives(string folder){return File.Exists(Path.Combine(folder,"common.rpf"))||File.Exists(Path.Combine(folder,"appdata0.rpf"));}
    static void FindIn(string folder,int depth,int limit,bool requireAssets,HashSet<string> results){
        var queue=new Queue<KeyValuePair<string,int>>();queue.Enqueue(new KeyValuePair<string,int>(folder,0));
        for(int i=0;queue.Count>0&&i<limit;i++){
            var item=queue.Dequeue();string p=Path.Combine(item.Key,FileName);
            if(File.Exists(p)&&(!requireAssets||HasArchives(item.Key))){results.Add(p);continue;}
            if(item.Value<depth)foreach(var child in Children(item.Key).OrderByDescending(Named))queue.Enqueue(new KeyValuePair<string,int>(child,item.Value+1));
        }
    }
    internal static string[] FromFolder(string folder){
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        FindIn(Path.GetFullPath(folder),5,12000,false,result);
        var complete=result.Where(p=>HasArchives(Path.GetDirectoryName(p))).ToArray();
        return (complete.Length>0?complete:result.ToArray()).OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string[] Auto(){
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string app=AppDomain.CurrentDomain.BaseDirectory;
        if(File.Exists(Path.Combine(app,FileName)))result.Add(Path.Combine(app,FileName));
        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var drive in DriveInfo.GetDrives()){
            try{
                if((drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)||!drive.IsReady)continue;
                string r=drive.RootDirectory.FullName;
                if(File.Exists(Path.Combine(r,FileName)))result.Add(Path.Combine(r,FileName));
                foreach(var dir in Children(r).Where(Named))roots.Add(dir);
                foreach(var name in new[]{@"SteamLibrary\steamapps\common",@"Steam\steamapps\common",@"Program Files (x86)\Steam\steamapps\common",@"Program Files\Rockstar Games",@"Program Files\Epic Games"}){
                    var path=Path.Combine(r,name);if(Directory.Exists(path))foreach(var title in Children(path).Where(Named))roots.Add(title);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        foreach(var path in roots)FindIn(path,4,600,true,result);
        return result.OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
