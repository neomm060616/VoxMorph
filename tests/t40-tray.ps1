param(
 [string]$Portable='',
 [string]$OutDir='',
 [string]$StateDir=''
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
if($Portable -eq ''){$Portable=Join-Path $root 'build\t40-tray\VoxMorph'}
if($OutDir -eq ''){$OutDir=Join-Path $root 'build\t40-evidence'}
if($StateDir -eq ''){$StateDir=Join-Path $root 'build\t40-tray'}
$Portable=(Resolve-Path -LiteralPath $Portable).Path
$OutDir=[IO.Path]::GetFullPath($OutDir)
$StateDir=[IO.Path]::GetFullPath($StateDir)
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
New-Item -ItemType Directory -Path $StateDir -Force | Out-Null
$log=Join-Path $OutDir 't40-tray-run.log'
function Say([string]$s){
 $line=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff')+' '+$s
 Write-Host $line
 Add-Content -LiteralPath $log -Value $line -Encoding UTF8
}
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies System.Drawing,System.Windows.Forms -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
public class T40Tray {
 [StructLayout(LayoutKind.Sequential)] public struct HIGHCONTRAST { public uint cbSize; public uint dwFlags; public IntPtr lpszDefaultScheme; }
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hWnd,uint Msg,UIntPtr wParam,string lParam,uint flags,uint timeout,out UIntPtr result);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SystemParametersInfo(uint action,uint param,ref HIGHCONTRAST hc,uint winIni);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 public static void Broadcast(string area){ UIntPtr r; SendMessageTimeout(new IntPtr(0xffff),0x001A,UIntPtr.Zero,area,0x0002,3000,out r); }
 public static uint HcFlags(){ HIGHCONTRAST hc=new HIGHCONTRAST(); hc.cbSize=(uint)Marshal.SizeOf(typeof(HIGHCONTRAST)); SystemParametersInfo(0x0042,hc.cbSize,ref hc,0); return hc.dwFlags; }
 public static string SetHc(uint flags,string scheme){
  HIGHCONTRAST hc=new HIGHCONTRAST(); hc.cbSize=(uint)Marshal.SizeOf(typeof(HIGHCONTRAST)); hc.dwFlags=flags;
  IntPtr p=IntPtr.Zero; if(scheme!=null)p=Marshal.StringToHGlobalUni(scheme);
  hc.lpszDefaultScheme=p; bool ok=SystemParametersInfo(0x0043,hc.cbSize,ref hc,3); int err=Marshal.GetLastWin32Error();
  if(p!=IntPtr.Zero)Marshal.FreeHGlobal(p);
  return "ok="+ok+" flags="+hc.dwFlags+" err="+err;
 }
 public static void Capture(string path){
  var s=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
  using(var b=new Bitmap(s.Width,s.Height))
  using(var g=Graphics.FromImage(b)){ g.CopyFromScreen(s.Left,s.Top,0,0,b.Size); b.Save(path,ImageFormat.Png); }
 }
 public static void CropFromFile(string srcPath,string dstPath,int x,int y,int w,int h){
  using(var src=new Bitmap(srcPath))
  using(var dst=new Bitmap(w,h))
  using(var g=Graphics.FromImage(dst)){
   g.DrawImage(src,new Rectangle(0,0,w,h),new Rectangle(x,y,w,h),GraphicsUnit.Pixel);
   dst.Save(dstPath,ImageFormat.Png);
  }
 }
 public static void ZoomFromFile(string srcPath,string dstPath,int x,int y,int w,int h,int scale){
  using(var src=new Bitmap(srcPath))
  using(var dst=new Bitmap(w*scale,h*scale))
  using(var g=Graphics.FromImage(dst)){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
   g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
   g.DrawImage(src,new Rectangle(0,0,w*scale,h*scale),new Rectangle(x,y,w,h),GraphicsUnit.Pixel);
   dst.Save(dstPath,ImageFormat.Png);
  }
 }
 public static string Pixel(int x,int y){
  using(var b=new Bitmap(1,1))
  using(var g=Graphics.FromImage(b)){
   g.CopyFromScreen(x,y,0,0,b.Size);
   var c=b.GetPixel(0,0);
   return c.R+","+c.G+","+c.B;
  }
 }
 public static void Click(int x,int y){
  POINT old; GetCursorPos(out old);
  SetCursorPos(x,y);
  mouse_event(0x0002,0,0,0,UIntPtr.Zero);
  mouse_event(0x0004,0,0,0,UIntPtr.Zero);
  SetCursorPos(old.X,old.Y);
 }
}
'@
$exe=Join-Path $Portable 'VoxMorph.exe'
if(-not (Test-Path -LiteralPath $exe)){throw "portable exe not found: $exe"}
$exeHash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$guest=Join-Path $env:LOCALAPPDATA 'VoxMorph\0.8.4\Guest'
$backup=Join-Path $StateDir 'guest-backup'
if(-not (Test-Path -LiteralPath $backup)){
 if(Test-Path -LiteralPath $guest){ Copy-Item -LiteralPath $guest -Destination $backup -Recurse }
 else { New-Item -ItemType Directory -Path $backup -Force | Out-Null }
}
$personalize='HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$hcKey='HKCU:\Control Panel\Accessibility\HighContrast'
$themesKey='HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes'
$origLight=(Get-ItemProperty $personalize).SystemUsesLightTheme
$origApps=(Get-ItemProperty $personalize).AppsUseLightTheme
$origHc=[T40Tray]::HcFlags()
$origTheme=(Get-ItemProperty $themesKey).CurrentTheme
$origHighContrastScheme=(Get-ItemProperty $hcKey).'High Contrast Scheme'
Say '=== T40 tray three-state run ==='
Say "portable=$Portable"
Say "exeSHA256=$exeHash"
Say "dpi=$((Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -Name AppliedDPI -ErrorAction SilentlyContinue).AppliedDPI)"
Say "screen=$([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width)x$([System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Height)"
Say "original SystemUsesLightTheme=$origLight AppsUseLightTheme=$origApps HcFlags=$origHc CurrentTheme=$origTheme Scheme=$origHighContrastScheme"
reg.exe export 'HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' (Join-Path $StateDir 'personalize-before.reg') /y | Out-Null
reg.exe export 'HKCU\Control Panel\Accessibility\HighContrast' (Join-Path $StateDir 'highcontrast-before.reg') /y | Out-Null
Say "guest backup exists=$(Test-Path -LiteralPath $backup) files=$((Get-ChildItem -LiteralPath $backup -Force | Measure-Object).Count)"
Say "guest current files=$((Get-ChildItem -LiteralPath $guest -Force -ErrorAction SilentlyContinue | Measure-Object).Count)"
$running=Get-Process -Name VoxMorph -ErrorAction SilentlyContinue
if($running){ throw ('VoxMorph already running: ' + (($running | ForEach-Object { $_.Id }) -join ',')) }

