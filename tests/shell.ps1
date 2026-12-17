$ErrorActionPreference='Stop'
& "$PSScriptRoot\scope.ps1"
& "$PSScriptRoot\profile.ps1"
& "$PSScriptRoot\palette.ps1"
$dir=(Resolve-Path "$PSScriptRoot\..\release\免安装版").Path
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 "/lib:$fx\WPF" /r:System.Management.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll /debug+ "/out:$PSScriptRoot\..\build\ShellCheck.exe" "$PSScriptRoot\ShellCheck.cs"
if($LASTEXITCODE){throw 'shell harness build'}
& "$PSScriptRoot\..\build\ShellCheck.exe" $dir
if($LASTEXITCODE){throw 'shell regression'}
& "$fx\csc.exe" /nologo /platform:x64 "/lib:$fx\WPF" /r:System.IO.Compression.dll,System.Web.Extensions.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$PSScriptRoot\..\build\SkinImageCheck.exe" "$PSScriptRoot\SkinImageCheck.cs"
if($LASTEXITCODE){throw 'theme background harness build'}
& "$PSScriptRoot\..\build\SkinImageCheck.exe" $dir
if($LASTEXITCODE){throw 'theme background regression'}
& "$fx\csc.exe" /nologo /platform:x64 "/out:$PSScriptRoot\..\build\OfflineLifetime.exe" "$PSScriptRoot\OfflineLifetime.cs"
if($LASTEXITCODE){throw 'offline lifetime build'}
& "$PSScriptRoot\..\build\OfflineLifetime.exe" "$dir\VoxMorph.exe"
if($LASTEXITCODE){throw 'offline lifetime regression'}
