# Supplemental checks against an already built guest directory. No physical endpoints.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Handoff,[switch]$ThirdParty)
$ErrorActionPreference='Stop'
$Handoff=(Resolve-Path -LiteralPath $Handoff).Path
Push-Location "$PSScriptRoot\.."
try{
 $env:PYTHONUTF8='1'
 & python tools/progress084.py $Handoff
 if($LASTEXITCODE){throw 'ledger drift'}
 & python tests/design084.py $Handoff
 if($LASTEXITCODE){throw 'document mismatch'}
 & python tools/issues084.py test
 if($LASTEXITCODE){throw 'local issue reopen'}
 foreach($suite in 'a1-state','net_cancel','isolation084'){
  $options=@()
  if($suite -eq 'isolation084' -and $ThirdParty){$options+='-ThirdParty'}
  & pwsh -NoProfile -File "tests/$suite.ps1" @options
  if($LASTEXITCODE){throw "$suite failed"}
 }
 & python tests/rvc_compare084.py
 if($LASTEXITCODE){throw 'engine baseline failed'}
 Write-Host 'PASS A1 local supplements; manual and hardware checks excluded'
}finally{Pop-Location}
