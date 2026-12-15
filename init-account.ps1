$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if((Test-Path vendor/account.dat) -or (Test-Path vendor/username.txt)){throw '本机配置已存在。更换前请先备份并移走 vendor 下的 account.dat 和 username.txt。'}
$name=Read-Host '本地账号'
$secret=Read-Host '本地密码' -AsSecureString
$ptr=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
try{
 $salt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
 $value=[Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2([Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr),$salt,600000,[Security.Cryptography.HashAlgorithmName]::SHA256,32)
 [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'vendor/username.txt'),$name)
 [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'vendor/account.dat'),[Convert]::ToHexString($salt)+[Convert]::ToHexString($value))
}finally{[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr);$secret.Dispose()}
