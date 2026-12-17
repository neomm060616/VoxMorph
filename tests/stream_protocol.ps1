$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
Push-Location $root
try{
 & g++ -std=c++17 -O2 -static tests\stream_protocol_test.cpp -o build\stream_protocol_test.exe -lshell32
 if($LASTEXITCODE){throw 'stream protocol test build'}
 & .\build\stream_protocol_test.exe
 if($LASTEXITCODE){throw 'stream protocol test'}
}finally{Pop-Location -ErrorAction SilentlyContinue}
