// Built only by tests/modules080.ps1, never compiled into release.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Diagnostics;
class CheckModules {
 [STAThread] static int Main(string[] args){
  try{new Application();MainWindow.Check(args);return 0;}
  catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
partial class MainWindow {
 void printPage(string name){
  var old=(FrameworkElement)Content;Content=null;
  var root=new Border{Resources=Resources,Background=Background,Child=old};root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);
  var dims=new Size(1440,900);root.Measure(dims);root.Arrange(new Rect(dims));root.UpdateLayout();update();root.UpdateLayout();
  var bitmap=new RenderTargetBitmap(1440,900,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));
  using(var s=File.Create("build/"+name+".png"))enc.Save(s);
  root.Child=null;Content=old;Console.WriteLine(name+" OK");
 }
 internal static void Check(string[] args){
  home=Path.GetFullPath("build/test080/"+Guid.NewGuid().ToString("N"));
  var w=new MainWindow();w.timer.Stop();w.logged=true;w.user="VoxMorph";w.refresh();
  try{w.exercise(args);}finally{w.stop();w.leavePreview();}
 }
 void exercise(string[] argv){
  if(manifestUrl("https://github.com/example/test")!="https://raw.githubusercontent.com/example/test/main/models.json")throw new Exception("url");
  entries=parseCatalog("{\"models\":[{\"name\":\"Test\",\"gender\":\"female\",\"id\":\"test\",\"files\":[{\"name\":\"test.pth\",\"url\":\"test.pth\"}]}]}");
  if(entries[0].gender!="女声")throw new Exception("repo");
  entries=new VoiceInfo[0];Console.WriteLine("catalog parse OK");
  go(0);printPage("home080");go(5);printPage("rvc080");go(4);printPage("mix080");
  boardView=1;fxChannel=2;render();printPage("fx080");boardView=0;
  setTheme(true);go(6);printPage("mask080");maskTab=6;render();printPage("catalog080");maskTab=3;render();printPage("match080");
  if(argv.Length<2)return;
  if(argv.Contains("live")){
   var input=inputs.First(x=>x.name.Contains("Realtek"));
   if(takeStart(input.index)==0)throw new Exception("take");
   Thread.Sleep(1150);var take=new float[96000];int n=takeEnd(take,take.Length);
   Console.WriteLine("press preview frames "+n);if(n<48000)throw new Exception("capture");
   Console.WriteLine("capture session "+readerPid(readback.id));
  }
  var time=Stopwatch.StartNew();
  referenceClip=decode(argv[0]);referenceRate=fileRate(argv[0]);refFile=Path.GetFileName(argv[0]);
  b=Math.Min(48000*15,referenceClip.Length);a=0;inspect();Console.WriteLine("analysis "+time.ElapsedMilliseconds+" ms "+refData.pitchText);
  if(!refData.clear)throw new Exception("reference");
  trialClip=decode(argv[1]);trialRate=fileRate(argv[1]);trialFile=Path.GetFileName(argv[1]);trialData=Analysis.measure(trialClip,0,trialClip.Length);
  selectEngine(true,true);var id=new float[256];var wav=selection();var runtime=Path.Combine(rootDir,"onnxruntime.dll");
  time.Restart();if(embedVoice(runtime,refDir,wav,wav.Length,id)!=1)throw new Exception("embedding");
  Console.WriteLine("embedding "+time.ElapsedMilliseconds+" ms");
  mix.id=id;conf.refs["sample"]=cloneMix(mix);save();var second=new MainWindow();second.timer.Stop();
  if(!second.conf.refs["sample"].id.SequenceEqual(id))throw new Exception("roundtrip");
  selectReference("sample");printPage("voice080");
  if(argv.Contains("live"))foreach(string mode in argv.Contains("all")?new[]{"MeanVC2","RVC","DSP"}:new[]{"MeanVC2"}){
   selectEngine(mode!="DSP",mode=="MeanVC2");
   if(mode=="DSP")val[2]=100;
   if(mode=="RVC"&&argv.Contains("imported")){
    conf.ai.dir=conf.modelDir=Path.GetFullPath("build/import080");conf.ai.index=Path.Combine(conf.modelDir,"features.f32");conf.ai.k[22]=15;
   }
   mic=inputs.First(x=>x.name.Contains("Realtek"));dest=outputs.First(x=>x.cable);head=null;conf.current.head="";sync();
   toggle();if(!running)throw new Exception(error);
   for(int j=0;j<300&&aiMode&&phase!=3;j++){Thread.Sleep(100);update();if(!running)throw new Exception(error);}
   if(aiMode&&phase!=3)throw new Exception("startup");
   Console.WriteLine(mode+" "+engineInfo());
   if(wetBegin()!=1)throw new Exception("live preview");
   Thread.Sleep(300);var temp=new float[48000];if(wetEnd(temp,temp.Length)<4800)throw new Exception("wet tap");
   if(!sendMuted)throw new Exception("tap changed send");
   sendMuted=false;apply();publish(1);matrixRead(boardMeters);Console.WriteLine("published locked "+boardMeters[37]);
   foreach(int pg in new[]{0,5,4,6}){go(pg);Thread.Sleep(170);update();if(!running||sendMuted||mode!=kind)throw new Exception("navigation "+error);}
   if(beginCheck()==0)throw new Exception("CABLE unavailable");
   var speaker=heads.First(x=>x.name.Contains("Realtek"));
   if(playPreview(speaker.index,trialClip,trialClip.Length,1)==0)throw new Exception("playback");
   var result=new float[3];int status=1;
   for(int i=0;i<85&&status==1;i++){
    Thread.Sleep(90);update();status=checkState(result);
    if(!running||sendMuted||mode!=kind)throw new Exception("interrupted "+error+" "+metrics[4]);
   }
   Console.WriteLine("check "+status+" input/engine/match "+string.Join(",",result)+" B1 frames "+boardMeters[33]+" under "+boardMeters[28]+" gapPTS "+metrics[6]);
   if(status!=2)throw new Exception("readback mismatch");
   stop();stopPreview();
  }
  if(argv.Contains("profile")){
   selectEngine(true,false);syncMix();float[] measures=new float[3];
   for(int k=1;k<3;k++){
    if(profileVoice(runtime,modelDir,trialClip,trialClip.Length,k,measures)!=1)throw new Exception("profile");
    Console.WriteLine("profile "+k+" "+string.Join(",",measures));
   }
  }
  if(argv.Contains("render")){
   selectEngine(true,true);
   for(int k=0;k<2;k++){
    mix.k[2]=k==0?0:-6;syncMix();var y=new float[trialClip.Length];
    if(convertClip(trialClip,y.Length,y,args,runtime,refDir)!=1)throw new Exception("conversion");
    Console.WriteLine("gain "+mix.k[2]+" RMS "+Math.Sqrt(y.Average(x=>x*x)));
    using(var f=new BinaryWriter(File.Create("build/test080/render"+k+".f32")))foreach(float x in y)f.Write(x);
   }
  }
 }
}
