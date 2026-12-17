using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
partial class MainWindow {
 const int protocol084=0x564D8401;
 static void writeFloats084(BinaryWriter writer,float[] samples){
  var bytes=new byte[checked(samples.Length*4)];
  Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);writer.Write(bytes);
 }
 static float[] readFloats084(BinaryReader reader,int count){
  if(count<1||count>48000*600)throw new InvalidDataException();
  byte[] bytes=reader.ReadBytes(count*4);
  if(bytes.Length!=count*4)throw new EndOfStreamException();
  var result=new float[count];Buffer.BlockCopy(bytes,0,result,0,bytes.Length);
  if(result.Any(x=>float.IsInfinity(x)||float.IsNaN(x)))throw new InvalidDataException();
  return result;
 }
 static string local084Path(BinaryReader reader){
  int length=reader.ReadInt32();
  if(length<0||length>32768)throw new InvalidDataException();
  if(length==0)return null;
  byte[] bytes=reader.ReadBytes(length);
  if(bytes.Length!=length)throw new EndOfStreamException();
  string path=new System.Text.UTF8Encoding(false,true).GetString(bytes);
  if(path.Length<3||path[1]!=':'||path[2]!='\\'||!localFolder(Path.GetDirectoryName(path.TrimEnd('\\'))??path))
   throw new InvalidDataException();
  return path;
 }
 static void sendPath084(BinaryWriter w,string path){
  byte[] bytes=System.Text.Encoding.UTF8.GetBytes(path??"");
  w.Write(bytes.Length);w.Write(bytes);
 }
 static int worker084(){
  try{
   using(var input=new BinaryReader(Console.OpenStandardInput()))
   using(var writer=new BinaryWriter(Console.OpenStandardOutput())){
    if(input.ReadInt32()!=protocol084)return 2;
    var token=input.ReadBytes(16);if(token.Length!=16)return 2;
    int count=input.ReadInt32();
    bool reference=input.ReadBoolean();
    var folder=local084Path(input);var index=local084Path(input);
    if(reference&&folder==null||index!=null&&(folder==null||reference||!index.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)))return 3;
    var settings=readFloats084(input,26);var mixValues=readFloats084(input,7);var parameters=readFloats084(input,7);
    var id=reference?readFloats084(input,256):null;
    var source=readFloats084(input,count);
    if(configure(settings,id,index)==0)return 4;
    mixSettings(mixValues,1);
    var output=new float[count];
    if(convertClip(source,count,output,parameters,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"),folder)==0)return 5;
    if(!output.Any(x=>Math.Abs(x)>.0001))return 6;
    writer.Write(protocol084);writer.Write(token);writer.Write(count);writeFloats084(writer,output);writer.Flush();
    return 0;
   }
  }catch{return 7;}
 }
 // JOBOBJECT_EXTENDED_LIMIT_INFORMATION on Windows x64.
 [StructLayout(LayoutKind.Explicit,Size=144)]
 struct OfflineLimits084 {
  [FieldOffset(16)] public uint LimitFlags;
 }
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
 static extern SafeFileHandle CreateJobObject(IntPtr attributes,string name);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref OfflineLimits084 limits,uint size);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
 static SafeFileHandle bindOffline084(Process child){
  // The worker cannot start conversion until the parent writes the request.
  var job=CreateJobObject(IntPtr.Zero,null);
  var limits=new OfflineLimits084{LimitFlags=0x2000}; // KILL_ON_JOB_CLOSE
  try{
   if(job.IsInvalid||!SetInformationJobObject(job,9,ref limits,(uint)Marshal.SizeOf(limits))||
      !AssignProcessToJobObject(job,child.Handle))
    throw new IOException("离线任务隔离失败，已取消转换",new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
   return job;
  }catch{
   job.Dispose();
   try{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}catch(InvalidOperationException){}
   throw;
  }
 }
 static float[] offlineJob084(float[] source,Mix m,float[] p,string folder,bool reference){
  if(source==null||source.Length==0||source.Length>48000*600||m.k.Length!=26||p.Length!=7||reference&&(m.id==null||m.id.Length!=256))
   throw new InvalidDataException("离线转换参数无效");
  var exe=Assembly.GetExecutingAssembly().Location;
  var start=new ProcessStartInfo(exe,"--offline-084"){
   WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
   RedirectStandardInput=true,RedirectStandardOutput=true
  };
  var id=Guid.NewGuid().ToByteArray();
  using(var child=Process.Start(start))
  using(var lifetime=bindOffline084(child)){
   var exchange=Task.Run(delegate{
    using(var writer=new BinaryWriter(child.StandardInput.BaseStream)){
     writer.Write(protocol084);writer.Write(id);writer.Write(source.Length);writer.Write(reference);
     sendPath084(writer,folder);sendPath084(writer,reference||folder==null?null:m.index);
     writeFloats084(writer,m.k);writeFloats084(writer,new[]{m.input,m.send,m.ear,m.pitch,m.gate,m.chunk,m.blend});
     writeFloats084(writer,p);if(reference)writeFloats084(writer,m.id);
     writeFloats084(writer,source);writer.Flush();
    }
    using(var reader=new BinaryReader(child.StandardOutput.BaseStream)){
     if(reader.ReadInt32()!=protocol084||!reader.ReadBytes(16).SequenceEqual(id)||reader.ReadInt32()!=source.Length)
      throw new InvalidDataException("响应不匹配");
     return readFloats084(reader,source.Length);
    }
   });
   try{
    if(!exchange.Wait(600000)||!child.WaitForExit(5000))throw new InvalidDataException("离线转换超时，已终止独立任务");
    if(child.ExitCode!=0)throw new InvalidDataException("离线进程异常退出");
    return exchange.Result;
   }catch(AggregateException){
    if(child.WaitForExit(1000)&&child.ExitCode==6)throw new InvalidDataException("结果静音，请检查输入电平和静音开关");
    throw new InvalidDataException("离线转换失败，请检查模型、索引和计算后端");
   }finally{
    if(!child.HasExited){try{child.Kill();child.WaitForExit(3000);}catch(InvalidOperationException){}}
   }
  }
 }
}
