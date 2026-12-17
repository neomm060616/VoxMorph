using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Drawing=System.Drawing;

class StartupCheck {
 delegate bool EnumProc(IntPtr hwnd,IntPtr lParam);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr lParam);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder text,int max);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach,uint idAttachTo,bool attach);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out RECT rect);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,out bool value,uint update);
 class Top { public IntPtr Handle; public string Title,Class; public bool Visible; }
 [StructLayout(LayoutKind.Sequential)] struct RECT{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)] struct POINT{public int X,Y;}
 static List<Top> windows(int pid){
  var list=new List<Top>();
  EnumWindows(delegate(IntPtr hwnd,IntPtr unused){
   uint id;GetWindowThreadProcessId(hwnd,out id);
   if(id==(uint)pid){
    var sb=new StringBuilder(512);GetWindowText(hwnd,sb,sb.Capacity);
    var cl=new StringBuilder(256);GetClassName(hwnd,cl,cl.Capacity);
    if(sb.Length>0)list.Add(new Top{Handle=hwnd,Title=sb.ToString(),Class=cl.ToString(),Visible=IsWindowVisible(hwnd)});
   }
   return true;
  },IntPtr.Zero);
  return list;
 }
 static void Check(bool ok,string what){if(!ok)throw new Exception("check failed: "+what);}
 static void FocusWindow(IntPtr hwnd){
  IntPtr foreground=GetForegroundWindow();uint ignored;
  uint other=GetWindowThreadProcessId(foreground,out ignored);
  uint target=GetWindowThreadProcessId(hwnd,out ignored);
  AttachThreadInput(GetCurrentThreadId(),other,true);
  AttachThreadInput(GetCurrentThreadId(),target,true);
  SetForegroundWindow(hwnd);
  SetFocus(hwnd);
  AttachThreadInput(GetCurrentThreadId(),target,false);
  AttachThreadInput(GetCurrentThreadId(),other,false);
 }
 static void Capture(IntPtr hwnd,string path){
  RECT r;if(!GetWindowRect(hwnd,out r))throw new Exception("GetWindowRect failed");
  using(var bmp=new Drawing.Bitmap(Math.Max(1,r.Right-r.Left),Math.Max(1,r.Bottom-r.Top)))
  using(var g=Drawing.Graphics.FromImage(bmp)){
   g.CopyFromScreen(r.Left,r.Top,0,0,bmp.Size);
   bmp.Save(path,Drawing.Imaging.ImageFormat.Png);
  }
 }
 static int Main(string[] args){
  if(args.Length<2){Console.Error.WriteLine("usage: StartupCheck <VoxMorph.exe> <noanim|normal|skip|click|key|click400|key400|shot> [shot.png]");return 2;}
  string exe=args[0],mode=args[1],shot=args.Length>2?args[2]:"";Process p=null;
  try{
   SetProcessDPIAware();
   bool noAnim=mode=="noanim",skip=mode=="skip",keyMode=mode=="key",clickMode=mode=="click",shotMode=mode=="shot",click400=mode=="click400",key400=mode=="key400";
   if(shotMode&&shot=="")throw new Exception("shot mode requires a destination path");
   Check(AnimationEnabled(),"client-area animation enabled");
   var psi=new ProcessStartInfo(exe,noAnim?"--no-startup-animation":""){UseShellExecute=false,WorkingDirectory=System.IO.Path.GetDirectoryName(exe)};
   bool testHold=false;
   if(clickMode||keyMode){psi.EnvironmentVariables["VOX_TEST_STARTUP_HOLD_MS"]="10000";testHold=true;}
   if(shotMode){psi.EnvironmentVariables["VOX_TEST_STARTUP_HOLD_MS"]="5000";testHold=true;}
   if(click400||key400)psi.EnvironmentVariables.Remove("VOX_TEST_STARTUP_HOLD_MS");
   string startupMark="";
   if(click400||key400){
    startupMark=Path.Combine(Path.GetTempPath(),"vox-startup-"+Process.GetCurrentProcess().Id+"-"+Guid.NewGuid().ToString("N")+".mark");
    try{File.Delete(startupMark);}catch{}
    psi.EnvironmentVariables["VOX_TEST_STARTUP_MARK"]=startupMark;
   }
   var sw=Stopwatch.StartNew();
   p=Process.Start(psi);
   IntPtr splash=IntPtr.Zero,main=IntPtr.Zero;double splashMs=-1,mainMs=-1,skipMs=-1,inputMs=-1,loadedMs=-1;
   while(sw.ElapsedMilliseconds<15000&&!p.HasExited){
    if((click400||key400)&&loadedMs<0&&File.Exists(startupMark))loadedMs=sw.Elapsed.TotalMilliseconds;
    var list=windows(p.Id);
    if(splash==IntPtr.Zero){
      var s=list.FirstOrDefault(w=>w.Visible&&w.Title=="VoxMorph");
     if(s!=null){
      splash=s.Handle;splashMs=sw.Elapsed.TotalMilliseconds;
      if(shotMode){p.WaitForInputIdle(2000);Thread.Sleep(1500);Capture(splash,shot);}
      if(clickMode){
       p.WaitForInputIdle(2000);Thread.Sleep(2000);
       IntPtr foreground=GetForegroundWindow();uint ignored;
       uint other=GetWindowThreadProcessId(foreground,out ignored);
       uint target=GetWindowThreadProcessId(splash,out ignored);
       AttachThreadInput(GetCurrentThreadId(),other,true);
       AttachThreadInput(GetCurrentThreadId(),target,true);
       SetForegroundWindow(splash);
       SetFocus(splash);
       AttachThreadInput(GetCurrentThreadId(),target,false);
       AttachThreadInput(GetCurrentThreadId(),other,false);
       Thread.Sleep(80);
       if(GetForegroundWindow()!=splash)throw new Exception("splash did not become foreground for click");
       RECT r;GetWindowRect(splash,out r);POINT old;
       GetCursorPos(out old);
       SetCursorPos((r.Left+r.Right)/2,(r.Top+r.Bottom)/2);
       mouse_event(0x0002,0,0,0,UIntPtr.Zero);
       mouse_event(0x0004,0,0,0,UIntPtr.Zero);
       Thread.Sleep(300);
       SetCursorPos(old.X,old.Y);
       skipMs=sw.Elapsed.TotalMilliseconds;
      }
      if(keyMode){
       p.WaitForInputIdle(2000);Thread.Sleep(2000);
       IntPtr foreground=GetForegroundWindow();uint ignored;
       uint other=GetWindowThreadProcessId(foreground,out ignored);
       uint target=GetWindowThreadProcessId(splash,out ignored);
       AttachThreadInput(GetCurrentThreadId(),other,true);
       AttachThreadInput(GetCurrentThreadId(),target,true);
       SetForegroundWindow(splash);
       SetFocus(splash);
       AttachThreadInput(GetCurrentThreadId(),target,false);
       AttachThreadInput(GetCurrentThreadId(),other,false);
       Thread.Sleep(80);
       if(GetForegroundWindow()!=splash)throw new Exception("splash did not become foreground");
       PostMessage(splash,0x0100,(IntPtr)0x1B,IntPtr.Zero);
       PostMessage(splash,0x0101,(IntPtr)0x1B,IntPtr.Zero);
       skipMs=sw.Elapsed.TotalMilliseconds;
      }
      if(skip){
       Thread.Sleep(60);
       IntPtr foreground=GetForegroundWindow();uint ignored;
       uint other=GetWindowThreadProcessId(foreground,out ignored);
       uint target=GetWindowThreadProcessId(splash,out ignored);
       AttachThreadInput(GetCurrentThreadId(),other,true);
       AttachThreadInput(GetCurrentThreadId(),target,true);
       SetForegroundWindow(splash);
       SetFocus(splash);
       AttachThreadInput(GetCurrentThreadId(),target,false);
       AttachThreadInput(GetCurrentThreadId(),other,false);
       Thread.Sleep(40);
       PostMessage(splash,0x0100,(IntPtr)0x1B,IntPtr.Zero);
       PostMessage(splash,0x0101,(IntPtr)0x1B,IntPtr.Zero);
       skipMs=sw.Elapsed.TotalMilliseconds;
      }
      if(click400||key400){
       FocusWindow(splash);
       RECT clickRect;POINT oldPoint=default(POINT);bool cursorAtSplash=false;
       if(click400){
        GetWindowRect(splash,out clickRect);
        GetCursorPos(out oldPoint);
        SetCursorPos((clickRect.Left+clickRect.Right)/2,(clickRect.Top+clickRect.Bottom)/2);
        cursorAtSplash=true;
       }
       if(loadedMs<0){
        var markWait=sw.ElapsedMilliseconds+5000;
        while(sw.ElapsedMilliseconds<markWait&&!File.Exists(startupMark))Thread.Sleep(1);
        if(File.Exists(startupMark))loadedMs=sw.Elapsed.TotalMilliseconds;
       }
       if(loadedMs<0)throw new Exception("startup Loaded marker missing");
       double targetMs=loadedMs+140;
       while(sw.Elapsed.TotalMilliseconds<targetMs)Thread.Sleep(1);
       if(GetForegroundWindow()!=splash)FocusWindow(splash);
       if(click400){
        mouse_event(0x0002,0,0,0,UIntPtr.Zero);
        mouse_event(0x0004,0,0,0,UIntPtr.Zero);
        if(cursorAtSplash)SetCursorPos(oldPoint.X,oldPoint.Y);
       }else{
        PostMessage(splash,0x0100,(IntPtr)0x1B,IntPtr.Zero);
        PostMessage(splash,0x0101,(IntPtr)0x1B,IntPtr.Zero);
       }
       inputMs=sw.Elapsed.TotalMilliseconds;
       skipMs=inputMs;
      }
      }
     }
     var m=list.FirstOrDefault(w=>w.Visible&&w.Title.StartsWith("VoxMorph 0.8.4"));
    if(m!=null){main=m.Handle;mainMs=sw.Elapsed.TotalMilliseconds;break;}
    Thread.Sleep(5);
   }
   Check(main!=IntPtr.Zero,"main window appeared, last error "+(p.HasExited?"process exited":"timeout"));
   Check(noAnim==(splash==IntPtr.Zero),"splash visibility for "+mode);
   if(skip)Check(skipMs>0,"skip key sent");
   if(clickMode)Check(skipMs>0,"click sent");
   if(keyMode)Check(skipMs>0,"Escape sent to active splash");
   if(clickMode)Check(mainMs-skipMs<2800,"click bypassed the hold timer");
   if(keyMode)Check(mainMs-skipMs<2800,"Escape bypassed the hold timer");
   if(click400)Check(skipMs>0,"mouse click sent on 400ms path");
   if(key400)Check(skipMs>0,"Escape sent on 400ms path");
   if(click400||key400)Check(loadedMs>0&&inputMs-loadedMs>=120&&inputMs-loadedMs<=230,"400ms Loaded input delay "+((inputMs-loadedMs).ToString("0"))+"ms outside 120-230ms");
   double goneMs=0;
   if(splash!=IntPtr.Zero){
    goneMs=-1;
    var until=sw.ElapsedMilliseconds+2000;
    while(sw.ElapsedMilliseconds<until&&!p.HasExited){
     if(!IsWindowVisible(splash)){goneMs=sw.Elapsed.TotalMilliseconds;break;}
     Thread.Sleep(5);
    }
    Check(goneMs>=0,"visible splash removed");
   }
   Thread.Sleep(120);
   var after=windows(p.Id);
   bool splashAlive=IsWindow(splash)&&IsWindowVisible(splash);
   Check(!after.Any(w=>w.Title=="VoxMorph"&&w.Visible),"visible splash returned; windows="+string.Join(" | ",after.Select(w=>w.Title+":"+w.Class+":"+w.Visible).ToArray()));
   Check(after.Count(w=>w.Title.StartsWith("VoxMorph 0.8.4"))==1,"one main window");
   bool ort=false;
   foreach(ProcessModule m in p.Modules)if(string.Equals(System.IO.Path.GetFileName(m.ModuleName),"onnxruntime.dll",StringComparison.OrdinalIgnoreCase))ort=true;
   Check(!ort,"no ORT before the engine is started");
   PostMessage(main,0x0010,IntPtr.Zero,IntPtr.Zero);
   bool exited=p.WaitForExit(5000);if(!exited){p.Kill();throw new Exception("window did not exit");}
   double inputDelayMs=splashMs>0&&inputMs>0?inputMs-splashMs:-1;
   double inputAfterLoadedMs=loadedMs>0&&inputMs>0?inputMs-loadedMs:-1;
   double mainAfterSplashMs=splashMs>0&&mainMs>0?mainMs-splashMs:-1;
   double splashLifetimeMs=splashMs>0&&goneMs>0?goneMs-splashMs:-1;
   Console.WriteLine("PASS startup "+mode+" splashMs="+splashMs.ToString("0")+" loadedMs="+(loadedMs<0?"-":loadedMs.ToString("0"))+" mainMs="+mainMs.ToString("0")+" skipMs="+(skipMs<0?"-":skipMs.ToString("0"))+" splashGoneMs="+goneMs.ToString("0")+" splashAliveVision="+splashAlive+" inputDelayMs="+(inputDelayMs<0?"-":inputDelayMs.ToString("0"))+" inputAfterLoadedMs="+(inputAfterLoadedMs<0?"-":inputAfterLoadedMs.ToString("0"))+" mainAfterSplashMs="+(mainAfterSplashMs<0?"-":mainAfterSplashMs.ToString("0"))+" splashLifetimeMs="+(splashLifetimeMs<0?"-":splashLifetimeMs.ToString("0"))+" testHold="+testHold);
   if(!string.IsNullOrEmpty(startupMark)){try{File.Delete(startupMark);}catch{}}
   return 0;
  }catch(Exception ex){
   Console.Error.WriteLine("FAIL startup "+mode+" "+ex.Message);
   if(p!=null){
    try{Console.Error.WriteLine("windows="+string.Join(" | ",windows(p.Id).Select(w=>w.Title).ToArray()));}catch{}
   }
   return 1;
  }finally{
   if(p!=null){
    try{if(!p.HasExited){p.Kill();p.WaitForExit(3000);}}catch{}
    p.Dispose();
   }
  }
 }
 static bool AnimationEnabled(){
  bool value=false;
  return SystemParametersInfo(0x1042,0,out value,0)&&value;
 }
}
