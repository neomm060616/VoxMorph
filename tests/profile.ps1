$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root 'release\免安装版'
$fixture=Join-Path $root ('build\profiles-'+[guid]::NewGuid().ToString('N'))
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$exe=Join-Path $root 'build\ProfileCheck.exe'
& "$fx\csc.exe" /nologo /debug+ /platform:x64 "/lib:$fx\WPF" /r:System.Security.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$exe" "$PSScriptRoot\ProfileCheck.cs"
if($LASTEXITCODE){throw 'profile harness build'}
& $exe $dir $fixture
if($LASTEXITCODE){throw 'guest check'}
$before=Get-ChildItem "$fixture\Guest" -File -Recurse|Get-FileHash
& $exe $dir $fixture --account
if($LASTEXITCODE){throw 'account check'}
$after=Get-ChildItem "$fixture\Guest" -File -Recurse|Get-FileHash
if(!$before -or (Compare-Object $before $after -Property Path,Hash)){throw 'guest state changed'}
Write-Host 'PASS guest history and project hashes unchanged during account checks'
& $exe $dir $fixture --reopen
if($LASTEXITCODE){throw 'guest reopen'}
