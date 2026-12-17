# PowerShell 7. App/Native guest checks only. Packaging is a separate local step.
[CmdletBinding()]
param([string]$Python='python',[switch]$Force)
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try{
 New-Item -Type Directory -Force build | Out-Null
 $run=[guid]::NewGuid().ToString('N')
 $dirty=[bool](git status --porcelain)
 $eventFile=Join-Path $pwd 'build\a1-progress.jsonl'
 function Write-StageEvent($stage,$result,$key){
   [ordered]@{run=$run;dirty=$dirty;time=(Get-Date -Format o);head=(git rev-parse HEAD);stage=$stage;result=$result;inputs=$key} |
    ConvertTo-Json -Compress | Add-Content -LiteralPath $eventFile -Encoding utf8
 }
 function Invoke-CheckedStage($stage,$paths,$output,$action){
   $parts=foreach($path in $paths){
    Get-ChildItem -File -Path $path | Sort-Object FullName | ForEach-Object {
      (Resolve-Path -Relative $_.FullName)+':'+(Get-FileHash -LiteralPath $_.FullName).Hash
    }
   }
   $compilers=if($stage -eq 'Native'){@('gcc','g++')}else{@("$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe")}
   $parts+=@($PSVersionTable.PSVersion.ToString())
   foreach($cc in $compilers){$parts+=(Get-FileHash (Get-Command $cc -CommandType Application | Select-Object -First 1).Source).Hash}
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
 $native=$common+@('src/*.cpp','src/*.hpp','src/ma.c','vendor/miniaudio.h','vendor/ort/*.h','vendor/vst3/pluginterfaces/gui/*.h','vendor/vst3/pluginterfaces/base/*.h','vendor/vst3/pluginterfaces/vst/*.h','tests/send_gate.*')
 $portable='release\免安装版'
 Invoke-CheckedStage 'Native' $native "$portable\VoiceCore.dll" {
    & .\build.ps1 -Stage Native
    & .\tests\send_gate.ps1
 }
 Invoke-CheckedStage 'App' ($common+@('src/*.cs','src/*.ico','src/skin.xaml','src/VoxMorph.manifest','assets/brand/*.svg')) "$portable\VoxMorph.exe" {
    & .\build.ps1 -Stage App -CredentialRoot "$pwd\build\guest-empty"
 }
 Write-StageEvent 'Smoke' 'started' ''
 try{
    & .\tests\icon084.ps1
    if($LASTEXITCODE){throw 'Icon mapping check failed'}
    & .\tests\shell.ps1
    $complete=$false
    if(Test-Path 'build\baseline\免安装版\VoiceCore.dll'){
       & $Python tests/dsp_compare.py 'build\baseline\免安装版\VoiceCore.dll' "$portable\VoiceCore.dll"
       if($LASTEXITCODE){throw 'DSP mismatch'}
       $complete=$true
       Write-StageEvent 'DSP comparison' 'passed' (Get-FileHash 'build\baseline\免安装版\VoiceCore.dll').Hash
    }else{Write-StageEvent 'DSP comparison' 'blocked' 'no baseline';Write-Warning 'DSP comparison blocked: missing baseline'}
    $artifacts=Get-ChildItem $portable -File | Where-Object Name -in 'VoxMorph.exe','VoiceCore.dll' | ForEach-Object {
      [ordered]@{file=$_.Name;sha256=(Get-FileHash $_.FullName).Hash;bytes=$_.Length}
    }
    $status=if($complete){'passed'}else{'partial'}
    [ordered]@{run=$run;head=(git rev-parse HEAD);dirty=$dirty;smoke=$status;artifacts=$artifacts} |
      ConvertTo-Json -Depth 5 | Set-Content "build\a1-$run.json" -Encoding utf8
    Write-StageEvent 'Smoke' $status $run
 }catch{Write-StageEvent 'Smoke' 'failed' '';throw}
}finally{Pop-Location}
