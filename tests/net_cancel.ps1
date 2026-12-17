$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$portable=(Resolve-Path "$root\release\免安装版").Path
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$run=Join-Path $root ('build\net-cancel-'+ [guid]::NewGuid().ToString('N'))
$server=$null
$harness=Join-Path $run 'CatalogCancelCheck.exe'
try{
 $server=Start-Process -FilePath (Get-Command python -CommandType Application | Select-Object -First 1).Source -ArgumentList @(('"{0}"' -f (Join-Path $root 'tests\net_cancel_server.py')),('"'+$run+'"')) -PassThru -WindowStyle Hidden
 $portFile=Join-Path $run 'port.txt'
 for($i=0;$i -lt 200 -and -not (Test-Path $portFile);$i++){Start-Sleep -Milliseconds 50}
 if(-not (Test-Path $portFile)){throw 'TLS test server did not start'}
 $port=(Get-Content $portFile -Raw -Encoding ASCII).Trim()
 if(-not (Test-Path $harness)){
  & "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 "/lib:$fx\WPF" /r:System.dll,System.Core.dll,System.Windows.Forms.dll,System.Drawing.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll "/out:$harness" (Join-Path $root 'tests\CatalogCancelCheck.cs')
  if($LASTEXITCODE){throw 'net cancel harness build'}
 }
 & $harness $portable ("https://127.0.0.1:$port/slow?token=secret") (Join-Path $run 'connected.txt')
 if($LASTEXITCODE){throw 'net cancel check'}
}finally{
 if($server -and -not $server.HasExited){try{Stop-Process -Id $server.Id -Force}catch{}}
 foreach($item in @($harness,(Join-Path $run 'key.pem'))){
  if(Test-Path -LiteralPath $item){Remove-Item -LiteralPath $item -Force}
 }
}
