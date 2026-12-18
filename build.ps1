# Windows x64. Compile and package only. No tests, installation, application launches or downloads.
[CmdletBinding()]
param(
 [string]$OutputRoot=(Join-Path $PSScriptRoot 'release'),
 [string]$RuntimeRoot=(Join-Path $PSScriptRoot 'build'),
 [string]$CredentialRoot=(Join-Path $PSScriptRoot 'vendor'),
 [string]$WindowHint=(Join-Path $PSScriptRoot 'release\RvcWindow.local.txt'),
 [ValidateSet('All','Native','App','Package','Core')][string]$Stage='All'
)
$ErrorActionPreference='Stop'
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
$RuntimeRoot=[IO.Path]::GetFullPath($RuntimeRoot)
$CredentialRoot=[IO.Path]::GetFullPath($CredentialRoot)
if($WindowHint){$WindowHint=[IO.Path]::GetFullPath($WindowHint)}
Set-Location -LiteralPath $PSScriptRoot
$portable=Join-Path $OutputRoot '免安装版'
$setupDir=Join-Path $OutputRoot '安装包'
$setup=Join-Path $setupDir 'VoxMorph-0.9.2-Setup-x64.exe'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
foreach($path in @('build',$portable,$setupDir)){New-Item -ItemType Directory -Path $path -Force|Out-Null}
$definitions=@('-DMA_ENABLE_ONLY_SPECIFIC_BACKENDS','-DMA_ENABLE_WASAPI','-DMA_NO_ENGINE','-DMA_NO_RESOURCE_MANAGER','-DMA_NO_NODE_GRAPH','-DMA_NO_ENCODING')
if($Stage -in 'All','Native','Core'){
 if($Stage -ne 'Core'){
 gcc -O2 -c src\ma.c -o build\ma.o @definitions
 if($LASTEXITCODE){throw 'miniaudio compilation failed'}
 }
 $objects=@()
 foreach($unit in @('common','fft','matlabfunctions','dio','stonemask','cheaptrick','d4c','world90','match90')){
  $dir=if($unit.EndsWith('90')){'src'}else{'vendor/World/src'}
  $obj="build/$unit.o"
  if($Stage -ne 'Core' -or $dir -eq 'src' -or !(Test-Path $obj)){
   g++ -std=c++17 -O3 -Ivendor/World/src -c "$dir/$unit.cpp" -o $obj
   if($LASTEXITCODE){throw "DSP Match dependency missing or failed: $unit"}
  }
  $objects+=$obj
 }
 g++ @definitions -std=c++17 -O2 -Ivendor/vst3 -c src\audio.cpp -o build\audio.o
 if($LASTEXITCODE){throw 'audio compilation failed'}
 g++ -shared -static -s "-Wl,-Map,build/VoiceCore.map" build\audio.o build\ma.o @objects -o build\VoiceCore.dll -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'VoiceCore compilation failed'}
 Copy-Item -LiteralPath build\VoiceCore.dll -Destination $portable
 Write-Host "Compiled $portable\VoiceCore.dll"
}
if($Stage -in 'All','App'){
$appFiles=@('App','Match90','Pages','Studio','Reference','Session','External','Workbench','Remote','ConsolePage','ConsoleState','Modules','VoiceValidation','Dubbing','Tuning','Workspace','MaskTools','Catalog','Scenes','VisualDesk','ScopeAnalysis','PlotSurface','DeskHistory','EngineHistory','Shell084','Appearance','Locale084','Runtime084','Offline084','Plugin084','EffectPresets084','Profile084','Migration084','MigrationPreview','Entry','Brand084','Icon084','VocalExtract092')|ForEach-Object {"src\$_.cs"}
 $refs=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Web.Extensions.dll,System.Management.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin','/resource:src\VoxMorph.ico,brandicon','/resource:src\TrayDark.ico,traydark','/resource:src\TrayLight.ico,traylight','/resource:src\TrayContrast.ico,traycontrast')
 if((Test-Path -LiteralPath "$CredentialRoot\username.txt") -and (Test-Path -LiteralPath "$CredentialRoot\account.dat")){
   $refs+=@("/resource:$CredentialRoot\username.txt,username","/resource:$CredentialRoot\account.dat,account")
 }else{Write-Host 'Guest build without account resources'}
 & "$fx\csc.exe" @refs /win32icon:src\VoxMorph.ico /win32manifest:src\VoxMorph.manifest /target:winexe "/out:$portable\VoxMorph.exe" @appFiles
 if($LASTEXITCODE){throw 'WPF compilation failed'}
 Write-Host "Compiled $portable\VoxMorph.exe"
}
if($Stage -in 'All','Package'){
 $assets=@('onnxruntime.dll','DirectML.dll','content.onnx','voice.onnx','content_80ms.onnx','dit_40ms.onnx','speaker.onnx','vocoder.onnx')
 foreach($asset in $assets){
   if($RuntimeRoot -ne $portable){Copy-Item -LiteralPath (Join-Path $RuntimeRoot $asset) -Destination $portable}
 }
 if($WindowHint -and [IO.File]::Exists($WindowHint)){
   Copy-Item -LiteralPath $WindowHint -Destination $portable
   Copy-Item -LiteralPath $WindowHint -Destination $setupDir
 }
 $licenses=@('vendor/World/LICENSE.txt','vendor/Stretch/LICENSE.txt','vendor/Stretch/signalsmith-linear/LICENSE.txt','vendor\vst3\pluginterfaces\LICENSE.txt','docs\第三方来源.md','vendor\MeanVC2\NOTICE','vendor\MeanVC2\LICENSE.CC-BY-SA-3.0','vendor\MeanVC2\LICENSE.MIT-WavLM',
 'vendor\mobile-rvc\LICENSE','vendor\mobile-rvc\RVC-MIT.txt','vendor\mobile-rvc\LICENSE-ContentVec','vendor\mobile-rvc\Apache-2.0.txt',
 'vendor\ort\LICENSE','vendor\ort\ThirdPartyNotices.txt','vendor\ort\DirectML-License.txt','vendor\ort\DirectML-ThirdParty.txt')
 Get-Content -LiteralPath $licenses | Set-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 Get-Content vendor\miniaudio.h -Tail 48 | Add-Content -LiteralPath "$portable\LICENSE.txt"
 Get-Content -LiteralPath 'docs\A1-NOTICE.md','docs\native-notices\GCC-RUNTIME.txt','docs\native-notices\mingw-w64.txt','docs\native-notices\winpthreads.txt' | Add-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 Copy-Item tools\read_voice.py,tools\import_voice.py,tools\vocal_extract.py,vendor\mobile-rvc\synth_modules.py -Destination $portable
 $vocalModels=Join-Path $PSScriptRoot 'build\VocalExtract'
 if(Test-Path -LiteralPath (Join-Path $vocalModels 'hdemucs_high_trained.pt')){
  $vocalDir=Join-Path $portable 'VocalExtract'
  New-Item -ItemType Directory -Path $vocalDir -Force|Out-Null
  Copy-Item -Path (Join-Path $vocalModels '*') -Destination $vocalDir -Recurse -Force
 }
 $files=@('read_voice.py','import_voice.py','vocal_extract.py','synth_modules.py','VoxMorph.exe','VoiceCore.dll','LICENSE.txt')+$assets
 $wizard=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll','/resource:src\Installer.xaml,wizard','/resource:src\VoxMorph.ico,brandicon')+@($files|ForEach-Object {"/resource:$portable\$_,$_"} )
 & "$fx\csc.exe" @wizard /win32icon:src\VoxMorph.ico /target:winexe "/out:$setup" src\Setup.cs
 if($LASTEXITCODE){throw 'Installer compilation failed'}
 Write-Host "Packaged $setup"
}
