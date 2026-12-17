# Local-only A1 build receipts. No paths or user data in event payloads.
function Get-A1Digest([string]$Text){
 [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Text)))
}
function Write-A1Atomic([string]$Path,[string]$Text){
 $tmp="$Path.$([guid]::NewGuid().ToString('N')).tmp"
 try{
  $data=[Text.Encoding]::UTF8.GetBytes($Text)
  $stream=[IO.File]::Open($tmp,'CreateNew','Write','None')
  try{$stream.Write($data);$stream.Flush($true)}finally{$stream.Dispose()}
  [IO.File]::Move($tmp,$Path,$true)
 }finally{if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
}
function Open-A1Lock([string]$Path){
 try{[IO.File]::Open($Path,'OpenOrCreate','ReadWrite','None')}
 catch{throw 'A1 build locked or inaccessible'}
}
function Read-A1History([string]$Path){
 $history=@{open=@{};verified=@{};invalid=0}
 if(!(Test-Path -LiteralPath $Path)){return $history}
 foreach($line in [IO.File]::ReadLines($Path)){
  if(!$line.Trim()){continue}
  try{$e=ConvertFrom-Json -InputObject $line -AsHashtable -ErrorAction Stop}
  catch{$history.invalid++;continue}
  if(!$e.run -or !$e.stage){continue}
  $id="$($e.run)/$($e.stage)"
  if($e.result -eq 'started'){$history.open[$id]=$e}
  elseif($e.result -eq 'interrupted' -and $e.source){$history.open.Remove($e.source)}
  elseif($e.result -in 'failed','passed','blocked','partial','not-run','cached'){
   if($e.result -eq 'passed' -and $e.output -and $history.open.ContainsKey($id) -and $history.open[$id].inputs -eq $e.inputs){$history.verified[$id]=$e}
   $history.open.Remove($id)
  }
 }
 return $history
}
function Get-A1CacheReason($Receipt,$Key,$Output,$History,$Stage,[bool]$Forced){
 if($Forced){return 'forced'}
 if($History.open.Values|Where-Object stage -eq $Stage){return 'interrupted'}
 if(!(Test-Path -LiteralPath $Output -PathType Leaf)){return 'output-missing'}
 if(!$Receipt){return 'no-receipt'}
 $e=$History.verified["$($Receipt.run)/$Stage"]
 if(!$e -or $e.inputs -ne $Receipt.key -or $e.output -ne $Receipt.output){return 'unverified-receipt'}
 if($Receipt.key -ne $Key){return 'inputs-changed'}
 if((Get-FileHash -LiteralPath $Output).Hash -ne $Receipt.output){return 'output-changed'}
 return 'verified'
}
function Get-A1Baseline([string]$Path){
 if(!(Test-Path -LiteralPath $Path -PathType Leaf)){return 'missing-baseline'}
 $digest=(Get-FileHash -LiteralPath $Path).Hash
 # Recorded Windows x64 0.8.3 comparison artifact, design 56.
 if($digest -ne 'CF3ACDD2006E6BA94C3BA120178F1E62BC8A8532C7AF5D7C451CA3EE63D7C816'){return 'unverified-baseline'}
 return $digest
}
function Test-A1Assets([string]$Directory,[string]$Manifest){
 $lines=Get-Content -LiteralPath $Manifest
 $names=@{}
 foreach($line in $lines){
  if($line -notmatch '^([0-9A-F]{64})  ([a-z0-9_-]+\.(?:onnx|dll))$'){throw 'Invalid asset manifest'}
  $file=$Matches[2];$expected=$Matches[1]
  if($names.ContainsKey($file)){throw 'Duplicate asset'}
  $names[$file]=$true
  $path=Join-Path $Directory $file
  if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "missing-asset $file"}
  if((Get-FileHash -LiteralPath $path).Hash -ne $expected){throw "asset-mismatch $file"}
 }
 if($names.Count -ne 8){throw 'Incomplete asset manifest'}
}
