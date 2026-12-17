using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace BI {
public class Team {
    public string Key,Name,Tag,ArtKey,Code,Event;
    public string[] Players;
    public string Era => Key.EndsWith("24")||Key.EndsWith("25")||Key.EndsWith("26")?"CS2":"CS:GO";
    public string[] Roles => new[]{"狙击","突击","步枪","稳守","协作"};
    public Team With(string[] p) {
        var team=(Team)MemberwiseClone();
        team.Players=p;
        return team;
    }
}
static class Art {
    internal static byte[] Bytes(string path) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(path))
        using(var buf=new MemoryStream()) {stream.CopyTo(buf); return buf.ToArray();}
    }
    static Dictionary<string,BitmapImage> logos=new Dictionary<string,BitmapImage>();
    public static BitmapImage Logo(Team t) {
        if(!logos.ContainsKey(t.ArtKey)) {
            var bmp=new BitmapImage();
            using(var s=new MemoryStream(Bytes(t.ArtKey+".png"))) {
                bmp.BeginInit(); bmp.CacheOption=BitmapCacheOption.OnLoad; bmp.StreamSource=s; bmp.EndInit();
            }
            bmp.Freeze();logos[t.ArtKey]=bmp;
        }
        return logos[t.ArtKey];
    }
}
static class Data {
    public static readonly List<Team> All=Encoding.UTF8.GetString(Art.Bytes("teams.txt")).TrimStart('\ufeff').Split('\n')
        .Select(l=>l.Trim()).Where(l=>l.Length>0&&!l.StartsWith("#")).Select(l=>l.Split('|'))
        .Select(a=>new Team{Key=a[0],Name=a[1],Tag=a[2],ArtKey=a[3],Code=a[4],Event=a[5],Players=a[6].Split(' ')}).ToList();
    public static string[] Maps={"de_mirage","de_dust2","de_inferno","de_nuke","de_overpass","de_ancient","de_vertigo","de_anubis","de_cache","de_train"};
    public static string[] MapNames={"荒漠迷城","炙热沙城 II","炼狱小镇","核子危机","死亡游乐园","远古遗迹","殒命大厦","阿努比斯","死城之谜","列车停放站"};
    public static string[] Levels={"入门","标准","困难","专家"};
    public static string[] Difficulty={"Easy","Normal","Hard","Expert"};
    public static readonly string Templates=Encoding.ASCII.GetString(Art.Bytes("base.db")).Split(new[]{"Easy+Entry BIE_Flint"},StringSplitOptions.None)[0].TrimEnd();
}
public class Custom {
    public string Key;
    public string[] Members;
}
public class Plan {
    public string Cfg,Db,Args;
    public bool Enhance;
}
public class Match {
    public string Left="navi21", Right="g223", Map="de_mirage", Root="";
    public int Side,Slot,Level=2, Rounds=30, Freeze=25, BuyTime=45, Overlay=1;
    public bool Watch, NoBorder=true, Nades=true, Overtime=true, Enhance, ViaLauncher=true, MenuFirst;
    public List<Custom> Edits=new List<Custom>();
    [XmlIgnore] public Team A=>Get(Left);
    [XmlIgnore] public Team B=>Get(Right);
    [XmlIgnore] public Team Own=>Side==0?A:B;
    public Team Get(string key) {
        var t=Data.All.FirstOrDefault(x=>x.Key==key);
        if(t==null)throw new InvalidOperationException("阵容不存在。");
        var edit=Edits.FirstOrDefault(e=>e.Key==key);
        return edit==null?t:t.With(edit.Members);
    }
    static void Check(string[] p) {
        if(p==null||p.Length!=5||p.Any(x=>x==null||!Regex.IsMatch(x,@"\A[A-Za-z0-9_.-]{1,16}\z"))||p.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=5)
            throw new InvalidOperationException("每队需要 5 个不同的 ID，限 1 到 16 个英文字母、数字、点、横线或下划线。");
    }
    public void Edit(int side,string[] p) {
        Check(p);
        var team=side==0?A:B;
        Edits.RemoveAll(e=>e.Key==team.Key);
        if(!Data.All.First(t=>t.Key==team.Key).Players.SequenceEqual(p))
            Edits.Add(new Custom{Key=team.Key, Members=p});
    }
    public void Swap() {string tmp=Left;Left=Right;Right=tmp;Side=1-Side;}
    public void Save(string path) {
        using(var ms=new MemoryStream()) {
            new XmlSerializer(typeof(Match)).Serialize(ms,this);
            Install.Atomic(path,ms.ToArray());
        }
    }
    public static Match Load(string path) {
        if(new FileInfo(path).Length>128*1024)throw new InvalidOperationException("方案文件过大。");
        using(var fs=File.OpenRead(path)) {
            var m=(Match)new XmlSerializer(typeof(Match)).Deserialize(fs);
            foreach(var edit in m.Edits) Check(edit.Members);
            m.Create();return m;
        }
    }
    public void ExportPreset(string path) {
        var preset=(Match)MemberwiseClone();
        preset.Root="";
        preset.Save(path);
    }
    public static Match ImportPreset(string path,string root) {
        var match=Load(path);
        match.Root=root;
        return match;
    }
    public Plan Create() {
        var a=A;var b=B;
        if(a.Tag==b.Tag)throw new InvalidOperationException("请选择两个不同的俱乐部。");
        if(!Data.Maps.Contains(Map)||Level<0||Level>3||Side<0||Side>1||Slot<0||Slot>4||
           !new[]{12,24,30}.Contains(Rounds)||!new[]{3,7,15,20,25,30,45}.Contains(Freeze)||
           !new[]{20,30,45,60,90}.Contains(BuyTime)||BuyTime<Freeze||Overlay<0||Overlay>2)
            throw new InvalidOperationException("对局设置超出范围。");
        Check(a.Players);Check(b.Players);
        string diff=Data.Difficulty[Level];
        int n=Watch?10:9;
        var db=new StringBuilder(Data.Templates.Replace("0.1 | Classic","0.3.0 | Classic")+"\r\n");
        var cfg=new List<string>{
            "// Bot Improver | local competitive only",
            "mp_limitteams 0","mp_autoteambalance 0","mp_autokick 0","mp_spectators_max 4","mp_force_pick_time "+(Watch?900:2),
            "mp_humanteam "+(Watch?"any":Side==0?"CT":"T"),"mp_forcecamera "+(Watch?0:1),"mp_freezetime "+Freeze,"mp_maxrounds "+Rounds,
            "mp_halftime 1","mp_overtime_enable "+(Overtime?1:0),
            "mp_buytime "+BuyTime,"mp_buy_anywhere 0","mp_buy_during_immunity 0","mp_startmoney 800","mp_maxmoney 16000",
            "mp_afterroundmoney 0","mp_free_armor 0","mp_defuser_allocation 0","mp_playercashawards 1","mp_teamcashawards 1",
            "mp_starting_losses 1","cash_team_loser_bonus 1400","cash_team_loser_bonus_consecutive_rounds 500",
            "cash_team_elimination_bomb_map 3250","cash_team_win_by_time_running_out_bomb 3250","cash_team_terrorist_win_bomb 3500",
            "cash_team_win_by_defusing_bomb 3500","cash_team_planted_bomb_but_defused 800","cash_player_bomb_planted 300",
            "cash_player_bomb_defused 300","cash_player_killed_enemy_default 300","cash_player_killed_enemy_factor 1",
            "ammo_grenade_limit_total 4","ammo_grenade_limit_flashbang 2","sv_infinite_ammo 0","mp_overtime_startmoney 10000",
            "bot_quota 0","bot_kick","bot_quota_mode normal","bot_join_team any","bot_join_after_player 0",
            "bot_difficulty "+Level,"bot_allow_rogues 0","bot_defer_to_human_goals 0","bot_defer_to_human_items 0",
            "bot_allow_rifles 1","bot_allow_snipers 1","bot_allow_sub_machine_guns 1",
            "bot_allow_grenades "+(Nades?1:0),"bot_allow_machine_guns 0","bot_allow_shotguns 0",
            "mp_teamname_1 \""+a.Name+"\"","mp_teamname_2 \""+b.Name+"\"",
            "mp_teamlogo_1 "+a.Code,"mp_teamlogo_2 "+b.Code,
            "echo BI_SEAT_"+(Watch?"SPEC":Side==0?"CT":"T")
        };
        string[] types={"Scope","Entry","Rifle","Anchor","Rifle"};
        int[] agg={44,92,74,46,65};
        for(int side=0;side<2;side++) {
            var team=side==0?a:b;
            for(int pos=0;pos<5;pos++) {
                if(!Watch&&side==Side&&pos==Slot) continue;
                string name=team.Tag+"."+team.Players[pos];
                // At map startup the engine can ignore bot_add's requested side and refill from the DB.
                string faction=side==0?"CT":"T";
                db.Append($"\r\n{diff}+{types[pos]} {name}\r\n    Team = {faction}\r\n    Aggression = {agg[pos]}\r\n    Teamwork = {(pos==4?100:94)}\r\nEnd\r\n");
                cfg.Add("bot_add_"+(side==0?"ct":"t")+" "+diff.ToLowerInvariant()+" \""+name+"\"");
            }
        }
        cfg.Add("bot_quota "+n);
        cfg.AddRange(new[]{"mp_warmuptime 7","mp_warmuptime_all_players_connected 5","mp_do_warmup_period 0",
            "mp_warmup_end","sv_auto_adjust_bot_difficulty 0","bot_autodifficulty_threshold_high 20",
            "bot_autodifficulty_threshold_low -20","echo BI_READY","mp_restartgame 2"});
        return new Plan {Db=db.ToString(),Cfg=string.Join("\r\n",cfg)+"\r\n",Enhance=Enhance,
            Args="-insecure -novid -worldwide -noworkshop -maxplayers_override 12 "+(NoBorder?"-windowed -noborder ":"")+
            "+sv_lan 1 +cl_resend 2 +cl_resend_timeout 180 +game_type 0 +game_mode 1"+(MenuFirst?"":" +map "+Map)};
    }
}
}
