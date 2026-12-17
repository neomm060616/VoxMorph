using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class MainWindow {
 static string moduleHash084(string file){
  using(var input=File.OpenRead(pluginFile084(file)))
  using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
 }
 static string fxName084(string text){
  string s=(text??"").Trim();
  if(s.Length==0||s.Length>48||s.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
    s.EndsWith(".")||s.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
   throw new InvalidDataException();
  return s;
 }
 string fxFolder084(string cid,bool create){
  if(readOnlyMigration||!logged||!localFolder(home)||effectDigest084.Length!=64)throw new InvalidDataException();
  var folder=home;
  foreach(var part in new[]{"EffectPresets084",cid+"-"+effectDigest084}){
   folder=Path.Combine(folder,part);
   if(!Directory.Exists(folder)){if(!create)return Path.Combine(home,"EffectPresets084",cid+"-"+effectDigest084);Directory.CreateDirectory(folder);}
   if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
  }
  return folder;
 }
 int[] fxSnapshot084(List<FxRow084> rows){
  var values=new int[rows.Count];
  foreach(var item in rows){
   if(fxReceipt084(item.index)==1||!readFx084(item,false))throw new InvalidDataException();
   values[item.index]=item.value;
  }
  return values;
 }
 // Length-bounded, versioned parameter snapshots. No module paths or opaque plugin state.
 void fxSave084(string cid,List<FxRow084> rows,string name){
  if(!canSave||moduleHash084(effectPath084)!=effectDigest084)throw new InvalidDataException();
  var values=fxSnapshot084(rows);
  string file=Path.Combine(fxFolder084(cid,true),"P-"+fxName084(name)+".vmfx");
  var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
   using(var writer=new BinaryWriter(stream)){
    writer.Write(Encoding.ASCII.GetBytes("VMFX0001"+cid+effectDigest084));writer.Write(rows.Count);
    foreach(var item in rows){writer.Write(item.id);writer.Write(item.steps);writer.Write(values[item.index]);}
    writer.Flush();stream.Flush(true);
   }
   File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 int[] fxLoad084(string cid,List<FxRow084> rows,string name){
  if(moduleHash084(effectPath084)!=effectDigest084)throw new InvalidDataException();
  string file=Path.Combine(fxFolder084(cid,false),"P-"+fxName084(name)+".vmfx");
  if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
  var result=Enumerable.Repeat(-1,rows.Count).ToArray();
  var map=rows.ToDictionary(r=>r.id);
  using(var stream=File.OpenRead(file))
  using(var reader=new BinaryReader(stream)){
   if(stream.Length!=108+12*rows.Count||Encoding.ASCII.GetString(reader.ReadBytes(104))!="VMFX0001"+cid+effectDigest084||
      reader.ReadInt32()!=rows.Count)throw new InvalidDataException();
   for(int j=0;j<rows.Count;j++){
    uint id=reader.ReadUInt32();int steps=reader.ReadInt32(),v=reader.ReadInt32();FxRow084 item;
    if(!map.TryGetValue(id,out item)||item.steps!=steps||result[item.index]!=-1||v<0||v>fxScale084||
       (steps>0&&Math.Abs(snapFx084(v*100d/fxScale084,steps)-v)>100))throw new InvalidDataException();
    result[item.index]=v;
   }
  }
  return result;
 }
 async Task<bool> fxBatch084(List<FxRow084> rows,int[] values,Func<bool> alive){
  if(!alive())return false;
  bool accepted=true;
  foreach(var item in rows)if(fxWrite084(item.index,values[item.index])!=1)accepted=false;
  var clock=System.Diagnostics.Stopwatch.StartNew();
  while(alive()&&rows.Any(r=>fxReceipt084(r.index)==1)&&clock.ElapsedMilliseconds<2500)await Task.Delay(25);
  return alive()&&accepted&&rows.All(r=>fxReceipt084(r.index)==2&&readFx084(r,false)&&Math.Abs(r.value-values[r.index])<=100);
 }
 FrameworkElement fxPresets084(Window win,List<FxRow084> rows,string cid,Action<string> reportFx,FrameworkElement controls,Button editor,out Action translate,Func<bool> ready){
  var name=new TextBox{Name="FxName",MaxLength=48,FontSize=15,VerticalContentAlignment=VerticalAlignment.Center};
  var list=new ComboBox{Name="FxPresets",FontSize=15};

  var load=btn("应用预设",delegate{});load.Name="FxLoad";
  Action<string> refresh=chosen=>{
   try{
    var dir=fxFolder084(cid,false);
    var entries=Directory.Exists(dir)?Directory.EnumerateFiles(dir,"P-*.vmfx").Select(f=>Path.GetFileNameWithoutExtension(f).Substring(2)).OrderBy(x=>x).ToArray():new string[0];
    list.ItemsSource=entries;list.SelectedItem=chosen;
    if(list.SelectedIndex<0&&entries.Length>0)list.SelectedIndex=0;
    load.IsEnabled=entries.Length>0;
   }catch{load.IsEnabled=false;reportFx("预设目录不可用");}
  };
  var saveButton=btn("另存预设",delegate{
   if(!ready()||fxUnsafe084){reportFx("请等待参数回读或重启引擎");return;}
   try{
    var key=fxName084(name.Text);fxSave084(cid,rows,key);refresh(key);name.Clear();reportFx("已保存本档案参数预设");
   }catch(InvalidDataException){reportFx("名称、插件身份或参数无效，未保存");}
   catch{reportFx("无法保存，请检查重名或目录权限");}
  });
  saveButton.Name="FxSave";
  var caption=title("本地参数预设");
  translate=delegate{
   caption.Text=local084("本地参数预设");load.Content=local084("应用预设");saveButton.Content=local084("另存预设");
   AutomationProperties.SetName(name,local084("新预设名称"));AutomationProperties.SetName(list,local084("本档案的参数预设"));
   name.ToolTip=local084("新预设名称");
  };
  var area=stack(line(),caption,gap(6),row("* 8 148",name,null,saveButton),gap(6),row("* 8 148",list,null,load));
  refresh(null);
  load.Click+=async delegate{
   if(!ready()||fxApplying084||fxUnsafe084){reportFx("请等待参数回读或重启引擎");return;}
   if(!sendMuted){reportFx("请先关闭发送再应用整组参数");return;}
   int[] current,next;
   try{next=fxLoad084(cid,rows,list.SelectedItem as string);current=fxSnapshot084(rows);}
   catch{reportFx("预设损坏或版本不匹配，未写入");return;}
   fxApplying084=true;area.IsEnabled=controls.IsEnabled=editor.IsEnabled=false;
   reportFx("正在核对整组参数…");
   Func<bool> alive=()=>effectWindow084==win&&ready();
   try{
    if(await fxBatch084(rows,next,alive))reportFx("整组参数回读一致");
    else if(alive()&&await fxBatch084(rows,current,alive))reportFx("未能完整应用，已回退");
    else if(effectWindow084==win){fxUnsafe084=true;reportFx("回退未确认，发送锁定，请重启引擎");}
   }catch{if(effectWindow084==win){fxUnsafe084=true;reportFx("参数异常，发送锁定，请重启引擎");}}
   finally{
    if(effectWindow084==win){fxApplying084=false;area.IsEnabled=controls.IsEnabled=editor.IsEnabled=true;}
   }
  };
  return area;
 }
}

partial class MainWindow {
 [DllImport(dll)] static extern int fxStartupState084(int index,byte[] data,int size);
 [DllImport(dll)] static extern int fxRequestState084();
 [DllImport(dll)] static extern int fxReadState084([Out]byte[] data,int capacity);
 readonly List<bool> fxRestore084=new List<bool>();
 const int stateLimit084=2*1024*1024+20;
 byte[] stateEntropy084(int i){
  return Encoding.UTF8.GetBytes("VoxMorph/VMST1/"+Path.GetFullPath(home)+"/"+fxHashes084[i]+"/"+i);
 }
 string stateFile084(int i,bool create){
  if(readOnlyMigration||!logged||!localFolder(home)||i<0||i>=fxHashes084.Count)throw new InvalidDataException();
  string dir=Path.Combine(home,"PluginStates084");
  if(create)Directory.CreateDirectory(dir);
  if(Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
  string path=Path.Combine(dir,fxHashes084[i]+"-"+i+".vmstate");
  if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
  return path;
 }
 bool stateExists084(int i){try{return File.Exists(stateFile084(i,false));}catch{return false;}}
 byte[] readState084(int i){
  byte[] protectedData;
  using(var f=File.OpenRead(stateFile084(i,false)))protectedData=ReadAllLimited084(f,stateLimit084+16384);
  byte[] data=ProtectedData.Unprotect(protectedData,stateEntropy084(i),DataProtectionScope.CurrentUser);
  if(data.Length<=20||data.Length>stateLimit084)throw new InvalidDataException();
  return data;
 }
 async Task captureState084(int i,Func<bool> live){
  if(!canSave||!live()||moduleHash084(fxPaths084[i])!=fxHashes084[i]||fxRequestState084()!=1)throw new InvalidDataException();
  var watch=System.Diagnostics.Stopwatch.StartNew();int n;
  do{
   await Task.Delay(25);
   if(!live()||watch.ElapsedMilliseconds>3000)throw new InvalidDataException();
   n=fxReadState084(null,0);
  }while(n==0);
  if(n<=20||n>stateLimit084)throw new InvalidDataException();
  var data=new byte[n];var cid=new byte[16];
  if(fxReadState084(data,n)!=n||fxCount084(cid)<0||!data.Take(16).SequenceEqual(cid))throw new InvalidDataException();
  var encrypted=ProtectedData.Protect(data,stateEntropy084(i),DataProtectionScope.CurrentUser);
  migrationWrite084(stateFile084(i,true),encrypted);
 }
}

partial class MainWindow {
 [DllImport(dll)] static extern int fxLaneStart084(int index,int[] data,int count);
 [DllImport(dll)] static extern int fxLaneMode084();
 [DllImport(dll)] static extern int fxLaneStop084();
 [DllImport(dll)] static extern int fxLaneRead084([Out]int[] data,int capacity);
 bool laneActive084;
 string laneFile084(string cid,uint id,bool create){
  string file=Path.Combine(fxFolder084(cid,create),"Lane-"+fxIndex084+"-"+id+".vmauto");
  if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
  return file;
 }
 byte[] laneKey084(string cid,uint id){
  return Encoding.UTF8.GetBytes("VM-AUTO1/"+cid+"/"+id+"/"+Convert.ToBase64String(stateEntropy084(fxIndex084)));
 }
 void saveLane084(string cid,uint id){
  var data=new int[16385];int n=fxLaneRead084(data,data.Length);
  if(!canSave||n<3||n>data.Length||n%2==0)throw new InvalidDataException();
  var bytes=new byte[n*4];Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
  migrationWrite084(laneFile084(cid,id,true),ProtectedData.Protect(bytes,laneKey084(cid,id),DataProtectionScope.CurrentUser));
 }
 int[] loadLane084(string cid,uint id){
  byte[] bytes;
  using(var f=File.OpenRead(laneFile084(cid,id,false)))bytes=ReadAllLimited084(f,100000);
  bytes=ProtectedData.Unprotect(bytes,laneKey084(cid,id),DataProtectionScope.CurrentUser);
  if(bytes.Length%4!=0||bytes.Length>16385*4)throw new InvalidDataException();
  var data=new int[bytes.Length/4];Buffer.BlockCopy(bytes,0,data,0,bytes.Length);return data;
 }
}
