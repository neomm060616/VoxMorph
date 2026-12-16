$ErrorActionPreference="Stop"
Set-Location (Join-Path $PSScriptRoot "..")
$CredentialRoot=(Resolve-Path vendor).Path
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $appFiles=@('App','Pages','Studio','Reference','Session','External','Workbench','Remote','ConsolePage','ConsoleState','Modules','VoiceValidation','Dubbing','Tuning','Workspace','MaskTools','Catalog','Scenes','Entry')|ForEach-Object {"src\$_.cs"}
 $refs=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.Web.Extensions.dll,System.Management.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin',"/resource:$CredentialRoot\username.txt,username","/resource:$CredentialRoot\account.dat,account")
& "$fx\csc.exe" @refs /main:CheckModules /out:build\Check080.exe @appFiles tests\Modules080.cs
if($LASTEXITCODE){throw "compile"}
& .\build\Check080.exe @args
exit $LASTEXITCODE
