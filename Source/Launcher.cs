using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BI {
public enum PlatformState { Closed, Ready, Conflict, Unknown }
public sealed class SteamGuard {
    public string Exe,Client,Client64;
    public int PID,Registered,App;
    public PlatformState State;
    public static PlatformState Classify(bool running,bool pid,bool dll,bool dll64) {
        if(!running)return dll||dll64?PlatformState.Conflict:PlatformState.Closed;
        return pid&&dll&&dll64?PlatformState.Ready:PlatformState.Conflict;
    }
    public static bool Running(params string[] names) {
        foreach(string name in names) {
            var hits=Process.GetProcessesByName(name);
            foreach(var p in hits)p.Dispose();
            if(hits.Length!=0)return true;
        }
        return false;
    }
    static bool Same(string a,string b)=>!String.IsNullOrEmpty(a)&&String.Equals(a.Replace('/','\\'),b,StringComparison.OrdinalIgnoreCase);
    public static SteamGuard Read() {
        var s=new SteamGuard {State=PlatformState.Unknown};
        try {
            using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry32))
            using(var reg=machine.OpenSubKey(@"Software\Valve\Steam"))
            using(var user=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            using(var active=user?.OpenSubKey("ActiveProcess")){
                var home=reg?.GetValue("InstallPath") as string;
                if(String.IsNullOrEmpty(home)||!Path.IsPathRooted(home))return s;
                var exe=Path.Combine(home,"Steam.exe");
                if(!File.Exists(exe)||!Same(user?.GetValue("SteamExe") as string,exe))return s;
                s.Exe=exe;
                s.App=Convert.ToInt32(user.GetValue("RunningAppID",0));
                s.Registered=Convert.ToInt32(active?.GetValue("pid",0));
                s.Client=active?.GetValue("SteamClientDll") as string;
                s.Client64=active?.GetValue("SteamClientDll64") as string;
                foreach(var p in Process.GetProcessesByName("steam"))using(p) {
                    if(p.HasExited)continue;
                    if(!Same(p.MainModule.FileName,exe)||s.PID!=0){s.Exe=null;return s;}
                    s.PID=p.Id;
                }
                bool ok32=Same(s.Client,Path.Combine(home,"steamclient.dll"))&&File.Exists(s.Client);
                bool ok64=Same(s.Client64,Path.Combine(home,"steamclient64.dll"))&&File.Exists(s.Client64);
                s.State=s.PID==0?Classify(false,false,!ok32&&!String.IsNullOrEmpty(s.Client),!ok64&&!String.IsNullOrEmpty(s.Client64)):
                    Classify(true,s.PID==s.Registered,ok32,ok64);
            }
        } catch {s.Exe=null;s.State=PlatformState.Unknown;}
        return s;
    }
    public string Label=>State==PlatformState.Ready?"Steam 正常":State==PlatformState.Conflict?"Steam 冲突":State==PlatformState.Closed?"Steam 已退出":"检查 Steam";
    public static void Request(bool stop) {
        var s=Read();
        if(s.Exe==null||s.App!=0||Running("csgo","cs2","Run_CS2","revLoader","FinchGame"))
            throw new InvalidOperationException("请先退出游戏和 7Launcher，再操作 Steam。");
        if((s.PID>0)!=stop)return;
        Process.Start(new ProcessStartInfo(s.Exe,stop?"-shutdown":"-silent"){WorkingDirectory=Path.GetDirectoryName(s.Exe),UseShellExecute=false});
    }
}
public static class Launcher {
    public static bool Available(string root)=>Install.Valid(root)&&File.Exists(Path.Combine(root,"Run_CS2.exe"))&&File.Exists(Path.Combine(root,"7lcfg_cs2.ini"));
    static string Marker(string root)=>Path.Combine(root,"BI-Panel-Backup","launcher.args");
    public static bool Pending(string root)=>!String.IsNullOrEmpty(root)&&File.Exists(Marker(root));
    static readonly Encoding Raw=Encoding.GetEncoding(28591);
    static void CheckArgs(string args) {
        if(!Regex.IsMatch(args,@"\A -insecure [A-Za-z0-9_+ .-]+ \+game_mode 1( \+map de_[a-z0-9_]+)?\z"))
            throw new InvalidOperationException("启动参数记录无效，已停止。");
    }
    // Some launcher builds also cache the complete command in rev.ini.
    public static void ClearGenerated(string root,string args) {
        CheckArgs(args);
        var path=Path.Combine(root,"rev.ini");
        if(!File.Exists(path))return;
        if(!Install.Valid(root)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>1024*1024)
            throw new InvalidOperationException("请检查启动器生成的 rev.ini。");
        var bytes=File.ReadAllBytes(path);
        var raw=Raw.GetString(bytes);
        var match=new Regex(@"(?im)^([ \t]*ProcName[ \t]*=[^\r\n]*)"+Regex.Escape(args)+@"(?=[ \t]*\r?$)");
        var next=match.Replace(raw,"$1");
        if(raw==next)return;
        if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("启动器刚刚更新了设置，请重试。");
        Install.Atomic(path,Raw.GetBytes(next));
    }
    // Preserve every byte outside the two ASCII launch parameters, including the user's code page.
    static void Change(string root,string args,bool undo) {
        var path=Path.Combine(root,"7lcfg_cs2.ini");
        var backup=Path.Combine(root,"BI-Panel-Backup");
        if(!Directory.Exists(backup)||(File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0||
           (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>1024*1024)
            throw new InvalidOperationException("请检查启动器配置和面板备份目录。");
        CheckArgs(args);
        var bytes=File.ReadAllBytes(path);
        var parts=Regex.Split(Raw.GetString(bytes),@"(\r\n|\n|\r)");
        string section="";int count=0;
        for(int i=0;i<parts.Length;i+=2){
            string line=parts[i];string header=line.TrimStart('\u00ef','\u00bb','\u00bf',' ','\t').TrimEnd();
            if(header.StartsWith("[")){section=header.ToLowerInvariant();continue;}
            string key=section=="[gamesettings]"?"GameProcName":section=="[gamelaunchoptions]"?"csgo":null;
            if(key==null||!Regex.IsMatch(line,@"^\s*"+key+@"\s*=",RegexOptions.IgnoreCase))continue;
            if(undo){
                int at=line.IndexOf(args,StringComparison.Ordinal);
                if(at>=0)parts[i]=line.Remove(at,args.Length);
            } else {
                if(Regex.IsMatch(line,@"(?i)(\+map\b|\+exec\b|\+game_mode\b|\+game_type\b|-secure\b)"))
                    throw new InvalidOperationException("7Launcher 已有地图或模式启动项。为避免覆盖，请在启动器里先移除冲突项。");
                parts[i]=line+args;
            }
            count++;
        }
        if(count!=2)throw new InvalidOperationException("7Launcher 配置格式有变，请检查启动参数。");
        var next=Raw.GetBytes(String.Concat(parts));
        if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("启动器刚刚更新了设置，请重试。");
        if(!undo)Install.Atomic(Marker(root),Encoding.ASCII.GetBytes(args));
        if(!next.SequenceEqual(bytes))Install.Atomic(path,next);
        if(undo) {
            ClearGenerated(root,args);
            Install.Atomic(Marker(root),null);
        }
    }
    public static void Stage(string root,string args) {
        if(Pending(root))Undo(root);
        Change(root," "+args.Replace(" -novid "," "),false);
    }
    public static void Undo(string root) {
        if(Pending(root))Change(root,File.ReadAllText(Marker(root),Encoding.ASCII),true);
    }
}
}
