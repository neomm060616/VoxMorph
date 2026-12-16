using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows;

class CatalogCancelCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static void Check(bool ok,string what){if(!ok)throw new Exception("check failed: "+what);}
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length!=3)throw new Exception("usage: CatalogCancelCheck <portable-dir> <https-url> <connected-marker>");
   string dir=Path.GetFullPath(args[0]);string url=args[1];string marker=args[2];
   Directory.SetCurrentDirectory(dir);
   ServicePointManager.ServerCertificateValidationCallback=delegate{return true;};
   WebRequest.DefaultWebProxy=null;
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var asm=Assembly.LoadFrom(Path.Combine(dir,"VoxMorph.exe"));
   var type=asm.GetTypes().Single(t=>t.Name=="MainWindow");
   type.GetField("home",flags).SetValue(null,Path.Combine(Path.GetTempPath(),"vm-r33-"+Guid.NewGuid().ToString("N")));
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
   try{w.Close();}catch{}
   return 0;
  }catch(Exception ex){
   Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+"\n"+ex);
   return 1;
  }
 }
}
