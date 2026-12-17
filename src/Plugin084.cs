using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;

partial class MainWindow {
 // x64 IPluginFactory ABI, see docs/VST3-scan.md. Only the worker calls native code.
 delegate IntPtr Factory084();
 [return:MarshalAs(UnmanagedType.I1)] delegate bool Entry084();
 delegate int FactoryCount084(IntPtr self);
 delegate int FactoryInfo084(IntPtr self,int index,IntPtr info);
 delegate uint FactoryRelease084(IntPtr self);
 [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint flags);
 static T slot084<T>(IntPtr instance,int index) where T:class{
  return (T)(object)Marshal.GetDelegateForFunctionPointer(
   Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),index*IntPtr.Size),typeof(T));
 }
 static string pluginFile084(string path){
  if(string.IsNullOrEmpty(path)||path.Length<4||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0)
   throw new InvalidDataException();
  path=Path.GetFullPath(path.TrimEnd('\\'));
  if(!path.EndsWith(".vst3",StringComparison.OrdinalIgnoreCase)||
     new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)throw new InvalidDataException();
  for(int pass=0;pass<2;pass++){
   for(string p=path;p!=null;p=Path.GetDirectoryName(p))
    if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
   if(File.Exists(path))return path;
   path=Path.Combine(path,"Contents","x86_64-win",Path.GetFileName(path));
  }
  throw new InvalidDataException();
 }
 static int scanWorker084(){
  SetErrorMode(3);
  try{
   var input=new BinaryReader(Console.OpenStandardInput());
   string path=pluginFile084(local084Path(input));
   var module=LoadLibraryEx(path,IntPtr.Zero,0x900);
   if(module==IntPtr.Zero)return 11;
   var records=new List<byte[]>();
   bool initialized=false;
   try{
    var entry=GetProcAddress(module,"InitDll");
    var get=GetProcAddress(module,"GetPluginFactory");
    if(get==IntPtr.Zero)return 12;
    if(entry!=IntPtr.Zero&&!((Entry084)Marshal.GetDelegateForFunctionPointer(entry,typeof(Entry084)))())return 13;
    initialized=true;
    var factory=((Factory084)Marshal.GetDelegateForFunctionPointer(get,typeof(Factory084)))();
    if(factory==IntPtr.Zero)return 14;
    try{
     int n=slot084<FactoryCount084>(factory,4)(factory);
     if(n<1||n>512)return 15;
     var info=slot084<FactoryInfo084>(factory,5);
     var mem=Marshal.AllocHGlobal(116);
     try{
      for(int i=0;i<n;i++){
       var row=new byte[116];Marshal.Copy(row,0,mem,116);
       if(info(factory,i,mem)!=0)return 16;
       Marshal.Copy(mem,row,0,116);records.Add(row);
      }
     }finally{Marshal.FreeHGlobal(mem);}
    }finally{slot084<FactoryRelease084>(factory,2)(factory);}
   }finally{
    var exit=GetProcAddress(module,"ExitDll");
    if(initialized&&exit!=IntPtr.Zero)((Entry084)Marshal.GetDelegateForFunctionPointer(exit,typeof(Entry084)))();
    FreeLibrary(module);
   }
   using(var w=new BinaryWriter(Console.OpenStandardOutput())){
    w.Write(records.Count);foreach(var row in records)w.Write(row);
   }
   return 0;
  }catch{return 17;}
 }
 static string pluginText084(byte[] row,int start,int length){
  int end=Array.IndexOf(row,(byte)0,start,length);
  if(end<=start)throw new InvalidDataException();
  return new UTF8Encoding(false,true).GetString(row,start,end-start);
 }
 static int scanPlugin084(string path){
  try{
   string exe=Assembly.GetExecutingAssembly().Location;
   var start=new ProcessStartInfo(exe,"--factory-worker-084"){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
    WorkingDirectory=Path.GetDirectoryName(exe)};
   path=pluginFile084(path);
   using(var child=Process.Start(start))
   using(var job=bindOffline084(child)){
    var exchange=Task.Run(delegate{
     using(var w=new BinaryWriter(child.StandardInput.BaseStream))sendPath084(w,path);
     using(var r=new BinaryReader(child.StandardOutput.BaseStream)){
      int n=r.ReadInt32();if(n<1||n>512)throw new InvalidDataException();
      var classes=new List<object>();
      for(int i=0;i<n;i++){
       var row=r.ReadBytes(116);if(row.Length!=116)throw new EndOfStreamException();
       classes.Add(new {cid=BitConverter.ToString(row,0,16).Replace("-",""),
        category=pluginText084(row,20,32),name=pluginText084(row,52,64)});
      }
      if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException();
      return new JavaScriptSerializer().Serialize(classes);
     }
    });
    if(!child.WaitForExit(8000)){job.Dispose();child.WaitForExit(2000);return 21;}
    job.Dispose();
    if(child.ExitCode!=0)return 22;
    if(!exchange.Wait(1000))return 23;
    using(var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)))
     output.WriteLine(exchange.Result);
    return 0;
   }
  }catch{return 24;}
 }
}
