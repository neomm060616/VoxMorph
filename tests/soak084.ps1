param([ValidateRange(10,28800)][int]$Seconds=60)
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try {
 . .\tools\a1-state.ps1
 $source=(Resolve-Path 'release\免安装版').Path
 Test-A1Assets $source 'tools/a1-assets.sha256'
 $dir=New-Item -ItemType Directory -Path ("build\soak-"+[guid]::NewGuid().ToString("N"))
 foreach($name in 'VoiceCore.dll','VoxMorph.exe','DirectML.dll','onnxruntime.dll','content.onnx','voice.onnx'){
   Copy-Item -LiteralPath (Join-Path $source $name) -Destination $dir.FullName
   if((Get-FileHash (Join-Path $dir.FullName $name)).Hash -ne (Get-FileHash (Join-Path $source $name)).Hash){throw 'copy mismatch'}
 }
 g++ -Ivendor/vst3 -municode -std=c++17 -O1 -static -DMA_ENABLE_ONLY_SPECIFIC_BACKENDS -DMA_ENABLE_WASAPI -DMA_NO_ENGINE -DMA_NO_RESOURCE_MANAGER -DMA_NO_NODE_GRAPH -DMA_NO_ENCODING tests/soak084.cpp build/ma.o -o "build/$($dir.Name)/soak084.exe" -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'compile failed'}
 & "$dir\soak084.exe" $dir.FullName $Seconds
 if($LASTEXITCODE){throw "synthetic soak failed $LASTEXITCODE"}
 Write-Host "PASS synthetic GPU queue and process exit ${Seconds}s"
} finally {Pop-Location}
