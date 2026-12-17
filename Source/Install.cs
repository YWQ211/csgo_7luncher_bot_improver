using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Collections.Generic;

namespace BI {
public static class Install {
    const string hook="cfg/gamemode_competitive_server.cfg";
    const string img="materials/panorama/images/tournaments/teams/";
    const string folder="BI-Panel-Backup";
    const string plugins="addons/sourcemod/plugins/";
    const int legacyCount=7;
    static readonly string[] names={"BotProfile.db","cfg/bi_match.cfg",hook,img+"biratm.png",img+"bifal.png",plugins+"bi_support.smx",plugins+"bi_lineup.smx",
        "resource/csgo_schinese.txt","resource/sfui_schinese.txt"};
    public static bool SupportsEnhanced(string root)=>Valid(root)&&Directory.Exists(At(root,plugins))&&Directory.Exists(At(root,"addons/sourcemod/bin"));
    static readonly string[] dirs={"csgo","csgo/cfg","csgo/materials","csgo/materials/panorama","csgo/materials/panorama/images","csgo/materials/panorama/images/tournaments","csgo/"+img.TrimEnd('/'),folder};
    static string At(string root,string rel)=>Path.Combine(root,"csgo",rel);
    public static bool Valid(string root)=>!string.IsNullOrWhiteSpace(root)&&Path.IsPathRooted(root)&&
        File.Exists(Path.Combine(root,"csgo.exe")) && File.Exists(At(root,"gameinfo.txt")) && Directory.Exists(At(root,"cfg"))&&!File.Exists(At(root,"gameinfo.gi"));
    public static bool Active(string root)=>Valid(root)&&Directory.Exists(Path.Combine(root,folder));
    static void Plain(string p) {
        if((File.Exists(p)||Directory.Exists(p)) && (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidOperationException("请使用普通游戏目录，检测到链接 "+p);
    }
    static void Ready(string root) {
        if(!Valid(root))throw new InvalidOperationException("请选旧版 csgo.exe，目录下应有 csgo\\gameinfo.txt 和 csgo\\cfg。");
        if(SteamGuard.Running("csgo"))
            throw new InvalidOperationException("请先退出正在运行的 CS:GO，再更换配置。");
        if(Directory.Exists(Path.Combine(root,"CSGO-BI-Backup")))throw new InvalidOperationException("检测到 v0.1 备份。请先用旧包的 Setup.cmd 选 3 还原。");
        foreach(string d in dirs)Plain(Path.Combine(root,d));
        foreach(string d in new[]{"addons","addons/sourcemod","addons/sourcemod/plugins","resource"})Plain(At(root,d));
        foreach(string n in names)Plain(At(root,n));
    }
    static byte[] Read(string path) {
        Plain(path);
        if(Directory.Exists(path))throw new InvalidOperationException("目标位置已有同名目录 "+path);
        return File.Exists(path)?File.ReadAllBytes(path):null;
    }
    static string Hash(byte[] bytes) {
        using(var sha=SHA256.Create())return bytes==null?"-":BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }
    public static void Atomic(string path,byte[] content) {
        Plain(path);
        if(content==null){ File.Delete(path); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(temp,content);
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        } finally { if(File.Exists(temp))File.Delete(temp); }
    }
    // Only change the ordinary bot name format. Keep the BOM, line endings, comments
    // and other translations (including [english], guardian and takeover) intact.
    static byte[] PlayerName(byte[] original) {
        if(original==null || original.Length<2)return original;
        Encoding encoding=original[0]==255 && original[1]==254 ? (Encoding)new UnicodeEncoding(false,false,true) :
            original[0]==254 && original[1]==255 ? (Encoding)new UnicodeEncoding(true,false,true) : new UTF8Encoding(false,true);
        string text;
        try { text=encoding.GetString(original); }
        catch(DecoderFallbackException){return original;}
        var format=new Regex("^(\\uFEFF?[ \\t]*\"SFUI_bot_decorated_name\"[ \\t]+\")电脑玩家[ \\t]*%s1\"",
            RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var result=format.Replace(text,"$1%s1\"");
        return result==text?original:encoding.GetBytes(result);
    }
    static byte[][] Build(Plan plan,byte[] previous,byte[][] backup=null) {
        if(previous!=null && previous.Contains((byte)0))throw new InvalidOperationException("原竞技配置含二进制内容或使用 UTF-16，已停止。");
        return new[]{Encoding.ASCII.GetBytes(plan.Db),Encoding.ASCII.GetBytes(plan.Cfg),
            (previous??new byte[0]).Concat(Encoding.ASCII.GetBytes("\r\n// BI Panel 0.2\r\nexec bi_match.cfg\r\n")).ToArray(),
            Art.Bytes("ra.png"),Art.Bytes("fal.png"),
            plan.Enhance?Art.Bytes("bi_support.smx"):backup?[5],plan.Enhance?Art.Bytes("bi_lineup.smx"):backup?[6],
            PlayerName(backup?[7]),PlayerName(backup?[8])};
    }
    public static void Export(string dst,Plan plan) {
        if(Directory.Exists(dst)||File.Exists(dst))throw new InvalidOperationException("导出位置已存在，请另选位置。");
        var data=Build(plan,null);
        for(int i=0;i<data.Length;i++)if(data[i]!=null)Atomic(At(dst,names[i]),data[i]);
        Atomic(Path.Combine(dst,"启动参数.txt"),Encoding.UTF8.GetBytes(plan.Args));
    }
    static byte[] Manifest(byte[][] data)=>Encoding.ASCII.GetBytes(string.Join("\n",data.Select(Hash)));
    static string[] Index(string dir,string key) {
        byte[] buffer=Read(Path.Combine(dir,key));
        if(buffer==null) throw new InvalidOperationException("缺少面板备份记录 "+dir);
        var rows=Encoding.ASCII.GetString(buffer).Split('\n');
        if(rows.Length!=names.Length && rows.Length!=legacyCount)throw new InvalidOperationException("备份记录不完整。");
        return rows;
    }
    public static void Apply(string root,Plan plan)=>Update(root,plan);
    public static void Restore(string root)=>Update(root,null);
    static void Update(string root,Plan plan) {
        Ready(root);
        if(Launcher.Pending(root)){
            if(SteamGuard.Running("Run_CS2","revLoader"))throw new InvalidOperationException("请先退出 7Launcher 再更换配置。");
            Launcher.Undo(root);
        }
        if(plan!=null&&plan.Enhance&&!SupportsEnhanced(root))
            throw new InvalidOperationException("没有检测到 SourceMod 目录。请在设置里关闭可选增强，基础功能可独立运行。");
        string dir=Path.Combine(root,folder);
        var before=names.Select(x=>Read(At(root,x))).ToArray();
        if(!Directory.Exists(dir)) {
            if(plan==null)throw new InvalidOperationException("此目录尚未应用过面板方案。");
            if(before[2]!=null&&Encoding.ASCII.GetString(before[2]).Contains("// BI Panel"))
                throw new InvalidOperationException("上一次备份目录不见了，请先找回 BI-Panel-Backup。");
            string tmp=dir+"."+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(tmp);
            for(int i=0;i<before.Length;i++)
                if(before[i]!=null)Atomic(Path.Combine(tmp,i+".bak"),before[i]);
            Atomic(Path.Combine(tmp,"original.sha"),Manifest(before));
            Atomic(Path.Combine(tmp,"current.sha"),Manifest(before));
            Directory.Move(tmp,dir);
        }
        var originals=Index(dir,"original.sha");
        var last=Index(dir,"current.sha");
        var pending=Path.Combine(dir,"pending.sha");
        var next=File.Exists(pending)?Index(dir,"pending.sha"):last;
        var original=names.Select((n,i)=>Read(Path.Combine(dir,i+".bak"))).ToArray();
        // Older installations did not manage translations. Their current copies
        // become the baseline when upgrading, and stay untouched on direct restore.
        bool upgrade=originals.Length==legacyCount;
        if(upgrade) {
            for(int i=legacyCount;i<names.Length;i++) {
                if(original[i]!=null && Hash(original[i])!=Hash(before[i]))
                    throw new InvalidOperationException("额外的语言备份与当前文件不符。");
                original[i]=before[i];
            }
            originals=originals.Concat(original.Skip(legacyCount).Select(Hash)).ToArray();
        }
        if(last.Length==legacyCount)last=last.Concat(originals.Skip(legacyCount)).ToArray();
        if(next.Length==legacyCount)next=next.Concat(originals.Skip(legacyCount)).ToArray();
        for(int i=0;i<names.Length;i++) {
            if(Hash(original[i])!=originals[i])throw new InvalidOperationException("原始备份有变化，请检查 "+dir);
            string now=Hash(before[i]);
            if(now!="-"&&now!=originals[i]&&now!=last[i]&&now!=next[i])
                throw new InvalidOperationException("发现其他修改，请先把此文件移出并保存，再重试。\n"+At(root,names[i]));
        }
        if(upgrade && plan!=null) {
            for(int i=legacyCount;i<names.Length;i++)
                if(original[i]!=null)Atomic(Path.Combine(dir,i+".bak"),original[i]);
            Atomic(Path.Combine(dir,"original.sha"),Manifest(original));
        }
        var after=plan==null?original:Build(plan,original[2],original);
        Atomic(pending,Manifest(after));
        var changed=new List<int>();
        try {
            for(int i=0;i<names.Length;i++) {
                if(Hash(before[i])==Hash(after[i]))continue;
                var file=At(root,names[i]);
                if(Hash(Read(file))!=Hash(before[i])) throw new IOException("写入期间文件发生变化 "+file);
                Atomic(file,after[i]);changed.Add(i);
                if(Hash(Read(file))!=Hash(after[i]))throw new IOException("写入校验未通过 "+file);
            }
            Atomic(Path.Combine(dir,"current.sha"),Manifest(after));
        } catch {
            foreach(var i in changed)Atomic(At(root,names[i]),before[i]);
            throw;
        }
        File.Delete(pending);
        if(plan==null)Directory.Move(dir,dir+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
    }
}
}
