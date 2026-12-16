# PowerShell 7. App/Native guest checks only. Packaging is a separate local step.
[CmdletBinding()]
param([string]$Python='python',[switch]$Force)
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try{
 New-Item -Type Directory -Force build | Out-Null
 $eventFile=Join-Path $pwd 'build\a1-progress.jsonl'
 function Write-StageEvent($stage,$result,$key){
   [ordered]@{time=(Get-Date -Format o);head=(git rev-parse HEAD);stage=$stage;result=$result;inputs=$key} |
    ConvertTo-Json -Compress | Add-Content -LiteralPath $eventFile -Encoding utf8
 }
 function Invoke-CheckedStage($stage,$paths,$output,$action){
   $parts=foreach($path in $paths){
    Get-ChildItem -File -Path $path | Sort-Object FullName | ForEach-Object {
      $_.Name+':'+(Get-FileHash -LiteralPath $_.FullName).Hash
    }
   }
   $key=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes(($parts -join '|'))))
   $cache="build\a1-$stage.txt"
   if(!$Force -and (Test-Path $cache) -and (Test-Path $output) -and
       (Get-Content $cache -Raw).Trim() -eq ($key+':'+(Get-FileHash $output).Hash)){
      Write-StageEvent $stage 'cached' $key; Write-Host "$stage cached";return
   }
   Write-StageEvent $stage 'started' $key
   try{
    & $action
    if($LASTEXITCODE -ne 0){throw "$stage failed"}
    ($key+':'+(Get-FileHash $output).Hash)|Set-Content $cache
    Write-StageEvent $stage 'passed' $key
   }catch{Write-StageEvent $stage 'failed' $key;throw}
 }
 $common=@('build.ps1','tools/a1.ps1')
 $native=$common+@('src/*.cpp','src/*.hpp','src/ma.c','vendor/miniaudio.h','vendor/ort/*.h','tests/send_gate.*')
 $portable='release\免安装版'
 Invoke-CheckedStage 'Native' $native "$portable\VoiceCore.dll" {
    & .\build.ps1 -Stage Native
    & .\tests\send_gate.ps1
 }
 Invoke-CheckedStage 'App' ($common+@('src/*.cs','src/skin.xaml','src/VoxMorph.manifest')) "$portable\VoxMorph.exe" {
    & .\build.ps1 -Stage App -CredentialRoot "$pwd\build\guest-empty"
 }
 Write-StageEvent 'Smoke' 'started' ''
 try{
    & .\tests\shell.ps1
    if(Test-Path 'build\baseline\免安装版\VoiceCore.dll'){
       & $Python tests/dsp_compare.py 'build\baseline\免安装版\VoiceCore.dll' "$portable\VoiceCore.dll"
       if($LASTEXITCODE){throw 'DSP mismatch'}
    }else{Write-StageEvent 'DSP comparison' 'no baseline' ''}
    Write-StageEvent 'Smoke' 'passed' ''
 }catch{Write-StageEvent 'Smoke' 'failed' '';throw}
}finally{Pop-Location}
