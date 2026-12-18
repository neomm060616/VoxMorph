$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
 & g++ -std=c++17 -Ivendor/vst3 -shared -static tests/gain084.cpp -o build/gain084.vst3
 if($LASTEXITCODE){throw 'gain fixture build'}
 & g++ -Ivendor/vst3 -municode -std=c++17 -O1 -static -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/effect084.cpp build/match90.o build/ma.o -o build/effect084.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'effect build'}
 & .\build\effect084.exe (Resolve-Path "release\免安装版\VoxMorph.exe").Path (Resolve-Path build/gain084.vst3).Path
 if($LASTEXITCODE){throw 'effect failure'}
}finally{Pop-Location}
