param([Parameter(Mandatory)][string]$GameRoot, [string]$Archives, [switch]$Remove)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$GameRoot=(Resolve-Path -LiteralPath $GameRoot).Path
$g=Join-Path $GameRoot 'csgo'
$target=Join-Path $g 'addons'
if(!(Test-Path -LiteralPath "$GameRoot\csgo.exe") -or !(Test-Path -LiteralPath "$g\gameinfo.txt") -or (Test-Path -LiteralPath "$g\gameinfo.gi")){throw 'Select legacy CS:GO.'}
if(Get-Process -Name csgo -ErrorAction SilentlyContinue){throw 'Exit CS:GO first.'}
foreach($p in $GameRoot,$g,$target){if((Test-Path -LiteralPath $p) -and ((Get-Item -LiteralPath $p).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Linked folder refused.'}}
if([IO.Path]::GetFullPath($target) -ne "$GameRoot\csgo\addons"){throw 'Check game folder.'}
if($Remove) {
  $list=Get-Content -LiteralPath "$target\bi-framework.sha256"
  function CheckTree([string]$dir) {
    foreach($f in Get-ChildItem -LiteralPath $dir -Force) {
      if($f.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Link in addons.'}
      if($f.PSIsContainer){CheckTree $f.FullName;continue}
      $name=$f.FullName.Substring($target.Length+1)
      if($name -eq 'bi-framework.sha256' -or $name -match '^sourcemod\\(logs|data)\\'){continue}
      if($list -notcontains ((Get-FileHash -LiteralPath $f.FullName).Hash+' '+$name)){throw ('Unexpected file. Disable plugins first: '+$name)}
    }
  }
  CheckTree $target
  $archive=Join-Path $GameRoot ('BI-Framework-Archive-'+(Get-Date -Format yyyyMMdd-HHmmss))
  if([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($archive)) -ne $GameRoot -or (Test-Path -LiteralPath $archive)){throw 'Archive exists.'}
  Move-Item -LiteralPath $target -Destination $archive
  Write-Output "Archived: $archive"
  return
}
if(Test-Path -LiteralPath $target){throw 'An addons folder already exists. No overwrite.'}
$mm=Join-Path $Archives 'mmsource-1.12.0-git1231-windows.zip'
$sm=Join-Path $Archives 'sm.zip'
if((Get-FileHash -LiteralPath $mm).Hash -ne '9EA0DF1022E49AF680A0ABFD037F91FFC331F6BDA113E161D2C460E3A76FCE32' -or (Get-FileHash -LiteralPath $sm).Hash -ne '63DBF5DA2557C10B3986791FD29E5B95E9282777837769EF29378BB0E1FC7784'){throw 'Unexpected download hash.'}
$stage=Join-Path $GameRoot ('BI-Framework-Stage-'+[guid]::NewGuid().ToString('N'))
if(Test-Path -LiteralPath $stage){throw 'Stage exists'}
foreach($file in $mm,$sm) {
  $zip=[IO.Compression.ZipFile]::OpenRead($file)
  try{
    foreach($e in $zip.Entries){
      $n=$e.FullName
      if(!$e.Name -or $n -notmatch '^addons/([a-zA-Z0-9_. /-]+)$' -or $n.Contains('..')){continue}
      if($file -eq $mm){
        if($n -notin 'addons/metamod.vdf','addons/metamod/bin/server.dll','addons/metamod/bin/metamod.2.csgo.dll'){continue}
      }elseif($n -ne 'addons/metamod/sourcemod.vdf' -and $n -notmatch '^addons/sourcemod/((configs|gamedata|translations)/|bin/(sourcemod\.2\.csgo|sourcemod\.logic|sourcemod_mm|sourcepawn\.jit\.x86)\.dll$|extensions/((game\.cstrike|sdktools|sdkhooks)\.ext\.2\.csgo|bintools\.ext|dbi\.sqlite\.ext|regex\.ext)\.dll$)'){continue}
      $out=Join-Path $stage $n.Substring(7)
      [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))
      [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$out)
    }
  }finally{$zip.Dispose()}
}
foreach($d in 'data','plugins','logs'){[void][IO.Directory]::CreateDirectory("$stage\sourcemod\$d")}
$core="$stage\sourcemod\configs\core.cfg"
[IO.File]::WriteAllText($core,([IO.File]::ReadAllText($core) -replace '"DisableAutoUpdate"\s+"no"','"DisableAutoUpdate" "yes"'),[Text.UTF8Encoding]::new($false))
$manifest=@(Get-ChildItem -LiteralPath $stage -Recurse -File|ForEach-Object{(Get-FileHash -LiteralPath $_.FullName).Hash+' '+$_.FullName.Substring($stage.Length+1)})
[IO.File]::WriteAllLines("$stage\bi-framework.sha256",[string[]]$manifest)
if([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($stage)) -ne $GameRoot -or (Test-Path -LiteralPath $target)){throw 'Check folder.'}
Move-Item -LiteralPath $stage -Destination $target
Write-Output "Installed local CS:GO x86 runtime in $target ($($manifest.Count) files)."
