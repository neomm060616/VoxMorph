$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
Push-Location $root
try{
 & g++ -std=c++17 -O2 -static tests\host_protocol_test.cpp -o build\host_protocol_test.exe -lshell32
 if($LASTEXITCODE){throw 'host protocol test build'}
 & .\build\host_protocol_test.exe
 if($LASTEXITCODE){throw 'host protocol test'}
}finally{Pop-Location -ErrorAction SilentlyContinue}
