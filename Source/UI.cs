using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Diagnostics;
using System.Reflection;
using IOPath=System.IO.Path;
using Dialog=System.Windows.Forms;

[assembly:AssemblyTitle("CS:GO Bot Improver Panel")]
[assembly:AssemblyVersion("0.3.0.0")]
namespace BI {
public partial class UI : Window {
    const string Bg="#101317", Card="#1A1F26", Soft="#232A32", Line="#303741", Dim="#97A4B4", White="#F0F4FA", Lime="#B8F568", Ink="#162010", Blue="#80C5FC", Gold="#F4BD72";
    static string Base=>AppDomain.CurrentDomain.BaseDirectory;
    static string Pref=>IOPath.Combine(Base,"Panel.settings.xml");
    static readonly FontFamily CN=new FontFamily("Microsoft YaHei UI");
    static readonly FontFamily Latin=new FontFamily("Segoe UI");
    static Brush C(string color)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    static ControlTemplate ClickStyle() {
        var root=new FrameworkElementFactory(typeof(Border));
        root.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        root.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var template=new ControlTemplate(typeof(Button)){VisualTree=root};
        var trigger=new Trigger {Property=UIElement.IsMouseOverProperty,Value=true};
        trigger.Setters.Add(new Setter(UIElement.OpacityProperty,0.78));template.Triggers.Add(trigger);
        return template;
    }
    static readonly ControlTemplate clickable=ClickStyle();
    static T Put<T>(Canvas host,T obj,double x,double y) where T:FrameworkElement {
        Canvas.SetLeft(obj,x); Canvas.SetTop(obj,y);host.Children.Add(obj);return obj;
    }
    static Canvas Box(Canvas host,double x,double y,double w,double h,string bg,double r=10,string stroke=null) {
        var canvas=new Canvas{Width=w,Height=h};
        Put(host,new Border {Width=w,Height=h,CornerRadius=new CornerRadius(r),Background=C(bg),
            BorderThickness=new Thickness(stroke==null?0:1),BorderBrush=stroke==null?null:C(stroke), Child=canvas},x,y);
        return canvas;
    }
    static TextBlock Txt(Canvas h,string val,double x,double y,double size,string color=White,bool bold=false,double width=0,
                         TextAlignment align=TextAlignment.Left,bool latin=false) {
        var t=new TextBlock{Text=val,FontFamily=latin?Latin:CN,FontSize=size,Foreground=C(color),
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextAlignment=align,TextTrimming=TextTrimming.CharacterEllipsis};
        if(width>0)t.Width=width;
        return Put(h,t,x,y);
    }
    new static void Icon(Canvas p,string glyph,double x,double y,double size=16,string color=White) {
        Txt(p,glyph,x,y,size,color).FontFamily=new FontFamily("Segoe MDL2 Assets");
    }
    static void Logo(Canvas p,Team t,double x,double y,double side,double opacity=1) {
        Put(p,new Image{Source=Art.Logo(t),Stretch=Stretch.Uniform,Width=side,Height=side,Opacity=opacity},x,y);
    }
    static Canvas Hit(Canvas host,double x,double y,double w,double h,Action action,string hint,string bg=null,string stroke=null,double radius=8) {
        var b=new Button {Template=clickable, Width=w,Height=h, Cursor=Cursors.Hand,ToolTip=hint,Focusable=true};
        System.Windows.Automation.AutomationProperties.SetName(b,hint);
        var body=new Canvas {Width=w,Height=h,Background=Brushes.Transparent};
        b.Content=body;
        b.Click+=(s,e)=>Safe(action);
        Put(host,b,x,y);
        return bg==null?body:Box(body,0,0,w,h,bg,radius,stroke);
    }
    static void Safe(Action action) {
        try {action();}catch(Exception e) {MessageBox.Show(e.Message,"Bot Improver",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    static void LabelBtn(Canvas h,double x,double y,double w,double height,string val,Action click,bool primary=false,string hint=null) {
        var b=Hit(h,x,y,w,height,click,hint??val,primary?Lime:Soft,primary?null:Line);
        Txt(b,val,0,(height-22)/2,14,primary?Ink:White,true,w,TextAlignment.Center);
    }
    static void Pill(Canvas h,string val,double x,double y,double width,string bg,string fg) {
        var p=Box(h,x,y,width,24,bg,5);
        Txt(p,val,0,3,12,fg,true,width,TextAlignment.Center);
    }
    static void Rule(Canvas p,double x,double y,double w) {Put(p,new Rectangle{Width=w,Height=1,Fill=C(Line)},x,y);}
    static void Configure(Window w,string caption,Canvas root) {
        w.Title=caption;w.Background=C(Bg);w.FontFamily=CN;
        w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var area=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min((area.Width-40)/root.Width,(area.Height-65)/root.Height));
        w.Width=root.Width*scale+16;w.Height=root.Height*scale+39;
        w.MinWidth=Math.Min(w.Width,790);w.MinHeight=Math.Min(w.Height,538);
        w.Content=new Viewbox{Stretch=Stretch.Uniform,Child=root};
        w.UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
        w.SourceInitialized+=(s,e)=>DarkFrame(w);
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr win,int attr,ref int value,int size);
    static void DarkFrame(Window window) {
        var hwnd=new WindowInteropHelper(window).Handle;
        int on=1;DwmSetWindowAttribute(hwnd,20,ref on,4);
    }
    Match m;
    Canvas page=new Canvas{Width=1120,Height=760,Background=C(Bg)};
    string note="";
    RosterOverlay overlay;
    readonly bool testing;
    public UI(bool test=false) {
        testing=test;
        m=new Match();
        if(!test && File.Exists(Pref)) {
            try{m=Match.Load(Pref);}catch{note="上次保存的方案无法读取，已载入默认阵容。";}
        }
        Configure(this,"CS:GO Bot Improver   ·   职业对战",page);
        if(!test) {
            overlay=new RosterOverlay();
            if(Install.Active(m.Root))overlay.Resume(m.Root);
            StartPlatformMonitor();
            Closed+=(s,e)=>{overlay.Stop(); Safe(()=>m.Save(Pref));};
        }
        Redraw();
    }
    void Redraw(string message=null) {
        note=message??"";
        var v=page;v.Children.Clear();
        var bar=Box(v,0,0,1120,68,"#15191F",0);
        for(int i=0;i<3;i++) {
            var mark=new Polygon{Fill=C(i==2?"#719A42":Lime),Points=new PointCollection{new Point(0,25),new Point(10,0),new Point(17,0),new Point(7,25)}};
            Put(bar,mark,36+i*11,22);
        }
        var brand=Txt(bar,"BOT IMPROVER",87,18,22,White,true,193,TextAlignment.Left,true);
        brand.FontStyle=FontStyles.Italic;brand.FontWeight=FontWeights.Black;
        Txt(bar,"CS:GO  /  0.3.0",272,25,13,Dim,true,128,TextAlignment.Left,true);
        LabelBtn(bar,401,14,136,40,testing?"检查 Steam":platform.Label,PlatformDialog,false,"Steam 检查与恢复");
        var load=Hit(bar,550,14,127,40,Import,"载入已保存的对战方案",Soft);
        Icon(load,"\uE8E5",17,12,16);
        Txt(load,"载入方案",42,9,14,White,true);
        bool ok=Install.Valid(m.Root),active=Install.Active(m.Root);
        var game=Hit(bar,690,14,278,40,ChooseGame,ok?m.Root:"选择旧版 csgo.exe",Soft);
        Box(game,16,16,8,8,ok?Lime:Gold,4);
        Txt(game,ok?(active?"已应用方案":"已连接旧版 CS:GO"):"未选择游戏",34,10,13,ok?Lime:Gold,true);
        Txt(game,"游戏目录",183,10,13);
        Icon(game,"\uE8B7",245,12,16);
        var set=Hit(bar,980,14,104,40,Settings,"比赛与显示设置",Soft);
        Icon(set,"\uE713",17,12,16);
        Txt(set,"设置",43,9,14,White,true);
        Rule(v,0,67,1120);
        Txt(v,"职业对战",36,87,28,White,true);
        Txt(v,m.Watch?"每次进图都请点选边页右下角的「观察」，两队各 5 人。":"点击任一选手，替他上场。",176,102,14,Dim);
        var mode=Box(v,774,85,310,46,"#222830",9);
        for(int i=0;i<2;i++){
            bool watch=i==1, sel=m.Watch==watch;
            var seg=Hit(mode,4+i*151,4,151,38,()=>{m.Watch=watch;Redraw();},watch?"十名 Bot 对战":"一名玩家与九名 Bot",sel?Lime:null);
            Icon(seg,watch?"\uE7B3":"\uE77B",27,11,16,sel?Ink:Dim);
            Txt(seg,watch?"仅观战":"替补上场",51,8,14,sel?Ink:Dim,true);
        }
        DrawTeam(v,0,36);DrawTeam(v,1,575);
        var sw=Hit(v,539,182,42,42,()=>{m.Swap();Redraw();},"交换开局阵营",Soft,"#47515B",21);
        Icon(sw,"\uE8AB",11,11,18);
        string[] labels={"对战地图","Bot 难度","回合上限","逐人队徽"};
        string mapEn=m.Map.Substring(3);
        string[] values={Data.MapNames[Array.IndexOf(Data.Maps,m.Map)]+"  /  "+char.ToUpper(mapEn[0])+mapEn.Substring(1),
            Data.Levels[m.Level]+"   "+(m.Level+1)+" / 4",m.Rounds+" 回合    MR"+(m.Rounds/2),new[]{"关闭","按住 Tab 显示","始终显示"}[m.Overlay]};
        int[] widths={311,219,225,251}; double xx=36;
        for(int i=0;i<4;i++){
            int idx=i;
            var item=Hit(v,xx,565,widths[i],74,()=>Options(idx),labels[i],Card,Line,10);
            Txt(item,labels[i],18,10,12,Dim);
            Txt(item,values[i],18,34,16,White,true,widths[i]-48);
            Icon(item,"\uE70D",widths[i]-35,31,13,Dim);xx+=widths[i]+14;
        }
        Rule(v,36,663,1048);
        Txt(v,m.Watch?"观战  ·  10 名 Bot  ·  进图请点「观察」":$"你将替补 {m.Own.Players[m.Slot]}   /   {(m.Side==0?"CT":"T")} 方   ·   9 名 Bot",36,685,16,White,true,490);
        bool local=m.ViaLauncher&&Launcher.Available(m.Root);
        string info=$"冻结 {m.Freeze} 秒   /   购买 {m.BuyTime} 秒   ·   竞技经济   ·   "+(m.Enhance&&m.Nades?"协同道具":m.Nades?"原生道具":"禁用道具");
        Txt(v,note!=""?note:info,36,714,13,note!=""?Lime:Dim,false,525);
        LabelBtn(v,574,689,116,46,"恢复原版",Restore);
        LabelBtn(v,702,689,123,46,"导出方案",Export);
        var go=Hit(v,837,689,247,46,()=>Apply(true),"备份游戏配置并启动离线竞技模式",Lime);
        Icon(go,"\uE768",25,14,17,Ink);Txt(go,local?(m.MenuFirst?"7Launcher  ·  先配装":"应用并打开 7Launcher"):"应用并启动游戏",54,11,16,Ink,true);
    }
    void DrawTeam(Canvas host,int side,int left) {
        Team t=side==0?m.A:m.B;
        bool ct=side==0, mine=!m.Watch&&m.Side==side;
        string accent=ct?Blue:Gold;
        var card=Box(host,left,151,509,394,Card,13,Line);
        var head=Hit(card,1,1,505,100,()=>Pick(side),"选择战队和年份");
        var band=Box(head,0,0,505,100,ct?"#203244":"#382E24",11);
        band.Clip=new RectangleGeometry(new Rect(0,0,505,100),10,10);
        Logo(band,t,304,-52,202,0.09);
        Logo(band,t,22,21,59);
        Txt(band,t.Name,99,14,24,White,true,227,TextAlignment.Left,true);
        Txt(band,t.Era+"   /   "+t.Event+(m.Edits.Any(ed=>ed.Key==t.Key)?"  ·  已编辑":""),100,55,13,accent,false,235);
        Pill(band,ct?"CT  防守":"T  进攻",341,19,80,ct?"#263F56":"#4B3C2C",accent);
        Txt(band,m.Watch?(ct?"左队":"右队"):mine?"我的队伍":"对手",340,54,13,White,true,82,TextAlignment.Center);
        Icon(band,"\uE70D",454,43,15,White);
        for(int i=0;i<5;i++) {
            int seat=i;bool chosen=mine&&i==m.Slot;
            var row=m.Watch?Box(card,12,111+i*47,483,44,Card,7):
                Hit(card,12,111+i*47,483,44,()=>{m.Side=side;m.Slot=seat;Redraw();},"替换 "+t.Players[i],chosen?"#273925":Card,chosen?"#5D8140":null,7);
            Txt(row,"0"+(i+1),12,13,12,Dim,false,28,TextAlignment.Left,true);
            Logo(row,t,47,10,24);
            Txt(row,t.Players[i],88,9,17,chosen?Lime:White,true,205,TextAlignment.Left,true);
            Txt(row,t.Roles[i],287,12,13,Dim,false,65,TextAlignment.Center);
            if(chosen) { Icon(row,"\uE73E",371,14,15,Lime);Txt(row,"我的席位",395,11,13,Lime,true); }
            else if(m.Watch)Txt(row,"BOT",413,12,13,Dim,true,44,TextAlignment.Right,true);
            else Put(row,new System.Windows.Shapes.Ellipse{Width=15,Height=15,Stroke=C("#637181"),StrokeThickness=1.5},435,15);
        }
        Rule(card,20,350,467);
        var edit=Hit(card,14,353,132,37,()=>Edit(side),"编辑本队五人名单");
        Icon(edit,"\uE70F",13,11,14,Dim);Txt(edit,"编辑名单",36,8,13,Dim);
        var choose=Hit(card,362,353,129,37,()=>Pick(side),"更换战队");
        Txt(choose,"更换战队",32,8,13,accent,true); Icon(choose,"\uE72A",100,11,14,accent);
    }

    Window DialogBox(string title,Canvas v) {
        var w=new Window{Owner=this,ShowInTaskbar=false};
        Configure(w,title,v);w.WindowStartupLocation=WindowStartupLocation.CenterOwner;
        w.MinHeight=0;w.MinWidth=0;
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};
        return w;
    }
    static Canvas Sheet(int w,int h)=>new Canvas{Width=w,Height=h,Background=C(Bg)};
    void Pick(int side) {
        var v=Sheet(810,608);
        var w=DialogBox("选择阵容",v);
        PickContent(v,w,side,0);
        w.ShowDialog();
    }
    void PickContent(Canvas v,Window win,int side,int era) {
        v.Children.Clear();
        Txt(v,"选择"+(side==0?" CT ":" T ")+"战队",24,18,23,White,true);
        Txt(v,"按赛事年份选择，支持跨时期对战",24,58,13,Dim);
        for(int i=0;i<3;i++) {
            var idx=i;
            LabelBtn(v,405+125*i,26,116,39,new[]{"全部","CS:GO","CS2"}[i],()=>PickContent(v,win,side,idx),era==i);
        }
        var list=Sheet(736,490);list.Background=C(Bg);
        var scroll=new ScrollViewer{Width=764,Height=489,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=list};
        Put(v,scroll,24,97);
        var count=0;
        foreach(var t in Data.All.Where(p=>era==0||p.Era==(era==1?"CS:GO":"CS2"))) {
            var team=m.Get(t.Key);
            bool disabled=team.Tag==(side==0?m.B:m.A).Tag;
            bool selected=team.Key==(side==0?m.Left:m.Right);
            string hint=string.Join("  /  ",team.Players);
            var tile=Hit(list,371*(count%2),78*(count/2),360,69,()=>{
                if(disabled) return;
                if(side==0)m.Left=team.Key;else m.Right=team.Key;
                win.Close();Redraw();
            },disabled?"另一侧已选这支俱乐部":hint,selected?"#253625":Card,selected?"#6C944B":Line);
            Logo(tile,team,14,14,39);
            Txt(tile,team.Name,67,9,16,White,true,159,TextAlignment.Left,true);
            Txt(tile,team.Event,214,11,12,team.Era=="CS2"?Gold:Blue,false,130,TextAlignment.Right);
            Txt(tile,hint,67,38,11.5,Dim,false,281,TextAlignment.Left,true);
            if(disabled)tile.Opacity=.36;
            count++;
        }
        list.Height=((count+1)/2)*78;
    }
    void Edit(int side) {
        var t=side==0?m.A:m.B;
        var v=Sheet(494,484);
        var w=DialogBox("编辑阵容",v);
        Logo(v,t,24,19,42);
        Txt(v,t.Name,82,14,21,White,true);
        Txt(v,t.Event+"   ·   角色为游戏内倾向",83,46,13,Dim);
        var inputs=new List<TextBox>();
        for(int i=0;i<5;i++){
            Txt(v,t.Roles[i],37,101+i*53,15,Dim);
            var field=Put(v,new TextBox {Width=333,Height=39,Padding=new Thickness(10,6,7,2),Text=t.Players[i],
                FontFamily=Latin,FontSize=16,Background=C(Soft),Foreground=C(White),CaretBrush=C(Lime),BorderBrush=C(Line),MaxLength=16},128,94+i*53);
            inputs.Add(field);
        }
        Txt(v,"支持英文字母、数字、点、横线和下划线，最长 16 位。",28,370,13,Dim);
        LabelBtn(v,27,413,157,43,"恢复预设名单",()=>{
            var source=Data.All.First(x=>x.Key==t.Key);
            for(int i=0;i<5;i++)inputs[i].Text=source.Players[i];
        });
        LabelBtn(v,314,413,149,43,"保存名单",()=>{
            m.Edit(side,inputs.Select(b=>b.Text.Trim()).ToArray());w.Close();Redraw();
        },true);
        w.ShowDialog();
    }
    void Options(int idx) {
        string[][] choices={Data.MapNames.Select((n,i)=>n+"    "+Data.Maps[i]).ToArray(),Data.Levels,
            new[]{"12 回合   /   MR6","24 回合   /   MR12","30 回合   /   MR15"},
            new[]{"关闭逐人队徽栏","按住 Tab 显示","始终显示队徽栏"}};
        int[] rounds={12,24,30};
        int selected=new[]{Array.IndexOf(Data.Maps,m.Map),m.Level,Array.IndexOf(rounds,m.Rounds),m.Overlay}[idx];
        string[] titles={"对战地图","Bot 难度","回合上限","逐人队徽"};
        var v=Sheet(448,choices[idx].Length*47+130);
        var w=DialogBox(titles[idx],v);
        Txt(v,titles[idx],25,14,22,White,true);
        Txt(v,new[]{"须已安装所选地图。","两侧使用同一难度，切换后需重新开局。","开局阵营在半场后互换。","窗口或无边框模式下显示，游戏时请保留面板。"}[idx],25,53,13,Dim);
        for(int i=0;i<choices[idx].Length;i++) {
            var j=i;
            LabelBtn(v,24,91+i*47,400,40,choices[idx][i],()=>{
                if(idx==0)m.Map=Data.Maps[j];if(idx==1)m.Level=j;if(idx==2)m.Rounds=rounds[j];
                if(idx==3){m.Overlay=j;if(j!=0)m.NoBorder=true;if(overlay!=null)overlay.Mode=j;}
                w.Close();Redraw();
            },selected==i);
        }
        w.ShowDialog();
    }
    void Settings() {
        var v=Sheet(686,670);
        var w=DialogBox("比赛与显示设置",v);
        Txt(v,"比赛与显示设置",26,18,22,White,true);
        int freeze=m.Freeze,buy=m.BuyTime;
        bool nade=m.Nades,ot=m.Overtime,nb=m.NoBorder,enhance=m.Enhance,via=m.ViaLauncher,menu=m.MenuFirst;
        bool local=Launcher.Available(m.Root),supported=Install.SupportsEnhanced(m.Root);
        int[] freezes={3,7,15,20,25,30,45},buys={20,30,45,60,90};
        Action draw=null;
        draw=()=>{
            while(v.Children.Count>1)v.Children.RemoveAt(1);
            string[] captions={"启动方式","每回合冻结时间","购买时间","Bot 投掷物","增强模块","平局加时","无边框窗口"};
            string[] notes={"本地皮肤需从 7Launcher 启动。","双方在出生点准备，建议 25 秒。","只在购买区内生效，建议 45 秒。","增强后按余款补道具，接敌后判断投掷。",supported?"已发现框架目录，实际加载以对局日志为准。":"未检测到框架，基础模式沿用游戏 AI。","平局后继续争胜。","开启后可使用逐人队徽栏。"};
            string[] values={via&&local?(menu?"7Launcher  ·  先到主菜单":"7Launcher  ·  直接进图"):"直接启动 CS:GO",freeze+" 秒",buy+" 秒",nade?(enhance?"团队协作":"原生投掷"):"禁用",enhance?"开启  ·  SourceMod":"关闭",ot?"开启":"关闭",nb?"开启":"沿用游戏设置"};
            for(int i=0;i<captions.Length;i++){
                int k=i,y=69+i*63;
                Txt(v,captions[i],28,y,15,White,true);
                Txt(v,notes[i],28,y+22,12,Dim,false,390);
                LabelBtn(v,414,y,243,41,values[i],()=>{
                    if(k==0){
                        if(!local){MessageBox.Show(w,"请先选择含 Run_CS2.exe 的旧版游戏目录。");return;}
                        if(!via){via=true;menu=false;}else if(!menu)menu=true;else{via=false;menu=false;}
                    }
                    if(k==1){freeze=freezes[(Array.IndexOf(freezes,freeze)+1)%freezes.Length];buy=Math.Max(freeze,buy);}
                    if(k==2){do{buy=buys[(Array.IndexOf(buys,buy)+1)%buys.Length];}while(buy<freeze);}
                    if(k==3)nade=!nade;
                    if(k==4){
                        if(!enhance&&!supported){MessageBox.Show(w,"未检测到 SourceMod，请先安装旧版 CS:GO 框架。");return;}
                        enhance=!enhance;
                    }
                    if(k==5)ot=!ot;if(k==6)nb=!nb;
                    draw();
                },k==4&&enhance);
            }
            Rule(v,27,512,628);
            Txt(v,"双方均使用竞技经济    $800 开局   /   $16,000 上限   /   不免费发甲和拆弹器",27,530,14,White,true);
            Txt(v,Install.Valid(m.Root)?m.Root:"尚未选择 csgo.exe",27,559,13,Dim,false,620);
            Action save=()=>{m.Freeze=freeze;m.BuyTime=buy;m.Nades=nade;m.Overtime=ot;m.NoBorder=nb;m.Enhance=enhance;m.ViaLauncher=via;m.MenuFirst=via&&menu&&local;w.Close();Redraw();};
            LabelBtn(v,27,600,190,44,"仅应用，不启动",()=>{save();Apply(false);});
            LabelBtn(v,493,600,163,44,"完成",save,true);
        };
        draw();w.ShowDialog();
    }
    void ChooseGame() {
        if(Launcher.Pending(m.Root))throw new InvalidOperationException("请先结束当前 7Launcher 会话。");
        var d=new Microsoft.Win32.OpenFileDialog{Title="请选择旧版 CS:GO 根目录下的 csgo.exe", Filter="旧版 CS:GO|csgo.exe",CheckFileExists=true};
        if(d.ShowDialog(this)!=true)return;
        var root=IOPath.GetDirectoryName(d.FileName);
        if(!Install.Valid(root))throw new InvalidOperationException("未找到 csgo\\gameinfo.txt，请选择旧版 CS:GO。");
        m.Root=root;Redraw("已选择 "+root);
        if(Install.Active(root))overlay.Resume(root);
    }
    void Restore() {
        if(!Install.Valid(m.Root)){ChooseGame();if(!Install.Valid(m.Root))return;}
        if(!Install.Active(m.Root)){Redraw("未发现本面板的安装记录，游戏文件未改动。");return;}
        if(MessageBox.Show(this,"退出 CS:GO 后还原面板改动的文件？备份将保留。","恢复原版",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        Install.Restore(m.Root);overlay.Clear();Redraw("已还原游戏文件，面板里的名单与选择保留。");
    }
    void Export() {
        using(var d=new Dialog.FolderBrowserDialog{Description="选择保存位置，程序会创建独立的对战方案文件夹"}) {
            if(d.ShowDialog()!=Dialog.DialogResult.OK)return;
            string dst=IOPath.Combine(d.SelectedPath,"BI-"+m.A.Tag+"-"+m.B.Tag+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Install.Export(dst,m.Create());m.ExportPreset(IOPath.Combine(dst,"对战方案.xml"));m.Save(Pref);
            Redraw("方案已导出。");MessageBox.Show(this,dst,"已保存对战方案");
        }
    }
    void Import() {
        var d=new Microsoft.Win32.OpenFileDialog{Title="载入对战方案",Filter="对战方案文件|*.xml",CheckFileExists=true};
        var presets=IOPath.Combine(Base,"预设方案");
        if(Directory.Exists(presets))d.InitialDirectory=presets;
        if(d.ShowDialog(this)!=true)return;
        var imported=Match.ImportPreset(d.FileName,m.Root);
        imported.ViaLauncher=m.ViaLauncher;imported.MenuFirst=m.MenuFirst;imported.Enhance=m.Enhance;
        m=imported;
        Redraw("已载入方案。点击应用后才会更新游戏文件。");
    }
    void Apply(bool launch,bool confirmed=false) {
        if(!Install.Valid(m.Root)){ ChooseGame(); if(!Install.Valid(m.Root))return; }
        var plan=m.Create();
        if(!confirmed && !Install.Active(m.Root) && MessageBox.Show(this,"在下列目录备份并部署离线对战配置？\n"+m.Root+
            "\n\n将备份并更新 Bot 档案、竞技配置、两枚补充队徽和简体中文 Bot 姓名格式。"+(m.Enhance?"已选两个 SourceMod 插件。":"")+"恢复原版可撤销。\n仅供离线使用。","首次应用",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        if(launch&&!LaunchAllowed())return;
        Install.Apply(m.Root,plan);m.Save(Pref);
        m.Save(IOPath.Combine(m.Root,"BI-Panel-Backup","lineup.xml"));overlay.Resume(m.Root);
        Redraw("已应用方案。如游戏未打开，可从 7Launcher 进入离线竞技。");
        if(launch) {
            StartGame(plan);
        }
    }
    static void Render(Canvas canvas,string path) {
        var size=new Size(canvas.Width,canvas.Height);
        canvas.Measure(size);canvas.Arrange(new Rect(size));canvas.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
        bmp.Render(canvas);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var s=File.Create(path))png.Save(s);
    }
    static Button FindButton(DependencyObject obj,string hint) {
        if(obj is Button btn && (string)btn.ToolTip==hint)return btn;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++) {
            var result=FindButton(VisualTreeHelper.GetChild(obj,i),hint);
            if(result!=null)return result;
        }
        return null;
    }
    public static void Snapshots(string dir) {
        var app=new Application();var ui=new UI(true);
        Render(ui.page,IOPath.Combine(dir,"面板预览.png"));
        void Click(string hint) {
            ui.page.Measure(new Size(1120,760));ui.page.Arrange(new Rect(0,0,1120,760));ui.page.UpdateLayout();
            var btn=FindButton(ui.page,hint);
            if(btn==null)throw new Exception("Missing control "+hint);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Click("替换 NiKo");
        if(ui.m.Side!=1||ui.m.Slot!=1||ui.m.Create().Db.Contains("G2.NiKo"))throw new Exception("Seat click");
        Click("交换开局阵营");
        if(ui.m.Side!=0||ui.m.Own.Tag!="G2")throw new Exception("Swap click");
        Click("交换开局阵营");
        Click("十名 Bot 对战");
        if(!ui.m.Watch||!ui.m.Create().Db.Contains("G2.NiKo"))throw new Exception("Watch click");
        ui.m.Right="spir24";ui.m.Map="de_dust2";ui.m.Overlay=2;ui.m.Level=3;ui.Redraw();
        Render(ui.page,IOPath.Combine(dir,"观战预览.png"));
        var picker=Sheet(810,608);ui.PickContent(picker,null,0,2);
        Render(picker,IOPath.Combine(dir,"选择阵容.png"));
        Render(RosterOverlay.Rail(ui.m,0),IOPath.Combine(dir,"队徽边栏.png"));
        Click("一名玩家与九名 Bot");
        if(ui.m.Watch)throw new Exception("Play click");
        Console.WriteLine("WPF seat, swap, watch and play controls passed.");
        app.Shutdown();
    }
    [STAThread]
    public static void Main() {
        var app=new Application();
        Safe(()=>app.Run(new UI()));
    }
}
}
