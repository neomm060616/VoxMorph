#requires -Version 7.2
# Local guest build only. No installation or downloads.
[CmdletBinding()]
param([string]$Python='python',[switch]$Force,[string]$Baseline='build\baseline\免安装版\VoiceCore.dll')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\a1-state.ps1"
$guard=$null
Push-Location (Join-Path $PSScriptRoot '..')
try{
 New-Item -Type Directory -Force build | Out-Null
 $guard=Open-A1Lock (Join-Path $pwd 'build\a1.lock')
 $run=[guid]::NewGuid().ToString('N')
 $head=git rev-parse HEAD
 $tree=git rev-parse 'HEAD^{tree}'
 if(!$head -or !$tree){throw 'Missing Git identity'}
 $dirty=[bool](git status --porcelain)
 $eventFile=Join-Path $pwd 'build\a1-progress.jsonl'
 $history=Read-A1History $eventFile
 if(Test-Path $eventFile){
  $last=[IO.File]::OpenRead($eventFile)
  try{if($last.Length){$last.Position=$last.Length-1;$torn=$last.ReadByte() -ne 10}}finally{$last.Dispose()}
  if($torn){[IO.File]::AppendAllText($eventFile,[string][char]10)}
 }
 function Write-StageEvent($stage,$result,$key,$reason='',$output='',$source=''){
   $record=[ordered]@{run=$run;dirty=$dirty;worktreeState=if($dirty){'dirty'}else{'clean'};time=(Get-Date -Format o);head=$head;headTree=$tree;stage=$stage;result=$result;inputs=$key;reason=$reason;output=$output;source=$source;pwsh=$PSVersionTable.PSVersion.ToString()}
   $bytes=[Text.Encoding]::UTF8.GetBytes(($record|ConvertTo-Json -Compress)+[char]10)
   $stream=[IO.File]::Open($eventFile,'Append','Write','Read')
   try{$stream.Write($bytes);$stream.Flush($true)}finally{$stream.Dispose()}
 }
 foreach($pair in $history.open.GetEnumerator()){
  Write-StageEvent $pair.Value.stage 'interrupted' $pair.Value.inputs 'unclosed-start' '' $pair.Key
 }
 Write-StageEvent 'Plan' 'passed' 'Native,App,Assets,Smoke,DSP' "invalid-lines=$($history.invalid)"
 function Invoke-CheckedStage($stage,$paths,$output,$action){
   $parts=foreach($path in $paths){
    Get-ChildItem -File -Path $path | Sort-Object FullName | ForEach-Object {
      (Resolve-Path -Relative $_.FullName)+':'+(Get-FileHash -LiteralPath $_.FullName).Hash
    }
   }
   $compilers=if($stage -eq 'Native'){@('gcc','g++')}else{@("$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe")}
   $parts+=@($PSVersionTable.PSVersion.ToString())
   foreach($cc in $compilers){$parts+=(Get-FileHash (Get-Command $cc -CommandType Application | Select-Object -First 1).Source).Hash}
   $key=Get-A1Digest ($parts -join '|')
   $cache=Join-Path $pwd "build\a1-$stage.receipt.json"
   $receipt=$null
   if(Test-Path $cache){try{$receipt=Get-Content $cache -Raw|ConvertFrom-Json -AsHashtable -ErrorAction Stop}catch{$receipt=$null}}
   $reason=Get-A1CacheReason $receipt $key $output $history $stage $Force.IsPresent
   if($reason -eq 'verified'){
      Write-StageEvent $stage 'cached' $key $reason $receipt.output "$($receipt.run)/$stage"
      Write-Host "$stage cached";return
   }
   Write-StageEvent $stage 'started' $key $reason
   try{
    & $action
    if($LASTEXITCODE -ne 0){throw "$stage failed"}
    $digest=(Get-FileHash $output).Hash
    Write-A1Atomic $cache (@{run=$run;key=$key;output=$digest}|ConvertTo-Json -Compress)
    Write-StageEvent $stage 'passed' $key $reason $digest
   }catch{Write-StageEvent $stage 'failed' $key;throw}
 }
 $common=@('build.ps1','tools/a1.ps1','tools/a1-state.ps1')
 $native=$common+@('src/*.cpp','src/*.hpp','src/ma.c','vendor/miniaudio.h','vendor/ort/*.h','vendor/mobile-rvc/*.hpp','vendor/vst3/pluginterfaces/gui/*.h','vendor/vst3/pluginterfaces/base/*.h','vendor/vst3/pluginterfaces/vst/*.h','tests/send_gate.*')
 $portable='release\免安装版'
 Invoke-CheckedStage 'Native' $native "$portable\VoiceCore.dll" {
    & .\build.ps1 -Stage Native
    & .\tests\send_gate.ps1
 }
 Invoke-CheckedStage 'App' ($common+@('src/*.cs','src/*.ico','src/skin.xaml','src/VoxMorph.manifest','assets/brand/*.svg')) "$portable\VoxMorph.exe" {
    & .\build.ps1 -Stage App -CredentialRoot "$pwd\build\guest-empty"
 }
 $manifest='tools/a1-assets.sha256'
 $assetKey=(Get-FileHash $manifest).Hash
 Write-StageEvent 'Assets' 'started' $assetKey
 try{
  Test-A1Assets $portable $manifest
  Write-StageEvent 'Assets' 'passed' $assetKey 'verified-local'
  Write-Host 'PASS 8 local model/runtime hashes verified'
 }catch{Write-StageEvent 'Assets' 'blocked' $assetKey 'missing-or-invalid';throw}
 Write-StageEvent 'Smoke' 'started' ''
 try{
    & .\tests\icon084.ps1
    if($LASTEXITCODE){throw 'Icon mapping check failed'}
    & .\tests\shell.ps1
    Write-StageEvent 'Smoke' 'passed' ''
 }catch{Write-StageEvent 'Smoke' 'failed' '';throw}
 $baselineId=Get-A1Baseline $Baseline
 $complete=$false
 if($baselineId -in 'missing-baseline','unverified-baseline'){
    Write-StageEvent 'DSP comparison' 'not-run' '' $baselineId
    Write-Warning "DSP comparison not run: $baselineId"
 }else{
    $compareKey=Get-A1Digest ($baselineId+(Get-FileHash "$portable\VoiceCore.dll").Hash+(Get-FileHash 'tests/dsp_compare.py').Hash)
    Write-StageEvent 'DSP comparison' 'started' $compareKey '' '' $baselineId
    try{
      & $Python tests/dsp_compare.py $Baseline "$portable\VoiceCore.dll"
      if($LASTEXITCODE){throw 'DSP mismatch'}
      $complete=$true
      Write-StageEvent 'DSP comparison' 'passed' $compareKey '' '' $baselineId
    }catch{Write-StageEvent 'DSP comparison' 'failed' $compareKey;throw}
 }
    $artifacts=Get-ChildItem $portable -File | Where-Object Name -in 'VoxMorph.exe','VoiceCore.dll' | ForEach-Object {
      [ordered]@{file=$_.Name;sha256=(Get-FileHash $_.FullName).Hash;bytes=$_.Length}
    }
    $status=if($complete){'passed'}else{'partial'}
 if((git rev-parse HEAD) -ne $head -or (!$dirty -and (git status --porcelain))){$status='partial'}
 $summary=[ordered]@{run=$run;head=$head;headTree=$tree;dirty=$dirty;smoke='passed';overall=$status;baseline=$baselineId;artifacts=$artifacts}
 Write-A1Atomic (Join-Path $pwd "build\a1-$run.json") ($summary|ConvertTo-Json -Depth 5)
 Write-StageEvent 'Overall' $status $run
 Write-Host "A1 $status $run"
}finally{if($guard){$guard.Dispose()};Pop-Location}
