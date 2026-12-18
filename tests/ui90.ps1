$ErrorActionPreference='Stop'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$qa="qa-"+[guid]::NewGuid().ToString("N")+".exe"
& "$fx\csc.exe" /nologo /platform:x64 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,UIAutomationTypes.dll,System.Web.Extensions.dll "/out:release\免安装版\$qa" tests\ui90.cs
if($LASTEXITCODE){throw 'UI test build failed'}
Push-Location release\免安装版
try{
 & ".\$qa" ..\..\build
 if($LASTEXITCODE){throw 'UI test failed'}
}finally{Remove-Item -LiteralPath $qa -ErrorAction SilentlyContinue; Pop-Location}
