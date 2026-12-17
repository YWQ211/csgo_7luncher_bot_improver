using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading.Tasks;

namespace BI {
public partial class UI {
    SteamGuard platform=new SteamGuard();
    readonly DispatcherTimer monitor=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
    bool busy,monitorSession,closingAsked;
    DateTime seenLauncher;
    static bool LocalBusy()=>SteamGuard.Running("Run_CS2","revLoader","csgo");
    static bool OtherGames()=>SteamGuard.Running("cs2","FinchGame");
    bool Ask(string text)=>MessageBox.Show(this,text,"Steam 与本地库存",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    void StartPlatformMonitor(){
        platform=SteamGuard.Read();
        monitorSession=Launcher.Pending(m.Root);
        seenLauncher=DateTime.UtcNow;
        monitor.Tick+=(sender,e)=>Safe(CheckSession);
        monitor.Start();
        Closing+=(sender,e)=>{
            if(busy){e.Cancel=true;return;}
            if(Launcher.Pending(m.Root)){
                if(LocalBusy()){
                    e.Cancel=true;WindowState=WindowState.Minimized;
                    if(!closingAsked)MessageBox.Show("本地库存会话中，面板将保留到游戏退出以还原启动项。","Bot Improver");
                    closingAsked=true;return;
                }
                try{Launcher.Undo(m.Root);}
                catch(Exception ex){e.Cancel=true;MessageBox.Show(ex.Message);return;}
            }
            monitor.Stop();
        };
    }
    void CheckSession(){
        if(busy)return;
        var now=SteamGuard.Read();
        bool changed=platform.State!=now.State;
        platform=now;
        if(monitorSession){
            if(LocalBusy()){seenLauncher=DateTime.UtcNow;return;}
            if((DateTime.UtcNow-seenLauncher).TotalSeconds<8)return;
            monitorSession=false;closingAsked=false;
            Launcher.Undo(m.Root);
            WindowState=WindowState.Normal;
            Redraw("已撤回 7Launcher 临时参数。可在顶部检查 Steam。");
            if(platform.Exe!=null&&(platform.State==PlatformState.Conflict||platform.PID==0))PlatformDialog();
            return;
        }
        if(changed)Redraw(now.State==PlatformState.Conflict?"检测到 Steam 路径异常，点顶部按钮检查。":null);
    }
    void PlatformDialog(){
        if(busy)return;
        platform=SteamGuard.Read();
        string details=platform.Label+"\n系统进程  "+platform.PID+"     登记进程  "+platform.Registered+
            "\n32 位  "+(String.IsNullOrEmpty(platform.Client)?"未登记":platform.Client)+
            "\n64 位  "+(String.IsNullOrEmpty(platform.Client64)?"未登记":platform.Client64)+"\n\n";
        if(LocalBusy()||OtherGames()||platform.App!=0){MessageBox.Show(this,details+"先退出游戏和 7Launcher，再操作 Steam。","Steam 检查");return;}
        if(platform.Exe==null||platform.State==PlatformState.Unknown){MessageBox.Show(this,details+"未确认官方安装路径。请从原有快捷方式启动 Steam。","Steam 检查");return;}
        if(platform.State==PlatformState.Ready){
            MessageBox.Show(this,details+"路径和进程一致。若要使用 7Launcher 库存，请选对应模式后点启动。","Steam 检查");return;
        }
        bool restart=platform.PID>0;
        if(Ask(details+(restart?"正常退出并重开 Steam？这会暂停下载。":"打开官方 Steam 并复查客户端路径？")+"\n"+platform.Exe+"\n不会手改注册表或强制结束进程。"))ChangeSteam(restart,true,false);
    }
    async void ChangeSteam(bool stop,bool reopen,bool play){
        if(busy)return;
        busy=true;page.IsEnabled=false;
        try{
            if(stop){
                Redraw("正在等待 Steam 正常退出，超时将取消。");
                SteamGuard.Request(true);
                for(int i=0;i<45 && SteamGuard.Running("steam");i++)await Task.Delay(1000);
                if(SteamGuard.Running("steam"))throw new InvalidOperationException("Steam 尚未退出。未强制结束进程，请检查后再试。");
            }
            if(reopen){
                SteamGuard.Request(false);
                Redraw("正在等待 Steam 恢复运行信息…");
                for(int i=0;i<75;i++){
                    await Task.Delay(1000);platform=SteamGuard.Read();
                    if(platform.State==PlatformState.Ready)break;
                }
                Redraw(platform.State==PlatformState.Ready?"Steam 进程和两个客户端路径已复核。":"Steam 可能仍在更新，请稍后点击顶部按钮复查。");
            }
            if(play){platform=SteamGuard.Read();Apply(true,true);}
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Steam 检查");}
        finally{busy=false;page.IsEnabled=true;}
    }
    bool LaunchAllowed(){
        if(LocalBusy()||OtherGames())throw new InvalidOperationException("请先退出游戏和 7Launcher。");
        platform=SteamGuard.Read();
        if(platform.App!=0)throw new InvalidOperationException("Steam 仍在运行游戏，请稍后再试。");
        if(m.Enhance&&!Install.SupportsEnhanced(m.Root))throw new InvalidOperationException("当前目录没有可用的 SourceMod。请先关闭增强。");
        if(m.ViaLauncher&&Launcher.Available(m.Root)){
            if(SteamGuard.Running("steam")){
                if(!busy&&Ask("本地库存要通过 7Launcher 启动。它可能改写 Steam 的客户端路径。\n\n是否先正常退出 Steam，再打开 7Launcher？下载会暂停。比赛结束后可确认重新打开 Steam。"))
                    ChangeSteam(true,false,true);
                return false;
            }
        }else if(platform.State==PlatformState.Conflict){
            PlatformDialog();return false;
        }
        return true;
    }
    void StartGame(Plan plan) {
        bool local=m.ViaLauncher&&Launcher.Available(m.Root);
        if(local){
            if(SteamGuard.Running("steam"))throw new InvalidOperationException("Steam 已重新启动，已取消本地启动。");
            Launcher.Stage(m.Root,plan.Args);
        }
        try{
            var app=System.IO.Path.Combine(m.Root,local?"Run_CS2.exe":"csgo.exe");
            Process.Start(new ProcessStartInfo(app,local?"":plan.Args){UseShellExecute=local,WorkingDirectory=m.Root});
        }catch{if(local)Launcher.Undo(m.Root);throw;}
        if(local){monitorSession=true;seenLauncher=DateTime.UtcNow.AddSeconds(12);}
        WindowState=WindowState.Minimized;
    }
}
}
