$ErrorActionPreference='Stop'
g++ -std=c++17 -O2 -Ivendor/vst3 -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/match90.cpp build/ma.o build/match90.o -o build/matchTest.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
if($LASTEXITCODE){throw 'test failed'}
