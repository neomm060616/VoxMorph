#requires -Version 7.2
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
. "$root\tools\a1-state.ps1"
$dir=Join-Path $root "build\state-$([guid]::NewGuid().ToString('N'))"
New-Item -Type Directory $dir|Out-Null
$log=Join-Path $dir events
$product=Join-Path $dir product
Write-A1Atomic $product 'output'
$hash=(Get-FileHash $product).Hash
$receipt=@{run='A';key='K';output=$hash}
$records=@(
 @{run='A';stage='App';result='started';inputs='K'}
 @{run='A';stage='App';result='passed';inputs='K';output=$hash}
 @{run='B';stage='Native';result='started';inputs='Z'}
)
$lines=$records|ForEach-Object {$_|ConvertTo-Json -Compress}
Write-A1Atomic $log (($lines -join [char]10)+[char]10+'{"run":')
$state=Read-A1History $log
if($state.invalid -ne 1 -or !$state.open.ContainsKey('B/Native')){throw 'torn log'}
if((Get-A1CacheReason $receipt K $product $state Native $false) -ne 'interrupted'){throw 'unfinished stage'}
if((Get-A1CacheReason $receipt K $product $state App $false) -ne 'verified'){throw 'not reusable'}
if((Get-A1CacheReason $receipt Z $product $state App $false) -ne 'inputs-changed'){throw 'input drift'}
if((Get-A1CacheReason $receipt K $product $state App $true) -ne 'forced'){throw 'force'}
Write-A1Atomic $product 'damaged'
if((Get-A1CacheReason $receipt K $product $state App $false) -ne 'output-changed'){throw 'output drift'}
if((Get-A1Baseline $product) -ne 'unverified-baseline'){throw 'baseline'}
if((Get-A1Baseline "$product.absent") -ne 'missing-baseline'){throw 'missing'}
$bad=$false
try{Test-A1Assets $dir "$root\tools\a1-assets.sha256"}catch{$bad=$_.Exception.Message -like 'missing-asset*'}
if(!$bad){throw 'asset not blocked'}
Write-Host 'PASS R69 torn log, interrupted stage, verified reuse, force, drift, missing assets and untrusted baseline'
