# Local synthetic signals only. No physical endpoints or plugin downloads.
[CmdletBinding()]
param([switch]$ThirdParty)
$ErrorActionPreference='Stop'
$cases=@('host_protocol','stream_protocol','inference084','plugin084','effect084')
if($ThirdParty){$cases+=@('thirdparty084','effect_ui084')}
foreach($case in $cases){
 Write-Host "Running $case"
 & pwsh -NoProfile -File (Join-Path $PSScriptRoot "$case.ps1")
 if($LASTEXITCODE -ne 0){throw "Failed: $case"}
}
Write-Host "PASS isolation suite ($($cases.Count) scripts)"
