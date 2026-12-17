# 编译面板

在 Windows 上安装 .NET 8 SDK 和 .NET Framework 4.8。退出旧版 CS:GO 后，打开 PowerShell，在仓库根目录运行下面两条命令。

```powershell
.\Source\build.ps1 -Test
.\Source\build.ps1
```

第一条运行测试，生成界面预览和示例方案。第二条在仓库根目录生成 `Panel.exe`。只改面板时可以直接运行第二条。

## 修改插件

`bi_lineup.sp` 负责开局分队，`bi_support.sp` 负责购买装备、移动和投掷。投掷判断写在 `bi_utility.inc` 里。

改动插件后，先用 SourceMod 1.12 的 SourcePawn 编译器生成对应的 `.smx`，放回本目录，再编译面板。构建脚本会把这两个插件嵌入程序。

[插件许可证](COPYING.GPLv3.txt) · [素材来源](sources.txt)
