using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Runtime.InteropServices;

class LiveSendCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access,bool inherit,int tid);
 [DllImport("kernel32.dll")] static extern uint SuspendThread(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr processHandle);
 static int exitCode;
 static Type type;
 static string captureExe,capturePrefix,eventLog;
 static int captureSeconds;
 static int soakSeconds=600;
 static int reserveOverride=-1;
 static string mode="dsp";
 static string voiceFile="";
 static readonly List<string> events=new List<string>();
 static readonly List<string> notes=new List<string>();
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length<2||!Directory.Exists(args[0]))throw new Exception("usage: LiveSendCheck <portable-dir> <capture-exe> [capture-prefix]");
   string dir=Path.GetFullPath(args[0]);
   captureExe=Path.GetFullPath(args[1]);
   captureSeconds=args.Length>2?int.Parse(args[2]):16;
   capturePrefix=args.Length>3?Path.GetFullPath(args[3]):Path.Combine(Path.GetTempPath(),"vm-r26-live-"+Guid.NewGuid().ToString("N"));
   mode=args.Length>4?args[4].ToLowerInvariant():"dsp";
   if(mode=="ai-vst-b2"){dualAI=true;}
   if(mode=="ai-b2"){dualAI=true;mode="ai-host-kill";}
   if(newAiFault())captureSeconds=Math.Max(captureSeconds,45);
   voiceFile=args.Length>5&&args[5]!=""?Path.GetFullPath(args[5]):"";
   soakSeconds=args.Length>6?int.Parse(args[6]):600;
   reserveOverride=args.Length>7?int.Parse(args[7]):-1;
   eventLog=capturePrefix+"-events.txt";
   Directory.SetCurrentDirectory(dir);
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var asm=Assembly.LoadFrom(Path.Combine(dir,"VoxMorph.exe"));
   type=asm.GetTypes().Single(t=>t.Name=="MainWindow");
   string home=Path.Combine(Path.GetTempPath(),"vm-r26-profile-"+Guid.NewGuid().ToString("N"));
   type.GetField("home",flags).SetValue(null,home);
   var w=(Window)Activator.CreateInstance(type,true);
   w.ShowInTaskbar=false;w.Opacity=0;
   w.Loaded+=async delegate{
    try{await Run(w,dir);}
    catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+"\n"+ex);notes.Add("FAIL "+ex.Message);exitCode=1;}
    finally{try{w.Close();}catch{}app.Shutdown();}
   };
   app.Run(w);
  }catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+"\n"+ex);exitCode=1;}
  return exitCode;
 }
 static object Get(object w,string name){return type.GetField(name,flags).GetValue(w);}
 static object Call(object w,string name,params object[] a){return type.GetMethod(name,flags).Invoke(w,a);}
 static void Mark(string name){events.Add(GetTickCount64().ToString()+" "+name);}
 static void ClickWhenShown(string title){
  var t=new Thread(delegate(){
   for(int i=0;i<200;i++){
    Thread.Sleep(50);
    IntPtr h=FindWindow("#32770",title);
    if(h!=IntPtr.Zero){PostMessage(h,0x0111,(IntPtr)6,IntPtr.Zero);return;}
   }
  });
  t.IsBackground=true;t.Start();
 }
 static string Name(object d){return (string)d.GetType().GetField("name",flags).GetValue(d);}
 static string Id(object d){return (string)d.GetType().GetField("id",flags).GetValue(d);}
 static object Find(IEnumerable list,Func<object,bool> test){
  foreach(var x in list){if(test(x))return x;}
  return null;
 }
 static void WriteTone(string path,int seconds){
  int n=48000*seconds;
  using(var f=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.Read)){
   using(var w=new BinaryWriter(f,Encoding.ASCII,true)){
    w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(Encoding.ASCII.GetBytes("WAVE"));
    w.Write(Encoding.ASCII.GetBytes("fmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
    w.Write(48000);w.Write(48000*2);w.Write((short)2);w.Write((short)16);
    w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n*2);
    for(int i=0;i<n;i++)w.Write((short)(Math.Sin(2*Math.PI*440*i/48000.0)*0.02*32767));
   }
  }
 }
 static bool dualAI;
 static bool newAiFault(){
  return mode=="ai-vst-b2"||mode=="ai-timeout"||mode=="ai-timeout-retry"||mode=="ai-model"||mode=="ai-model-retry"||mode=="ai-shared"||
   mode=="ai-host-kill"||mode=="ai-host-hang"||mode=="ai-host-cmd-hang";
 }
 static Process StartCapture(string wav,string meta,string device,int channels=1,int seconds=-1){
  int n=seconds>0?seconds:captureSeconds;
  var psi=new ProcessStartInfo(captureExe,"\""+n+"\" \""+wav+"\" \""+meta+"\" \""+device+"\" \""+channels+"\""){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(captureExe)};
  return Process.Start(psi);
 }
 static async Task WaitUntil(Window w,Func<bool> ready,int milliseconds,string message){
  for(int i=0;i<milliseconds/100;i++){
   if(ready())return;
   await Task.Delay(100);
  }
  throw new Exception(message+": "+(string)Get(w,"error"));
 }
 static void SuspendChild(int pid){
  IntPtr h=OpenProcess(0x0800,false,pid);
  if(h==IntPtr.Zero)throw new Exception("OpenProcess(PROCESS_SUSPEND_RESUME) failed for pid "+pid);
  try{
   int status=NtSuspendProcess(h);
   if(status!=0)throw new Exception("NtSuspendProcess status="+status+" pid="+pid);
  }finally{CloseHandle(h);}
 }
 static void SuspendThreadId(int tid){
  IntPtr h=OpenThread(0x0002,false,tid);
  if(h==IntPtr.Zero)throw new Exception("OpenThread(PROCESS_SUSPEND_RESUME) failed for tid "+tid);
  try{if(SuspendThread(h)==0xFFFFFFFF)throw new Exception("SuspendThread failed for tid "+tid);}
  finally{CloseHandle(h);}
 }
 static async Task RecoverAiSend(Window w){
 if(!(bool)Get(w,"running")){
   if((bool)Get(w,"needScan"))Call(w,"refresh");
   Call(w,"toggle");
   for(int i=0;i<300&&(int)Get(w,"phase")<3&&(bool)Get(w,"running");i++)await Task.Delay(100);
  }else{
   for(int i=0;i<300&&(int)Get(w,"phase")<3&&(bool)Get(w,"running");i++)await Task.Delay(100);
  }
  if(!(bool)Get(w,"running")||(int)Get(w,"phase")<3)throw new Exception("AI did not return to ready before manual rearm: "+(string)Get(w,"error"));
  ClickWhenShown("确认发送目标");
  Call(w,"sendSwitch");
  if((bool)Get(w,"sendMuted"))throw new Exception("manual rearm left send locked: "+(string)Get(w,"error"));
  await Task.Delay(650);
  Mark("recover-from");
  await Task.Delay(850);
  Mark("recover-to");
 }
 static string ReadTick(string meta){
  for(int i=0;i<100;i++){
   if(File.Exists(meta)){
    foreach(string line in File.ReadAllLines(meta)){
     if(line.StartsWith("start="))return line.Substring(6).Trim();
    }
   }
   Thread.Sleep(50);
  }
  return "";
 }
 static double Rms(byte[] wav,double from,double to){
  const int rate=48000,off=44;
  int a=Math.Max(0,(int)(from*rate)),b=Math.Min((wav.Length-off)/2,(int)(to*rate));
  if(b<=a)return -1;
  double sum=0;
  for(int i=a;i<b;i++){
   int s=(short)(wav[off+i*2]|(wav[off+i*2+1]<<8));
   sum+=(s/32768.0)*(s/32768.0);
  }
  return Math.Sqrt(sum/(b-a));
 }
 static async Task Run(Window w,string dir){
  if(mode=="soak"||mode.StartsWith("soak-ai")){
   int speed=mode.EndsWith("-hq")?2:mode.EndsWith("-studio")?3:-1;
   await RunSoak(w,mode.StartsWith("soak-ai"),speed);return;
  }
  string tone= capturePrefix+"-tone.wav",wav=capturePrefix+".wav",meta=capturePrefix+".meta";
  string play=voiceFile;
  if(play==""){WriteTone(tone,20);play=tone;}
  Call(w,"refresh");
  var inputs=(IEnumerable)Get(w,"inputs");
  var outputs=(IEnumerable)Get(w,"outputs");
  var publications=(IEnumerable)Get(w,"publications");
  object mic=Find(inputs,d=>Name(d).IndexOf("Realtek",StringComparison.OrdinalIgnoreCase)>=0);
  if(mic==null)mic=Find(inputs,d=>true);
  object dest=Find(outputs,d=>Name(d).IndexOf("CABLE Input",StringComparison.OrdinalIgnoreCase)>=0);
  if(mic==null||dest==null)throw new Exception("required physical/mic CABLE devices not found");
  if(mode=="take-check"){
   int micIndex=(int)mic.GetType().GetField("index",flags).GetValue(mic);
   var takeStart=type.GetMethod("takeStart",flags);
   var takeEnd=type.GetMethod("takeEnd",flags);
   if(takeStart==null||takeEnd==null)throw new Exception("take entry points missing");
   if((int)takeStart.Invoke(null,new object[]{micIndex})==0)throw new Exception("takeStart rejected");
   await Task.Delay(1200);
   var buf=new float[48000*3];
   int n=(int)takeEnd.Invoke(null,new object[]{buf,buf.Length});
   if(n<=0)throw new Exception("takeEnd returned no samples");
   for(int i=0;i<n;i++)if(float.IsNaN(buf[i])||float.IsInfinity(buf[i]))throw new Exception("takeEnd non-finite sample");
   Console.WriteLine("PASS live take host n="+n);
   return;
  }
  if(mode=="preview-check"){
   object outDev=Find(outputs,d=>Name(d).IndexOf("USB Audio",StringComparison.OrdinalIgnoreCase)>=0);
   if(outDev==null)throw new Exception("preview-check requires an USB Audio output");
   int outIndex=(int)outDev.GetType().GetField("index",flags).GetValue(outDev);
   var playMethod=type.GetMethod("playPreview",flags);
   var stopMethod=type.GetMethod("stopPreviewDevice",flags);
   if(playMethod==null||stopMethod==null)throw new Exception("preview entry points missing");
   var buf=new float[4800];
   for(int i=0;i<buf.Length;i++)buf[i]=(float)Math.Sin(2*Math.PI*440*i/48000.0)*0.1f;
   if((int)playMethod.Invoke(null,new object[]{outIndex,buf,buf.Length,0.1f})==0)throw new Exception("playPreview rejected");
   await Task.Delay(250);
   stopMethod.Invoke(null,null);
   Console.WriteLine("PASS live preview host");
   return;
  }
  var conf=Get(w,"conf");
  var cur=conf.GetType().GetField("current",flags).GetValue(conf);
  cur.GetType().GetField("mic",flags).SetValue(cur,Id(mic));
  cur.GetType().GetField("output",flags).SetValue(cur,Id(dest));
  cur.GetType().GetField("head",flags).SetValue(cur,"");
  var board=conf.GetType().GetField("board",flags).GetValue(conf);
  var cuts=(bool[])board.GetType().GetField("cuts",flags).GetValue(board);
  var gains=(float[])board.GetType().GetField("gains",flags).GetValue(board);
  var channels=(float[][])board.GetType().GetField("channels",flags).GetValue(board);
  if(mode=="ai-aux"||mode=="ai-loop"||mode=="ai-auxloop"){
   if(mode.Contains("aux")){
    object aux=Find(inputs,d=>Name(d).IndexOf("USB Audio",StringComparison.OrdinalIgnoreCase)>=0);
    if(aux==null)throw new Exception("ai-aux requires an USB Audio physical input");
    board.GetType().GetField("aux",flags).SetValue(board,Id(aux));
   }
   if(mode.Contains("loop")){
    object loopHead=Find(outputs,d=>Name(d).IndexOf("USB Audio",StringComparison.OrdinalIgnoreCase)>=0);
    if(loopHead==null)throw new Exception("ai-loop requires an USB Audio physical output");
    board.GetType().GetField("loop",flags).SetValue(board,Id(loopHead));
   }
  }
  if(mode=="ai-head"){
   object head=Find(outputs,d=>Name(d).IndexOf("USB Audio",StringComparison.OrdinalIgnoreCase)>=0);
   if(head==null)throw new Exception("ai-head requires an USB Audio physical output");
   cur.GetType().GetField("head",flags).SetValue(cur,Id(head));
   cuts[0]=false;gains[0]=0;
  }
  if(mode=="ai-a2"||mode=="ai-a3"){
   object head=Find(outputs,d=>Name(d).IndexOf("USB Audio",StringComparison.OrdinalIgnoreCase)>=0);
   if(head==null)throw new Exception(mode+" requires an USB Audio physical output");
   int b=mode=="ai-a2"?1:2;
   board.GetType().GetField(b==1?"a2":"a3",flags).SetValue(board,Id(head));
   cuts[b]=false;gains[b]=0;
   channels[1][4]=(float)(((int)channels[1][4])|(1<<b));
  }
  cuts[3]=false;gains[3]=0;channels[1][2]=0;channels[1][4]=(float)(((int)channels[1][4])|8);
  if(mode=="b2"||dualAI){
   object vmIn=Find(outputs,d=>Name(d).StartsWith("VoiceMeeter Input",StringComparison.OrdinalIgnoreCase));
   object vmOut=Find(publications,d=>Name(d).StartsWith("VoiceMeeter Output",StringComparison.OrdinalIgnoreCase));
   if(vmIn==null||vmOut==null)throw new Exception("Voicemeeter Input/Output devices not found");
   board.GetType().GetField("b2",flags).SetValue(board,Id(vmIn));
   board.GetType().GetField("publish2",flags).SetValue(board,Id(vmOut));
   cuts[4]=false;gains[4]=0;channels[1][4]=(float)(((int)channels[1][4])|16);
  }
  Call(w,"refresh");
  if(Get(w,"mic")==null||Get(w,"dest")==null)throw new Exception("refresh did not select devices: "+(string)Get(w,"error"));
  bool aiMode=mode=="ai"||mode.StartsWith("ai-");
  bool timeoutMode=mode=="ai-timeout"||mode=="ai-timeout-retry";
  bool modelMode=mode=="ai-model"||mode=="ai-model-retry";
  bool sharedMode=mode=="ai-shared";
  bool retryWanted=mode=="ai-retry"||mode=="ai-timeout-retry"||mode=="ai-model-retry"||mode=="ai-shared"||mode=="ai-host-kill-retry";
  if(!retryWanted)conf.GetType().GetField("retry084",flags).SetValue(conf,false);
  if(modelMode&&dir.IndexOf("r26-model-test",StringComparison.OrdinalIgnoreCase)<0)
   throw new Exception("model-loss test requires an isolated r26-model-test portable copy, got dir="+dir);
  if(mode=="ai-vst-b2"){
   string plugin=Path.Combine(Path.GetDirectoryName(captureExe),"gain084.vst3");
   if(!File.Exists(plugin))throw new Exception("build tests/gain084.cpp first");
   type.GetField("effectPath084",flags).SetValue(w,plugin);
  }
  if(aiMode)Call(w,"selectEngine",new object[]{true,false});
  Call(w,"toggle");
  if(aiMode){
   for(int i=0;i<300&&(int)Get(w,"phase")<3&&(bool)Get(w,"running");i++)await Task.Delay(100);
  }else await Task.Delay(800);
  if(!(bool)Get(w,"running"))throw new Exception("engine did not start: "+(string)Get(w,"error"));
  if(aiMode&&(int)Get(w,"phase")<3)throw new Exception("RVC did not reach ready: "+(string)Get(w,"error"));
  var cap=StartCapture(wav,meta,"CABLE Output");
  string startText=ReadTick(meta);
  if(startText=="")throw new Exception("capture did not start");
  ulong start=ulong.Parse(startText);
  string wav2=capturePrefix+"-b2.wav",meta2=capturePrefix+"-b2.meta";
  Process cap2=null;ulong start2=0;
  Process capExtra=null;
  if(mode=="b2"||dualAI){
   cap2=StartCapture(wav2,meta2,"VoiceMeeter Output",8);
   string text2=ReadTick(meta2);
   if(text2=="")throw new Exception("Voicemeeter capture did not start");
   start2=ulong.Parse(text2);
  }
  ClickWhenShown("确认发送目标");
  Call(w,"sendSwitch");
  if((bool)Get(w,"sendMuted"))throw new Exception("send remained locked: "+(string)Get(w,"error"));
  var keyArgs=new object[]{null};
  string readerKey=(string)Call(w,"recipientKey",keyArgs);
  if(readerKey==null)notes.Add("reader detection unavailable: "+(string)keyArgs[0]);
  else notes.Add("reader key: "+(string)keyArgs[0]+" ("+readerKey.Length+" hex)");
  if(mode=="b2"||dualAI){
   notes.Add("B2 openBus4="+Call(w,"openBus",new object[]{4})+" validatePlan="+(string)Call(w,"validatePlan"));
   notes.Add("B2 target="+board.GetType().GetField("b2",flags).GetValue(board)+" publish2="+board.GetType().GetField("publish2",flags).GetValue(board));
  }
  if(retryWanted){
   if(readerKey==null)throw new Exception("real multi-app reader was not detected: "+(string)keyArgs[0]);
   var recipients=(IDictionary)conf.GetType().GetField("recipient084",flags).GetValue(conf);
   if(recipients==null)throw new Exception("recipient consent dictionary missing");
   recipients[readerKey]=true;
   conf.GetType().GetField("retry084",flags).SetValue(conf,true);
   notes.Add("retry consent granted for detected reader");
  }
  var player=new SoundPlayer(play);
  player.PlayLooping();
  if(aiMode){
   await Task.Delay(700);
   Mark("positive-from");await Task.Delay(900);Mark("positive-to");
   if(mode=="ai-host-replay"){
    uint a0=(uint)type.GetMethod("audioHostApplied084",flags).Invoke(null,null);
    int rep=(int)type.GetMethod("audioHostReplay084",flags).Invoke(null,null);
    await Task.Delay(200);
    uint a1=(uint)type.GetMethod("audioHostApplied084",flags).Invoke(null,null);
    if(rep==0||a1!=a0)throw new Exception("host replay was not deduped applied="+a0+"->"+a1+" reply="+rep);
    if(!(bool)Get(w,"running")||(bool)Get(w,"sendMuted"))throw new Exception("host replay disturbed playback");
    notes.Add("host replay applied="+a0+"->"+a1+" reply="+rep);
    await Task.Delay(500);
   }else if(mode=="ai-check"){
    var beginCheck=type.GetMethod("beginCheck",flags);
    var checkState=type.GetMethod("checkState",flags);
    if(beginCheck==null||checkState==null)throw new Exception("check entry points missing");
    var seen=new float[3];
    if((int)beginCheck.Invoke(null,null)==0)throw new Exception("beginCheck rejected host check start");
    int st=0;
    for(int i=0;i<80;i++){
     await Task.Delay(100);
     st=(int)checkState.Invoke(null,new object[]{seen});
     if(st>=2)break;
    }
    if(st!=2||seen[2]<.75f)throw new Exception("host check failed state="+st+" similarity="+seen[2]);
    notes.Add("host check state="+st+" similarity="+seen[2].ToString("P0"));
   }
   uint pid=(uint)type.GetMethod("inferencePid084",flags).Invoke(null,null);
   if(pid==0)throw new Exception("inference child pid is zero");
   if(timeoutMode){
    Mark("fault");
    SuspendChild((int)pid);
    if(mode=="ai-timeout-retry"){
     await WaitUntil(w,delegate{return (bool)Get(w,"retried084");},20000,"AI timeout did not perform the consented retry");
     if(!(bool)Get(w,"running")||!(bool)Get(w,"sendMuted"))throw new Exception("AI timeout retry did not keep send locked");
     await WaitUntil(w,delegate{return (int)Get(w,"phase")>=3;},20000,"AI timeout retry did not return to ready");
     await Task.Delay(100);
     Mark("fault-from");await Task.Delay(800);Mark("fault-to");
     notes.Add("timeout retry error="+(string)Get(w,"error"));
     if(!((string)Get(w,"error")).Contains("缺帧"))throw new Exception("timeout fault was not reported");
     await RecoverAiSend(w);
    }else{
     await WaitUntil(w,delegate{return !(bool)Get(w,"running");},20000,"AI timeout did not stop the engine");
     if((bool)Get(w,"retried084")||!(bool)Get(w,"sendMuted"))throw new Exception("AI timeout altered send/retry state");
     await Task.Delay(100);
     Mark("fault-from");await Task.Delay(800);Mark("fault-to");
     notes.Add("timeout fault error="+(string)Get(w,"error"));
     if(!((string)Get(w,"error")).Contains("缺帧"))throw new Exception("timeout fault was not reported");
     await RecoverAiSend(w);
    }
   }else if(modelMode){
    if((int)Get(w,"blocks")<=0)throw new Exception("model loss test did not reach real inference before deleting files");
    string cp=Path.Combine(dir,"content.onnx"),vp=Path.Combine(dir,"voice.onnx");
    string cb=cp+".r26missing",vb=vp+".r26missing";
    if(!File.Exists(cp)||!File.Exists(vp))throw new Exception("RVC model files absent before model-loss test");
    if(File.Exists(cb)||File.Exists(vb))throw new Exception("stale model-loss backup present");
    File.Move(cp,cb);File.Move(vp,vb);
    try{
     Mark("fault");
     await WaitUntil(w,delegate{return !(bool)Get(w,"running");},20000,"model-file loss did not stop the engine");
     if(!((string)Get(w,"error")).Contains("模型"))throw new Exception("model-file loss fault was not reported: "+(string)Get(w,"error"));
     if((bool)Get(w,"retried084")||!(bool)Get(w,"sendMuted"))throw new Exception("model-file loss allowed retry or reopen");
     await Task.Delay(100);
     Mark("fault-from");await Task.Delay(800);Mark("fault-to");
     notes.Add("model fault error="+(string)Get(w,"error"));
     File.Move(cb,cp);File.Move(vb,vp);
     await RecoverAiSend(w);
    }finally{
     if(File.Exists(cb))File.Move(cb,cp);
     if(File.Exists(vb))File.Move(vb,vp);
    }
   }else if(sharedMode){
    string xwav=capturePrefix+"-shared.wav",xmeta=capturePrefix+"-shared.meta";
    capExtra=StartCapture(xwav,xmeta,"CABLE Output");
    if(ReadTick(xmeta)=="")throw new Exception("second reader capture did not start");
    var sharedArgs=new object[]{null};
    string sharedKey=null,sharedLabel="";
    for(int i=0;i<50;i++){
     sharedKey=(string)Call(w,"recipientKey",sharedArgs);
     sharedLabel=(string)sharedArgs[0];
     if(sharedKey==null&&sharedLabel.IndexOf("多个应用",StringComparison.Ordinal)>=0)break;
     await Task.Delay(100);
    }
    if(sharedKey!=null||sharedLabel.IndexOf("多个应用",StringComparison.Ordinal)<0)
     throw new Exception("shared reader was not refused: key="+sharedKey+" label="+sharedLabel);
    notes.Add("shared reader rejection: "+sharedLabel);
    Call(w,"setConsent084");
    notes.Add("shared consent refusal: "+(string)Get(w,"error"));
    Mark("fault");Process.GetProcessById((int)pid).Kill();
    await WaitUntil(w,delegate{return !(bool)Get(w,"running");},20000,"shared-reader fault did not stop the engine");
    if((bool)Get(w,"retried084")||!(bool)Get(w,"sendMuted"))throw new Exception("shared reader allowed retry or reopened send");
    await Task.Delay(100);
    Mark("fault-from");await Task.Delay(800);Mark("fault-to");
    notes.Add("shared fault error="+(string)Get(w,"error"));
    if(capExtra!=null){try{capExtra.Kill();capExtra.WaitForExit(5000);}catch{}capExtra=null;}
    await WaitUntil(w,delegate{
     var a=new object[]{null};return (string)Call(w,"recipientKey",a)!=null;
    },8000,"single reader did not return after shared capture stopped");
    await RecoverAiSend(w);
   }else if(mode=="ai-retry"){
    Mark("fault");Process.GetProcessById((int)pid).Kill();
    await Task.Delay(500);Mark("fault-from");await Task.Delay(800);Mark("fault-to");
    for(int i=0;i<100&&!(bool)Get(w,"retried084");i++)await Task.Delay(100);
    if(!(bool)Get(w,"retried084")||!(bool)Get(w,"running")||!(bool)Get(w,"sendMuted"))
     throw new Exception("AI retry did not respect consent/send lock");
    await Task.Delay(800);
    if(!(bool)Get(w,"sendMuted"))throw new Exception("AI retry reopened send");
   }else if(mode=="ai-vst-b2"){
    if((int)type.GetMethod("effectState084",flags).Invoke(null,null)!=1440)throw new Exception("VST latency mismatch");
    int killed=0;
    using(var search=new System.Management.ManagementObjectSearcher("SELECT ProcessId,CommandLine FROM Win32_Process WHERE Name='VoxMorph.exe' AND ParentProcessId="+Process.GetCurrentProcess().Id))
    using(var rows=search.Get()){
     foreach(System.Management.ManagementObject row in rows){
      if(!Convert.ToString(row["CommandLine"]).Contains(" --effect-084 "))continue;
      using(var child=Process.GetProcessById(Convert.ToInt32(row["ProcessId"]))){
       if(!string.Equals(child.MainModule.FileName,type.Assembly.Location,StringComparison.OrdinalIgnoreCase))throw new Exception("unexpected VST worker");
       Mark("fault");child.Kill();killed++;
      }
     }
    }
    if(killed!=1)throw new Exception("no unique effect worker");
    await WaitUntil(w,delegate{return !(bool)Get(w,"running");},10000,"effect worker exit did not stop engine");
    string why=(string)Get(w,"error");
    if(!(bool)Get(w,"sendMuted")||!why.Contains("VST3"))throw new Exception("effect fault not locked: "+why);
    notes.Add("VST3 worker terminated, locked: "+why);
    await Task.Delay(250);Mark("fault-from");await Task.Delay(800);Mark("fault-to");
    await RecoverAiSend(w);
    if((int)type.GetMethod("effectState084",flags).Invoke(null,null)!=1440)throw new Exception("effect missing after restart");
   }else if(mode=="ai-host-kill"){
    uint hp=(uint)type.GetMethod("audioHostPid084",flags).Invoke(null,null);
    if(hp==0)throw new Exception("audio host pid is zero");
    Mark("fault");Process.GetProcessById((int)hp).Kill();
    await WaitUntil(w,delegate{return !(bool)Get(w,"running");},30000,"audio-host kill did not stop the engine");
    if(!(bool)Get(w,"sendMuted"))throw new Exception("audio-host kill left send open");
    await Task.Delay(100);
    Mark("fault-from");await Task.Delay(800);Mark("fault-to");
    notes.Add("host-kill pid="+hp+" error="+(string)Get(w,"error"));
    await RecoverAiSend(w);
   }else if(mode=="ai-host-kill-retry"){
    uint hp=(uint)type.GetMethod("audioHostPid084",flags).Invoke(null,null);
    if(hp==0)throw new Exception("audio host pid is zero");
    Mark("fault");Process.GetProcessById((int)hp).Kill();
    for(int i=0;i<300&&!(bool)Get(w,"retried084");i++)await Task.Delay(100);
    if(!(bool)Get(w,"retried084")||!(bool)Get(w,"running")||!(bool)Get(w,"sendMuted"))
     throw new Exception("host auto-retry did not restart safely");
    notes.Add("host-kill-retry pid="+hp+" error="+(string)Get(w,"error"));
    await Task.Delay(800);
    if(!(bool)Get(w,"running")||!(bool)Get(w,"sendMuted"))throw new Exception("host auto-retry reopened send");
   }else if(mode=="ai-host-hang"){
    uint hp=(uint)type.GetMethod("audioHostPid084",flags).Invoke(null,null);
    if(hp==0)throw new Exception("audio host pid is zero");
    Mark("fault");SuspendChild((int)hp);
    await WaitUntil(w,delegate{return !(bool)Get(w,"running");},30000,"audio-host suspension did not stop the engine");
    if(!(bool)Get(w,"sendMuted"))throw new Exception("audio-host suspension left send open");
    await Task.Delay(100);
    Mark("fault-from");await Task.Delay(800);Mark("fault-to");
   notes.Add("host-hang pid="+hp+" error="+(string)Get(w,"error"));
   await RecoverAiSend(w);
   }else if(mode=="ai-host-cmd-hang"){
    uint tid=(uint)type.GetMethod("audioHostThreadId084",flags).Invoke(null,null);
    if(tid==0)throw new Exception("audio host command thread id is zero");
    Mark("fault");SuspendThreadId((int)tid);
    var begin=type.GetMethod("beginCheck",flags);
    if(begin==null)throw new Exception("beginCheck missing");
    int br=(int)begin.Invoke(null,null);
    await WaitUntil(w,delegate{return !(bool)Get(w,"running");},30000,"host command timeout did not stop the engine");
    if(!(bool)Get(w,"sendMuted"))throw new Exception("host command timeout left send open");
    await Task.Delay(100);
    Mark("fault-from");await Task.Delay(800);Mark("fault-to");
    notes.Add("host-cmd-hang tid="+tid+" begin="+br+" error="+(string)Get(w,"error"));
    await RecoverAiSend(w);
   }else{
    Mark("fault");Process.GetProcessById((int)pid).Kill();
    await Task.Delay(500);Mark("fault-from");await Task.Delay(800);Mark("fault-to");
    for(int i=0;i<50&&(bool)Get(w,"running");i++)await Task.Delay(100);
    if((bool)Get(w,"running")||!(bool)Get(w,"sendMuted"))throw new Exception("AI fault did not stop and lock send");
   }
  }else{
   await Task.Delay(500);
   Mark("positive-from");await Task.Delay(1000);Mark("positive-to");
   Mark("emergency");
   Call(w,"emergencyAction",new object[]{false});
   await Task.Delay(500);Mark("safe-from");await Task.Delay(700);Mark("safe-to");
   if(!(bool)Get(w,"emergency")||!(bool)Get(w,"sendMuted"))throw new Exception("emergency did not latch and mute");
   ClickWhenShown("解除急停");
   Call(w,"emergencyAction",new object[]{true});
   if((bool)Get(w,"emergency")||!(bool)Get(w,"sendMuted"))throw new Exception("release changed send state");
   await Task.Delay(500);Mark("release-from");await Task.Delay(600);Mark("release-to");
   ClickWhenShown("确认发送目标");
   Call(w,"sendSwitch");
   if((bool)Get(w,"sendMuted"))throw new Exception("explicit rearm did not open send");
   await Task.Delay(700);Mark("rearm-from");await Task.Delay(800);Mark("rearm-to");
  }
  player.Stop();
  Call(w,"stop");
  Mark("stopped");
  if(capExtra!=null){try{capExtra.Kill();capExtra.WaitForExit(5000);}catch{}capExtra=null;}
  cap.WaitForExit(120000);
  if(cap2!=null)cap2.WaitForExit(30000);
  if(!File.Exists(wav))throw new Exception("capture output missing");
  byte[] data=File.ReadAllBytes(wav);
  Func<string,double> seconds=delegate(string name){
   foreach(string line in events){
    var p=line.Split(' ');
    if(p.Length==2&&p[1]==name)return (ulong.Parse(p[0])-start)/1000.0;
   }
   return 0;
  };
  double p0=seconds("positive-from"),p1=seconds("positive-to");
  double pos=Rms(data,p0,p1),safe=0,rel=0,rearm=0,recovered=0;bool b2Bad=false;
  bool newFault=newAiFault();
  if(aiMode){
   safe=Rms(data,seconds("fault-from"),seconds("fault-to"));
   if(dualAI){
    if(!File.Exists(wav2))throw new Exception("Voicemeeter capture output missing");
    byte[] data2=File.ReadAllBytes(wav2);
    Func<string,double> seconds2=delegate(string name){
     foreach(string line in events){
      var p=line.Split(' ');
      if(p.Length==2&&p[1]==name)return (ulong.Parse(p[0])-start2)/1000.0;
     }
     return 0;
    };
    double p20=seconds2("positive-from"),p21=seconds2("positive-to");
    double on=Rms(data2,p20,p21),off=Rms(data2,seconds2("fault-from"),seconds2("fault-to")),again=Rms(data2,seconds2("recover-from"),seconds2("recover-to"));
    notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS B2 positive={0:F6} fault={1:F6} recovered={2:F6}",on,off,again));
    b2Bad=!(on>0.0005&&off<0.0001&&again>0.0005);
   }
   if(newFault){
    recovered=Rms(data,seconds("recover-from"),seconds("recover-to"));
    notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS positive={0:F6} fault={1:F6} recovered={2:F6}",pos,safe,recovered));
   }else{
    notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS positive={0:F6} fault={1:F6}",pos,safe));
   }
  }else{
   safe=Rms(data,seconds("safe-from"),seconds("safe-to"));
   rel=Rms(data,seconds("release-from"),seconds("release-to"));
   rearm=Rms(data,seconds("rearm-from"),seconds("rearm-to"));
   notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS positive={0:F6} emergency={1:F6} release={2:F6} rearm={3:F6}",pos,safe,rel,rearm));
   if(mode=="b2"||dualAI){
    if(!File.Exists(wav2))throw new Exception("Voicemeeter capture output missing");
    byte[] data2=File.ReadAllBytes(wav2);
    Func<string,double> seconds2=delegate(string name){
     foreach(string line in events){
      var p=line.Split(' ');
      if(p.Length==2&&p[1]==name)return (ulong.Parse(p[0])-start2)/1000.0;
     }
     return 0;
    };
    double p20=seconds2("positive-from"),p21=seconds2("positive-to");
    double s20=seconds2("safe-from"),s21=seconds2("safe-to");
    double r20=seconds2("release-from"),r21=seconds2("release-to");
    double a20=seconds2("rearm-from"),a21=seconds2("rearm-to");
    double pos2=Rms(data2,p20,p21),safe2=Rms(data2,s20,s21),rel2=Rms(data2,r20,r21),rearm2=Rms(data2,a20,a21);
    notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS B2 positive={0:F6} emergency={1:F6} release={2:F6} rearm={3:F6}",pos2,safe2,rel2,rearm2));
    b2Bad=pos2<=0.0005||safe2>=0.0001||rel2>=0.0001||rearm2<=0.0005;
   }
  }
  foreach(string line in events)notes.Add(line);
  File.WriteAllLines(eventLog,notes);
  if(b2Bad)throw new Exception("live B2 audio threshold failed");
  if(aiMode){
   if(newFault){
    if(pos<=0.0005||safe>=0.0001||recovered<=0.0005)
     throw new Exception("live AI fault/recovery threshold failed: "+mode);
    Console.WriteLine("PASS live app "+mode+": fault isolated, send locked, manual recovery positive");
   }else{
    if(pos<=0.0005||safe>=0.0001)throw new Exception("live AI fault send protection threshold failed");
    Console.WriteLine(mode=="ai-retry"||mode=="ai-timeout-retry"||mode=="ai-model-retry"||mode=="ai-shared"
     ?"PASS live app AI retry: real reader detected, one restart, send stays locked"
     :"PASS live app "+mode+": positive send then child-kill silence and send lock");
   }
  }else{
   if(pos<=0.0005||safe>=0.0001||rel>=0.0001||rearm<=0.0005)
    throw new Exception("live audio send protection threshold failed");
   Console.WriteLine(mode=="b2"
    ?"PASS live app B1+B2 audio: both positive, emergency silent, release silent, manual rearm positive"
    :"PASS live app audio: send positive, emergency silent, release stays silent, manual rearm positive");
  }
  if(voiceFile=="")File.Delete(tone);
 }
 static async Task RunSoak(Window w,bool ai,int speed){
  w.Closing+=delegate{try{File.AppendAllText(capturePrefix+"-window.log",DateTime.Now.ToString("o")+" closing\n");}catch{}};
  string tone=capturePrefix+"-tone.wav";
  if(voiceFile=="")WriteTone(tone,20);
  else if(!File.Exists(voiceFile))throw new Exception("soak voice file not found");
  Call(w,"refresh");
  var inputs=(IEnumerable)Get(w,"inputs");
  var outputs=(IEnumerable)Get(w,"outputs");
  object mic=Find(inputs,d=>Name(d).IndexOf("Realtek",StringComparison.OrdinalIgnoreCase)>=0);
  if(mic==null)mic=Find(inputs,d=>true);
  object dest=Find(outputs,d=>Name(d).IndexOf("CABLE Input",StringComparison.OrdinalIgnoreCase)>=0);
  if(mic==null||dest==null)throw new Exception("soak devices not found");
  var conf=Get(w,"conf");
  var cur=conf.GetType().GetField("current",flags).GetValue(conf);
  cur.GetType().GetField("mic",flags).SetValue(cur,Id(mic));
  cur.GetType().GetField("output",flags).SetValue(cur,Id(dest));
  cur.GetType().GetField("head",flags).SetValue(cur,"");
  var board=conf.GetType().GetField("board",flags).GetValue(conf);
  var cuts=(bool[])board.GetType().GetField("cuts",flags).GetValue(board);
  var gains=(float[])board.GetType().GetField("gains",flags).GetValue(board);
  var channels=(float[][])board.GetType().GetField("channels",flags).GetValue(board);
  cuts[3]=false;gains[3]=0;channels[1][2]=0;channels[1][4]=(float)(((int)channels[1][4])|8);
  Call(w,"refresh");
  if(Get(w,"mic")==null||Get(w,"dest")==null)throw new Exception("soak device refresh failed: "+(string)Get(w,"error"));
  if(ai)Call(w,"selectEngine",new object[]{true,false});
  if(ai&&speed>=0)Call(w,"speed084",new object[]{speed});
  if(ai&&reserveOverride>=0){
   var aiCfg=conf.GetType().GetField("ai").GetValue(conf);
   var aiK=(float[])aiCfg.GetType().GetField("k").GetValue(aiCfg);
   aiK[25]=reserveOverride;
  }
  Call(w,"toggle");
  if(ai)for(int i=0;i<300&&(int)Get(w,"phase")<3&&(bool)Get(w,"running");i++)await Task.Delay(100);
  if(!(bool)Get(w,"running")||(ai&&(int)Get(w,"phase")<3))throw new Exception("soak engine did not start: "+(string)Get(w,"error"));
  ClickWhenShown("确认发送目标");
  Call(w,"sendSwitch");
  if((bool)Get(w,"sendMuted"))throw new Exception("soak send remained locked: "+(string)Get(w,"error"));
  w.IsEnabled=false;w.Hide();
  if(ai){
   int gpu=(int)type.GetMethod("gpuActive",flags).Invoke(null,null);
   int hop=(int)type.GetMethod("inferenceHop084",flags).Invoke(null,null);
   var aiCfg=conf.GetType().GetField("ai").GetValue(conf);
   var aiK=(float[])aiCfg.GetType().GetField("k").GetValue(aiCfg);
   float chunk=(float)aiCfg.GetType().GetField("chunk").GetValue(aiCfg);
   notes.Add("soak start gpu="+gpu+" hop="+hop+" phase="+(int)Get(w,"phase")+" reserve="+(int)aiK[25]+" water="+(int)aiK[23]+" chunk="+chunk+" expectedPreloadMs="+((gpu!=0?hop/48+70:400)+(int)aiK[25]));
  }
  string progress=capturePrefix+"-soak-progress.txt";
  try{File.WriteAllText(progress,notes.Count>0?notes[notes.Count-1]+"\n":"");}catch{}
  var player=new SoundPlayer(voiceFile==""?tone:voiceFile);
  player.PlayLooping();
  await Task.Delay(1200);
  double[] ep=(double[])Get(w,"endpoints");
  double startFrames=ep.Length>1?ep[1]:0;
  long maxFault=0,maxDrops=0,maxOverload=0,maxRss=0,maxWorker=0;
  var sw=Stopwatch.StartNew();int nextReport=60;
  try{
   while(sw.Elapsed.TotalSeconds<soakSeconds){
    await Task.Delay(100);
    if(!(bool)Get(w,"running")||(bool)Get(w,"sendMuted"))throw new Exception("soak interrupted: "+(string)Get(w,"error"));
    if(ai&&(int)Get(w,"phase")<3)throw new Exception("soak inference left ready state");
    var m=(double[])Get(w,"metrics");
    maxFault=Math.Max(maxFault,(long)m[4]);maxDrops=Math.Max(maxDrops,(long)m[5]);maxOverload=Math.Max(maxOverload,(long)m[9]);
    if(ai){
     var args=new object[]{0f,0};
     type.GetMethod("aiStatus",flags).Invoke(null,args);
     maxWorker=Math.Max(maxWorker,(long)(float)args[0]);
    }
    maxRss=Math.Max(maxRss,Process.GetCurrentProcess().WorkingSet64);
    if(sw.Elapsed.TotalSeconds>=nextReport){
     double[] epNow=(double[])Get(w,"endpoints");
     double framesNow=epNow.Length>1?epNow[1]-startFrames:0;
     string line="SOAK t="+nextReport+"s fault="+maxFault+" drops="+maxDrops+" overload="+maxOverload+" rssMB="+(maxRss/1048576)+" worker="+(float)Get(w,"workerMs")+" maxWorker="+maxWorker+" sendFrames="+framesNow;
     Console.WriteLine(line);
     try{File.AppendAllText(progress,line+"\n");}catch{}
     nextReport+=60;
    }
   }
  }catch(Exception ex){
   var m=(double[])Get(w,"metrics");
   notes.Add("soak failure t="+sw.Elapsed.TotalSeconds.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" "+ex.Message+" running="+(bool)Get(w,"running")+" sendMuted="+(bool)Get(w,"sendMuted")+" phase="+(int)Get(w,"phase")+" fault="+m[4]+" drops="+m[5]+" overload="+m[9]+" worker="+(float)Get(w,"workerMs")+" maxWorker="+maxWorker+" err="+(string)Get(w,"error"));
   File.WriteAllLines(capturePrefix+"-soak.txt",notes);
   throw;
  }
  string endWav=capturePrefix+"-end.wav",endMeta=capturePrefix+"-end.meta";
  double endRms=0;
  if(!string.IsNullOrEmpty(captureExe)){
   var capEnd=StartCapture(endWav,endMeta,"CABLE Output",1);
   if(ReadTick(endMeta)=="")throw new Exception("end capture did not start");
   capEnd.WaitForExit(30000);
   if(!File.Exists(endWav))throw new Exception("end capture missing");
   endRms=Rms(File.ReadAllBytes(endWav),2,14);
   notes.Add("end capture="+endWav+" rms="+endRms.ToString("F6",System.Globalization.CultureInfo.InvariantCulture));
  }
  if((bool)Get(w,"sendMuted")||!(bool)Get(w,"running"))throw new Exception("send stopped before end capture");
  if(endRms<=0.0005)throw new Exception("end capture silent");
  double[] epEnd=(double[])Get(w,"endpoints");
  double frames=(epEnd.Length>1?epEnd[1]:0)-startFrames;
  player.Stop();Call(w,"stop");
  notes.Add("soak mode="+(ai?"RVC":"DSP")+" seconds="+soakSeconds+" fault="+maxFault+" drops="+maxDrops+" overload="+maxOverload+" maxRssMB="+(maxRss/1048576.0).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" sendFrames="+frames.ToString("0",System.Globalization.CultureInfo.InvariantCulture)+" maxWorkerMs="+maxWorker+" endRms="+endRms.ToString("F6",System.Globalization.CultureInfo.InvariantCulture));
  File.WriteAllLines(capturePrefix+"-soak.txt",notes);
  if(maxFault!=0||maxDrops!=0||frames<soakSeconds*48000*0.5)throw new Exception("soak stability threshold failed");
  Console.WriteLine("PASS live "+(ai?"RVC":"DSP")+" soak "+soakSeconds+"s, fault=0, drops=0, send frames active");
  if(voiceFile==""&&File.Exists(tone))File.Delete(tone);
 }
}
