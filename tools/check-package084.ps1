param([Parameter(Mandatory)][string]$Ledger)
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
 $binaryHash=(Get-FileHash -LiteralPath $setup).Hash
 $map=Join-Path $root 'build\VoiceCore.map'
 $ledgerHash=(Get-FileHash -LiteralPath $Ledger).Hash
 $proof=[ordered]@{
  head=(git -C $root rev-parse HEAD);dirty=[bool](git -C $root status --porcelain)
  installer=$binaryHash;ledger=$ledgerHash;map=(Get-FileHash -LiteralPath $map).Hash
  resources=$names.Count;guest=$true;release='HOLD';payload=$output
 }
 Write-A1Atomic "$root\build\package-$binaryHash.json" ($proof|ConvertTo-Json -Depth 5)
 Write-Host "PASS installer SHA256 $binaryHash"
 $output|Export-Csv "$root\build\package084.csv" -Encoding utf8BOM
 Write-Host "Compared $($files.Count) files; no embedded account resources. Distribution HOLD."
}finally{$sha.Dispose()}
