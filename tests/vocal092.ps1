$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$qa="qa-vocal-"+[guid]::NewGuid().ToString('N')+".exe"
Push-Location $repo
try{
 & "$fx\csc.exe" /nologo /platform:x64 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Web.Extensions.dll "/out:release\免安装版\$qa" tests\vocal092.cs
 if($LASTEXITCODE){throw 'vocal UI test build failed'}
 Push-Location 'release\免安装版'
 try{
  & ".\$qa" "$repo\build\vocal-test092" "$repo\build\vocal-qa-out"
  if($LASTEXITCODE){throw 'vocal UI test failed'}
 }finally{ Remove-Item -LiteralPath "$repo\release\免安装版\$qa" -ErrorAction SilentlyContinue; Pop-Location }
}finally{ Pop-Location }
