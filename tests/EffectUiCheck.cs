using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;
using System.Diagnostics;

class EffectUiCheck {
 const string dll="VoiceCore.dll";
 [DllImport(dll)] static extern int fixtureOpen084();
 [DllImport(dll)] static extern void fixtureClose084();
 [DllImport(dll)] static extern double fixtureTone084();
 [DllImport(dll)] static extern int fxEditor084(int command);
 [DllImport(dll)] static extern int fxReceipt084(int index);
 [DllImport(dll)] static extern int fxWrite084(int index,int v);
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static FrameworkElement find(DependencyObject node,string name){
  var f=node as FrameworkElement;
  if(f!=null&&f.Name==name)return f;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
   var r=find(VisualTreeHelper.GetChild(node,i),name);if(r!=null)return r;
  }
  return null;
 }
 static void check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void wait(Func<bool> condition,string reason){
  var time=Stopwatch.StartNew();
  while(!condition()&&time.ElapsedMilliseconds<8000){
   Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));Thread.Sleep(10);
  }
  check(condition(),reason);
 }
 static void click(Button b){check(b!=null&&b.IsEnabled,"disabled action");b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 [STAThread] static int Main(string[] args){
  try{run(args[0]);return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}
  finally{fixtureClose084();}
 }
 static void run(string path){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var dir=AppDomain.CurrentDomain.BaseDirectory;
  Directory.SetCurrentDirectory(dir);
  var t=Assembly.LoadFrom(Path.Combine(dir,"VoxMorph.exe")).GetType("MainWindow",true);
  t.GetField("home",flags).SetValue(null,Path.Combine(dir,"profile"));
  var w=(Window)Activator.CreateInstance(t,true);
  Func<string,object> get=n=>t.GetField(n,flags).GetValue(w);
  Action<string,object> set=(n,x)=>t.GetField(n,flags).SetValue(w,x);
  Func<string,object[],object> call=(n,a)=>t.GetMethod(n,flags).Invoke(w,a);
  w.ShowActivated=false;w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-30000;w.Top=-30000;w.Show();
  ((DispatcherTimer)get("timer")).Stop();
  set("effectPath084",path);
  check((bool)call("prepareEffect084",null)&&fixtureOpen084()==1,"load real plugin");
  set("running",true);
  call("effectPanel084",null);click((Button)get("effectTools084"));
  var win=(Window)get("effectWindow084");win.UpdateLayout();
  Func<string,FrameworkElement> ui=n=>find(win,n);
  var pick=(ComboBox)ui("FxPick");var slider=(Slider)ui("FxValue");
  check(pick.Items.Count==6&&pick.SelectedItem.ToString().Contains("Low")&&Math.Abs(slider.Value-50)<.01,"initial values");
  check(fxReceipt084(0)==0&&fxWrite084(0,-1)==0&&fxWrite084(6,1)==0,"initialization and bad writes");
  double before=fixtureTone084();
  slider.Value=10;
  wait(()=>pick.IsEnabled&&fxReceipt084(0)==2,"readback");
  double after=fixtureTone084();
  check(Math.Abs(slider.Value-10)<.001&&before>.05&&after>0&&after<.03,"actual change");
  click((Button)ui("FxReset"));wait(()=>pick.IsEnabled&&Math.Abs(slider.Value-50)<.001,"reset");
  double restored=fixtureTone084();check(Math.Abs(restored-before)<.001,"reset output");
  Console.WriteLine("PASS WPF 3BandEQ six parameters, invalid requests blocked, Low 50/10/reset RMS {0:F7}/{1:F7}/{2:F7}",before,after,restored);
  var editor=(Button)ui("FxEditor");
  click(editor);wait(()=>fxEditor084(0)==2,"editor open");
  click(editor);wait(()=>fxEditor084(0)==1,"editor hide");
  Console.WriteLine("PASS editor open and hide by WPF with controller receipt");
  fixtureClose084();wait(()=>get("effectWindow084")==null,"stale window");
  check(fxWrite084(0,0)==0,"stale write");
  set("running",false);w.Close();
  Console.WriteLine("PASS detached plugin closes controls and rejects stale request");
 }
}
