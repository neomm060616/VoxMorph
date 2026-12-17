$ErrorActionPreference='Stop'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 "/lib:$fx\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$PSScriptRoot\..\build\PaletteCheck.exe" "$PSScriptRoot\PaletteCheck.cs"
if($LASTEXITCODE){throw 'palette build'}
& "$PSScriptRoot\..\build\PaletteCheck.exe" "$PSScriptRoot\..\release\免安装版" @args
if($LASTEXITCODE){throw 'palette regression'}
