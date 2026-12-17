param(
 [string]$Portable='',
 [int]$Runs=5,
 [string]$OutDir=''
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
if($Portable -eq ''){$Portable=Join-Path $root 'build\t40-tray\VoxMorph'}
if($OutDir -eq ''){$OutDir=Join-Path $root 'build\t40-evidence'}
$Portable=(Resolve-Path -LiteralPath $Portable).Path
$OutDir=[IO.Path]::GetFullPath($OutDir)
$work=Join-Path $root 'build\t40-skip400'
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
New-Item -ItemType Directory -Path $work -Force | Out-Null
$log=Join-Path $OutDir 't40-skip400-run.log'
$csv=Join-Path $OutDir 't40-skip400-runs.csv'
function Say([string]$s){
 $line=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff')+' '+$s
 Write-Host $line
 Add-Content -LiteralPath $log -Value $line -Encoding UTF8
}
$exe=Join-Path $Portable 'VoxMorph.exe'
if(-not (Test-Path -LiteralPath $exe)){throw "portable exe not found: $exe"}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$check=Join-Path $root 'build\StartupCheck400.exe'
$guest=Join-Path $env:LOCALAPPDATA 'VoxMorph\0.8.4\Guest'
$bak=Join-Path $work 'guest-backup'
if(-not (Test-Path -LiteralPath $bak)){
 if(Test-Path -LiteralPath $guest){ Copy-Item -LiteralPath $guest -Destination $bak -Recurse }
 else { New-Item -ItemType Directory -Path $bak -Force | Out-Null }
}
$hadEnv=$null -ne (Get-Item -Path Env:VOX_TEST_STARTUP_HOLD_MS -ErrorAction SilentlyContinue)
$envVal=$env:VOX_TEST_STARTUP_HOLD_MS
Remove-Item Env:VOX_TEST_STARTUP_HOLD_MS -ErrorAction SilentlyContinue
Say '=== T40 formal 400ms skip timing run ==='
Say "portable=$Portable"
Say "exeSHA256=$((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash)"
Say "runs=$Runs modes=noanim,normal,click400,key400 (each round order alternates)"
Say "VOX_TEST_STARTUP_HOLD_MS before=$hadEnv value=$envVal ; now absent=$($null -eq (Get-Item -Path Env:VOX_TEST_STARTUP_HOLD_MS -ErrorAction SilentlyContinue))"
Say "guest backup files=$((Get-ChildItem -LiteralPath $bak -Force | Measure-Object).Count)"
& "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 /optimize+ /r:System.Drawing.dll /target:exe "/out:$check" (Join-Path $root 'tests\StartupCheck.cs')
if($LASTEXITCODE){ throw 'StartupCheck compile failed' }
Say "compiled $check SHA256=$((Get-FileHash -LiteralPath $check -Algorithm SHA256).Hash)"
function Restore-Profile {
 if(Test-Path -LiteralPath $guest){ Remove-Item -LiteralPath $guest -Recurse -Force }
 if(Test-Path -LiteralPath $bak){ Copy-Item -LiteralPath $bak -Destination $guest -Recurse }
}
function Stop-App {
 try{
  Get-Process -Name 'VoxMorph' -ErrorAction SilentlyContinue | ForEach-Object {
   try{ if($_.Path -eq $exe){ Stop-Process -Id $_.Id -Force } }catch{}
  }
 }catch{}
}
$rows=New-Object System.Collections.ArrayList
$failed=0
try{
 for($round=1;$round -le $Runs;$round++){
  $modes=if($round % 2 -eq 1){@('noanim','normal','click400','key400')}else{@('key400','click400','normal','noanim')}
  foreach($mode in $modes){
   Restore-Profile
   Stop-App
   Start-Sleep -Milliseconds 250
   $line=(& $check $exe $mode 2>&1 | Out-String).Trim()
   $code=$LASTEXITCODE
   Say "round=$round mode=$mode exit=$code :: $line"
   if($code -ne 0){ $failed++ }
   if($line -match '^PASS startup '){
    $fields=@{}
    foreach($m in [regex]::Matches($line,'(\w+)=([^\s]+)')){
     $fields[$m.Groups[1].Value]=$m.Groups[2].Value
    }
    $row=[pscustomobject]@{
     round=$round; mode=$mode; exit=$code
     splashMs=$fields['splashMs']; mainMs=$fields['mainMs']; skipMs=$fields['skipMs']
     splashGoneMs=$fields['splashGoneMs']; loadedMs=$fields['loadedMs']; inputDelayMs=$fields['inputDelayMs']; inputAfterLoadedMs=$fields['inputAfterLoadedMs']
     mainAfterSplashMs=$fields['mainAfterSplashMs']; splashLifetimeMs=$fields['splashLifetimeMs']
     testHold=$fields['testHold']
    }
    [void]$rows.Add($row)
   }
  }
 }
}finally{
 try{Stop-App}catch{}
 Restore-Profile
 Say "profile restored files=$((Get-ChildItem -LiteralPath $guest -Force -ErrorAction SilentlyContinue | Measure-Object).Count)"
 Say "VOX_TEST_STARTUP_HOLD_MS at end absent=$($null -eq (Get-Item -Path Env:VOX_TEST_STARTUP_HOLD_MS -ErrorAction SilentlyContinue))"
}
$rows | Export-Csv -LiteralPath $csv -NoTypeInformation -Encoding UTF8
Say "wrote $csv rows=$($rows.Count) failedRuns=$failed"
function Num([string]$s){ if($s -eq '-' -or $s -eq '' -or $null -eq $s){ return $null } return [double]$s }
function ModeStats([string]$mode){
 $rs=@($rows | Where-Object mode -eq $mode)
 $splash=@($rs | ForEach-Object { Num $_.splashMs } | Where-Object { $null -ne $_ })
 $main=@($rs | ForEach-Object { Num $_.mainMs } | Where-Object { $null -ne $_ })
 $after=@($rs | ForEach-Object { Num $_.mainAfterSplashMs } | Where-Object { $null -ne $_ })
 $life=@($rs | ForEach-Object { Num $_.splashLifetimeMs } | Where-Object { $null -ne $_ })
 $input=@($rs | ForEach-Object { Num $_.inputDelayMs } | Where-Object { $null -ne $_ })
 function Med($a){ if($a.Count -eq 0){ return $null }; $s=@($a | Sort-Object); return $s[[int][Math]::Floor(($s.Count-1)/2)] }
 function Avg($a){ if($a.Count -eq 0){ return $null }; return ($a | Measure-Object -Average).Average }
 return [pscustomobject]@{
  mode=$mode; n=$rs.Count
  mainMs_med=(Med $main); mainMs_avg=(Avg $main); mainMs_min=($main | Measure-Object -Minimum).Minimum; mainMs_max=($main | Measure-Object -Maximum).Maximum
  splashMs_med=(Med $splash); inputDelayMs_med=(Med $input)
  mainAfterSplashMs_med=(Med $after); mainAfterSplashMs_avg=(Avg $after)
  splashLifetimeMs_med=(Med $life); splashLifetimeMs_avg=(Avg $life)
 }
}
$all=@('noanim','normal','click400','key400') | ForEach-Object { ModeStats $_ }
foreach($s in $all){
 Say ("STAT mode={0} n={1} mainMs avg={2:0} med={3:0} min={4:0} max={5:0} splashMs_med={6} inputDelayMs_med={7} mainAfterSplashMs avg={8} med={9} splashLifetimeMs avg={10} med={11}" -f $s.mode,$s.n,$s.mainMs_avg,$s.mainMs_med,$s.mainMs_min,$s.mainMs_max,$s.splashMs_med,$s.inputDelayMs_med,$s.mainAfterSplashMs_avg,$s.mainAfterSplashMs_med,$s.splashLifetimeMs_avg,$s.splashLifetimeMs_med)
}
$normal=($all | Where-Object mode -eq 'normal')
$click=($all | Where-Object mode -eq 'click400')
$key=($all | Where-Object mode -eq 'key400')
if($normal -and $click -and $key -and $normal.mainAfterSplashMs_med -and $click.mainAfterSplashMs_med -and $key.mainAfterSplashMs_med){
 Say ("COMPARE normal.mainAfterSplashMs_med={0} click400={1} key400={2}" -f $normal.mainAfterSplashMs_med,$click.mainAfterSplashMs_med,$key.mainAfterSplashMs_med)
 Say ("SAVINGS vs normal: click400={0:0}ms key400={1:0}ms (normal med {2:0})" -f ($normal.mainAfterSplashMs_med-$click.mainAfterSplashMs_med),($normal.mainAfterSplashMs_med-$key.mainAfterSplashMs_med),$normal.mainAfterSplashMs_med)
 Say ("LIFETIME savings vs normal: click400={0:0}ms key400={1:0}ms" -f ($normal.splashLifetimeMs_med-$click.splashLifetimeMs_med),($normal.splashLifetimeMs_med-$key.splashLifetimeMs_med))
}
Say "done failedRuns=$failed"
if($failed -ne 0){ exit 1 }
