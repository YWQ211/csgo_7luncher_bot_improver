# CS:GO Bot Improver

给 7Launcher 旧版 CS:GO 做的离线对战面板。选好两边的阵容，点一个位置就能上场。想看两队自己打，选「仅观战」就行。

**[下载 Windows 版 v0.3.0](https://github.com/YWQ211/csgo_7luncher_bot_improver/releases/download/v0.3.0/CSGO-Bot-Improver-v0.3.0-public.zip)** · [备用下载](https://github.com/YWQ211/csgo_7luncher_bot_improver/raw/refs/heads/main/downloads/CSGO-Bot-Improver-v0.3.0-public.zip)

需要 Windows 10 或 11、.NET Framework 4.8 和旧版 CS:GO。只支持本地离线对局。

## 怎么开一局

1. 解压 ZIP，双击 `Panel.exe`。第一次用，点「游戏目录」，选游戏里的 `csgo.exe`。
2. 选阵容、地图和难度。你上场时有 9 个 Bot，观战时两边各 5 人。
3. 点「应用并打开 7Launcher」，再到启动器里点「开始游戏」。

每回合默认有 25 秒准备时间，购买时间为 45 秒。都能在「设置」里改。Bot 买枪、补甲和买道具会花自己的钱。装好可选的 SourceMod 插件后，队友交火时，附近的 Bot 还会尝试投掷道具支援。

## 常见问题

**库存里看不到原来的皮肤？**  
在「设置」里把启动方式切到「7Launcher · 先到主菜单」，换好装备再开离线竞技。直接运行 `csgo.exe` 可能读不到本地配装。

**打完还要玩 Steam 游戏？**  
先退出 CS:GO 和 7Launcher，留着面板等几秒。按提示重新打开 Steam，等面板顶部显示「Steam 正常」再启动其他游戏。

**想换回原来的 Bot？**  
退出游戏和启动器，点「恢复原版」。游戏目录里的 `BI-Panel-Backup` 是原始备份，还原前请保留。

[安装与还原说明](docs/先读我.txt) · [编译方法](Source/README.md)
