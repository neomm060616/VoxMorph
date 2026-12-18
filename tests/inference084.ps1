$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
 if(!(Test-Path build/ma.o)){throw 'Build Native first'}
 g++ -Ivendor/vst3 -municode -std=c++17 -O1 -static -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/inference084.cpp build/match90.o build/ma.o -o build/inference084.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'compile failed'}
 & .\build\inference084.exe (Resolve-Path "release\免安装版").Path
 if($LASTEXITCODE){throw 'AI process regression'}
} finally {Pop-Location}
