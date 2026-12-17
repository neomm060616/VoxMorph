$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
 if(!(Test-Path build/ma.o)){throw 'Build Native first'}
 g++ -Ivendor/vst3 -std=c++17 -O1 -static -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/send_gate.cpp build/ma.o -o build/send_gate.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'compile failed'}
 & .\build\send_gate.exe
 if($LASTEXITCODE){throw 'gate regression'}
} finally {Pop-Location}
