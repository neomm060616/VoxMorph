using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
partial class MainWindow {
 MainWindow(){
  Title="实时变声器";FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=16;
  Width=Math.Min(1456,SystemParameters.WorkArea.Width*.94);Height=Math.Min(939,SystemParameters.WorkArea.Height*.94);
  MinWidth=Math.Min(1000,Width);MinHeight=Math.Min(650,Height);WindowStartupLocation=WindowStartupLocation.CenterScreen;
  var asm=Assembly.GetExecutingAssembly();
  Resources=(ResourceDictionary)XamlReader.Load(asm.GetManifestResourceStream("skin"));
  user=new StreamReader(asm.GetManifestResourceStream("username")).ReadToEnd();
  account=new StreamReader(asm.GetManifestResourceStream("account")).ReadToEnd().Trim();
  Directory.CreateDirectory(home);cfg=Path.Combine(home,"preferences-v060.json");session=Path.Combine(home,"session.bin");log=Path.Combine(home,"events.log");
  loadPreferences();loadWindowHint();
  logged=remembered();if(logged)refresh();render();
  timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=delegate{if(logged&&++externalTicks%10==0)pollExternal();update();};timer.Start();
  Closing+=(sender,e)=>{if(clipBusy){error="文件仍在处理中，请稍后关闭";e.Cancel=true;return;}timer.Stop();closeExternal();leavePreview();stop();};
 }
 [STAThread] static void Main(){
#if TEST
  home=Path.GetFullPath("build/check-060/"+Guid.NewGuid().ToString("N"));
  var w=new MainWindow();w.logged=false;w.conf.dark=false;w.render();w.snap("login");
  if(w.verify(w.user,Guid.NewGuid().ToString()))throw new Exception("negative");if(Environment.GetEnvironmentVariable("VOICE_AUTH_TEST")=="1"){var test=Console.ReadLine();if(!string.IsNullOrEmpty(test)&&!w.verify(w.user,test))throw new Exception("invalid");}w.remember();if(!w.remembered())throw new Exception();File.Delete(w.session);if(w.remembered())throw new Exception();
  w.user="本地用户";w.logged=true;w.conf=new Config();w.loadWindowHint();w.refresh();w.render();w.snap("desk");w.snap("small");w.selectEngine(true);w.snap("ai-mode");w.selectEngine(false);w.setTheme(true);w.snap("purple");w.setTheme(false);w.go(1);w.snap("routing");w.go(2);w.snap("settings");
  if(Environment.GetEnvironmentVariable("VOX_WINDOW_CHECK")=="1"){
   if(w.externalRvcActive||checkGui(w.conf.rvcGuiRoot)!="")throw new Exception("RVC GUI not available");
   w.go(1);w.launchRvc();
   for(int i=0;i<250&&alive(w.ownedRvc)&&rvcWindow()==IntPtr.Zero;i++)Thread.Sleep(200);
   w.pollExternal();
   Console.WriteLine("RVC: "+w.externalRvcStatus);
   if(w.ownedGui()==null)throw new Exception("No owned GUI "+w.rvcFailure);
   w.toggle();if(w.running)throw new Exception("ownership conflict");
   w.requestRvcClose();
   for(int i=0;i<90&&w.externalRvcActive;i++){Thread.Sleep(200);w.pollExternal();}
   w.pollExternal();Console.WriteLine("RVC: "+w.externalRvcStatus);
   if(w.externalRvcActive||w.running)throw new Exception("Did not release RVC");
   w.go(2);
  }
  if(Environment.GetEnvironmentVariable("VOX_VM_CHECK")=="1"){
   w.go(1);Console.WriteLine("Panel "+w.panelPath());
   w.connectVm();Console.WriteLine("Remote status "+w.vmInfo);w.disconnectVm();
  }
  w.go(3);w.snap("bench-dsp");w.selectEngine(true);w.setTheme(true);w.snap("bench-ai");w.tab=1;w.render();w.snap("mix");w.tab=2;w.selectEngine(true,true);w.snap("ref");
  if(File.Exists("build/verify060/ref.wav")||File.Exists("build/zero/ref.wav")){
   string path=File.Exists("build/verify060/ref.wav")?"build/verify060/ref.wav":"build/zero/ref.wav";
   w.referenceClip=w.decode(path);w.referenceRate=fileRate(path);w.refFile="参考片段.wav";w.a=0;w.b=Math.Min(w.referenceClip.Length,15*clipRate);w.inspect();
   if(File.Exists("build/verify060/line.wav")){
    w.trialClip=w.decode("build/verify060/line.wav");w.trialRate=fileRate("build/verify060/line.wav");w.trialData=Analysis.measure(w.trialClip,0,w.trialClip.Length);w.trialFile="试音.wav";
   }
   w.render();w.snap("ref-data");
   w.mix.id=new float[256];
   if(embedVoice(Path.Combine(w.rootDir,"onnxruntime.dll"),w.refDir,w.selection(),w.b-w.a,w.mix.id)==0||!w.validId(w.mix))throw new Exception("speaker encoder");
   w.conf.refs["round"]=w.cloneMix(w.mix);w.save();
   if(w.trialClip!=null){
    w.syncMix();
    var result=new float[w.trialClip.Length];
    if(convertClip(w.trialClip,result.Length,result,w.args,Path.Combine(w.rootDir,"onnxruntime.dll"),w.refDir)==0||!Array.Exists(result,x=>Math.Abs(x)>.001))throw new Exception("silent");
    Console.WriteLine("WPF reference + render OK, frames="+result.Length);
   }
   foreach(var include in new[]{false,true}){
    var exported=w.json.Serialize(w.portablePreset(include));
    var imported=w.json.Deserialize<Preset>(exported);
    if((imported.mix.id!=null)!=include)throw new Exception("export consent");
    w.loadPortable(imported);
   }
   if(!w.validId(new MainWindow().conf.refs["round"]))throw new Exception("reference");
  }
  w.tab=0;w.selectEngine(true);
  w.conf.voices["check"]=w.cloneMix(w.conf.ai);w.conf.ai.pitch=0;w.selectEngine(false);w.setTheme(false);
  if(Environment.GetEnvironmentVariable("VOX_TEST_ROUTE")=="1"){
   if(!w.routed||!w.mic.name.Contains("Realtek"))throw new Exception("route");
   w.toggle();
   for(int j=0;j<40;j++){w.go(j%2==0?0:3);Thread.Sleep(100);w.update();if(!w.running||w.metrics[16]!=0)throw new Exception("routing "+w.error);}
   Console.WriteLine("Navigation PTS {0} under {1}",w.metrics[3],w.metrics[16]);w.stop();
  }
  w.hasCable=false;w.dest=null;w.render();w.snap("bench-local");
  if(new MainWindow().conf.voices["check"].pitch!=4)throw new Exception("AI preset");
  w.conf.presets["check"]=w.conf.current;w.save();if(new MainWindow().conf.presets["check"].values[0]!=-3)throw new Exception();
  Console.WriteLine("OK");
#else
  bool first;using(var singleton=new Mutex(true,"Local\\VoiceChangerDesktop01",out first)){
   if(!first){MessageBox.Show("已有实时变声器正在运行。请先退出旧窗口，再打开 0.6.0。");return;}
   var app=new Application();
   app.DispatcherUnhandledException+=delegate(object s,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){halt();MessageBox.Show(e.Exception.Message,"操作失败，音频已停止");};
   app.Run(new MainWindow());
  }
#endif
 }
#if TEST
 void snap(string name){
  var root=new System.Windows.Controls.Border{Background=Background,Resources=Resources};var old=(FrameworkElement)Content;Content=null;root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);root.Child=old;int width=name=="small"?1100:1440,height=name=="small"?720:900;root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
  var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(root);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create("build/ui060-"+name+".png"))enc.Save(stream);root.Child=null;Content=old;
 }
#endif
}
