# Verify the local guest installer. Does not run setup or modify any profile.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Ledger,
 [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{32}$')][string]$A1Run,
 [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{32}$')][string]$PriorRun
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$checker=Join-Path $root 'tools/check-package084.ps1'
$prior=Get-Content -LiteralPath "$root\build\a1-$PriorRun.json" -Raw|ConvertFrom-Json
if($prior.overall -ne 'passed' -or $prior.head -eq (git -C $root rev-parse HEAD)){throw 'Need a prior successful run from a different commit'}
$log=& pwsh -NoProfile -File $checker -Ledger $Ledger -A1Run $PriorRun 2>&1
if(!$LASTEXITCODE -or ($log|Out-String) -notmatch 'Need clean A1 pass on this commit'){throw 'Old receipt rejection not verified'}
Write-Host 'PASS older successful A1 receipt rejected'
& pwsh -NoProfile -File $checker -Ledger $Ledger -A1Run $A1Run
if($LASTEXITCODE){throw 'Current installer failed verification'}
