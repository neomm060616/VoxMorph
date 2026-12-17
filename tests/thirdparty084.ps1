$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
 $plugin=(Resolve-Path 'build\DPF-Plugins-v1.7\3BandEQ.vst3\Contents\x86_64-win\3BandEQ.vst3').Path
 if((Get-FileHash -LiteralPath $plugin).Hash -ne '6EE75ED5A854D4E939C3CA1ABFCF15AE58889A1682CC1620851EA7C4754F7BBF'){throw 'unexpected test binary'}
 & g++ -Ivendor/vst3 -municode -std=c++17 -O1 -static -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/thirdparty084.cpp build/ma.o -o build/thirdparty084.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'compile'}
 & .\build\thirdparty084.exe (Resolve-Path 'release\免安装版\VoxMorph.exe').Path $plugin
 if($LASTEXITCODE){throw 'third party test'}
}finally{Pop-Location}
