param([switch]$Test,[switch]$SkipNative)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!(Test-Path vendor/account.dat) -or !(Test-Path vendor/username.txt)){throw "请先运行 pwsh -File .\init-account.ps1 配置本地账号。"}
foreach($dir in 'build','release'){New-Item -ItemType Directory -Force $dir | Out-Null}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if((Get-FileHash vendor\miniaudio.h).Hash -ne '7E4F3F13C8FE66DF2080AC3DD12A89193E3C2463CB7F067C798ABD7331CD8EE6'){throw 'miniaudio hash'}
foreach($asset in "content.onnx","voice.onnx","onnxruntime.dll"){if(!(Test-Path "build\$asset")){throw "请先运行 tools\prepare-ai.ps1"}}
if((Get-FileHash build\onnxruntime.dll).Hash -ne "7788F3F38E9A339003F7D7E1BF47F928287CF409BB5273273149E1282FBF503F"){throw "ORT checksum"}
if(!$SkipNative){
 gcc -O2 -c src\ma.c -o build\ma.o -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_DECODING -DMA_NO_ENCODING
 if($LASTEXITCODE){throw 'ma'}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_DECODING -DMA_NO_ENCODING -std=c++17 -shared -O2 -static -s src\audio.cpp build\ma.o -o build\VoiceCore.dll -lole32 -luuid -lwinmm
 if($LASTEXITCODE){throw 'core'}
}
$refs=@('/utf8output','/nologo','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.Web.Extensions.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin','/resource:vendor\username.txt,username','/resource:vendor\account.dat,account')
if($Test){
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_DECODING -DMA_NO_ENCODING -std=c++17 -O2 -static tests\core.cpp build\ma.o -o build\coretest.exe -lole32 -luuid -lwinmm
 if($LASTEXITCODE){throw "native test compile"}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_DECODING -DMA_NO_ENCODING -std=c++17 -O2 -static -s tests\replay.cpp build\ma.o -o build\replay.exe -lole32 -luuid -lwinmm

 if($LASTEXITCODE){throw "replay compile"}
 g++ -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_DECODING -DMA_NO_ENCODING -std=c++17 -O2 -static -s tests\cable_probe.cpp build\ma.o -o build\cable_probe.exe -lole32 -luuid -lwinmm
 if($LASTEXITCODE){throw "CABLE probe compile"}
 & .\build\coretest.exe
 if($LASTEXITCODE){throw "core test"}
 & "$fx\csc.exe" @refs /define:TEST /out:build\Check.exe src\App.cs src\Pages.cs src\Entry.cs
 if($LASTEXITCODE){throw 'compile tests'}
 & .\build\Check.exe
 if($LASTEXITCODE){throw 'ui'}
}
& "$fx\csc.exe" @refs /target:winexe /out:build\VoiceChanger.exe src\App.cs src\Pages.cs src\Entry.cs
if($LASTEXITCODE){throw 'compile app'}



Get-Content docs\第三方来源.md,vendor\mobile-rvc\LICENSE,vendor\mobile-rvc\RVC-MIT.txt,vendor\mobile-rvc\LICENSE-ContentVec,vendor\mobile-rvc\Apache-2.0.txt,vendor\ort\LICENSE,vendor\ort\ThirdPartyNotices.txt |Set-Content build\LICENSE.txt
Get-Content vendor\miniaudio.h -Tail 48 |Add-Content build\LICENSE.txt
& "$fx\csc.exe" /nologo /utf8output /platform:x64 /optimize+ /target:winexe "/lib:$fx\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll /resource:src\Installer.xaml,wizard /resource:build\VoiceChanger.exe,VoiceChanger.exe /resource:build\VoiceCore.dll,VoiceCore.dll /resource:build\LICENSE.txt,LICENSE.txt /resource:build\onnxruntime.dll,onnxruntime.dll /resource:build\content.onnx,content.onnx /resource:build\voice.onnx,voice.onnx /out:release\VoiceChanger-Setup-x64.exe src\Setup.cs
if($LASTEXITCODE){throw 'installer'}
if($Test){
 & "$fx\csc.exe" /nologo /utf8output /platform:x64 /optimize+ /define:TEST "/lib:$fx\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll /resource:src\Installer.xaml,wizard /resource:build\VoiceChanger.exe,VoiceChanger.exe /resource:build\VoiceCore.dll,VoiceCore.dll /resource:build\LICENSE.txt,LICENSE.txt /resource:build\onnxruntime.dll,onnxruntime.dll /resource:build\content.onnx,content.onnx /resource:build\voice.onnx,voice.onnx /out:build\SetupTest.exe src\Setup.cs 
 if($LASTEXITCODE){throw "wizard compile"}
 & .\build\SetupTest.exe
 if($LASTEXITCODE){throw "wizard test"}
 $p=Start-Process .\release\VoiceChanger-Setup-x64.exe -ArgumentList '/check' -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode){throw 'install check'}
 foreach($n in 'VoiceChanger.exe','VoiceCore.dll','LICENSE.txt','content.onnx','voice.onnx','onnxruntime.dll'){
  if((Get-FileHash "build\$n").Hash -ne (Get-FileHash "build\install-test\$n").Hash){throw 'payload'}
 }
}
Get-FileHash release\*.exe,build\VoiceChanger.exe,build\VoiceCore.dll,build\*.onnx,build\onnxruntime.dll,vendor\miniaudio.h | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content docs\SHA256.txt




