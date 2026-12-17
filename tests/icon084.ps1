$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$exe=Join-Path $root 'build\IconCheck.exe'
try{
 & "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 /target:exe "/out:$exe" (Join-Path $root 'src\Icon084.cs') (Join-Path $root 'tests\IconCheck.cs')
 if($LASTEXITCODE){throw 'icon check build'}
 $raw=Select-String -Path (Join-Path $root 'src\App.cs'),(Join-Path $root 'src\Pages.cs') -Pattern '\\uE[0-9A-Fa-f]{3}' | Select-Object -First 1
 if($raw){throw ('raw icon glyph remains at '+$raw.Path+':'+$raw.LineNumber)}
 & $exe
 if($LASTEXITCODE){throw 'icon check run'}
}finally{
 if(Test-Path -LiteralPath $exe){Remove-Item -LiteralPath $exe -Force -ErrorAction SilentlyContinue}
}
