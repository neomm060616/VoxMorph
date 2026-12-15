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
  Directory.CreateDirectory(home);cfg=Path.Combine(home,"preferences.json");session=Path.Combine(home,"session.bin");log=Path.Combine(home,"events.log");
  try{var data=json.Deserialize<Config>(File.ReadAllText(cfg));if(data.current.values.Length==7&&data.presets!=null)conf=data;}catch{}
  logged=remembered();if(logged)refresh();render();
  timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=delegate{update();};timer.Start();
  Closing+=delegate{timer.Stop();stop();};
 }
 [STAThread] static void Main(){
#if TEST
  home=Path.GetFullPath("build/check");
  var w=new MainWindow();w.logged=false;w.conf.dark=false;w.render();w.snap("login");
  if(w.verify(w.user,Guid.NewGuid().ToString()))throw new Exception("negative");if(Environment.GetEnvironmentVariable("VOICE_AUTH_TEST")=="1"){var test=Console.ReadLine();if(!string.IsNullOrEmpty(test)&&!w.verify(w.user,test))throw new Exception("invalid");}w.remember();if(!w.remembered())throw new Exception();File.Delete(w.session);if(w.remembered())throw new Exception();
  w.logged=true;w.conf=new Config();w.refresh();w.render();w.snap("desk");w.snap("small");w.selectEngine(true);w.snap("ai-mode");w.selectEngine(false);w.setTheme(true);w.snap("purple");w.setTheme(false);w.go(1);w.snap("routing");w.go(2);w.snap("settings");
  w.go(3);w.snap("bench-dsp");w.selectEngine(true);w.setTheme(true);w.snap("bench-ai");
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
   if(!first){MessageBox.Show("实时变声器已在运行");return;}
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
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create("build/"+name+".png"))enc.Save(stream);root.Child=null;Content=old;
 }
#endif
}





