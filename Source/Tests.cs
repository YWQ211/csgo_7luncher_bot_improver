using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BI {
class Tests {
    static int passed;
    static void Assert(bool ok, string why) {
        if (!ok) throw new Exception(why);
        passed++;
    }
    static void Reject(Action action,string why) {
        try { action(); } catch(InvalidOperationException) { passed++; return; }
        throw new Exception(why);
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            var all = Data.All;
            Assert(all.Count>=26 && all.Any(t=>t.Era=="CS2") && all.Any(t=>t.Era=="CS:GO"),"eras");
            var m = new Match();
            Assert(m.Create().Cfg.Contains("mp_freezetime 25") && m.Create().Cfg.Contains("mp_buytime 45"),"longer default buy window");
            foreach(var cvar in new[]{"mp_afterroundmoney 0","mp_free_armor 0","mp_defuser_allocation 0","mp_buy_anywhere 0","mp_maxmoney 16000","mp_startmoney 800","mp_teamcashawards 1","mp_playercashawards 1","mp_starting_losses 1","cash_team_loser_bonus 1400","cash_team_loser_bonus_consecutive_rounds 500","sv_infinite_ammo 0"})
                Assert(m.Create().Cfg.Split('\n').Any(x=>x.Trim()==cvar),cvar);
            Reject(()=>new Match{BuyTime=15,Freeze=30}.Create(),"invalid time pair");
            Assert(new Match{Nades=false,Enhance=true}.Create().Cfg.Contains("bot_allow_grenades 0"),"respect utility setting");
            Assert(SteamGuard.Classify(false,false,false,false)==PlatformState.Closed,"platform closed");
            Assert(SteamGuard.Classify(true,true,true,true)==PlatformState.Ready,"platform ready");
            Assert(SteamGuard.Classify(true,false,true,true)==PlatformState.Conflict,"wrong pid");
            Assert(SteamGuard.Classify(true,true,true,false)==PlatformState.Conflict,"missing 64-bit DLL");
            Assert(SteamGuard.Classify(false,false,true,false)==PlatformState.Conflict,"orphan steam path");
            Assert(m.Create().Args.Contains("-noworkshop") && m.Create().Args.Contains("+cl_resend 2 +cl_resend_timeout 180 "),"set retry interval and total time separately");
            Assert(m.Create().Args.IndexOf("+cl_resend_timeout")<m.Create().Args.IndexOf("+map ") && !m.Create().Args.Contains("-noip"),"local network available before connecting");
            foreach(int h in new[]{720,768,900,1080,1440,2160}){
                foreach(int w in new[]{h*4/3,h*16/9,h*21/9}) {
                    var r=UI.RailBounds(w,h,true);
                    Assert(r.Top>h*.369 && r.Bottom<h*.50,"clear radar, money and spectator HUD");
                    Assert(r.Width<w*.24 && r.Height>=h*.079,"compact spectator roster");
                    var player=UI.RailBounds(w,h,false);
                    Assert(Math.Abs(player.Top*2+player.Height-h)<=1,"player roster centered");
                }
            }
            Assert(m.A.Key=="navi21" && m.B.Key=="g223","defaults");
            foreach(var team in all) {
                Assert(team.Players.Length==5 && team.Players.Distinct().Count()==5 && team.Roles.Length==5,team.Key);
                Assert(Art.Logo(team).PixelWidth>=40,team.Key+" logo");
                var s = new Match { Left=team.Key, Right=team.Tag=="G2"?"navi21":"g223", Watch=true };
                var full=s.Create();
                foreach(string p in team.Players) Assert(full.Cfg.Contains(team.Tag+"."+p+"\""),team.Key+" "+p);
            }
            foreach (bool spec in new[]{false,true})
            for(int side=0;side<2;side++)
            for (int slot=0;slot<5;slot++)
            for(int level=0;level<4;level++) {
                var s=new Match { Watch=spec, Side=side, Slot=slot, Level=level };
                var plan=s.Create();
                var adds=plan.Cfg.Split('\n').Where(l=>l.StartsWith("bot_add_")).ToList();
                Assert(adds.Count==(spec?10:9),"count");
                Assert(adds.Count(l=>l.StartsWith("bot_add_ct"))==(spec||side==1?5:4),"ct");
                Assert(adds.Count(l=>l.StartsWith("bot_add_t"))==(spec||side==0?5:4),"t");
                Assert(!plan.Cfg.Contains("jointeam ") && !plan.Cfg.Contains("mp_allowspectators"),"no premature client commands");
                Assert(plan.Cfg.Contains("echo BI_SEAT_"+(spec?"SPEC":side==0?"CT":"T")),"seat");
                if(!spec) Assert(plan.Cfg.Contains("mp_humanteam "+(side==0?"CT":"T")),"human side");
                else Assert(plan.Cfg.Contains("mp_force_pick_time 900") && plan.Cfg.Contains("mp_humanteam any"),"avoid forcing a spectator onto T/CT");
                Assert(plan.Args.Contains("-worldwide") && plan.Args.Contains("+sv_lan 1") && !plan.Args.Contains("+exec"),"offline launch once");
                Assert(plan.Cfg.Contains("mp_warmuptime 7") && plan.Cfg.Contains("sv_auto_adjust_bot_difficulty 0"),"short warmup, fixed level");
                Assert(plan.Cfg.Contains("bot_difficulty "+level),"difficulty");
                Assert(plan.Cfg.Contains("mp_teamlogo_1 navi") && plan.Cfg.Contains("mp_teamlogo_2 g2"),"logos");
                Assert(plan.Cfg.Contains("mp_teamname_1") && plan.Cfg.Contains("mp_teamname_2"),"team names");
                Assert(plan.Args.Contains("+map de_mirage") && plan.Args.Contains("-insecure"), "launch");
                for(int j=0;j<10;j++) {
                    var t=j<5?s.A:s.B;
                    string name=t.Tag+"."+t.Players[j%5];
                    bool include=spec||j!=side*5+slot;
                    Assert(adds.Any(x=>x.Contains("\""+name+"\""))==include,"seat "+name);
                    Assert(plan.Db.Contains(" "+name+"\r\n")==include,"profile "+name);
                    Assert(plan.Db.Contains(" "+name+"\r\n    Team = "+(j<5?"CT":"T")+"\r\n")==include,"profile side "+name);
                }
            }
            m.Edit(0,new[]{"Lime","XX","Long","Short","Bravo"});
            m.Slot=3;
            Assert(m.Create().Cfg.Contains("NAVI.Lime")&&!m.Create().Cfg.Contains("NAVI.Short"),"edit");
            m.Swap();
            Assert(m.Side==1 && m.Create().Cfg.Contains("mp_teamlogo_2 navi") && !m.Create().Db.Contains("NAVI.Short"),"swap sides");
            Reject(()=>m.Edit(0,new[]{"a","b","a","d","e"}),"duplicate");
            Reject(()=>m.Edit(0,new[]{"a;quit","b","c","d","e"}),"unsafe name");
            Reject(()=>new Match{Map="bad;quit"}.Create(),"unsafe map");
            Reject(()=>new Match{Left="g223",Right="g224"}.Create(),"same club");
            var root=Path.Combine(Path.GetTempPath(),"BI Panel [测试] "+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root,"csgo","cfg"));
            try {
                Reject(()=>Install.Apply(root,m.Create()),"invalid game");
                File.WriteAllText(Path.Combine(root,"csgo.exe"),"test file");
                File.WriteAllText(Path.Combine(root,"csgo","gameinfo.txt"),"GameInfo");
                var cfg=Path.Combine(root,"csgo","cfg","gamemode_competitive_server.cfg");
                var db=Path.Combine(root,"csgo","BotProfile.db");
                var bi=Path.Combine(root,"csgo","cfg","bi_match.cfg");
                var res=Path.Combine(root,"csgo","resource");
                Directory.CreateDirectory(res);
                var cn=Path.Combine(res,"csgo_schinese.txt");
                var sf=Path.Combine(res,"sfui_schinese.txt");
                const string tag="\"SFUI_bot_decorated_name\"";
                const string originalText="\t"+tag+"\t\"电脑玩家%s1\"\r\n\"[english]SFUI_bot_decorated_name\" \"BOT %s1\"\r\n"+
                    "\"SFUI_bot_decorated_name_guardian\" \"攻击者 %s1\"\r\n\"SFUI_bot_controlled_by\" \"电脑玩家（%s1）\"\r\n";
                File.WriteAllText(cn,originalText,Encoding.Unicode);
                File.WriteAllText(sf,originalText.Replace("电脑玩家%s1","电脑玩家 %s1"),new UTF8Encoding(false));
                var rawCn=File.ReadAllBytes(cn);var rawSf=File.ReadAllBytes(sf);
                var old=new byte[]{47,47,128,10,13};
                File.WriteAllBytes(cfg,old);
                File.WriteAllText(db,"original");
                Install.Apply(root,m.Create());
                var ini=Path.Combine(root,"7lcfg_cs2.ini");
                var originalIni="[GameSettings]\r\nGameProcName=-novid\r\n[GameLaunchOptions]\r\ncsgo=-novid\r\n[Other]\r\ncsgo=stay\r\nName=本地皮肤\r\n";
                File.WriteAllText(ini,originalIni,Encoding.UTF8);
                var iniBytes=File.ReadAllBytes(ini);
                Launcher.Stage(root,m.Create().Args);
                var rev=Path.Combine(root,"rev.ini");
                var suffix=File.ReadAllText(Path.Combine(root,"BI-Panel-Backup","launcher.args"));
                var tail="\r\nOther=保留"+suffix+"\r\n";
                File.WriteAllText(rev,"[Loader]\r\nProcName=game.exe -novid"+suffix+tail,Encoding.UTF8);
                Assert(File.ReadAllText(ini).Contains("csgo=-novid -insecure") && File.ReadAllText(ini).Contains("csgo=stay"),"7Launcher launch options");
                Launcher.Undo(root);
                Assert(File.ReadAllText(rev)=="[Loader]\r\nProcName=game.exe -novid"+tail,"only undo cached ProcName suffix");
                var extra="ProcName=game.exe"+suffix+" -user";
                File.WriteAllText(rev,extra);
                Launcher.ClearGenerated(root,suffix);
                Assert(File.ReadAllText(rev)==extra,"preserve modified cached command");
                Reject(()=>Launcher.ClearGenerated(root," -novid"),"reject unknown cached options");
                Assert(File.ReadAllBytes(ini).SequenceEqual(iniBytes),"byte-identical launcher restoration");
                Launcher.Stage(root,new Match{MenuFirst=true}.Create().Args);
                Assert(!File.ReadAllText(ini).Contains("+map ") && File.ReadAllText(ini).Contains("-insecure"),"menu first for loadout");
                Launcher.Undo(root);
                Launcher.Stage(root,m.Create().Args);
                File.AppendAllText(ini,"after=1");
                Launcher.Undo(root);
                Assert(File.ReadAllText(ini)==originalIni+"after=1","preserve external launcher changes");
                Assert(File.ReadAllText(cn)==originalText.Replace("电脑玩家%s1","%s1"),"hide native bot prefix in CS:GO");
                Assert(File.ReadAllText(sf)==File.ReadAllText(cn),"hide spaced format without touching other tokens");
                Assert(File.ReadAllBytes(cn).Take(2).SequenceEqual(rawCn.Take(2)) && File.ReadAllBytes(sf)[0]==9,"keep encodings");
                Assert(File.ReadAllText(cfg).Contains("exec bi_match"),"auto load");
                m.Watch=true;
                Install.Apply(root,m.Create());
                Assert(File.ReadAllText(bi)==m.Create().Cfg,"change roster");
                Assert(File.ReadAllBytes(cfg).Take(old.Length).SequenceEqual(old),"original bytes");
                Assert(File.ReadAllText(cfg).Split(new[]{"exec bi_match"},StringSplitOptions.None).Length==2,"single exec");
                File.AppendAllText(bi,"user");
                Reject(()=>Install.Restore(root),"changed file");
                Assert(File.ReadAllText(db)==m.Create().Db,"no partial restore");
                File.WriteAllText(bi,m.Create().Cfg,new UTF8Encoding(false));
                var patched=File.ReadAllBytes(cn);
                File.AppendAllText(cn,"// user",Encoding.Unicode);
                Reject(()=>Install.Restore(root),"reject changed localization");
                File.WriteAllBytes(cn,patched);
                Install.Restore(root);
                Assert(File.ReadAllBytes(cn).SequenceEqual(rawCn)&&File.ReadAllBytes(sf).SequenceEqual(rawSf),"restore localization bytes");
                // Simulate an active seven-file 0.2.1 backup and a different game language.
                File.Delete(cn);File.Delete(sf);
                Install.Apply(root,m.Create());
                Assert(!File.Exists(cn)&&!File.Exists(sf),"do not invent missing translations");
                foreach(var manifest in new[]{"current.sha","original.sha"}) {
                    var path=Path.Combine(root,"BI-Panel-Backup",manifest);
                    File.WriteAllText(path,string.Join("\n",File.ReadAllLines(path).Take(7)),Encoding.ASCII);
                }
                File.WriteAllBytes(cn,rawCn);
                Install.Apply(root,m.Create());
                Assert(File.ReadAllBytes(cn).SequenceEqual(patched),"upgrade 0.2.1 in place");
                Install.Restore(root);
                Assert(File.ReadAllBytes(cn).SequenceEqual(rawCn)&&!File.Exists(sf),"restore after migration");
                Assert(!File.Exists(bi)&&File.ReadAllBytes(cfg).SequenceEqual(old)&&File.ReadAllText(db)=="original","restore");
                var plugins=Path.Combine(root,"csgo","addons","sourcemod","plugins");
                Assert(!Directory.Exists(plugins),"no third-party framework required");
                m.Enhance=true;
                Reject(()=>Install.Apply(root,m.Create()),"check for SourceMod before changes");
                Assert(!Install.Active(root),"failed preflight must not install");
                Directory.CreateDirectory(plugins);
                Directory.CreateDirectory(Path.Combine(root,"csgo","addons","sourcemod","bin"));
                File.WriteAllText(Path.Combine(plugins,"bi_support.smx"),"previous");
                Install.Apply(root,m.Create());
                foreach(var fn in new[]{"bi_lineup.smx","bi_support.smx"}) {
                    var blob=File.ReadAllBytes(Path.Combine(plugins,fn));
                    Assert(BitConverter.ToUInt32(blob,0)==0x53504646 && BitConverter.ToInt32(blob,7)==blob.Length,fn);
                }
                m.Enhance=false;
                Install.Apply(root,m.Create());
                Assert(!File.Exists(Path.Combine(plugins,"bi_lineup.smx")) && File.ReadAllText(Path.Combine(plugins,"bi_support.smx"))=="previous","optional cleanup");
                Install.Restore(root);
                Assert(File.ReadAllText(db)=="original","restore after optional");
                m.Save(Path.Combine(root,"settings.xml"));
                var saved=Match.Load(Path.Combine(root,"settings.xml"));
                Assert(saved.Watch && saved.B.Players[0]=="Lime" && saved.Create().Cfg==m.Create().Cfg,"reload");
                Install.Export(Path.Combine(root,"export"),m.Create());
                Assert(File.ReadAllText(Path.Combine(root,"export","csgo","cfg","bi_match.cfg"))==m.Create().Cfg,"export");
                m.Root=root;
                string preset=Path.Combine(root,"preset.xml");
                m.ExportPreset(preset);
                Assert(!File.ReadAllText(preset).Contains(root),"must not export local installation path");
                var imported=Match.ImportPreset(preset,"D:\\Games");
                Assert(imported.Root=="D:\\Games" && imported.Create().Cfg==m.Create().Cfg,"import preset");
            } finally {Directory.Delete(root,true);}
            if(args.Length>0) {
                UI.Snapshots(args[0]);
                var examples = new Dictionary<string,Match>{
                    {"01 经典替补 - NAVI 2021 vs G2 2023",new Match()},
                    {"02 跨时代观战 - NAVI 2021 vs Spirit 2024",new Match{Right="spir24",Watch=true,Level=3,Map="de_dust2",Overlay=2}},
                    {"03 中国战队 - TYLOO vs Rare Atom",new Match{Left="tyl23",Right="ra23",Slot=1,Level=1,Map="de_inferno"}},
                    {"04 上海决赛 - Spirit vs FaZe",new Match{Left="spir24",Right="faze24",Watch=true,Rounds=24,Level=3,Map="de_nuke"}},
                    {"05 CS2 阵容 - Vitality vs Falcons",new Match{Left="vita25",Right="fal25",Side=1,Slot=1,Rounds=24}}
                };
                foreach(var item in examples){
                    var f=Path.Combine(args[0],"预设方案",item.Key+".xml");
                    item.Value.ExportPreset(f);
                    if(item.Key.StartsWith("02 ")) Assert(Match.ImportPreset(f,"").Overlay==2,"tested watch preset shows all logos");
                    Assert(item.Value.Create().Cfg==Match.ImportPreset(f,"").Create().Cfg,"example "+item.Key);
                }
            }
            Console.WriteLine(passed+" assertions passed. "+all.Count+" lineups.");
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
    }
}
}
