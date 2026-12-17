param(
 [string]$Setup='',
 [string]$InstallDir='',
 [string]$OutDir='',
 [switch]$DesktopShortcut
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
if($Setup -eq ''){$Setup=Join-Path $root 'build\r40c-preview\安装包\VoxMorph-0.8.4-Setup-x64.exe'}
if($InstallDir -eq ''){$InstallDir=Join-Path $root 'build\t40-install\VoxMorph'}
if($OutDir -eq ''){$OutDir=Join-Path $root 'build\t40-evidence'}
$Setup=(Resolve-Path -LiteralPath $Setup).Path
$InstallDir=[IO.Path]::GetFullPath($InstallDir)
$OutDir=[IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$log=Join-Path $OutDir 't40-install-run.log'
$frames=Join-Path $OutDir 'install-frames'
New-Item -ItemType Directory -Path $frames -Force | Out-Null
Get-ChildItem -LiteralPath $frames -Filter '*.png' -ErrorAction SilentlyContinue | Remove-Item -Force
function Say([string]$s){
 $line=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff')+' '+$s
 Write-Host $line
 Add-Content -LiteralPath $log -Value $line -Encoding UTF8
}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
public class T40Snap {
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; }
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a,uint b,bool attach);
 [DllImport("user32.dll")] public static extern IntPtr SetFocus(IntPtr h);
 [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
 [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int n);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 public static string Capture(IntPtr hwnd,string path){
  RECT r;
  if(!GetWindowRect(hwnd,out r))return "GetWindowRect failed";
  int w=Math.Max(1,r.Right-r.Left),h=Math.Max(1,r.Bottom-r.Top);
  using(var bmp=new Bitmap(w,h))
  using(var g=Graphics.FromImage(bmp)){
   g.CopyFromScreen(r.Left,r.Top,0,0,bmp.Size);
   bmp.Save(path,ImageFormat.Png);
  }
  return r.Left+","+r.Top+","+w+","+h;
 }
 public static void Front(IntPtr hwnd){
  ShowWindow(hwnd,9);
  SetWindowPos(hwnd,new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0040);
  IntPtr fg=GetForegroundWindow();
  uint pid;
  uint fgThread=GetWindowThreadProcessId(fg,out pid);
  uint targetThread=GetWindowThreadProcessId(hwnd,out pid);
  uint cur=GetCurrentThreadId();
  AttachThreadInput(cur,fgThread,true);
  AttachThreadInput(cur,targetThread,true);
  BringWindowToTop(hwnd);
  SetForegroundWindow(hwnd);
  SetFocus(hwnd);
  AttachThreadInput(cur,targetThread,false);
  AttachThreadInput(cur,fgThread,false);
 }
 public static string Foreground(){
  IntPtr fg=GetForegroundWindow();
  uint pid;
  uint t=GetWindowThreadProcessId(fg,out pid);
  return "fg="+fg+" tid="+t+" pid="+pid;
 }
 public static void NotTop(IntPtr hwnd){ SetWindowPos(hwnd,new IntPtr(-2),0,0,0,0,0x0001|0x0002); }
 public static void Screen(string path,int x,int y,int w,int h){
  using(var bmp=new Bitmap(w,h))
  using(var g=Graphics.FromImage(bmp)){ g.CopyFromScreen(x,y,0,0,bmp.Size); bmp.Save(path,ImageFormat.Png); }
 }
}
'@
$REG='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VoxMorphOffline084'
function Uia([string]$name,[int]$timeoutMs=20000){
 $root=[System.Windows.Automation.AutomationElement]::RootElement
 $sw=[Diagnostics.Stopwatch]::StartNew()
 while($sw.ElapsedMilliseconds -lt $timeoutMs){
  $cond=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,$name)
  $w=$root.FindFirst([System.Windows.Automation.TreeScope]::Children,$cond)
  if($w){return $w}
  Start-Sleep -Milliseconds 40
 }
 return $null
}
function ById($win,[string]$id){
 $cond=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
 return $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$cond)
}
function UiMap($win){
 $map=@{}
 $all=$win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
 foreach($e in $all){
  $a=$e.Current.AutomationId
  if($a -and -not $map.ContainsKey($a)){$map[$a]=$e}
 }
 return $map
}
function WaitById($win,[string]$id,[int]$timeoutMs=20000){
 $hwnd=[IntPtr]$win.Current.NativeWindowHandle
 $sw=[Diagnostics.Stopwatch]::StartNew()
 while($sw.ElapsedMilliseconds -lt $timeoutMs){
  try{
   $fresh=[System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
   $map=UiMap $fresh
   if($map.ContainsKey($id)){return $map[$id]}
  }catch{}
  Start-Sleep -Milliseconds 80
 }
 return $null
}
function TopDialogs(){
 $root=[System.Windows.Automation.AutomationElement]::RootElement
 return $root.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition)
}
function LinkInfo([string]$f){
 if(-not (Test-Path -LiteralPath $f)){return 'ABSENT'}
 try{
  $sh=New-Object -ComObject WScript.Shell
  $s=$sh.CreateShortcut($f)
  return "target=$($s.TargetPath); working=$($s.WorkingDirectory); icon=$($s.IconLocation); arguments=$($s.Arguments)"
 }catch{return "ERROR $($_.Exception.Message)"}
}
$smLink=Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\VoxMorph 0.8.4.lnk'
$dkLink=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'VoxMorph 0.8.4.lnk'
$regExisted=Test-Path $REG
Say "=== T40 install/uninstall run ==="
Say "setup=$Setup"
Say "installDir=$InstallDir"
 Say "setupSHA256=$((Get-FileHash -LiteralPath $Setup -Algorithm SHA256).Hash)"
 Say "desktopShortcutRequested=$([bool]$DesktopShortcut)"
