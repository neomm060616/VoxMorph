param([Parameter(Mandatory)][string]$Ledger)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root 'release\免安装版'
$setup=Join-Path $root 'release\安装包\VoxMorph-0.8.4-Setup-x64.exe'
$expected=Import-Csv -LiteralPath $Ledger -Encoding utf8
$files=Get-ChildItem -LiteralPath $dir -File
$assembly=[Reflection.Assembly]::LoadFile($setup)
$names=$assembly.GetManifestResourceNames()
$extra=$names|Where-Object {$_ -notin @('wizard','brandicon') -and $_ -notin $files.Name}
if($extra){throw 'Unknown installer resources'}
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
 $output|Export-Csv "$root\build\package084.csv" -Encoding utf8BOM
 Write-Host "Compared $($files.Count) files; no embedded account resources. Distribution HOLD."
}finally{$sha.Dispose()}
