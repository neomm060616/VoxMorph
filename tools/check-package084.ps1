param([Parameter(Mandatory)][string]$Ledger,[ValidatePattern('^[a-f0-9]{32}$')][string]$A1Run)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root 'release\免安装版'
$setup=Join-Path $root 'release\安装包\VoxMorph-0.8.4-Setup-x64.exe'
$expected=Import-Csv -LiteralPath $Ledger -Encoding utf8
$files=Get-ChildItem -LiteralPath $dir -Force -File
if($expected.Count -ne 14 -or $files.Count -ne 14 -or
 (Compare-Object ($expected.文件|Sort-Object -Unique) ($files.Name|Sort-Object -Unique) -CaseSensitive)){
 throw 'Reviewed payload requires precisely 14 files'
}
. "$PSScriptRoot\a1-state.ps1"
Test-A1Assets $dir "$PSScriptRoot\a1-assets.sha256"
Write-Host 'PASS package runtime/model pins (8 local files)'
$assembly=[Reflection.Assembly]::LoadFile($setup)
$names=$assembly.GetManifestResourceNames()
$extra=$names|Where-Object {$_ -notin @('wizard','brandicon') -and $_ -notin $files.Name}
if($extra -or $names.Count -ne 16){throw 'Unknown installer resources'}
$sha=[Security.Cryptography.SHA256]::Create()
try{
 foreach($item in @{wizard='Installer.xaml';brandicon='VoxMorph.ico'}.GetEnumerator()){
   $stream=$assembly.GetManifestResourceStream($item.Key)
   if(!$stream){throw "Missing installer resource $($item.Key)"}
   try{$hash=[Convert]::ToHexString($sha.ComputeHash($stream))}finally{$stream.Dispose()}
   if($hash -ne (Get-FileHash -LiteralPath "$root\src\$($item.Value)").Hash){throw "Installer resource mismatch $($item.Key)"}
 }
 Write-Host 'Verified installer wizard and brandicon against source.'
 $output=foreach($f in $files){
   if($f.Name -notin $names){throw "Not in installer: $($f.Name)"}
   $stream=$assembly.GetManifestResourceStream($f.Name)
   try{$packed=[Convert]::ToHexString($sha.ComputeHash($stream))}finally{$stream.Dispose()}
   if($packed -ne (Get-FileHash $f.FullName).Hash){throw "Hash mismatch: $($f.Name)"}
   $line=$expected|Where-Object 文件 -eq $f.Name
   if(!$line){throw "Not in reviewed list: $($f.Name)"}
   [pscustomobject]@{file=$f.Name;sha256=$packed;matchesSample=($line.样本SHA256 -eq $packed);review=$line.随包判断;basis=$line.许可依据;release='HOLD'}
 }
 $app=[Reflection.Assembly]::LoadFile((Join-Path $dir 'VoxMorph.exe'))
 if($app.GetManifestResourceNames()|Where-Object {$_ -in 'username','account'}){throw 'Account resources present'}
 if($A1Run){
  $result=Get-Content -Raw -LiteralPath "$root\build\a1-$A1Run.json"|ConvertFrom-Json
  if($result.run -ne $A1Run -or $result.dirty -ne $false -or $result.overall -ne 'passed' -or
    $result.smoke -ne 'passed' -or $result.head -ne (git -C $root rev-parse HEAD) -or
    $result.headTree -ne (git -C $root rev-parse 'HEAD^{tree}') -or (git -C $root status --porcelain)){
    throw 'Need clean A1 pass on this commit'
  }
  foreach($binary in 'VoiceCore.dll','VoxMorph.exe'){
    $proofRows=@($result.artifacts|Where-Object file -eq $binary)
    if($proofRows.Count -ne 1 -or $proofRows[0].sha256 -ne ($output|Where-Object file -eq $binary).sha256){
      throw "Installer differs from A1 result for $binary"
    }
  }
  Push-Location -LiteralPath $dir
  try{
    $exports=& objdump -p VoiceCore.dll
    if($LASTEXITCODE -or ($exports -match '\bfixture\w*084\b')){throw 'Unexpected native test exports or unreadable DLL'}
    foreach($api in 'fxCount084','fxParam084','fxEditor084','fxWrite084','fxReceipt084'){
      if(!($exports -cmatch ("\s"+$api+"$"))){throw "Missing $api"}
    }
  }finally{Pop-Location}
  Write-Host "PASS clean A1 $A1Run matches installer binaries, production VST3 exports verified"
 }
 $binaryHash=(Get-FileHash -LiteralPath $setup).Hash
 $map=Join-Path $root 'build\VoiceCore.map'
 $ledgerHash=(Get-FileHash -LiteralPath $Ledger).Hash
 $proof=[ordered]@{
  head=(git -C $root rev-parse HEAD);dirty=[bool](git -C $root status --porcelain)
  a1Run=$A1Run;installer=$binaryHash;ledger=$ledgerHash;map=(Get-FileHash -LiteralPath $map).Hash
  resources=$names.Count;guest=$true;release='HOLD';payload=$output
 }
 Write-A1Atomic "$root\build\package-$binaryHash.json" ($proof|ConvertTo-Json -Depth 5)
 Write-Host "PASS installer SHA256 $binaryHash"
 $output|Export-Csv "$root\build\package084.csv" -Encoding utf8BOM
 Write-Host "Compared $($files.Count) files; no embedded account resources. Distribution HOLD."
}finally{$sha.Dispose()}
