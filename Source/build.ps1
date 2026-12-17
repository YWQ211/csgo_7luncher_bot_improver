param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$sdk= Get-ChildItem -LiteralPath "$env:ProgramFiles\dotnet\sdk" -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$out=Join-Path (Split-Path -Parent $PSScriptRoot) 'CSGO-Bot-Improver-v0.2'
if ((Split-Path -Leaf $PSScriptRoot) -eq 'Source') { $out=Split-Path -Parent $PSScriptRoot }
[IO.Directory]::CreateDirectory($out) | Out-Null
$refs = @("mscorlib","System","System.Core","System.Xml","System.Xaml","System.Windows.Forms","System.Drawing","WPF\PresentationCore","WPF\PresentationFramework","WPF\WindowsBase") | ForEach-Object {"/reference:$fx\$_.dll"}
$inputFiles=@("/nologo","/nostdlib+","/optimize+","/codepage:65001","/langversion:latest","/warnaserror+","/resource:teams.txt,teams.txt","/resource:base.db,base.db")
$inputFiles+="/resource:bi_support.smx,bi_support.smx"
$inputFiles+="/resource:bi_lineup.smx,bi_lineup.smx"
$inputFiles+="/win32icon:panel.ico"
Get-ChildItem -LiteralPath 'logos' -Filter '*.png' | ForEach-Object { $inputFiles+="/resource:$($_.FullName),$($_.Name)" }
$source = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Where-Object Name -ne 'Tests.cs' | ForEach-Object Name
if($Test) {
    dotnet "$($sdk.FullName)\Roslyn\bincore\csc.dll" @refs @inputFiles /target:exe /main:BI.Tests /out:TestPanel.exe @source Tests.cs
    if($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
    & "$PSScriptRoot\TestPanel.exe" "$out"
    exit $LASTEXITCODE
}
dotnet "$($sdk.FullName)\Roslyn\bincore\csc.dll" @refs @inputFiles /target:winexe /main:BI.UI "/out:$out\Panel.exe" @source
exit $LASTEXITCODE
} finally {
    Pop-Location
}
