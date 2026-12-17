param([switch]$Test,[switch]$SkipNative,[switch]$AppOnly,[switch]$CheckUI)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!(Test-Path vendor/account.dat) -or !(Test-Path vendor/username.txt)){throw "请先运行 pwsh -File .\init-account.ps1 配置本地账号。"}
foreach($dir in 'build','release'){New-Item -ItemType Directory -Force $dir | Out-Null}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if((Get-FileHash vendor\miniaudio.h).Hash -ne '7E4F3F13C8FE66DF2080AC3DD12A89193E3C2463CB7F067C798ABD7331CD8EE6'){throw 'miniaudio hash'}
foreach($asset in "content.onnx","voice.onnx","onnxruntime.dll","DirectML.dll"){if(!(Test-Path "build\$asset")){throw "请先运行 tools\prepare-ai.ps1"}}
if((Get-FileHash build\onnxruntime.dll).Hash -ne "F722DD91A311B9FA4B7F2341D22C379A72FB7BC5B639DF18B64821F23CDDE14B"){throw "ORT checksum"}
if((Get-FileHash build\DirectML.dll).Hash -ne "9C9E6D822561C6C41B90E6994B3E8857CF1D66DBFB1E0C4C799C7C89B4E92DA1"){throw "DML checksum"}
$models=@("content.onnx","voice.onnx","content_80ms.onnx","dit_40ms.onnx","speaker.onnx","vocoder.onnx")
foreach($line in Get-Content -LiteralPath vendor\MeanVC2\runtime.sha256){
 $hash,$name=$line -split '  ',2
 if(!(Test-Path -LiteralPath "build\$name") -or (Get-FileHash -LiteralPath "build\$name").Hash -ne $hash){throw "Missing or mismatched $name. Copy the original files from the 0.6.0 package into build."}
}
if(!$SkipNative){
 gcc -O2 -c src\ma.c -o build\ma.o -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING
 if($LASTEXITCODE){throw 'ma'}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING -std=c++17 -shared -O2 -static -s src\audio.cpp build\ma.o -o build\VoiceCore.dll -lole32 -luuid -lwinmm -ldxgi
 if($LASTEXITCODE){throw 'core'}
}
$refs=@('/utf8output','/nologo','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.Web.Extensions.dll,System.Management.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin','/resource:vendor\username.txt,username','/resource:vendor\account.dat,account')
if($Test){
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING -std=c++17 -O2 -static tests\core.cpp build\ma.o -o build\coretest.exe -lole32 -luuid -lwinmm -ldxgi
 if($LASTEXITCODE){throw "native test compile"}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING -std=c++17 -O2 -static -s tests\replay.cpp build\ma.o -o build\replay.exe -lole32 -luuid -lwinmm -ldxgi

 if($LASTEXITCODE){throw "replay compile"}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING -std=c++17 -O2 -static -s tests\cable_probe.cpp build\ma.o -o build\cable_probe.exe -lole32 -luuid -lwinmm -ldxgi
 if($LASTEXITCODE){throw "CABLE probe compile"}
g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING -std=c++17 -DVOX_TRACE -shared -O2 -static -s src\audio.cpp build\ma.o -o build\TraceCore.dll -lole32 -luuid -lwinmm -ldxgi
 if($LASTEXITCODE){throw "trace compile"}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING -std=c++17 -w -O2 -static -s tests\acoustic.cpp build\ma.o -o build\acoustic.exe -lole32 -luuid -lwinmm -ldxgi
 if($LASTEXITCODE){throw "acoustic compile"}
 & .\build\coretest.exe
 if($LASTEXITCODE){throw "core test"}
}
if($Test -or $CheckUI){
 & "$fx\csc.exe" @refs /define:TEST /out:build\Check060.exe src\App.cs src\Pages.cs src\Studio.cs src\Reference.cs src\Session.cs src\External.cs src\Workbench.cs src\Entry.cs
 if($LASTEXITCODE){throw 'compile tests'}
 & .\build\Check060.exe
 if($LASTEXITCODE){throw 'ui'}
}
& "$fx\csc.exe" @refs /target:winexe /out:build\VoiceChanger.exe src\App.cs src\Pages.cs src\Studio.cs src\Reference.cs src\Session.cs src\External.cs src\Workbench.cs src\Entry.cs
if($LASTEXITCODE){throw 'compile app'}
if($AppOnly){return}



$licenses=@('docs\第三方来源.md','vendor\MeanVC2\NOTICE','vendor\MeanVC2\LICENSE.CC-BY-SA-3.0','vendor\MeanVC2\LICENSE.MIT-WavLM',
 'vendor\mobile-rvc\LICENSE','vendor\mobile-rvc\RVC-MIT.txt','vendor\mobile-rvc\LICENSE-ContentVec','vendor\mobile-rvc\Apache-2.0.txt',
 'vendor\ort\LICENSE','vendor\ort\ThirdPartyNotices.txt','vendor\ort\DirectML-License.txt','vendor\ort\DirectML-ThirdParty.txt')
Get-Content -LiteralPath $licenses |Set-Content build\LICENSE.txt -Encoding utf8
Get-Content vendor\miniaudio.h -Tail 48 |Add-Content build\LICENSE.txt
$files=@("VoiceChanger.exe","VoiceCore.dll","LICENSE.txt","DirectML.dll","onnxruntime.dll") + $models
$setup="release\VoxMorph-0.6.0-Setup-x64.exe"
$wizard=@('/nologo','/utf8output','/platform:x64','/optimize+',"/lib:$fx\WPF",
 '/r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll',
 '/resource:src\Installer.xaml,wizard') + @($files | ForEach-Object {"/resource:build\$_,$_"})
& "$fx\csc.exe" @wizard /target:winexe "/out:$setup" src\Setup.cs
if($LASTEXITCODE){throw 'installer'}
if($Test){
 $folder=Join-Path $PSScriptRoot ("build\install-060-"+[guid]::NewGuid().ToString('N'))
 $p=Start-Process -FilePath $setup -ArgumentList @('/check',('"' + $folder + '"')) -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode){throw 'install check'}
 foreach($n in $files){
  if((Get-FileHash "build\$n").Hash -ne (Get-FileHash "$folder\$n").Hash){throw "payload: $n"}
 }
}
$paths=@($setup,'vendor\miniaudio.h')+@($files|ForEach-Object {"build\$_"})
Get-FileHash -LiteralPath $paths | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content docs\SHA256-0.6.0.txt
