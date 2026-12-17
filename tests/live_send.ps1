param([string]$Mode='dsp',[string]$Voice='',[int]$SoakSeconds=600,[int]$Reserve=-1,[string]$Portable='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$portableDir=(Resolve-Path "$root\release\免安装版").Path
if($Portable -ne ''){ $portableDir=(Resolve-Path -LiteralPath $Portable).Path }
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$harness=Join-Path $portableDir 'LiveSendCheck.exe'
$capture=Join-Path $root 'build\cable_capture.exe'
Write-Host "portable=$portableDir"
if($Mode -in @('b2','ai-b2','ai-vst-b2') -and -not (Get-Process -Name 'voicemeeter*' -ErrorAction SilentlyContinue)){
 throw 'B2 live test needs the installed Voicemeeter panel running with its normal 48 kHz routing.'
}
try{
 Push-Location $root
 & g++ '-DMA_ENABLE_ONLY_SPECIFIC_BACKENDS' '-DMA_ENABLE_WASAPI' '-DMA_NO_ENGINE' '-DMA_NO_RESOURCE_MANAGER' '-DMA_NO_NODE_GRAPH' '-DMA_NO_ENCODING' -std=c++17 -O2 'tests\cable_capture.cpp' 'build\ma.o' -o 'build\cable_capture.exe' -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'cable capture build'}
 & "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 "/lib:$fx\WPF" /r:System.dll,System.Management.dll,System.Core.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$harness" (Join-Path $root 'tests\LiveSendCheck.cs')
 if($LASTEXITCODE){throw 'live send harness build'}
 $prefix=Join-Path $root ('build\r26-live-'+ (Get-Date -Format 'yyyyMMdd-HHmmss'))
 & $harness $portableDir $capture 16 $prefix $Mode $Voice $SoakSeconds $Reserve
 if($LASTEXITCODE){throw 'live send check'}
}finally{
 if(Test-Path -LiteralPath $harness){Remove-Item -LiteralPath $harness -Force -ErrorAction SilentlyContinue}
 Pop-Location -ErrorAction SilentlyContinue
}
