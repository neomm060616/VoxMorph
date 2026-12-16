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
   for(;ex!=null;ex=ex.InnerException)Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message);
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
