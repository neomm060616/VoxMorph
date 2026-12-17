using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Automation;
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
partial class MainWindow {
 [DllImport(dll)] static extern int effectChild084(IntPtr file,IntPtr request,IntPtr response,IntPtr owner);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int effectSelect084(string path,string exe);
 [DllImport(dll)] static extern int effectState084();
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int effectAppend084(string path);
 [DllImport(dll)] static extern int fxFocus084(int slot);
 string effectPath084="",effectDigest084="";
 readonly List<string> fxPaths084=new List<string>();
 readonly List<string> fxHashes084=new List<string>();
 int fxIndex084;
 void chooseSlot084(int index){
  if(fxApplying084||laneActive084||index<0||index>=fxPaths084.Count)return;
  if(effectWindow084!=null)effectWindow084.Close();
  if(running&&fxFocus084(index)!=1)return;
  fxIndex084=index;effectPath084=fxPaths084[index];effectDigest084=fxHashes084[index];
 }
 void editChain084(int move,string file){
  if(running||externalRvcActive||fxApplying084)return;
  int i=fxIndex084;
  if(file!=null){
   if(fxPaths084.Count>=4)return;
   string hash=moduleHash084(file);
   i=fxPaths084.Count;fxPaths084.Add(file);fxHashes084.Add(hash);fxRestore084.Add(false);
  }else if(i>=fxPaths084.Count)return;
  else if(move==0){
   fxPaths084.RemoveAt(i);fxHashes084.RemoveAt(i);fxRestore084.RemoveAt(i);for(int k=i;k<fxRestore084.Count;k++)fxRestore084[k]=false;
   i=Math.Min(i,fxPaths084.Count-1);
  }else{
   int j=i+move;if(j<0||j>=fxPaths084.Count)return;
   fxPaths084.Reverse(Math.Min(i,j),2);fxHashes084.Reverse(Math.Min(i,j),2);for(int k=Math.Min(i,j);k<=Math.Max(i,j);k++)fxRestore084[k]=false;i=j;
  }
  if(i<0){effectPath084=effectDigest084="";fxIndex084=0;}
  else chooseSlot084(i);
  error="";render();
 }
 bool fxApplying084,fxUnsafe084;
 System.Windows.Controls.TextBlock effectLabel084;
 bool prepareEffect084(){
  try{
   if(fxPaths084.Count==0&&effectPath084!=""){
    string file=pluginFile084(effectPath084);
    string hash=moduleHash084(file);
    fxPaths084.Add(file);fxHashes084.Add(hash);fxRestore084.Add(false);
   }
   for(int i=0;i<fxPaths084.Count;i++)
    if(moduleHash084(fxPaths084[i])!=fxHashes084[i])throw new InvalidDataException();
   if(effectSelect084(fxPaths084.FirstOrDefault()??"",Assembly.GetExecutingAssembly().Location)!=1)throw new InvalidDataException();
   for(int i=1;i<fxPaths084.Count;i++)if(effectAppend084(fxPaths084[i])!=1)throw new InvalidDataException();
   for(int i=0;i<fxPaths084.Count;i++)if(fxRestore084[i]){
    byte[] data=readState084(i);
    if(fxStartupState084(i,data,data.Length)!=1)throw new InvalidDataException();
   }
   if(fxPaths084.Count>0){
    if(fxFocus084(fxIndex084)!=1)throw new InvalidDataException();
    effectDigest084=fxHashes084[fxIndex084];
   }
   fxUnsafe084=false;fxApplying084=false;return true;
  }catch{}
  error=local084("VST3 文件不可用，已取消启动，请移除或重新选择");return false;
 }
 string effectStatus084(){
  if(effectPath084=="")return local084("实时 VST3 · 已关闭");
  int state=running?effectState084():0;
  return string.Join(" → ",fxPaths084.Select(f=>Path.GetFileNameWithoutExtension(f)))+" · "+(!running?local084("启动后生效"):state<0?local084("加载中 · 发送锁定"):state==0?local084("未接入"):
   local084("处理中 · 缓冲和插件延迟")+" "+(state/48.0).ToString("0.0")+" ms");
 }
 System.Windows.FrameworkElement effectPanel084(){
  var select=btn("选择 VST3",delegate{
   if(running)return;
   var picker=new Microsoft.Win32.OpenFileDialog{Filter="x64 VST3|*.vst3",Multiselect=false};
   if(picker.ShowDialog(this)!=true||running)return;
   try{
    string file=pluginFile084(picker.FileName);
    if(System.Windows.MessageBox.Show(this,local084("只加载可信插件。独立进程仍有当前用户的文件与网络权限。")+"\n"+file,
      local084("允许本次会话使用此插件？"),System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Warning,
      System.Windows.MessageBoxResult.No)==System.Windows.MessageBoxResult.Yes&&!running){
      editChain084(0,file);return;
    }
   }catch{error=local084("请选择本地固定盘中的 x64 VST3 文件");}
   render();
  });
  var remove=btn("移除",()=>editChain084(0,null));
  var up=btn("↑",()=>editChain084(-1,null));var down=btn("↓",()=>editChain084(1,null));
  AutomationProperties.SetName(up,local084("上移插件"));AutomationProperties.SetName(down,local084("下移插件"));
  bool canEdit=!running&&!externalRvcActive;
  select.IsEnabled=canEdit&&fxPaths084.Count<4;remove.IsEnabled=canEdit&&fxPaths084.Count>0;
  up.IsEnabled=canEdit&&fxIndex084>0;down.IsEnabled=canEdit&&fxIndex084+1<fxPaths084.Count;
  var slots=new ComboBox{Name="FxSlots",FontSize=15,ItemsSource=fxPaths084.Select((f,i)=>(i+1)+" · "+Path.GetFileNameWithoutExtension(f)).ToArray(),
   SelectedIndex=fxPaths084.Count>0?fxIndex084:-1};
  AutomationProperties.SetName(slots,local084("插件链"));
  var restore=btn("",delegate{
   if(!running&&fxIndex084<fxRestore084.Count){fxRestore084[fxIndex084]=!fxRestore084[fxIndex084];render();}
  });
  restore.Name="FxRestore";
  Action reflectState=delegate{
   bool valid=fxIndex084<fxPaths084.Count;
   restore.Visibility=valid&&!running?Visibility.Visible:Visibility.Collapsed;
   if(!valid)return;
   restore.IsEnabled=canEdit&&(fxRestore084[fxIndex084]||stateExists084(fxIndex084));
   restore.Content=local084(fxRestore084[fxIndex084]?"启动时恢复插件状态 ✓":"启动时恢复插件状态");
  };
  reflectState();
  slots.SelectionChanged+=delegate{
   if(slots.SelectedIndex==fxIndex084)return;
   chooseSlot084(slots.SelectedIndex);
   if(slots.SelectedIndex!=fxIndex084)slots.SelectedIndex=fxIndex084;
   reflectState();
   up.IsEnabled=!running&&!externalRvcActive&&fxIndex084>0;
   down.IsEnabled=!running&&!externalRvcActive&&fxIndex084+1<fxPaths084.Count;
  };
  effectLabel084=T(effectStatus084(),14,"sub");effectLabel084.TextWrapping=System.Windows.TextWrapping.Wrap;
  effectTools084=btn("参数与编辑器",openEffect084);
  effectTools084.IsEnabled=running&&fxCount084(null)>=0;
  var chainRow=row("* 6 44 4 44",slots,null,up,null,down);
  if(fxPaths084.Count==0)chainRow.Visibility=Visibility.Collapsed;
  var hint=T("本次会话最多串联 4 个效果器，停机可排序",12,"sub");hint.TextWrapping=TextWrapping.Wrap;
  return stack(effectLabel084,gap(),chainRow,gap(5),row("* 8 *",select,null,remove),gap(),effectTools084,restore,gap(),hint);
 }
}

