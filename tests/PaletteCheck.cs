using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Collections.Generic;

class PaletteCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static IEnumerable<Button> Buttons(DependencyObject node){
  var b=node as Button;
  if(b!=null)yield return b;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
   foreach(var child in Buttons(VisualTreeHelper.GetChild(node,i)))yield return child;
 }
 static void Require(bool test,string reason){if(!test)throw new Exception(reason);}
 [STAThread] static int Main(string[] args){return Run(args);}
 static int Run(string[] args){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  Directory.SetCurrentDirectory(args[0]);
  var t=Assembly.LoadFrom(Path.Combine(args[0],"VoxMorph.exe")).GetType("MainWindow",true);
  t.GetField("home",flags).SetValue(null,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"palette-"+Guid.NewGuid()));
  var w=(Window)Activator.CreateInstance(t,true);
  Func<string,object> get=k=>t.GetField(k,flags).GetValue(w);
  Action<string,object[]> call=(k,a)=>t.GetMethod(k,flags).Invoke(w,a);
  w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-30000;w.Top=-30000;
  w.ShowActivated=false;w.ShowInTaskbar=false;w.Width=1250;w.Height=800;w.Show();
  var session=get("session084");var stream=get("stream084");
  var bmp=new RenderTargetBitmap(1250,800,96,96,PixelFormats.Pbgra32);
  byte[] pixels=new byte[1250*800*4];
  var colors=new HashSet<string>();
  int scans=0;
  for(int theme=0;theme<4;theme++){
   call("setPalette",new object[]{theme});
   colors.Add(w.Resources["card"].ToString());
   foreach(int id in new[]{0,1,2,3,4,5,7,63,65,66,67,68,81,82}){
    if(id>=80)call("home084",new object[]{id-80});
    else if(id>=60)call("libraryTab",new object[]{id-60});
    else call("go",new object[]{id});
    w.UpdateLayout();
    Require((int)get("page")== (id>=80?8:id>=60?6:id),"navigation");
    var buttons=Buttons(w).Where(b=>b.IsEnabled&&b.IsVisible&&b.Focusable&&b.IsTabStop&&b.ActualWidth>=20&&b.ActualHeight>=20).ToArray();
    Require(buttons.Length>=8,"buttons");
    var nav=buttons.Where(b=>AutomationProperties.GetAutomationId(b).StartsWith("nav-")||AutomationProperties.GetAutomationId(b)=="settings").ToArray();
    Require(nav.Length==6&&nav.All(b=>!string.IsNullOrEmpty(AutomationProperties.GetName(b))),"navigation names");
    var stop=buttons.Single(b=>b.Content as string=="外发急停  Ctrl+F12");
    Require(stop.IsHitTestVisible,"emergency");
    bmp.Clear();bmp.Render(w);bmp.CopyPixels(pixels,5000,0);
    int opaque=0;var shades=new HashSet<int>();
    for(int p=0;p<pixels.Length;p+=412){
     if(pixels[p+3]>200)opaque++;
     shades.Add(BitConverter.ToInt32(pixels,p));
    }
    Require(opaque>2500&&shades.Count>12,"raster");
    Require(stream.Equals(get("stream084"))&&session.Equals(get("session084"))&&(bool)get("sendMuted")&&!(bool)get("running"),"session");
    scans++;
   }
   Console.WriteLine("PASS palette {0}: 14 WPF routes rendered with focusable emergency button",theme);
  }
  Require(colors.Count==4&&scans==56,"colors");
  foreach(int width in new[]{1000,1440,1920}){
   w.Width=width;w.Height=width==1000?650:900;
   foreach(int id in new[]{0,1,2,3,4,5,6,7}){
    call("go",new object[]{id});w.UpdateLayout();
    var emergency=Buttons(w).Single(b=>AutomationProperties.GetAutomationId(b)=="emergency");
    var area=emergency.TransformToAncestor(w).TransformBounds(new Rect(emergency.RenderSize));
    Require(area.Left>=0&&area.Top>=0&&area.Right<=w.ActualWidth&&area.Bottom<=w.ActualHeight&&
     area.Width>=30&&emergency.IsEnabled&&emergency.IsVisible&&emergency.IsHitTestVisible,"emergency bounds "+width+" page "+id);
    Require(stream.Equals(get("stream084"))&&session.Equals(get("session084")),"resize session");
   }
  }
  Console.WriteLine("PASS R58 24 WPF window/route combinations with visible emergency bounds and unchanged idle session");
  w.Width=1250;w.Height=800;w.UpdateLayout();
  foreach(string id in new[]{"nav-0","nav-7","nav-6","nav-4","nav-1","settings","theme","home","emergency","workspace","account"}){
   var before=Buttons(w).Single(b=>AutomationProperties.GetAutomationId(b)==id);
   System.Windows.Input.FocusManager.SetFocusedElement(w,before);
   if(id=="theme"||id=="settings"||id.StartsWith("nav-"))before.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   else call("render",null);
   w.UpdateLayout();
   var after=Buttons(w).Single(b=>AutomationProperties.GetAutomationId(b)==id);
   Require(after!=before&&System.Windows.Input.FocusManager.GetFocusedElement(w)==after&&after.IsVisible&&after.IsEnabled,"logical focus "+id);
  }
  Console.WriteLine("PASS R58 logical focus follows 11 shell actions across active section, settings, palette and redraw");
  call("setPalette",new object[]{3});
  var conf=get("conf");
  var chosen=conf.GetType().GetField("selected").GetValue(conf);
  var mic=get("mic");var output=get("dest");
  call("go",new object[]{7});
  var project=get("project");var draft=project.GetType().GetField("draft");
  draft.SetValue(project,"fixture text");
  int tab=(int)get("maskTab");
  t.GetField("projectOk",flags).SetValue(w,false);
  call("libraryTab",new object[]{tab==7?8:7});
  Require((int)get("page")==7&&(int)get("maskTab")==tab&&(string)draft.GetValue(project)=="fixture text","failed save mutated navigation");
  t.GetField("projectOk",flags).SetValue(w,true);
  var metrics=(double[])get("metrics");metrics[7]=48000d*3661;
  t.GetField("rec",flags).SetValue(w,true);
  foreach(int page in new[]{0,3,4,7}){
   call("go",new object[]{page});
   Require(((TextBlock)get("state")).Text.Contains("01:01:01")&&(bool)get("rec"),"recording indicator");
  }
  t.GetField("rec",flags).SetValue(w,false);
  Require((string)draft.GetValue(project)=="fixture text"&&get("mic")==mic&&get("dest")==output&&
    chosen.Equals(conf.GetType().GetField("selected").GetValue(conf))&&!(bool)get("aiMode"),"roundtrip");
  Require(File.ReadAllText(Path.Combine((string)get("home"),"Dubbing-084.json")).Contains("fixture text"),"draft save");
  Console.WriteLine("PASS module roundtrip: draft persisted, device and preset unchanged, failed save blocks navigation, simulated 01:01:01 indication");
  t.GetField("clipBusy",flags).SetValue(w,true);
  int priorTab=(int)get("tab");
  call("navigateSection084",new object[]{3,priorTab==1?0:1});
  Require((int)get("page")==7&&(int)get("tab")==priorTab,"busy tab");
  call("setPalette",new object[]{0});
  Require((int)t.GetProperty("paletteId",flags).GetValue(w,null)==3,"busy preserved");
  t.GetField("clipBusy",flags).SetValue(w,false);
  Console.WriteLine("PASS accessible names for six navigation actions and busy guard");
  w.Close();Console.WriteLine("PASS 56 offscreen WPF layouts and pixel checks; unchanged idle stream and session");return 0;
 }
}
