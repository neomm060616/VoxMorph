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
 static Process StartCapture(string wav,string meta,string device,int channels=1){
  var psi=new ProcessStartInfo(captureExe,"\""+captureSeconds+"\" \""+wav+"\" \""+meta+"\" \""+device+"\" \""+channels+"\""){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(captureExe)};
  return Process.Start(psi);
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
  if(mode=="b2"){
   object vmIn=Find(outputs,d=>Name(d).StartsWith("VoiceMeeter Input",StringComparison.OrdinalIgnoreCase));
   object vmOut=Find(publications,d=>Name(d).StartsWith("VoiceMeeter Output",StringComparison.OrdinalIgnoreCase));
   if(vmIn==null||vmOut==null)throw new Exception("Voicemeeter Input/Output devices not found");
   board.GetType().GetField("b2",flags).SetValue(board,Id(vmIn));
   board.GetType().GetField("publish2",flags).SetValue(board,Id(vmOut));
   cuts[4]=false;gains[4]=0;channels[1][4]=(float)(((int)channels[1][4])|16);
  }
  Call(w,"refresh");
  if(Get(w,"mic")==null||Get(w,"dest")==null)throw new Exception("refresh did not select devices: "+(string)Get(w,"error"));
  bool aiMode=mode=="ai"||mode=="ai-retry";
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
  if(mode=="b2"){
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
  if(mode=="b2"){
   notes.Add("B2 openBus4="+Call(w,"openBus",new object[]{4})+" validatePlan="+(string)Call(w,"validatePlan"));
   notes.Add("B2 target="+board.GetType().GetField("b2",flags).GetValue(board)+" publish2="+board.GetType().GetField("publish2",flags).GetValue(board));
  }
  if(mode=="ai-retry"){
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
   uint pid=(uint)type.GetMethod("inferencePid084",flags).Invoke(null,null);
   if(pid==0)throw new Exception("inference child pid is zero");
   Mark("fault");Process.GetProcessById((int)pid).Kill();
   await Task.Delay(500);Mark("fault-from");await Task.Delay(800);Mark("fault-to");
   if(mode=="ai-retry"){
    for(int i=0;i<100&&!(bool)Get(w,"retried084");i++)await Task.Delay(100);
    if(!(bool)Get(w,"retried084")||!(bool)Get(w,"running")||!(bool)Get(w,"sendMuted"))
     throw new Exception("AI retry did not respect consent/send lock");
    await Task.Delay(800);
    if(!(bool)Get(w,"sendMuted"))throw new Exception("AI retry reopened send");
   }else{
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
  cap.WaitForExit(30000);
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
  double pos=Rms(data,p0,p1),safe=0,rel=0,rearm=0;bool b2Bad=false;
  if(aiMode){
   safe=Rms(data,seconds("fault-from"),seconds("fault-to"));
   notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS positive={0:F6} fault={1:F6}",pos,safe));
  }else{
   safe=Rms(data,seconds("safe-from"),seconds("safe-to"));
   rel=Rms(data,seconds("release-from"),seconds("release-to"));
   rearm=Rms(data,seconds("rearm-from"),seconds("rearm-to"));
   notes.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"RMS positive={0:F6} emergency={1:F6} release={2:F6} rearm={3:F6}",pos,safe,rel,rearm));
   if(mode=="b2"){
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
   if(pos<=0.0005||safe>=0.0001)throw new Exception("live AI fault send protection threshold failed");
   Console.WriteLine(mode=="ai"
    ?"PASS live app AI fault: positive send then child-kill silence and send lock"
    :"PASS live app AI retry: real reader detected, one restart, send stays locked");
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
