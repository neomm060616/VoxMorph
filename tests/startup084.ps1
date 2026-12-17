param([string]$Portable='',[string[]]$Modes=@('noanim','normal','click','key'),[string]$ShotPath='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
if($Portable -eq ''){$Portable=(Resolve-Path "$root\release\免安装版").Path}else{$Portable=(Resolve-Path -LiteralPath $Portable).Path}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$check=Join-Path $root 'build\StartupCheck.exe'
$profile=Join-Path $env:LOCALAPPDATA 'VoxMorph\0.8.4\Guest'
$backup=Join-Path $root 'build\startup-profile-backup'
$hadProfile=Test-Path -LiteralPath $profile
$exe=Join-Path $Portable 'VoxMorph.exe'
function Restore-Profile{
 if(Test-Path -LiteralPath $profile){Remove-Item -LiteralPath $profile -Recurse -Force}
 if($hadProfile){Copy-Item -LiteralPath $backup -Destination $profile -Recurse}
}
try{
 if($hadProfile){
  if(Test-Path -LiteralPath $backup){Remove-Item -LiteralPath $backup -Recurse -Force}
  Copy-Item -LiteralPath $profile -Destination $backup -Recurse
 }
 & "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 /optimize+ /r:System.Drawing.dll /target:exe "/out:$check" (Join-Path $root 'tests\StartupCheck.cs')
 if($LASTEXITCODE){throw 'startup check build'}
 foreach($mode in $Modes){
  Restore-Profile
  $call=@($exe,$mode);if($mode -eq 'shot'){$call+=$ShotPath}
  & $check @call
  if($LASTEXITCODE){throw "startup $mode failed"}
 }
}finally{
 try{
  Get-Process -Name 'VoxMorph' -ErrorAction SilentlyContinue | ForEach-Object {
   try{if($_.Path -eq $exe){Stop-Process -Id $_.Id -Force}}catch{}
  }
  Start-Sleep -Milliseconds 300
 }catch{}
 Restore-Profile
 if(Test-Path -LiteralPath $check){Remove-Item -LiteralPath $check -Force -ErrorAction SilentlyContinue}
}
