$ErrorActionPreference='Stop'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 "/lib:$fx\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$PSScriptRoot\..\build\ScopeCheck.exe" "$PSScriptRoot\ScopeCheck.cs"
if($LASTEXITCODE){throw 'scope build'}
& "$PSScriptRoot\..\build\ScopeCheck.exe" "$PSScriptRoot\..\release\免安装版\VoxMorph.exe" @args
if($LASTEXITCODE){throw 'scope regression'}