function Luminance([string]$rgb){
 $p=$rgb.Split(',')
 return 0.299*[double]$p[0]+0.587*[double]$p[1]+0.114*[double]$p[2]
}
function Wait-Taskbar([string]$kind,[int]$timeoutSec=15){
 $last=''
 $until=(Get-Date).AddSeconds($timeoutSec)
 while((Get-Date) -lt $until){
  $last=[T40Tray]::Pixel(1300,1065)
  $lum=Luminance $last
  if($kind -eq 'light' -and $lum -gt 180){ return $last }
  if($kind -eq 'dark' -and $lum -lt 100){ return $last }
  if($kind -eq 'contrast' -and $lum -lt 40){ return $last }
  Start-Sleep -Milliseconds 300
 }
 throw "taskbar did not become $kind; lastPixel=$last"
}
function Set-Light {
 Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value 1 -Type DWord
 [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
 try{ return Wait-Taskbar 'light' 6 }
 catch{
  Say 'light taskbar did not repaint; forcing 0->1 toggle'
  Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value 0 -Type DWord
  [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
  $null=Wait-Taskbar 'dark' 6
  Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value 1 -Type DWord
  [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
  return Wait-Taskbar 'light' 15
 }
}
function Set-Dark {
 Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value 0 -Type DWord
 [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
 return Wait-Taskbar 'dark'
}
function Set-HcOn {
 $res=[T40Tray]::SetHc($origHc -bor 1,'C:\Windows\Resources\Ease of Access Themes\hcblack.theme')
 Say "SetHc on: $res"
 $last=''
 $until=(Get-Date).AddSeconds(20)
 while((Get-Date) -lt $until){
  $last=[T40Tray]::Pixel(1300,1065)
  $on=(([T40Tray]::HcFlags() -band 1) -ne 0)
  if($on -and (Luminance $last) -lt 40){ return $last }
  Start-Sleep -Milliseconds 300
 }
 throw "high contrast did not apply; lastPixel=$last flags=$([T40Tray]::HcFlags())"
}
function Set-HcOff {
 $res=[T40Tray]::SetHc($origHc,$null)
 Say "SetHc off: $res"
 Start-Sleep -Milliseconds 1500
}
function Get-Top([string]$class){
 $root=[System.Windows.Automation.AutomationElement]::RootElement
 return $root.FindFirst([System.Windows.Automation.TreeScope]::Children,(New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,$class)))
}
function Get-OverflowWindow { return Get-Top 'TopLevelWindowForOverflowXamlIsland' }
function Get-TaskbarElement {
 $t=Get-Top 'Shell_TrayWnd'
 if($null -eq $t){throw 'taskbar window not found'}
 return [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$t.Current.NativeWindowHandle)
}
function Find-NotificationButton($container){
 $all=$container.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
 foreach($e in $all){
  if($e.Current.ControlType.ProgrammaticName -eq 'ControlType.Button' -and $e.Current.Name -eq 'VoxMorph 0.8.4'){
   return $e
  }
 }
 return $null
}
function Open-Overflow {
 for($attempt=0;$attempt -lt 6;$attempt++){
  $ov=Get-OverflowWindow
  if($null -ne $ov){
   Start-Sleep -Milliseconds 250
   $stable=Get-OverflowWindow
   if($null -ne $stable){ return $stable }
  }
  $tray=Get-TaskbarElement
  $chev=$tray.FindFirst([System.Windows.Automation.TreeScope]::Descendants,(New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,'显示隐藏的图标')))
  if($null -eq $chev){throw 'show-hidden-icons button not found'}
  try{$chev.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()}catch{}
  $sw=[Diagnostics.Stopwatch]::StartNew()
  while($sw.ElapsedMilliseconds -lt 2000){
   if($null -ne (Get-OverflowWindow)){break}
   Start-Sleep -Milliseconds 60
  }
  if($null -ne (Get-OverflowWindow)){
   Start-Sleep -Milliseconds 300
   $stable=Get-OverflowWindow
   if($null -ne $stable){ return $stable }
  }
  Start-Sleep -Milliseconds 250
 }
 return $null
}
function Close-Overflow {
 $ov=Get-OverflowWindow
 if($null -eq $ov){ return }
 $tray=Get-TaskbarElement
 $chev=$tray.FindFirst([System.Windows.Automation.TreeScope]::Descendants,(New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,'显示隐藏的图标')))
 if($null -ne $chev){
  try{$chev.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()}catch{}
  Start-Sleep -Milliseconds 500
 }
 if($null -ne (Get-OverflowWindow)){
  [T40Tray]::Click(10,10)
  Start-Sleep -Milliseconds 500
 }
 if($null -ne (Get-OverflowWindow)){ Say 'WARN overflow still present after close attempts' }
}
function Start-TrayApp {
 $p=Start-Process -FilePath $exe -ArgumentList '--no-startup-animation' -PassThru
 $sw=[Diagnostics.Stopwatch]::StartNew()
 while($sw.ElapsedMilliseconds -lt 20000){
  $p.Refresh()
  if($p.HasExited){throw "VoxMorph exited early code=$($p.ExitCode)"}
  if($p.MainWindowHandle -ne [IntPtr]::Zero -and $p.MainWindowTitle -like 'VoxMorph 0.8.4*'){ break }
  Start-Sleep -Milliseconds 100
 }
 if($p.MainWindowHandle -eq [IntPtr]::Zero){throw 'VoxMorph main window did not appear'}
 Say "app started pid=$($p.Id) title=$($p.MainWindowTitle) windowMs=$([int]$sw.ElapsedMilliseconds)"
 Start-Sleep -Milliseconds 2500
 return $p
}
function Stop-TrayApp($p){
 try{if($p -and -not $p.HasExited){ $p.CloseMainWindow() | Out-Null; if(-not $p.WaitForExit(6000)){ Stop-Process -Id $p.Id -Force; Say "app pid=$($p.Id) force stopped" } else { Say "app pid=$($p.Id) closed" } }}catch{ Say "app close error: $($_.Exception.Message)" }
 Start-Sleep -Milliseconds 800
}
function Capture-Tray([string]$state){
 $tray=Get-TaskbarElement
 $visible=Find-NotificationButton $tray
 $where='visible-tray'
 $ov=$null
 $btn=$visible
 if($null -eq $btn){
  $ov=Open-Overflow
  if($null -eq $ov){throw 'no overflow window'}
  $ovEl=[System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$ov.Current.NativeWindowHandle)
  $btn=Find-NotificationButton $ovEl
  $where='overflow'
 }
 if($null -eq $btn){throw 'VoxMorph notification icon not found'}
 $r=$btn.Current.BoundingRectangle
 if($where -eq 'overflow'){
  $or=$ov.Current.BoundingRectangle
  Say "overflow rect=$($or.X),$($or.Y),$($or.Width),$($or.Height)"
 }
 Say "tray icon element state=$state where=$where name=$($btn.Current.Name) id=$($btn.Current.AutomationId) rect=$($r.X),$($r.Y),$($r.Width),$($r.Height) enabled=$($btn.Current.IsEnabled)"
 $full=Join-Path $OutDir ("tray-$state-full.png")
 [T40Tray]::Capture($full)
 $crop=Join-Path $OutDir ("tray-$state-area.png")
 $cx=1120; $cy=800; $cw=800; $ch=280
 [T40Tray]::CropFromFile($full,$crop,$cx,$cy,$cw,$ch)
 $ix=[int]($r.X+$r.Width/2-8); $iy=[int]($r.Y+$r.Height/2-8)
 $raw=Join-Path $OutDir ("tray-$state-16.png")
 [T40Tray]::CropFromFile($full,$raw,$ix,$iy,16,16)
 $zoom=Join-Path $OutDir ("tray-$state-16x8.png")
 [T40Tray]::ZoomFromFile($full,$zoom,$ix,$iy,16,16,8)
 Say "captured full=$full area=$crop raw16=$raw zoom=$zoom icon16At=$ix,$iy"
 $px=[T40Tray]::Pixel(1300,1065)
 Say "state=$state SystemUsesLightTheme=$((Get-ItemProperty $personalize).SystemUsesLightTheme) HcFlags=$([T40Tray]::HcFlags()) taskbarPixel=$px theme=$((Get-ItemProperty $themesKey).CurrentTheme)"
 Close-Overflow
}
$app=$null
$restoreOk=$false
try{
 Remove-Item -LiteralPath $guest -Recurse -Force -ErrorAction SilentlyContinue
 New-Item -ItemType Directory -Path $guest -Force | Out-Null
 Say 'guest profile reset to empty temporary profile'
 $taskbar=Set-Light
 Say "state=light taskbarPixel=$taskbar"
 $app=Start-TrayApp
 Capture-Tray 'light'
 Stop-TrayApp $app; $app=$null
 $taskbar=Set-Dark
 Say "state=dark taskbarPixel=$taskbar"
 $app=Start-TrayApp
 Capture-Tray 'dark'
 Stop-TrayApp $app; $app=$null
 $taskbar=Set-HcOn
 Say "state=high-contrast taskbarPixel=$taskbar"
 $app=Start-TrayApp
 Capture-Tray 'contrast'
 Stop-TrayApp $app; $app=$null
 Set-HcOff
 $taskbar=Set-Light
 Say "state=light-restored taskbarPixel=$taskbar"
 Say '=== tray run states done ==='
}catch{
 Say "TRAY RUN ERROR: $($_.Exception.Message)"
 throw
}finally{
 try{ if($app){ Stop-TrayApp $app } }catch{}
 try{ Close-Overflow }catch{}
 try{
  if(([T40Tray]::HcFlags() -band 1) -ne ($origHc -band 1)){
   [T40Tray]::SetHc($origHc,$null) | Out-Null
   Start-Sleep -Milliseconds 1500
  }
  Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value $origLight -Type DWord
  Set-ItemProperty -Path $personalize -Name AppsUseLightTheme -Value $origApps -Type DWord
  [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
  Start-Sleep -Milliseconds 1500
  $wantKind=if($origLight -eq 1){'light'}else{'dark'}
  try{ $null=Wait-Taskbar $wantKind 3 }
  catch{
   Say "restored taskbar not repainted yet; forcing a toggle back to original"
   $tmp=if($origLight -eq 1){0}else{1}
   Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value $tmp -Type DWord
   [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
   Start-Sleep -Milliseconds 1800
   Set-ItemProperty -Path $personalize -Name SystemUsesLightTheme -Value $origLight -Type DWord
   [T40Tray]::Broadcast('ImmersiveColorSet'); [T40Tray]::Broadcast('Policy')
   Start-Sleep -Milliseconds 1800
   try{ $null=Wait-Taskbar $wantKind 12 }catch{ Say "WARN restored taskbar color not confirmed: lastPixel=$([T40Tray]::Pixel(1300,1065))" }
  }
  Say "RESTORED taskbarPixel=$([T40Tray]::Pixel(1300,1065))"
  $nowTheme=(Get-ItemProperty $themesKey).CurrentTheme
  if($nowTheme -ne $origTheme){
   Say "theme differs after restore: now=$nowTheme original=$origTheme"
  }
  if(Test-Path -LiteralPath $guest){ Remove-Item -LiteralPath $guest -Recurse -Force }
  if(Test-Path -LiteralPath $backup){ Copy-Item -LiteralPath $backup -Destination $guest -Recurse }
  Say "RESTORED SystemUsesLightTheme=$((Get-ItemProperty $personalize).SystemUsesLightTheme) AppsUseLightTheme=$((Get-ItemProperty $personalize).AppsUseLightTheme) HcFlags=$([T40Tray]::HcFlags()) theme=$((Get-ItemProperty $themesKey).CurrentTheme)"
  Say "RESTORED guest files=$((Get-ChildItem -LiteralPath $guest -Force -ErrorAction SilentlyContinue | Measure-Object).Count)"
  $restoreOk=$true
 }catch{
  Say "RESTORE ERROR: $($_.Exception.Message)"
 }
}
Say "restoreOk=$restoreOk"