Say "prior uninstallKey=$regExisted"
if($regExisted){
 reg.exe export 'HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VoxMorphOffline084' (Join-Path $OutDir 'prior-uninstall-084.reg') /y | Out-Null
 Get-ItemProperty $REG | Format-List | Out-String | Add-Content -LiteralPath $log -Encoding UTF8
}
Say "prior startMenu=$smLink :: $(LinkInfo $smLink)"
Say "prior desktop=$dkLink :: $(LinkInfo $dkLink)"
Say "prior installDirExists=$(Test-Path -LiteralPath $InstallDir)"
$running=Get-Process -Name VoxMorph -ErrorAction SilentlyContinue
if($running){ throw 'VoxMorph is running; close it before the install test' }
if($regExisted){ throw 'A prior VoxMorphOffline084 uninstall record exists; refusing to disturb it' }
if(Test-Path -LiteralPath $InstallDir){ throw "Install target already exists: $InstallDir" }

# --- install ---
$err=$null
$p=$null
try{
 $p=Start-Process -FilePath $Setup -PassThru
 Say "installer pid=$($p.Id) started"
 $win=Uia 'VoxMorph · 离线安装'
 if($null -eq $win){throw 'installer window not found'}
 $hwnd=[IntPtr]$win.Current.NativeWindowHandle
 Say "installer hwnd=$hwnd rect=$($win.Current.BoundingRectangle)"
 [T40Snap]::Front($hwnd)
 Start-Sleep -Milliseconds 3000
 Say "after front $([T40Snap]::Foreground())"
 $win=[System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
 $waitEdit=WaitById $win 'path' 15000
 if($null -eq $waitEdit){
  $cnt=-1
  try{$cnt=$win.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition).Count}catch{}
  throw "installer UI did not become ready (path edit absent, descendants=$cnt, $([T40Snap]::Foreground()))"
 }
 Say 'installer UI tree ready'
 [T40Snap]::Front($hwnd)
 Start-Sleep -Milliseconds 1200
 $rect=[T40Snap]::Capture($hwnd,(Join-Path $OutDir 'install-01-ready-before-path.png'))
 Say "ready-before-path rect=$rect"
 $edit=ById $win 'path'
 $vp=$edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
 $vp.SetValue($InstallDir)
 Start-Sleep -Milliseconds 400
 $hint=(WaitById $win 'hint' 5000).Current.Name
 $install=WaitById $win 'install' 5000
 $heading=(WaitById $win 'heading' 5000).Current.Name
 if($DesktopShortcut){
  $desk=WaitById $win 'desktop' 5000
  $tp=$desk.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
  if($tp.Current.ToggleState -ne 'On'){$tp.Toggle()}
  Say "desktop checkbox state=$($tp.Current.ToggleState)"
 }
 Say "path value=$($vp.Current.Value)"
 Say "after path: heading=$heading hint=$hint installEnabled=$($install.Current.IsEnabled) installName=$($install.Current.Name)"
 [T40Snap]::Front($hwnd)
 Start-Sleep -Milliseconds 300
 $rect=[T40Snap]::Capture($hwnd,(Join-Path $OutDir 'install-02-ready.png'))
 Say "ready rect=$rect"
 if(-not $install.Current.IsEnabled){throw 'install button is disabled after path entry'}
 $sw=[Diagnostics.Stopwatch]::StartNew()
 $install.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Say 'install button invoked'
 # Capture the real in-progress UI without UIA calls: the installer UI thread
 # is busy extracting, so an earlier UIA query blocked until completion.
 $burst=0
 while($sw.ElapsedMilliseconds -lt 8000 -and -not $p.HasExited){
  $burst++
  [T40Snap]::Capture($hwnd,(Join-Path $frames ("frame-{0:d3}.png" -f $burst))) | Out-Null
  Start-Sleep -Milliseconds 60
 }
 Say "progress capture burst frames=$burst elapsed=$([int]$sw.Elapsed.TotalMilliseconds)ms"
 $last=''
 $i=$burst
 $complete=$false
 while($sw.ElapsedMilliseconds -lt 90000){
  if($p.HasExited){ throw 'installer exited before completion' }
  $i++
  if($i -le 260){
   [T40Snap]::Capture($hwnd,(Join-Path $frames ("frame-{0:d3}.png" -f $i))) | Out-Null
  }
  $map=$null
  try{$win=[System.Windows.Automation.AutomationElement]::FromHandle($hwnd)}catch{}
  try{$map=UiMap $win}catch{}
  if($null -eq $map){throw 'installer window disappeared while installing'}
  $h=$map['heading'].Current.Name
  $s=$map['status'].Current.Name
  $barNode=$map['bar']
  $val=''
  try{$val=$barNode.GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current.Value}catch{}
  $cur="heading=$h status=$s bar=$val"
  if($cur -ne $last){
   Say ("t={0:0} ms {1}" -f $sw.Elapsed.TotalMilliseconds,$cur)
   $last=$cur
  }
  if($h -eq '安装完成'){ $complete=$true; break }
  Start-Sleep -Milliseconds 70
 }
 if(-not $complete){throw 'install completion page not observed within 90s'}
 [T40Snap]::Front($hwnd)
 Start-Sleep -Milliseconds 200
 $rect=[T40Snap]::Capture($hwnd,(Join-Path $OutDir 'install-03-complete.png'))
 Say "complete rect=$rect elapsed=$([int]$sw.Elapsed.TotalMilliseconds)ms"
 $doneMap=UiMap $win
 $detail=$doneMap['detail'].Current.Name
 $status=$doneMap['status'].Current.Name
 Say "complete page status=$status detail=$detail"
 Say "post-install registry:"
 if(Test-Path $REG){
  $props=Get-ItemProperty $REG
  foreach($name in 'DisplayName','DisplayVersion','DisplayIcon','UninstallString','InstallLocation','RvcWindow'){
   $v=$props.$name
   Say "  $name=$v"
  }
 }else{Say '  registry key ABSENT (unexpected)'}
 $files=Get-ChildItem -LiteralPath $InstallDir -Force | Sort-Object Name
 Say "installed files: count=$($files.Count) totalBytes=$(($files | Measure-Object Length -Sum).Sum)"
 foreach($f in $files){ Say ("  {0} {1} {2}" -f $f.Name,$f.Length,$f.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')) }
 Say "installed VoxMorph.exe SHA256=$((Get-FileHash -LiteralPath (Join-Path $InstallDir 'VoxMorph.exe') -Algorithm SHA256).Hash)"
 Say "installed Setup.exe SHA256=$((Get-FileHash -LiteralPath (Join-Path $InstallDir 'Setup.exe') -Algorithm SHA256).Hash) sameAsSource=$((Get-FileHash -LiteralPath $Setup -Algorithm SHA256).Hash -eq (Get-FileHash -LiteralPath (Join-Path $InstallDir 'Setup.exe') -Algorithm SHA256).Hash)"
 Say "installed VoiceCore.dll SHA256=$((Get-FileHash -LiteralPath (Join-Path $InstallDir 'VoiceCore.dll') -Algorithm SHA256).Hash)"
 Say "startMenu after=$(LinkInfo $smLink)"
 Say "desktop after=$(LinkInfo $dkLink)"
 $staging=Get-ChildItem -LiteralPath $InstallDir -Force -Directory | Where-Object Name -like '.vc-*'
 Say "leftover staging dirs=$(($staging | Measure-Object).Count)"
 $btn=$doneMap['install']
 Say "complete button name=$($btn.Current.Name)"
 $closedByButton=$false
 try{
  $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
  $closedByButton=$true
 }catch{
  Say "complete button invoke failed: $($_.Exception.Message); closing with WM_CLOSE"
 }
 if(-not $closedByButton){ [T40Snap]::PostMessage($hwnd,0x0010,[IntPtr]::Zero,[IntPtr]::Zero) | Out-Null }
 $p.WaitForExit(5000) | Out-Null
 Say "installer closed exited=$($p.HasExited)"
}catch{
 $err=$_
 Say "INSTALL ERROR: $($_.Exception.Message)"
 if($p -and -not $p.HasExited){ try{ [T40Snap]::Screen((Join-Path $OutDir 'install-error-screen.png'),0,0,1920,1080) }catch{} }
}finally{
 if($p -and -not $p.HasExited){ try{$p.Kill()}catch{} }
}
if($err){ throw $err }

# --- uninstall ---
$err2=$null
$u=$null
try{
 $installedSetup=Join-Path $InstallDir 'Setup.exe'
 $u=Start-Process -FilePath $installedSetup -ArgumentList '/remove' -PassThru
 Say "uninstall launcher pid=$($u.Id) args=/remove"
 $confirm=$null
 $until=(Get-Date).AddSeconds(20)
 while((Get-Date) -lt $until -and $null -eq $confirm){
  foreach($w in (TopDialogs)){
   if($w.Current.Name -eq '卸载'){ $confirm=$w; break }
  }
  if($null -eq $confirm){Start-Sleep -Milliseconds 80}
 }
 if($null -eq $confirm){throw 'uninstall confirmation dialog not found'}
 $ch=[IntPtr]$confirm.Current.NativeWindowHandle
 [T40Snap]::Front($ch)
 Start-Sleep -Milliseconds 400
 $rect=[T40Snap]::Capture($ch,(Join-Path $OutDir 'uninstall-01-confirm.png'))
 Say "uninstall confirm hwnd=$ch rect=$rect"
 $cdesc=$confirm.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
 $yes=$null
 foreach($e in $cdesc){
  $t=$e.Current.ControlType.ProgrammaticName
  $n=$e.Current.Name
  if($t -eq 'ControlType.Text' -and $n){ Say "  confirm text=$n" }
  if($t -eq 'ControlType.Button' -and $e.Current.IsEnabled){
   Say "  confirm button='$n'"
   if($n -match '^是'){ $yes=$e }
  }
 }
 if($null -eq $yes){throw 'uninstall Yes button not found'}
 $yes.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Say 'uninstall confirmation accepted'
 $done=$null
 $until=(Get-Date).AddSeconds(30)
 while((Get-Date) -lt $until -and $null -eq $done){
  foreach($w in (TopDialogs)){
   if($w.Current.ClassName -ne '#32770'){continue}
   try{
    $desc=$w.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
    foreach($e in $desc){
     if($e.Current.ControlType.ProgrammaticName -eq 'ControlType.Text' -and $e.Current.Name -like '*已卸载*'){ $done=$w; break }
    }
   }catch{}
   if($null -ne $done){break}
  }
  if($null -eq $done){Start-Sleep -Milliseconds 100}
 }
 if($null -eq $done){throw 'uninstall completion dialog not found'}
 $dh=[IntPtr]$done.Current.NativeWindowHandle
 [T40Snap]::Front($dh)
 Start-Sleep -Milliseconds 400
 $rect=[T40Snap]::Capture($dh,(Join-Path $OutDir 'uninstall-02-complete.png'))
 Say "uninstall completion hwnd=$dh rect=$rect"
 $ddesc=$done.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
 $ok=$null
 foreach($e in $ddesc){
  if($e.Current.ControlType.ProgrammaticName -eq 'ControlType.Text' -and $e.Current.Name){ Say "  done text=$($e.Current.Name)" }
  if($e.Current.ControlType.ProgrammaticName -eq 'ControlType.Button' -and $e.Current.IsEnabled){ Say "  done button='$($e.Current.Name)'"; if($e.Current.Name -match '确定|OK'){ $ok=$e } }
 }
 if($null -eq $ok){throw 'uninstall OK button not found'}
 $ok.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
 Say 'uninstall completion acknowledged'
 Start-Sleep -Milliseconds 500
 Say "post-uninstall uninstallKey=$(Test-Path $REG)"
 Say "post-uninstall installDirExists=$(Test-Path -LiteralPath $InstallDir)"
 if(Test-Path -LiteralPath $InstallDir){ Get-ChildItem -LiteralPath $InstallDir -Force | ForEach-Object { Say "  leftover $($_.Name)" } }
 Say "post-uninstall startMenu=$(LinkInfo $smLink)"
 Say "post-uninstall desktop=$(LinkInfo $dkLink)"
 $guest=Join-Path $env:LOCALAPPDATA 'VoxMorph\0.8.4\Guest'
 Say "post-uninstall guestProfileFiles=$((Get-ChildItem -LiteralPath $guest -Force -ErrorAction SilentlyContinue | Measure-Object).Count) (profile kept by design)"
}catch{
 $err2=$_
 Say "UNINSTALL ERROR: $($_.Exception.Message)"
 try{ [T40Snap]::Screen((Join-Path $OutDir 'uninstall-error-screen.png'),0,0,1920,1080) }catch{}
}
if($err2){ throw $err2 }
Say '=== T40 install/uninstall run finished OK ==='