partial class MainWindow {
 [DllImport(dll)] static extern int fxCount084([Out]byte[] cid);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int fxParam084(int i,[Out]StringBuilder label,out uint id,out int steps,out int reset);
 [DllImport(dll)] static extern int fxWrite084(int i,int value);
 [DllImport(dll)] static extern int fxReceipt084(int i);
 [DllImport(dll)] static extern int fxEditor084(int command);
 const int fxScale084=1000000000;
 Button effectTools084;
 Window effectWindow084;
 Action refreshFxText084;
 class FxRow084 {
  public uint id;public int index,steps,reset,value;
  public string name;
  public override string ToString(){return name+"  ·  #"+id;}
 }
 static bool readFx084(FxRow084 item,bool initial){
  uint id;int steps,reset;var name=initial?new StringBuilder(130):null;
  int value=fxParam084(item.index,name,out id,out steps,out reset);
  if(value<0||value>fxScale084||reset<0||reset>fxScale084||steps<0)return false;
  if(!initial&&(item.id!=id||item.steps!=steps||item.reset!=reset))return false;
  if(initial)item.name=new string(name.ToString().Where(c=>!char.IsControl(c)).ToArray()).Trim();
  item.value=value;item.id=id;item.steps=steps;item.reset=reset;return true;
 }
 static int snapFx084(double percent,int steps){
  double x=Math.Max(0,Math.Min(1,percent/100));
  if(steps>0)x=Math.Round(x*steps,MidpointRounding.AwayFromZero)/steps;
  return (int)Math.Round(x*fxScale084);
 }
 void openEffect084(){
  if(effectWindow084!=null){effectWindow084.Activate();return;}
  byte[] cid=new byte[16];int count=fxCount084(cid);
  if(fxApplying084||!running||count<0||count>1024)return;
  var rows=new List<FxRow084>();
  for(int i=0;i<count;i++){
   var item=new FxRow084{index=i};
   if(!readFx084(item,true)||rows.Any(existing=>existing.id==item.id)){
    effectLabel084.Text=local084("参数表异常，不能编辑");return;
   }
   rows.Add(item);
  }
  var epoch=stream084;
  var win=new Window{Owner=this,Resources=Resources,Background=Background,Foreground=Foreground,FontFamily=FontFamily,
   Title="VoxMorph · "+(fxIndex084+1)+" · "+Path.GetFileName(effectPath084),Width=570,SizeToContent=SizeToContent.Height,
   MaxHeight=SystemParameters.WorkArea.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
  string lastStatus=count==0?"插件没有公开可写参数":"实时生效 · 显示归一化百分比";
  var status=T(lastStatus,14,"sub");status.Name="FxStatus";
  Action<string> reportFx=message=>{lastStatus=message;status.Text=local084(message);};
  status.TextWrapping=TextWrapping.Wrap;
  var pick=new ComboBox{ItemsSource=rows,SelectedIndex=count>0?0:-1,FontSize=16,Name="FxPick"};
  var slider=new Slider{Minimum=0,Maximum=100,SmallChange=.1,LargeChange=5,Name="FxValue",VerticalAlignment=VerticalAlignment.Center};
  var value=T("",15,"primary");value.Name="FxActual";
  var editor=btn("打开原生界面",()=>fxEditor084(fxEditor084(0)==2?2:1));editor.Name="FxEditor";
  bool sync=false;int queued=-1,waiting=-1;long sent=0;
  Func<bool> live=()=>running&&epoch==stream084&&fxCount084(null)==count;
  Action<FxRow084> display=item=>{
   sync=true;
   try{
    slider.TickFrequency=item.steps>0?100d/item.steps:1;slider.IsSnapToTickEnabled=item.steps>0;
    slider.SmallChange=item.steps>0?100d/item.steps:.1;
    slider.Value=100d*item.value/fxScale084;
    value.Text=slider.Value.ToString("0.####")+" %";
   }finally{sync=false;}
  };
  var resetButton=btn("默认值",delegate{var item=pick.SelectedItem as FxRow084;if(item!=null)queued=item.reset;});
  resetButton.Name="FxReset";
  Action syncLane=null;
  Action update=delegate{
   if(!live()){if(fxApplying084)fxUnsafe084=true;fxApplying084=false;win.Close();return;}
   if(fxApplying084)return;
   if(syncLane!=null)syncLane();
   int state=fxEditor084(0);
   editor.IsEnabled=state>0;
   editor.Content=local084(state==2?"隐藏原生界面":state==1?"打开原生界面":state<0?"原生界面打开失败":"无原生界面");
   var item=pick.SelectedItem as FxRow084;
   if(item==null)return;
   if(!readFx084(item,false)){win.Close();return;}
   if(waiting>=0){
    int receipt=fxReceipt084(item.index);
    if(receipt==1){
     if(Stopwatch.GetTimestamp()-sent>2*Stopwatch.Frequency)reportFx("控制器响应超时，尚未确认");
     return;
    }
    if(!readFx084(item,false)){win.Close();return;}
    reportFx(receipt!=2?"控制器拒绝写入":Math.Abs(item.value-waiting)>100?"插件已调整，显示回读值":"控制器已确认");
    waiting=-1;
   }
   if(queued>=0){
    int target=queued;queued=-1;
    if(fxWrite084(item.index,target)==1){
     waiting=target;sent=Stopwatch.GetTimestamp();reportFx("正在等待控制器回读");pick.IsEnabled=false;return;
    }
    reportFx("参数请求未接收");
   }
   pick.IsEnabled=!laneActive084;
   if(!slider.IsMouseCaptureWithin)display(item);
  };
  pick.SelectionChanged+=delegate{if(live())update();};
  slider.ValueChanged+=delegate{
   if(sync)return;
   var item=pick.SelectedItem as FxRow084;
   if(item!=null){queued=snapFx084(slider.Value,item.steps);pick.IsEnabled=false;value.Text=slider.Value.ToString("0.####")+" % *";}
  };
  resetButton.Click+=delegate{pick.IsEnabled=false;};
  var controls=stack(pick,gap(),row("* 12 106 8 92",slider,null,value,null,resetButton));
  if(count==0)controls.Visibility=Visibility.Collapsed;
  Action refreshPresets=null;
  var presets=count>0?fxPresets084(win,rows,BitConverter.ToString(cid).Replace("-",""),reportFx,controls,editor,out refreshPresets,
   ()=>live()&&!laneActive084&&queued<0&&waiting<0):null;
  var saveState=btn("",delegate{});
  saveState.Name="FxSaveState";
  saveState.Click+=async delegate{
   if(laneActive084)return;
   if(!live()||fxApplying084||fxUnsafe084||queued>=0||waiting>=0||!sendMuted){
    reportFx("请先关闭发送并等待回读");return;
   }
   int slot=fxIndex084;
   if(stateExists084(slot)&&MessageBox.Show(win,local084("覆盖此位置上次保存的状态？"),"VST3",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(!live()||effectWindow084!=win||slot!=fxIndex084||!sendMuted||fxApplying084)return;
   fxApplying084=true;saveState.IsEnabled=controls.IsEnabled=editor.IsEnabled=false;
   if(presets!=null)presets.IsEnabled=false;
   try{
    await captureState084(slot,()=>live()&&effectWindow084==win&&slot==fxIndex084);
    reportFx("已保存插件状态，停机后可选择恢复");
   }catch{reportFx("插件未提供有效状态或保存失败");}
   finally{
    if(effectWindow084==win){
     fxApplying084=false;saveState.IsEnabled=controls.IsEnabled=true;
     if(presets!=null)presets.IsEnabled=true;
    }
   }
  };
  string classKey=BitConverter.ToString(cid).Replace("-","");
  var arm=btn("",delegate{});arm.Name="FxArm";
  var play=btn("",delegate{});play.Name="FxPlay";
  var stopLane=btn("",delegate{});stopLane.Name="FxLaneStop";
  var automation=row("* 6 * 6 *",arm,null,play,null,stopLane);
  if(count==0)automation.Visibility=Visibility.Collapsed;
  FxRow084 targetRow=null;bool playingLane=false;
  Action buttons=delegate{
   arm.Content=local084("录制参数");play.Content=local084("重放参数");
   stopLane.Content=local084(playingLane?"停止重放":"停止并保存");
   arm.IsEnabled=play.IsEnabled=!laneActive084;
   stopLane.IsEnabled=laneActive084;
   slider.IsEnabled=resetButton.IsEnabled=!laneActive084||!playingLane;
   if(presets!=null)presets.IsEnabled=!laneActive084;
   saveState.IsEnabled=!laneActive084;
  };
  Action<bool> launchLane=playback=>{
   if(!sendMuted||fxApplying084||fxUnsafe084||laneActive084||!live()||waiting>=0||queued>=0){
    reportFx("请先关闭发送并等待回读");return;
   }
   targetRow=pick.SelectedItem as FxRow084;
   if(targetRow==null)return;
   try{
    int[] events=playback?loadLane084(classKey,targetRow.id):null;
    if(!playback&&File.Exists(laneFile084(classKey,targetRow.id,false))&&
      MessageBox.Show(win,local084("覆盖此位置上次保存的状态？"),"VST3",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    if(!live()||effectWindow084!=win||!sendMuted||fxLaneStart084(targetRow.index,events,events==null?0:events.Length)!=1)throw new InvalidDataException();
    laneActive084=true;playingLane=playback;pick.IsEnabled=false;buttons();
    reportFx(playback?"正在重放参数":"录制中，调整当前参数");
   }catch{reportFx("无可用轨迹或启动失败");}
  };
  arm.Click+=delegate{launchLane(false);};play.Click+=delegate{launchLane(true);};
  stopLane.Click+=delegate{if(laneActive084&&live()&&waiting<0&&queued<0)fxLaneStop084();};
  syncLane=delegate{
   if(!laneActive084)return;
   int mode=fxLaneMode084();
   if(mode==1||mode==2||mode==3||mode==4||mode==7||mode==8)return;
   laneActive084=false;
   if(mode==5&&!playingLane){
    try{saveLane084(classKey,targetRow.id);reportFx("参数轨迹已保存");}
    catch{reportFx("参数轨迹未保存");}
   }else reportFx(mode==6?"参数重放完成":mode==0?"已停止":"参数轨迹未保存");
   playingLane=false;buttons();
  };
  win.Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=box(stack(
    title("VST3 · "+Path.GetFileNameWithoutExtension(effectPath084)),gap(),controls,gap(),automation,gap(),editor,gap(5),saveState,gap(),presets,gap(),status))};
  win.Closing+=(o,e)=>{
   if(fxApplying084&&running&&epoch==stream084)e.Cancel=true;
   if(laneActive084&&live()){
    if(!playingLane&&MessageBox.Show(win,local084("放弃本次未保存的参数录制？"),"VST3",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
    fxLaneStop084();
   }
  };
  refreshFxText084=delegate{
   buttons();saveState.Content=local084("保存插件状态");
   resetButton.Content=local084("默认值");reportFx(lastStatus);
   AutomationProperties.SetName(pick,local084("插件参数"));AutomationProperties.SetName(slider,local084("归一化百分比"));
   if(refreshPresets!=null)refreshPresets();
  };
  refreshFxText084();
  win.Closed+=delegate{if(laneActive084&&live())fxLaneStop084();laneActive084=false;timer.Stop();effectWindow084=null;refreshFxText084=null;};
  timer.Tick+=delegate{update();};
  effectWindow084=win;win.Show();update();if(effectWindow084==win)timer.Start();
 }
}
