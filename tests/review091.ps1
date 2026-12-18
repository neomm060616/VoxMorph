$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
 if(!(Test-Path build/ma.o)){throw 'Build Native first'}
 & g++ -std=c++17 -O2 -Ivendor/vst3 -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/review091.cpp build/ma.o build/common.o build/fft.o build/matlabfunctions.o build/dio.o build/stonemask.o build/cheaptrick.o build/d4c.o build/world90.o build/match90.o -o build/review091.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid -static
 if($LASTEXITCODE){throw 'review091 build failed'}
 & .\build\review091.exe
 if($LASTEXITCODE){throw 'review091 regression'}
} finally { Pop-Location }
