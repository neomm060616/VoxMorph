$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
 $dir=New-Item -ItemType Directory -Path "build\factory test.vst3\Contents\x86_64-win" -Force
 $dll=Join-Path $dir.FullName 'factory test.vst3'
 & g++ -shared -static -std=c++17 tests/factory084.cpp -o "build\factory test.vst3\Contents\x86_64-win\factory test.vst3"
 if($LASTEXITCODE){throw 'factory build failed'}
 $exe=(Resolve-Path 'release\免安装版\VoxMorph.exe').Path
 foreach($mode in 'normal','crash','hang','recover'){
  $file=if($mode -eq 'recover'){$dir.Parent.Parent.FullName}else{$dll}
  $info=[Diagnostics.ProcessStartInfo]::new($exe,('--scan-vst3 "'+$file+'"'))
  $info.UseShellExecute=$false
  $info.RedirectStandardOutput=$true
  $info.EnvironmentVariables['VM_FIXTURE']=$mode
  $p=[Diagnostics.Process]::Start($info)
  try{
   if(!$p.WaitForExit(15000)){$p.Kill();throw 'controller hung'}
   $out=$p.StandardOutput.ReadToEnd()
   $expected=if($mode -eq 'crash'){22}elseif($mode -eq 'hang'){21}else{0}
   if($p.ExitCode -ne $expected){throw "$mode exit $($p.ExitCode)"}
   if(!$expected){
    $row=$out|ConvertFrom-Json
    if($row.name -ne 'VM Test Factory' -or $row.category -ne 'Audio Module Class'){throw 'bad data'}
   }elseif($out){throw 'partial data'}
   if(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($p.Id) AND Name='VoxMorph.exe'"){throw 'orphan'}
   Write-Output "PASS factory $mode exit=$expected no child left"
  }finally{$p.Dispose()}
 }
}finally{Pop-Location}

