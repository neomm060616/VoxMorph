$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
 $plugin=(Resolve-Path 'build\DPF-Plugins-v1.7\3BandEQ.vst3\Contents\x86_64-win\3BandEQ.vst3').Path
 if((Get-FileHash -LiteralPath $plugin).Hash -ne '6EE75ED5A854D4E939C3CA1ABFCF15AE58889A1682CC1620851EA7C4754F7BBF'){throw 'unexpected test binary'}
 $dir=New-Item -Type Directory -Path ("build\fxui-"+[guid]::NewGuid().ToString("N"))
 Copy-Item -LiteralPath 'release\免安装版\VoxMorph.exe' -Destination $dir.FullName
 & g++ -std=c++17 -Ivendor/vst3 -shared -static tests/gain084.cpp -o "build/$($dir.Name)/gain084.vst3"
 if($LASTEXITCODE){throw 'fixture compile'}
 & g++ -Ivendor/vst3 -shared -std=c++17 -O1 -static -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/effect_ui084.cpp build/ma.o -o "build/$($dir.Name)/VoiceCore.dll" -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'compile'}
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 & "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 "/lib:$fx\WPF" /r:System.Web.Extensions.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$dir\EffectUiCheck.exe" tests\EffectUiCheck.cs
 if($LASTEXITCODE){throw 'UI harness compile'}
 & "$dir\EffectUiCheck.exe" $plugin
 if($LASTEXITCODE){throw 'UI parameter test'}
}finally{Pop-Location}
