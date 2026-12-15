# Development machine only. No downloader is included in the desktop app.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$temp=Join-Path $root 'build\model-export'
New-Item -Force -Type Directory $temp | Out-Null
Push-Location $temp
$old=$env:PYTHONPATH
function Get-VerifiedAsset($name,$url,$hash) {
 if(!(Test-Path $name)){curl.exe --fail --location --retry 3 $url -o $name}
 if($LASTEXITCODE -or (Get-FileHash $name).Hash -ne $hash){throw "Invalid asset $name"}
}
try {
 Get-VerifiedAsset ort.zip https://api.nuget.org/v3-flatcontainer/microsoft.ml.onnxruntime/1.22.1/microsoft.ml.onnxruntime.1.22.1.nupkg 7B091E012DCFEF2F9CC965F2252041101B1840C748FFBC1C18BA047BD6508B1C
 Get-VerifiedAsset content.onnx https://huggingface.co/OpenVoiceOS-Model-Exports/rvc/resolve/7b37aff13712bad07640a3ea22e8d07c1f6ffa9d/contentvec_768l12_q8.onnx 23D4914B29779CD68AF19191405423E82EC978FAFE9C12227DF23D3EBE04D421
 Get-VerifiedAsset voice.pth https://huggingface.co/Nekochu/RVC-VCTK_Voice-sample/resolve/005c2f948ee9dafd7e3aa7f261b4c3a24beebeef/F/All_F/rmvpe/All_Frmvpe.pth 5E5EA6E998CF5EA3DDDEF479166DDFE13C04ECCFF40288A6FD0149A6F2D5478B
 Get-VerifiedAsset synth_modules.py https://raw.githubusercontent.com/nasuiyile/mobile-rvc/0d392d20d67dcb1e167aace1aa14f7c1e362c016/tools/rvc_mobile/synth_modules.py A844252A015E05431CB7CD009DC8CC8B0A4237289DC12144E562175176BDA06A
 python -m zipfile -e ort.zip ort
 if($LASTEXITCODE){throw "ORT"}
 Copy-Item ort/runtimes/win-x64/native/onnxruntime.dll ..
 python "$PSScriptRoot\optimize_content.py"
 if($LASTEXITCODE){throw "ContentVec"}
 python "$PSScriptRoot\export_vctk.py"
 if($LASTEXITCODE){throw "VCTK"}
 Copy-Item content_cpu.onnx ..\content.onnx
 Copy-Item voice.onnx ..
}finally{Pop-Location;$env:PYTHONPATH=$old}
