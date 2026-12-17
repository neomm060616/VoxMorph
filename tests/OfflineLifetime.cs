using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
class OfflineLifetime {
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool DuplicateHandle(IntPtr from,IntPtr handle,IntPtr to,out IntPtr copy,uint access,bool inherit,uint options);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 static Process Start(string file,string args){
  return Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true});
 }
 static void Main(string[] args){
  if(args.Length==2){
   var type=Assembly.LoadFrom(args[0]).GetTypes().Single(t=>t.Name=="MainWindow");
   using(var child=Start(args[0],"--offline-084"))
   using(var job=(IDisposable)type.GetMethod("bindOffline084",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{child})){
    // Keep a second writer in the observer so EOF cannot explain worker exit.
    var writer=(FileStream)child.StandardInput.BaseStream;
    IntPtr copy;
    using(var observer=Process.GetProcessById(int.Parse(args[1])))
    if(!DuplicateHandle(Process.GetCurrentProcess().Handle,writer.SafeFileHandle.DangerousGetHandle(),observer.Handle,out copy,0,false,2))
     throw new System.ComponentModel.Win32Exception();
    Console.WriteLine(child.Id+" "+copy.ToInt64());Console.Out.Flush();
    Console.ReadLine();
   }
   return;
  }
  using(var owner=Start(Assembly.GetExecutingAssembly().Location,"\""+args[0]+"\" "+Process.GetCurrentProcess().Id)){
   try{
    var ready=owner.StandardOutput.ReadLineAsync();
    if(!ready.Wait(10000)||ready.Result==null)throw new Exception("No worker");
    var fields=ready.Result.Split(' ');
    var extra=new IntPtr(long.Parse(fields[1]));
    try{
     using(var child=Process.GetProcessById(int.Parse(fields[0]))){
      if(child.WaitForExit(500))throw new Exception("Worker exited before fault");
      owner.Kill();
      if(!owner.WaitForExit(3000)||!child.WaitForExit(3000))throw new Exception("Orphan worker");
      Console.WriteLine("PASS owner killed, offline worker exited with stdin held open");
     }
    }finally{CloseHandle(extra);}
   }finally{if(!owner.HasExited)owner.Kill();}
  }
 }
}
