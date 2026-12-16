using System;
using System.Reflection;
using System.IO;
using System.Windows;
using System.Linq;
using System.Diagnostics;
class ShellCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static void Check(bool ok){if(!ok)throw new Exception("check failed");}
 [STAThread] static void Main(string[] args){
  try{Run(args);}catch(Exception ex){
   for(;ex!=null;ex=ex.InnerException)Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace);
   Environment.Exit(1);
  }
 }
 static void Run(string[] args){
  Directory.SetCurrentDirectory(args[0]);
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var asm=Assembly.LoadFrom(Path.Combine(args[0],"VoxMorph.exe"));
  var type=asm.GetTypes().Single(t=>t.Name=="MainWindow");
  var h=type.GetField("home",flags);
  Check(((string)h.GetValue(null)).EndsWith(@"VoxMorph\0.8.4\Guest"));
  h.SetValue(null,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid()));
  var sw=Stopwatch.StartNew();
  var w=(Window)Activator.CreateInstance(type,true);
  Console.WriteLine("Window constructor + enumeration ms: "+sw.ElapsedMilliseconds);
  foreach(var name in new[]{"logged","sendMuted","guest"})Check((bool)type.GetField(name,flags).GetValue(w));
  foreach(var name in new[]{"running","aiMode"})Check(!(bool)type.GetField(name,flags).GetValue(w));
  foreach(ProcessModule m in Process.GetCurrentProcess().Modules)Check(!m.ModuleName.Equals("onnxruntime.dll",StringComparison.OrdinalIgnoreCase));
  var network=type.GetMethod("setNetwork",flags);
  network.Invoke(w,new object[]{0,true});
  network.Invoke(w,new object[]{-1,false});
  for(int i=0;i<3;i++){
   Check(!((bool[])type.GetField("netAllowed",flags).GetValue(w))[i]);
   try{
    type.GetMethod("fetchAsset",flags).Invoke(w,new object[]{i,new Uri("https://example.invalid/secret?token=secret"),new MemoryStream(),100L});
    throw new Exception("unexpected network access");
   }catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException);}
  }
  var events=(System.Collections.Generic.Queue<string>)type.GetField("netEvents",flags).GetValue(w);
  Check(events.Count==3 && !events.Any(x=>x.Contains("secret")));
  Console.WriteLine("PASS offline blocks all catalog purposes, no URL path or query logged");
  var colors=new System.Collections.Generic.HashSet<string>();
  type.GetMethod("go",flags).Invoke(w,new object[]{2});
  for(int i=0;i<4;i++){
   type.GetMethod("setPalette",flags).Invoke(w,new object[]{i});
   w.Measure(new Size(1280,800));w.Arrange(new Rect(0,0,1280,800));
   colors.Add(w.Resources["primary"].ToString());
  }
  Check(colors.Count==4);
  w.ShowInTaskbar=false;w.Opacity=0;w.Show();
  Func<string,object[],object> call=(name,x)=>type.GetMethod(name,flags).Invoke(w,x);
  Func<string,object> get=name=>type.GetField(name,flags).GetValue(w);
  call("openVisual",null);
  Window desk=(Window)get("visual");
  desk.UpdateLayout();
  if(Environment.GetEnvironmentVariable("VM_DESK_IMAGE")=="1"){
   var img=new System.Windows.Media.Imaging.RenderTargetBitmap((int)desk.ActualWidth,(int)desk.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   img.Render(desk);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));
   using(var dest=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desk.png")))png.Save(dest);
  }
  Check(((System.Windows.Controls.Canvas)get("surface")).Children.Count==6);
  var tone=Enumerable.Range(0,480).Select(i=>(float)Math.Sin(2*Math.PI*i/48)).ToArray();
  var pts=(System.Windows.Media.PointCollection)call("trace084",new object[]{tone,0,480,true,0});
  Check(pts.Count==240&&pts[9].Y<.1&&pts[9].X==20&&pts[49].Y>190);
  var clamp=(Rect)call("clamp084",new object[]{new Rect(-1600,0,1600,900),4000.0,-999.0,1700.0,1100.0});
  Check(clamp==new Rect(-1600,0,1600,900));
  float before=((float[])call("postFrame",null))[0];
  call("setDryDesk",new object[]{false});
  call("editPost",new object[]{0,-7f});
  call("editPost",new object[]{0,-8f});
  Check(((float[])call("postFrame",null))[0]==before);
  call("stepDesk",new object[]{false});
  Check(((float[])get("draft"))[0]==before);
  call("stepDesk",new object[]{true});
  call("setDryDesk",new object[]{true});
  Check(((float[])call("postFrame",null))[0]==-8f);
  call("stepDesk",new object[]{false});
  Check(((float[])call("postFrame",null))[0]==before);
  call("setDryDesk",new object[]{false});
  call("editPost",new object[]{0,-15f});
  call("setDryDesk",new object[]{false});
  call("stepDesk",new object[]{true});
  Check(((float[])call("postFrame",null))[0]==-8f);
  call("stepDesk",new object[]{false});
  Action<string> press=label=>{
   var history=(System.Windows.Controls.StackPanel)call("historyPanel",null);
   var button=history.Children.OfType<System.Windows.Controls.Grid>()
    .SelectMany(g=>g.Children.OfType<System.Windows.Controls.Button>())
    .First(b=>b.Content.ToString().Contains(label));
   Check(button.IsEnabled);button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  };
  call("editPost",new object[]{0,-4f});press("存入 A");press("存快照");
  call("editPost",new object[]{0,-9f});press("存入 B");
  press("切换 A");Check(((float[])call("postFrame",null))[0]==-4f);
  press("切换 B");Check(((float[])call("postFrame",null))[0]==-9f);
  var plan=get("deskPlan");
  plan.GetType().GetField("simple").SetValue(plan,true);
  call("rebuildDesk",null);
  Check(((System.Windows.Controls.Canvas)get("surface")).Children.Count==3);
  plan.GetType().GetField("simple").SetValue(plan,false);
  var p=((Array)plan.GetType().GetField("parts").GetValue(plan)).GetValue(1);
  p.GetType().GetField("floating").SetValue(p,true);
  p.GetType().GetField("screen").SetValue(p,"missing-device");
  p.GetType().GetField("left").SetValue(p,11900.0);
  call("rebuildDesk",null);
  var detached=((Window[])get("floats"))[1];
  Check(detached.IsVisible && detached.Left<SystemParameters.VirtualScreenWidth+SystemParameters.VirtualScreenLeft);
  desk.Close();
  call("openVisual",null);
  press(":");Check(((float[])call("postFrame",null))[0]==-4f);
  Console.WriteLine("PASS spectrum 1 kHz, A/B, snapshot restore and compact layout");
  Check(((Window[])get("floats"))[1]!=null);
  ((Window[])get("floats"))[1].Close();
  w.Dispatcher.Invoke(new Action(delegate{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
  Check(((System.Windows.Controls.Canvas)get("surface")).Children.Count==6);
  ((Window)get("visual")).Close();
  Console.WriteLine("PASS WPF workspace, float, re-dock, missing display, preview, undo/redo and apply");
  type.GetMethod("emergencyAction",flags).Invoke(w,new object[]{false});
  Check((bool)type.GetField("emergency",flags).GetValue(w));
  Console.WriteLine("CABLE enumerated: "+type.GetField("hasCable",flags).GetValue(w));
  w.Close();
  var reopened=(Window)Activator.CreateInstance(type,true);
  Check((int)type.GetProperty("paletteId",flags).GetValue(reopened,null)==3);
  reopened.Close();
  Console.WriteLine("PASS guest isolated, DSP idle, no ORT, four palettes, persistence, emergency");
 }
}
