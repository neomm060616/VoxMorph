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
 [DllImport(dll)] static extern void fixtureReject084(int count);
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
  SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(w.Dispatcher));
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
  var name=(TextBox)ui("FxName");var save=(Button)ui("FxSave");
  string profile=(string)get("home");
  name.Text="待保存";
  string community="{\"schemaVersion\":1,\"culture\":\"fr\",\"baseCulture\":\"en\",\"strings\":{\"fx.save\":\"Enregistrer\"}}";
  foreach(int language in new[]{1,2,3,0}){
   call("changeLocale084",new object[]{language,language==3?community:null});
   win.UpdateLayout();
   check(get("effectWindow084")==win&&name.Text=="待保存"&&pick.SelectedIndex==0&&Math.Abs(slider.Value-10)<.001,"hot language state");
   check((string)save.Content==new[]{"另存预设","另存預設","Save as new","Enregistrer"}[language],"save label");
   check(((TextBlock)ui("FxStatus")).Text==new[]{"控制器已确认","控制器已確認","Confirmed by controller","Confirmed by controller"}[language],"receipt translation");
   check(System.Windows.Automation.AutomationProperties.GetName(slider)==new[]{"归一化百分比","正規化百分比","Normalized percentage","Normalized percentage"}[language],"slider accessible name");
  }
  check(Math.Abs(fixtureTone084()-after)<.001,"locale and signal");
  Console.WriteLine("PASS R66 live VST3 labels, readback, accessible name, pending preset name and RMS in three locales and community fallback");
  name.Text="../invalid";click(save);
  check(Directory.GetFiles(profile,"*.vmfx",SearchOption.AllDirectories).Length==0,"bad name");
  name.Text="低频测试";click(save);
  var files=Directory.GetFiles(profile,"*.vmfx",SearchOption.AllDirectories);
  check(files.Length==1,"single preset");
  string file=files[0];byte[] bytes=File.ReadAllBytes(file);
  click((Button)ui("FxReset"));wait(()=>pick.IsEnabled&&Math.Abs(slider.Value-50)<.001,"reset");
  double restored=fixtureTone084();check(Math.Abs(restored-before)<.001,"reset output");
  Console.WriteLine("PASS WPF 3BandEQ six parameters, invalid requests blocked, Low 50/10/reset RMS {0:F7}/{1:F7}/{2:F7}",before,after,restored);
  click((Button)ui("FxArm"));check((bool)get("laneActive084"),"record armed");
  double high=fixtureTone084();
  slider.Value=10;
  wait(()=>((TextBlock)ui("FxStatus")).Text=="控制器已确认"&&fxReceipt084(0)==2,"recorded move");
  double low=fixtureTone084();check(high>.05&&low<.03&&low>0,"record signal");
  click((Button)ui("FxLaneStop"));fixtureTone084();
  wait(()=>!(bool)get("laneActive084")&&Directory.GetFiles(profile,"*.vmauto",SearchOption.AllDirectories).Length==1,"lane save");
  name.Text="低频测试";click(save);
  check(Convert.ToBase64String(bytes)==Convert.ToBase64String(File.ReadAllBytes(file)),"no overwrite");
  win.Close();fixtureClose084();check(fixtureOpen084()==1,"reopen");
  call("openEffect084",null);win=(Window)get("effectWindow084");win.UpdateLayout();
  slider=(Slider)ui("FxValue");pick=(ComboBox)ui("FxPick");
  var load=(Button)ui("FxLoad");check(load.IsEnabled,"preset on restart");
  set("sendMuted",false);click(load);set("sendMuted",true);
  check(fxReceipt084(0)==0,"blocked while sending");
  foreach(int index in new[]{4,9,41,108,112,119}){
   byte[] corrupt=(byte[])bytes.Clone();corrupt[index]^=0x80;
   File.WriteAllBytes(file,corrupt);click(load);
   check(fxReceipt084(0)==0&&!(bool)get("fxApplying084"),"refuse mismatch "+index);
  }
  File.WriteAllBytes(file,new byte[]{1,2});click(load);check(fxReceipt084(0)==0,"truncated");
  File.WriteAllBytes(file,bytes);
  string other=Path.Combine(dir,"other");Directory.CreateDirectory(other);
  set("home",other);click(load);check(fxReceipt084(0)==0,"profile isolation");set("home",profile);
  click(load);wait(()=>!(bool)get("fxApplying084")&&Math.Abs(slider.Value-10)<.001,"recall after restart");
  double recalled=fixtureTone084();
  check(Math.Abs(after-recalled)<.001&&!(bool)get("fxUnsafe084"),"preset output");
  for(int i=0;i<6;i++)check(fxReceipt084(i)==2,"all acknowledged");
  Console.WriteLine("PASS six parameter preset persisted over child restart RMS {0:F7}, profile isolation, name, overwrite, version, CID, digest, ID, steps, range, truncation and send guard",recalled);
  click((Button)ui("FxPlay"));check((bool)get("laneActive084"),"replay armed");
  double first=fixtureTone084(),second=fixtureTone084();fixtureTone084();
  wait(()=>!(bool)get("laneActive084"),"replay end");
  check(Math.Abs(first-high)<.001&&Math.Abs(second-low)<.001,"audio block timeline");
  Console.WriteLine("PASS WPF recorded and replayed 3BandEQ after restart, 5ms block cadence RMS {0:F7} -> {1:F7}",first,second);
  var editor=(Button)ui("FxEditor");
  click(editor);wait(()=>fxEditor084(0)==2,"editor open");
  click(editor);wait(()=>fxEditor084(0)==1,"editor hide");
  Console.WriteLine("PASS editor open and hide by WPF with controller receipt");
  click((Button)ui("FxReset"));wait(()=>pick.IsEnabled&&Math.Abs(slider.Value-50)<.001,"before partial failure");
  fixtureReject084(1);click(load);wait(()=>!(bool)get("fxApplying084"),"rollback");
  check(!(bool)get("fxUnsafe084")&&Math.Abs(fixtureTone084()-before)<.001,"restored output");
  fixtureReject084(2);click(load);wait(()=>!(bool)get("fxApplying084"),"double failure");
  check((bool)get("fxUnsafe084"),"unverified rollback guard");
  call("sendSwitch",null);
  check((bool)get("sendMuted")&&((string)get("error")).Contains("插件预设"),"send blocked");
  Console.WriteLine("PASS injected second write refusal restores original RMS, unconfirmed rollback blocks send");
  fixtureClose084();wait(()=>get("effectWindow084")==null,"stale window");
  check(fxWrite084(0,0)==0,"stale write");
  set("running",false);call("editChain084",new object[]{0,path});
  check((int)get("fxIndex084")==1,"append");
  call("editChain084",new object[]{-1,null});check((int)get("fxIndex084")==0,"move");
  check((bool)call("prepareEffect084",null)&&fixtureOpen084()==1,"dual open");
  set("running",true);call("openEffect084",null);win=(Window)get("effectWindow084");win.UpdateLayout();
  slider=(Slider)ui("FxValue");pick=(ComboBox)ui("FxPick");slider.Value=10;
  wait(()=>pick.IsEnabled&&fxReceipt084(0)==2,"slot zero");
  double one=fixtureTone084();
  call("chooseSlot084",new object[]{1});check(get("effectWindow084")==null,"close stale editor");
  call("openEffect084",null);win=(Window)get("effectWindow084");win.UpdateLayout();
  slider=(Slider)ui("FxValue");pick=(ComboBox)ui("FxPick");check(Math.Abs(slider.Value-50)<.001,"independent slot");
  slider.Value=10;wait(()=>pick.IsEnabled&&fxReceipt084(0)==2,"slot one");
  double two=fixtureTone084();check(one>.01&&two>0&&two<one*.7,"serial response");
  Console.WriteLine("PASS WPF dual 3BandEQ independent Low controls RMS {0:F7} -> {1:F7}",one,two);
  win.Close();fixtureClose084();set("running",false);
  call("editChain084",new object[]{0,null});check((int)get("fxIndex084")==0,"remove");
  call("editChain084",new object[]{0,null});
  call("editChain084",new object[]{0,Path.Combine(dir,"gain084.vst3")});
  check((bool)call("prepareEffect084",null)&&fixtureOpen084()==1,"private state plugin");
  set("running",true);call("openEffect084",null);win=(Window)get("effectWindow084");win.UpdateLayout();
  click((Button)ui("FxSaveState"));wait(()=>!(bool)get("fxApplying084"),"private state capture");
  var savedStates=Directory.GetFiles(profile,"*.vmstate",SearchOption.AllDirectories);
  check(savedStates.Length==1&&File.ReadAllBytes(savedStates[0]).Length>24,"protected state");
  win.Close();fixtureClose084();set("running",false);
  ((System.Collections.Generic.List<bool>)get("fxRestore084"))[0]=true;
  check((bool)call("prepareEffect084",null)&&fixtureOpen084()==1,"restored private state");
  check(Math.Abs(fixtureTone084()-.02828427)<.0001,"gain after restore");
  fixtureClose084();
  var damaged=File.ReadAllBytes(savedStates[0]);damaged[damaged.Length-1]^=1;File.WriteAllBytes(savedStates[0],damaged);
  check(!(bool)call("prepareEffect084",null),"reject damaged state");
  Console.WriteLine("PASS WPF private state DPAPI, no-parameter fixture restart, audio gain and corruption rejection");
  w.Close();
  Console.WriteLine("PASS detached plugin closes controls and rejects stale request");
 }
}
