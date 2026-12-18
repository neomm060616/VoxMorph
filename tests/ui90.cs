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
class QA {
 static Window w;static Type t;static string dir;
 static object field(string n){return t.GetField(n,(BindingFlags)52).GetValue(w);}
 static IEnumerable<DependencyObject> tree(DependencyObject obj){
  yield return obj;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++)foreach(var x in tree(VisualTreeHelper.GetChild(obj,i)))yield return x;
 }
 static void layout(){w.UpdateLayout();w.Dispatcher.Invoke(new Action(()=>{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);w.UpdateLayout();}
 static void click(string id){
  layout();var b=tree(w).OfType<Button>().Last(x=>x.IsEnabled&&(AutomationProperties.GetAutomationId(x)==id||x.Content as string==id));
  b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));layout();Console.WriteLine(id+" => "+field("page")+" / "+field("maskTab"));
 }
 static void shot(string name){
  layout();var v=(FrameworkElement)w.Content;
  var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);
  bmp.Render(v);var p=new PngBitmapEncoder();p.Frames.Add(BitmapFrame.Create(bmp));
  using(var f=File.Create(dir+name+".png"))p.Save(f);
  Console.WriteLine(name+" "+v.ActualWidth+" scroll="+((ScrollViewer)field("currentScroll")).ScrollableWidth);
 }
 static object get(object o,string n){return o.GetType().GetField(n).GetValue(o);}
 static void set(string n,object v){t.GetField(n,(BindingFlags)52).SetValue(w,v);}
 static object call(string n,params object[] a){return t.GetMethods((BindingFlags)60).First(x=>x.Name==n&&x.GetParameters().Length==a.Length).Invoke(w,a);}
 static void wait(){for(int j=0;j<1500&&(bool)field("clipBusy");j++){System.Threading.Thread.Sleep(40);layout();}layout();}
 [STAThread] static int Main(){
  try{
   dir=Path.GetFullPath(Environment.GetCommandLineArgs()[1])+Path.DirectorySeparatorChar;var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("VoxMorph.exe");t=asm.GetType("MainWindow");
   t.GetField("home",(BindingFlags)40).SetValue(null,dir+"qa-"+Guid.NewGuid().ToString("N"));
   w=(Window)Activator.CreateInstance(t,true);w.Width=1440;w.Height=925;w.Show();layout();Console.WriteLine(w.Title);if(w.Title!="VoxMorph 0.9.0 · DSP Match")throw new Exception("version");
   var js=new System.Web.Script.Serialization.JavaScriptSerializer();
   var tok=System.Threading.CancellationToken.None;
   var files=Directory.GetFiles(Path.GetFullPath(@"默认音源\参考人声"),"*.wav").OrderBy(x=>x).ToArray();
   var a=(float[])call("decode",files[5]);var b=(float[])call("decode",files[0]);
   set("trialClip",a);set("trialFile","zm_yunxi");set("sameSpeech",true);
   click("nav-match");shot("match-empty");
   try{call("analyze90",new float[96000],tok);throw new Exception("silence accepted");}catch(TargetInvocationException e){Console.WriteLine("silence: "+e.InnerException.Message);}
   click("批量匹配 8 个音源");wait();
   var results=(System.Collections.IList)field("results90");Console.WriteLine(field("status90"));
   foreach(var it in results){
    var r=get(it,"result");Console.WriteLine(get(it,"name")+" "+get(it,"reason"));
    if(r!=null)File.WriteAllText(dir+get(it,"name")+".json",js.Serialize(r));
   }
   if(results.Count!=8||get(results[0],"result")==null)throw new Exception("batch");
   shot("match");var draft=field("draft90");
   call("save90");var locked=(bool[])get(draft,"locked");locked[0]=true;((float[])get(draft,"p"))[0]=2.25f;
   var src=call("analyze90",a,tok);var dest=call("analyze90",b,tok);
   var coarse=call("fit90",src,dest,false,"test","qa",draft,tok);
   if(((float[])get(coarse,"p"))[0]!=2.25f||(bool)get(coarse,"aligned"))throw new Exception("lock");
   Console.WriteLine("coarse + lock PASS");
   var orig=js.Serialize(field("conf"));click("批量匹配 8 个音源");((System.Threading.CancellationTokenSource)field("cancel90")).Cancel();wait();
   if(orig!=js.Serialize(field("conf"))||draft!=field("draft90"))throw new Exception("cancel");
   Console.WriteLine("cancel PASS "+field("status90"));
   var counter=new int[4];call("worldCalls",counter);Console.WriteLine("Dio/StoneMask/CheapTrick/D4C "+string.Join(",",counter));
   set("draft90",get(results[1],"result"));click("应用到实时变声");shot("match-live");
   if(!(bool)field("matchMode")||!(bool)field("sendMuted")||(bool)field("running"))throw new Exception("live");
   if((int)call("currentSpeed")!=0)throw new Exception("default buffer");
   call("speed084",1);if((int)call("currentSpeed")!=1)throw new Exception("buffer switch");
   call("speed084",0);Console.WriteLine("Match fast/balanced PASS");
   click("nav-4");shot("match-board");click("nav-6");click("nav-7");click("nav-0");click("低延迟 DSP");click("内置 RVC");
   Console.WriteLine("routing and legacy entry PASS");
   w.Close();Console.WriteLine("PASS");return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}




