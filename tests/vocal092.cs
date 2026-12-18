using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

class VocalQA {
 static Window w;static Type t;static string home;static string dataDir,outDir;
 static DispatcherTimer driver;
 static string mode="";static int phase=0;static Window activeDlg;
 static bool done=false,sawPercent=false,sawFailure=false;
 static int dialogs=0,percentCount=0;
 static string failureText="";
 static object readMethod,useAssetMethod,saveMethod,loadMethod,cleanupMethod;
 static BindingFlags flags=(BindingFlags)52;

 static IEnumerable<DependencyObject> Desc(DependencyObject o){
  yield return o;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
   foreach(var c in Desc(VisualTreeHelper.GetChild(o,i)))yield return c;
 }
 static Button FindButton(Window win,string text){
  return Desc(win).OfType<Button>().FirstOrDefault(x=>x.IsEnabled&&(x.Content as string)==text);
 }
 static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static void DropFile(Border area,string path){
  var data=new DataObject();data.SetData(DataFormats.FileDrop,new string[]{path});
  var ctor=typeof(DragEventArgs).GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).First(x=>x.GetParameters().Length==5);
  var args=(DragEventArgs)ctor.Invoke(new object[]{data,DragDropKeyStates.None,DragDropEffects.Copy,area,new Point(1,1)});
  args.RoutedEvent=DragDrop.DropEvent;
  area.RaiseEvent(args);
 }
 static void Pump(int ms){
  var sw=Stopwatch.StartNew();
  while(sw.ElapsedMilliseconds<ms){
   var frame=new DispatcherFrame();
   var timer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(25)};
   timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};
   timer.Start();Dispatcher.PushFrame(frame);timer.Stop();Thread.Sleep(5);
  }
 }
 static void Layout(){w.UpdateLayout();Pump(60);}
 static object Field(string name){return t.GetField(name,flags).GetValue(w);}
 static string Str(string name){return (string)Field(name);}
 static bool Bool(string name){return (bool)Field(name);}
 static void WaitIdle(int ms){
  var sw=Stopwatch.StartNew();
  while((Bool("clipBusy")||activeDlg!=null)&&sw.ElapsedMilliseconds<ms)Pump(40);
  if(Bool("clipBusy"))throw new Exception("clipBusy timeout");
  Pump(80);
 }
 static void WaitDone(int ms){
  var sw=Stopwatch.StartNew();
  while(!done&&sw.ElapsedMilliseconds<ms)Pump(40);
  if(!done)throw new Exception("scenario timeout: "+mode);
  WaitIdle(8000);
 }
 static void Begin(string m){
  mode=m;phase=0;done=false;sawPercent=false;sawFailure=false;failureText="";percentCount=0;
  activeDlg=null;
 }
 static void Tick(){
  if(Application.Current==null)return;
  var dlg=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.Title=="AI 人声提取");
  if(dlg==null){
   if(activeDlg!=null){activeDlg=null;if(mode!="")done=true;}
   return;
  }
  if(dlg!=activeDlg){activeDlg=dlg;dialogs++;phase=0;}
  if(mode=="observe"){if(phase==0){phase=1;dlg.Close();}return;}
  if(mode=="direct"||mode=="failure-cancel"||mode=="failure-direct"){
   if(phase==0){
    var b=FindButton(dlg,mode=="direct"?"直接导入":"AI 人声提取");
    if(b!=null){phase=1;Click(b);}
   }else if(phase==1&&mode!="direct"){
    var fail=FindButton(dlg,"直接导入原录音");
    if(fail!=null){
     sawFailure=true;failureText=string.Join("\n",Desc(dlg).OfType<TextBlock>().Select(x=>x.Text).ToArray());
     var cancel=FindButton(dlg,"取消");
     if(mode=="failure-direct"){phase=2;Click(fail);}
     else if(cancel!=null){phase=2;Click(cancel);}
    }
   }
  }else if(mode=="extract"||mode=="cancel-proc"||mode=="close-proc"){
   if(phase==0){
    var b=FindButton(dlg,"AI 人声提取");
    if(b!=null){phase=1;Click(b);}
   }else if(phase==1){
    var bar=Desc(dlg).OfType<ProgressBar>().FirstOrDefault();
    if(bar!=null&&!bar.IsIndeterminate)sawPercent=true;
    foreach(var tx in Desc(dlg).OfType<TextBlock>())if(tx.Text!=null&&tx.Text.Contains("%"))percentCount++;
    if(mode=="extract"){
     var fail=FindButton(dlg,"直接导入原录音");
     if(fail!=null){sawFailure=true;failureText=string.Join("\n",Desc(dlg).OfType<TextBlock>().Select(x=>x.Text).ToArray());var c=FindButton(dlg,"取消");if(c!=null){phase=2;Click(c);}}
    }else if(mode=="cancel-proc"){
     var c=FindButton(dlg,"取消");
     if(c!=null){phase=2;Click(c);}
    }else{
     if(bar!=null){phase=2;dlg.Close();}
    }
   }
  }else if(mode=="cancel-ask-close"||mode=="escape-ask"){
   if(phase==0){
    phase=1;
    if(mode=="cancel-ask-close")dlg.Close();
    else{
     var source=PresentationSource.FromVisual(dlg);
     if(source==null)throw new Exception("no presentation source");
     var args=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,source,0,System.Windows.Input.Key.Escape);
     args.RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent;
     dlg.RaiseEvent(args);
    }
   }
  }
 }
 static void InvokeRead(bool reference,string path,bool external){
  var m=(MethodInfo)readMethod;
  m.Invoke(w,new object[]{reference,path,external});
 }
 static bool ProjectHas(string path){
  var project=Field("project");
  var assets=(System.Collections.IEnumerable)project.GetType().GetField("assets").GetValue(project);
  foreach(var a in assets){
   var p=(string)a.GetType().GetField("path").GetValue(a);
   if(string.Equals(p,path,StringComparison.OrdinalIgnoreCase))return true;
  }
  return false;
 }
 static object ProjectAsset(string path){
  var project=Field("project");
  var assets=(System.Collections.IEnumerable)project.GetType().GetField("assets").GetValue(project);
  foreach(var a in assets){
   var p=(string)a.GetType().GetField("path").GetValue(a);
   if(string.Equals(p,path,StringComparison.OrdinalIgnoreCase))return a;
  }
  return null;
 }
 static void Assert(bool ok,string message){if(!ok)throw new Exception("assert: "+message);}
 static void CheckWav(string path){
  Assert(File.Exists(path),"result exists");
  using(var br=new BinaryReader(File.OpenRead(path))){
   var h=br.ReadBytes(44);
   Assert(h[0]=='R'&&h[1]=='I'&&h[2]=='F'&&h[3]=='F',"RIFF");
   int channels=BitConverter.ToInt16(h,22),rate=BitConverter.ToInt32(h,24),bits=BitConverter.ToInt16(h,34);
   Assert(channels==1&&rate==48000&&bits==16,"wav format 1ch 48k 16bit");
  }
 }
 static int Files(string dir){
  if(!Directory.Exists(dir))return 0;
  return Directory.GetFiles(dir,"*.wav").Length;
 }
 static void RunScenarios(){
  string voice=Path.Combine(dataDir,"voice.wav"),music=Path.Combine(dataDir,"mix_music.wav"),fan=Path.Combine(dataDir,"mix_fan.wav");
  string fanOnly=Path.Combine(dataDir,"fan_only.wav"),bad=Path.Combine(dataDir,"corrupt.wav"),longFile=Path.Combine(dataDir,"long.wav");
  string cache=Path.Combine(home,"VocalExtract");
  // internal load must not show a dialog
  Begin("");InvokeRead(true,voice,false);WaitIdle(30000);
  Assert(Str("refPath")==voice,"internal load refPath");
  Assert(dialogs==0,"internal load no dialog");
  object oldRef=Field("referenceClip");string oldPath=Str("refPath");float[] oldArr=(float[])oldRef;
  // corrupt and overlong inputs fail validation before any dialog
  int before=dialogs;
  Begin("observe");InvokeRead(true,bad,true);Pump(1500);Assert(dialogs==before,"corrupt file no dialog");Assert(Str("error")!="","corrupt error");Assert(Str("refPath")==oldPath,"corrupt preserves ref");
  Begin("observe");InvokeRead(true,longFile,true);Pump(2500);Assert(dialogs==before,"long file no dialog");Assert(Str("refPath")==oldPath,"long preserves ref");
  // asking dialog: close and Esc cancel both keep old material
  Begin("cancel-ask-close");InvokeRead(true,music,true);WaitDone(30000);
  Assert(Str("refPath")==oldPath&&ReferenceEquals(Field("referenceClip"),oldRef),"close ask keeps ref");
  Begin("escape-ask");InvokeRead(true,music,true);WaitDone(30000);
  Assert(Str("refPath")==oldPath&&ReferenceEquals(Field("referenceClip"),oldRef),"esc ask keeps ref");
  // direct import
  Begin("direct");InvokeRead(true,music,true);WaitDone(30000);
  Assert(Str("refPath")==music,"direct import loads original");
  // AI extraction success
  Begin("extract");InvokeRead(true,music,true);WaitDone(240000);
  Assert(!sawFailure,"extraction did not fail: "+failureText);
  string result=Str("refPath");
  Assert(result!=music&&result.StartsWith(cache,StringComparison.OrdinalIgnoreCase)&&result.EndsWith(".wav"),"result in managed cache");
  CheckWav(result);
  Assert(ProjectHas(result),"project references result");
  Assert(sawPercent,"progress percent observed");
  float[] extracted=(float[])Field("referenceClip");
  Assert(extracted!=null&&extracted.Length>48000,"extracted length");
  double peak=0,energy=0;foreach(float v in extracted){if(float.IsNaN(v)||float.IsInfinity(v))throw new Exception("non-finite result");peak=Math.Max(peak,Math.Abs(v));energy+=v*v;}
  Assert(peak>0.001&&Math.Sqrt(energy/extracted.Length)>0.001,"result not silent");
  object refData=Field("refData");Assert((bool)refData.GetType().GetField("clear").GetValue(refData),"result clear");
  Console.WriteLine("extract ref ok peak="+peak.ToString("0.000")+" path="+Path.GetFileName(result));
  // saved project reopen and asset reuse do not ask again
  int dialogsBefore=dialogs;
  ((MethodInfo)saveMethod).Invoke(w,null);((MethodInfo)loadMethod).Invoke(w,null);
  Assert(ProjectHas(result),"project reload keeps result");
  var asset=ProjectAsset(result);Assert(asset!=null,"asset exists");
  ((MethodInfo)useAssetMethod).Invoke(w,new object[]{asset,true});WaitIdle(30000);
  Assert(Str("refPath")==result,"asset reuse loads same result");
  Assert(dialogs==dialogsBefore,"asset reuse no dialog");
  // the same external file must ask again on a new import
  long originalLength=new FileInfo(music).Length;
  Begin("direct");InvokeRead(true,music,true);WaitDone(30000);
  Assert(Str("refPath")==music,"repeat external import direct");
  Assert(new FileInfo(music).Length==originalLength,"original file unchanged");
  Assert(dialogs==dialogsBefore+1,"same external file asks again");
  // drag/drop on a single-file entry uses the same ask flow
  var dropArea=new Border();
  var acceptMethod=t.GetMethods(flags).First(x=>x.Name=="acceptClip"&&x.GetParameters().Length==2);
  acceptMethod.Invoke(w,new object[]{dropArea,false});
  int dropDialogs=dialogs;
  Begin("direct");DropFile(dropArea,fan);WaitDone(30000);
  Assert(Str("dryPath")==fan,"drop external direct import");
  Assert(dialogs==dropDialogs+1,"drop asks once");
  // external trial extraction
  string oldDry=Str("dryPath");object oldTrial=Field("trialClip");
  Begin("extract");InvokeRead(false,fan,true);WaitDone(240000);
  Assert(!sawFailure,"trial extraction success");
  string dry=Str("dryPath");
  Assert(dry!=fan&&dry.StartsWith(cache,StringComparison.OrdinalIgnoreCase),"trial result path");
  CheckWav(dry);
  Assert(((float[])Field("trialClip")).Length>48000,"trial result samples");
  Console.WriteLine("extract trial ok path="+Path.GetFileName(dry));
  // no-voice failure -> cancel keeps previous trial
  object beforeTrial=Field("trialClip");string beforeDry=Str("dryPath");
  Begin("failure-cancel");InvokeRead(false,fanOnly,true);WaitDone(180000);
  Assert(sawFailure,"fan-only fails");Assert(failureText.Contains("未检测到有效人声"),"no-voice reason");
  Assert(Str("dryPath")==beforeDry&&ReferenceEquals(Field("trialClip"),beforeTrial),"failure cancel keeps trial");
  // no-voice failure -> direct import original
  Begin("failure-direct");InvokeRead(false,fanOnly,true);WaitDone(180000);
  Assert(sawFailure,"fan-only direct offered");Assert(Str("dryPath")==fanOnly,"failure direct loads original");
  // cancel during processing and window close during processing
  string refBeforeCancel=Str("refPath");object refArrayBeforeCancel=Field("referenceClip");
  Begin("cancel-proc");InvokeRead(true,music,true);WaitDone(120000);
  Assert(Str("refPath")==refBeforeCancel&&ReferenceEquals(Field("referenceClip"),refArrayBeforeCancel),"cancel processing keeps ref");
  int afterCancel=Files(cache);
  Begin("close-proc");InvokeRead(true,music,true);WaitDone(120000);
  Assert(Str("refPath")==refBeforeCancel&&ReferenceEquals(Field("referenceClip"),refArrayBeforeCancel),"close processing keeps ref");
  Assert(Files(cache)==afterCancel,"processing cleanup leaves no partial files");
  // model missing failure
  string model=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VocalExtract","hdemucs_high_trained.pt");
  string backup=model+".bak";
  Assert(File.Exists(model),"model present");
  File.Move(model,backup);
  try{
   Begin("failure-cancel");InvokeRead(true,voice,true);WaitDone(60000);
   Assert(sawFailure,"missing model failure");Assert(failureText.Contains("模型")||failureText.Contains("运行环境"),"missing model reason");
   Assert(Str("refPath")==refBeforeCancel,"missing model keeps ref");
  }finally{File.Move(backup,model);}
  // cleanup removes unreferenced cache files and keeps referenced result
  Directory.CreateDirectory(cache);
  string orphan=Path.Combine(cache,"orphan-qa.wav");File.Copy(voice,orphan,true);
  ((MethodInfo)cleanupMethod).Invoke(w,null);
  Assert(!File.Exists(orphan),"orphan cleaned");
  Assert(File.Exists(result),"referenced result kept");
  Assert(Files(cache)>=1,"cache files remain");
  Console.WriteLine("dialog count "+dialogs+"; cleanup ok");
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length<2)throw new Exception("usage: dataDir outDir");
   dataDir=Path.GetFullPath(args[0]);outDir=Path.GetFullPath(args[1]);
   Directory.CreateDirectory(outDir);
   AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Console.WriteLine("UNHANDLED "+e.ExceptionObject);
   var app=new Application();
   System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   app.DispatcherUnhandledException+=(s,e)=>{Console.WriteLine("DISPATCH "+e.Exception.GetType().FullName+": "+e.Exception.Message);Console.WriteLine(e.Exception.StackTrace);e.Handled=true;};
   var asm=Assembly.LoadFrom("VoxMorph.exe");t=asm.GetType("MainWindow");
   home=Path.Combine(outDir,"qa-"+Guid.NewGuid().ToString("N"));
   t.GetField("home",(BindingFlags)40).SetValue(null,home);
   w=(Window)Activator.CreateInstance(t,true);w.Width=1200;w.Height=800;w.Show();Layout();
   readMethod=t.GetMethods(flags).First(x=>x.Name=="readLocalClip"&&x.GetParameters().Length==3);
   useAssetMethod=t.GetMethods(flags).First(x=>x.Name=="useAsset"&&x.GetParameters().Length==2);
   saveMethod=t.GetMethod("saveProject",flags);loadMethod=t.GetMethod("loadProject",flags);
   cleanupMethod=t.GetMethod("cleanupVocalExtract092",flags);
   driver=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};driver.Tick+=(s,e)=>{try{Tick();}catch(Exception ex){Console.WriteLine("TICKFAIL "+ex.GetType().FullName+": "+ex.Message);done=true;}};driver.Start();
   RunScenarios();
   driver.Stop();w.Close();Console.WriteLine("VOCAL092 PASS");return 0;
  }catch(Exception e){Console.WriteLine("FAIL "+e.GetType().FullName+": "+e.Message);if(e.InnerException!=null)Console.WriteLine("INNER "+e.InnerException.GetType().FullName+": "+e.InnerException.Message);Console.WriteLine(e.StackTrace);try{Console.Out.Flush();}catch{}return 1;}
 }
}
