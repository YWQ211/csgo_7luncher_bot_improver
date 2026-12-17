using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace BI {
public partial class UI {
    // Spectators have money below the radar and equipment rows from mid-screen down.
    internal static Rect RailBounds(int width,int height,bool watch){
        double scale=Math.Min(width/(watch?1150.0:1570.0),height/900.0);
        int w=(int)((watch?258:169)*scale),h=(int)((watch?98:228)*scale);
        return new Rect(8,watch?(int)(height*.378):(height-h)/2,w,h);
    }
    class RosterOverlay {
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X,Y; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr win,out uint pid);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr win,out RECT rc);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr win,ref POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr win,int idx);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr win,int idx,int val);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr win,IntPtr order,int x,int y,int w,int h,uint options);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr handle,uint flags,StringBuilder text,ref int length);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        // 7Launcher can run at higher integrity. Query only the path, never process memory.
        static bool MatchesGame(uint pid,string exe){
            if(pid==0)return false;
            using(var process=Process.GetProcessById((int)pid))
                if(!process.ProcessName.Equals("csgo",StringComparison.OrdinalIgnoreCase))return false;
            var handle=OpenProcess(0x1000,false,pid);
            if(handle==IntPtr.Zero)return false;
            try{
                int size=4096;var buffer=new StringBuilder(size);
                return QueryFullProcessImageName(handle,0,buffer,ref size)&&String.Equals(exe,buffer.ToString(),StringComparison.OrdinalIgnoreCase);
            }finally{CloseHandle(handle);}
        }
        DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
        Window[] windows=new Window[2];
        uint cachedPid;
        bool matches,watch;
        string exe;
        public int Mode;
        public RosterOverlay(){timer.Tick+=(sender,e)=>Tick();}
        static Canvas SpectatorRail(Team team,int side) {
            var rail=Sheet(258,98);rail.Background=Brushes.Transparent;
            var bg=Box(rail,0,0,258,98,"#F213181F",9,"#393F46");
            Txt(bg,team.Tag,11,8,14,side==0?Blue:Gold,true,77,TextAlignment.Left,true);
            Txt(bg,team.Event.Substring(0,4),86,10,11,Dim,false,32,TextAlignment.Right,true);
            for(int i=0;i<5;i++){
                int x=i<2?10:136, y=8+(i<2?i+1:i-2)*30;
                Logo(bg,team,x,y,20);
                Txt(bg,team.Players[i],x+26,y,14,White,true,87,TextAlignment.Left,true);
            }
            return rail;
        }
        public static Canvas Rail(Match m,int side) {
            var team=side==0?m.A:m.B;
            if(m.Watch)return SpectatorRail(team,side);
            var rail=Sheet(169,228);rail.Background=Brushes.Transparent;
            var bg=Box(rail,0,0,169,228,"#F213181F",9,"#393F46");
            Txt(bg,team.Tag,12,8,15,side==0?Blue:Gold,true,83,TextAlignment.Left,true);
            Txt(bg,team.Event.Substring(0,4),105,10,12,Dim,false,49,TextAlignment.Right,true);
            Rule(bg,11,34,144);
            for(int i=0;i<5;i++){
                bool mine=!m.Watch&&m.Side==side&&m.Slot==i;
                Logo(bg,team,11,45+i*36,21);
                Txt(bg,mine?"你  ·  "+team.Players[i]:team.Players[i],40,45+i*36,14,mine?Lime:White,true,120,TextAlignment.Left,!mine);
            }
            return rail;
        }
        public void Resume(string root) {
            Clear();
            var p=Path.Combine(root,"BI-Panel-Backup","lineup.xml");
            if(!File.Exists(p))return;
            var s=Match.Load(p);Mode=s.Overlay;watch=s.Watch;exe=Path.Combine(root,"csgo.exe");
            for(int i=0;i<2;i++){
                var canvas=Rail(s,i);
                var win=new Window{AllowsTransparency=true, WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                    ShowActivated=false,ShowInTaskbar=false,Topmost=true,IsHitTestVisible=false,Background=Brushes.Transparent,
                    Content=new Viewbox{Child=canvas},Width=canvas.Width,Height=canvas.Height};
                win.SourceInitialized+=(sender,e)=>{
                    var handle=new WindowInteropHelper(win).Handle;
                    SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x20|0x08000000|0x80);
                };
                windows[i]=win;
            }
            timer.Start();
        }
        void Hide() { foreach(var w in windows)if(w!=null&&w.IsVisible)w.Hide(); }
        public void Clear(){
            timer.Stop();cachedPid=0;matches=false;
            for(int i=0;i<2;i++){if(windows[i]!=null)windows[i].Close();windows[i]=null;}
        }
        public void Stop()=>Clear();
        void Tick() {
            if(Mode==0){Hide();return;}
            var hwnd=GetForegroundWindow();
            uint pid;GetWindowThreadProcessId(hwnd,out pid);
            if(pid!=cachedPid) {
                matches=false;cachedPid=pid;
                try {
                    matches=MatchesGame(pid,exe);
                } catch { matches=false; }
            }
            // Test only Tab, only for the selected foreground CS:GO. Never capture or send input.
            if(!matches||(Mode==1&&(GetAsyncKeyState(9)&0x8000)==0)){Hide();return;}
            RECT r;POINT p=new POINT();
            if(!GetClientRect(hwnd,out r)||!ClientToScreen(hwnd,ref p)||r.Right<640||r.Bottom<420){Hide();return;}
            var bounds=RailBounds(r.Right,r.Bottom,watch);
            int width=(int)bounds.Width,height=(int)bounds.Height;
            for(int i=0;i<2;i++){
                var w=windows[i];if(!w.IsVisible)w.Show();
                SetWindowPos(new WindowInteropHelper(w).Handle,new IntPtr(-1),p.X+(i==0?8:r.Right-width-8),p.Y+(int)bounds.Top,width,height,0x10);
            }
        }
    }
}
}
