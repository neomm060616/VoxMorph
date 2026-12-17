using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Media;

class CatalogCancelCheck {
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
 static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static void Check(bool ok,string what){if(!ok)throw new Exception("check failed: "+what);}
 static Button Find(DependencyObject root,string name){
  var b=root as Button;if(b!=null&&b.Name==name)return b;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var child=Find(VisualTreeHelper.GetChild(root,i),name);
   if(child!=null)return child;
  }
  return null;
 }
 static void Pump(Func<bool> ready,string what){
  var t=System.Diagnostics.Stopwatch.StartNew();
  while(!ready()&&t.ElapsedMilliseconds<8000){
   Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));
   Thread.Sleep(10);
  }
  Check(ready(),what);
 }
 static void InvokeButton(Window w,string name){
  w.Measure(new Size(960,660));w.Arrange(new Rect(0,0,960,660));w.UpdateLayout();
  var b=Find((DependencyObject)w.Content,name);
  Check(w.IsEnabled&&b!=null&&b.IsEnabled&&b.Focusable&&b.ActualWidth>70&&b.ActualHeight>10,name+" accessible");
  b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length!=3)throw new Exception("usage: CatalogCancelCheck <portable-dir> <https-url> <connected-marker>");
   string dir=Path.GetFullPath(args[0]);string url=args[1];string marker=args[2];
   Directory.SetCurrentDirectory(dir);
   var origin=new Uri(url);
   Check(origin.Scheme=="https"&&origin.Host=="127.0.0.1","loopback only");
   ServicePointManager.ServerCertificateValidationCallback=(sender,cert,chain,errors)=>
    sender is HttpWebRequest&&((HttpWebRequest)sender).Address.Host=="127.0.0.1";
   WebRequest.DefaultWebProxy=null;
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var asm=Assembly.LoadFrom(Path.Combine(dir,"VoxMorph.exe"));
   var type=asm.GetTypes().Single(t=>t.Name=="MainWindow");
   type.GetField("home",flags).SetValue(null,Path.Combine(Path.GetDirectoryName(marker),"guest"));
   var w=(Window)Activator.CreateInstance(type,true);
   type.GetMethod("setNetwork",flags).Invoke(w,new object[]{0,true});
   Exception error=null;var done=new ManualResetEventSlim(false);var started=new ManualResetEventSlim(false);
   var thread=new Thread(delegate(){
    try{
     started.Set();
     type.GetMethod("fetchAsset",flags).Invoke(w,new object[]{0,new Uri(url),new MemoryStream(),100000L});
    }catch(TargetInvocationException e){error=e.InnerException;}
    catch(Exception e){error=e;}
    finally{done.Set();}
   });
   thread.IsBackground=true;thread.Start();
   var deadline=DateTime.UtcNow.AddSeconds(10);
   while(!File.Exists(marker)&&DateTime.UtcNow<deadline)Thread.Sleep(20);
   Check(File.Exists(marker),"local TLS request reached server");
   Thread.Sleep(300);
   Check(!done.IsSet,"request still in flight before cancel");
   type.GetMethod("cancelNetworkTask",flags).Invoke(w,null);
   var cancelAt=DateTime.UtcNow;
   Check(done.Wait(3000),"cancel stopped request");
   var elapsed=(DateTime.UtcNow-cancelAt).TotalMilliseconds;
   Check(error is InvalidDataException,"cancel maps to InvalidDataException, got "+(error==null?"none":error.GetType().Name));
   Check(error.Message.Contains("已取消"),"cancel error message");
   var events=(System.Collections.Generic.Queue<string>)type.GetField("netEvents",flags).GetValue(w);
   Check(events.Any(x=>x.Contains("请求 127.0.0.1")),"network attempt recorded");
   Check(events.Any(x=>x.Contains("取消")),"cancel result recorded");
   Check(!events.Any(x=>x.Contains("secret")||x.Contains("/slow")),"path and query not logged");
   Console.WriteLine("PASS in-flight HTTPS cancel in "+elapsed.ToString("0")+" ms, no path/query logged");
   w.ShowActivated=false;w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;
   w.Left=-30000;w.Top=-30000;w.Show();
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(w.Dispatcher));
   Func<string,object> field=n=>type.GetField(n,flags).GetValue(w);
   Func<bool> idle=()=>!(bool)field("clipBusy");
   var perms=(bool[])field("netAllowed");
   var permit=type.GetMethod("setNetwork",flags);
   var load=type.GetMethod("loadCatalog",flags);
   type.GetMethod("installTray",flags).Invoke(w,null);
   var tray=(System.Windows.Forms.NotifyIcon)field("tray084");
   Check(tray!=null&&tray.Visible,"tray installed");
   try{
   var menu=tray.ContextMenuStrip.Items;
   Check(menu.Count==5&&tray.Icon!=null,"tray menu");
   foreach(int language in new[]{1,2,0}){
    type.GetMethod("changeLocale084",flags).Invoke(w,new object[]{language,null});
    Check(menu[0].Text==new[]{"打开 VoxMorph","開啟 VoxMorph","Open VoxMorph"}[language]&&
     menu[1].Text.EndsWith("Ctrl+Alt+F10")&&
     menu[2].Text==new[]{"一键离线","一鍵離線","Go offline"}[language]&&
     menu[3].Text==new[]{"内置外发急停","內建外送急停","Stop internal sends"}[language]&&
     menu[4].Text==(language==2?"Exit":"退出"),"tray localization");
   }
   foreach(var category in new[]{Microsoft.Win32.UserPreferenceCategory.General,Microsoft.Win32.UserPreferenceCategory.Color,Microsoft.Win32.UserPreferenceCategory.Accessibility}){
    var previous=tray.Icon;
    type.GetMethod("trayPreferenceChanged",flags).Invoke(w,new object[]{null,new Microsoft.Win32.UserPreferenceChangedEventArgs(category)});
    Pump(()=>!Object.ReferenceEquals(previous,tray.Icon),"queued tray icon refresh");
    Check(tray.Icon!=null&&tray.Visible&&tray.Icon.Handle!=IntPtr.Zero&&tray.ContextMenuStrip.Items==menu,"live tray");
   }
   Console.WriteLine("PASS R40 live tray, five entries in three languages, simulated preference notifications refresh the icon");
   foreach(string name in new[]{"CancelCatalog","RevokeCatalog","OfflineCatalog","TrayCancel","Hotkey","TrayOffline"}){
    if(name=="Hotkey"&&(IntPtr)field("hotkey084")==IntPtr.Zero){
     Console.WriteLine("SKIP hotkey registration unavailable");continue;
    }
    File.Delete(marker);
    for(int i=0;i<3;i++)permit.Invoke(w,new object[]{i,true});
    load.Invoke(w,new object[]{"slow",origin.GetLeftPart(UriPartial.Authority)+"/slow.json"});
    Pump(()=>File.Exists(marker),"HTTPS received");
    Check(!idle(),"active");
    type.GetMethod("render",flags).Invoke(w,null);
    if(name=="Hotkey"){
     Check(PostMessage((IntPtr)field("hotkey084"),0x0312,new IntPtr(0x0841),new IntPtr((0x79<<16)|3)),"WM_HOTKEY");
    }else if(name.StartsWith("Tray"))tray.ContextMenuStrip.Items[name=="TrayOffline"?2:1].PerformClick();
    else InvokeButton(w,name);
    Pump(idle,"returned to idle");
    Check(((string)field("error")).Contains("取消")&&(string)field("catalogKey")=="","no publication");
    bool offline=name=="OfflineCatalog"||name=="TrayOffline";
    Check(perms[0]==(!offline&&name!="RevokeCatalog")&&perms[1]==!offline&&perms[2]==perms[1],"purpose scope");
    Console.WriteLine("PASS WPF "+name+" during active TLS, scoped permissions and no publication");
   }
   Check(!(bool)field("emergency"),"not already stopped");
   menu[3].PerformClick();menu[3].PerformClick();
   Check((bool)field("emergency")&&(bool)field("sendMuted"),"repeat emergency cannot release");
   Console.WriteLine("PASS tray emergency locks idle send and second activation cannot unlock");
   }finally{type.GetMethod("disposeTray",flags).Invoke(w,null);}
   Check((IntPtr)field("hotkey084")==IntPtr.Zero&&field("tray084")==null,"release tray");
   Console.WriteLine("PASS tray and hotkey released");
   File.Delete(marker);
   load.Invoke(w,new object[]{"blocked",origin.GetLeftPart(UriPartial.Authority)+"/slow.json"});
   Pump(idle,"offline denial");
   Check(!File.Exists(marker)&&((string)field("error")).Contains("禁用"),"offline prevented retry");
   permit.Invoke(w,new object[]{0,true});
   load.Invoke(w,new object[]{"success",origin.GetLeftPart(UriPartial.Authority)+"/ok.json"});
   Pump(idle,"new operation");
   Check((string)field("catalogKey")=="success","new permission works");
   var hold=new ManualResetEventSlim(false);var entered=new ManualResetEventSlim(false);
   bool published=false;
   Action work=delegate{entered.Set();hold.Wait(5000);};
   permit.Invoke(w,new object[]{1,true});
   type.GetMethod("clipAction",flags).Invoke(w,new object[]{"late",work,(Action)delegate{published=true;},1,null});
   Check(entered.Wait(2000),"processing");
   InvokeButton(w,"OfflineCatalog");permit.Invoke(w,new object[]{1,true});hold.Set();
   Pump(idle,"late completion");
   Check(!published,"late completion discarded");
   Console.WriteLine("PASS offline retry blocked, fresh request succeeds, revoke/reallow rejects late result");
   File.Delete(marker);
   var vt=type.GetNestedType("VoiceInfo",flags);var ft=type.GetNestedType("AssetInfo",flags);
   var file=Activator.CreateInstance(ft);
   ft.GetField("url").SetValue(file,"/slow.bin");
   ft.GetField("sha256").SetValue(file,new string('a',64));
   permit.Invoke(w,new object[]{2,true});
   type.GetMethod("fetchModel",flags).Invoke(w,new object[]{Activator.CreateInstance(vt),file,origin,".onnx"});
   Pump(()=>File.Exists(marker),"model HTTPS");
   InvokeButton(w,"RevokeCatalog");Pump(idle,"model cancelled");
   Check(!Directory.EnumerateFileSystemEntries(Path.Combine((string)field("home"),"Downloads")).Any(),"model staging removed");
   Check(perms[1]&&!perms[2],"only model access revoked");
   Console.WriteLine("PASS model transfer cancelled, no final or staging files");
   w.Close();
   return 0;
  }catch(Exception ex){
   Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+"\n"+ex);
   return 1;
  }
 }
}
