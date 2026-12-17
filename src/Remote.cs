using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadF([MarshalAs(UnmanagedType.LPStr)]string key,out float value);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WriteF([MarshalAs(UnmanagedType.LPStr)]string key,float value);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadW([MarshalAs(UnmanagedType.LPStr)]string key,[Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder value);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WriteW([MarshalAs(UnmanagedType.LPStr)]string key,[MarshalAs(UnmanagedType.LPWStr)]string value);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Level(int type,int channel,out float value);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Script([MarshalAs(UnmanagedType.LPStr)]string command);
 class RemoteRow {
  public string key,caption,label,labelKey;
  public int channel,width;
  public bool bus;
  public float peak=-1;
  public Dictionary<string,float> values=new Dictionary<string,float>();
 }
 class RemoteSnapshot {
  public RemoteRow[] rows;
  public string name,message;
  public bool gains,labels,batch;
 }
 class RemoteEdit {
  public string key,field,text;
  public float value;
 }
 sealed class RemoteJob {
  public volatile bool quit;
  public volatile RemoteSnapshot view;
  public volatile string failure;
  public Thread worker;
  public ConcurrentQueue<RemoteEdit> pending=new ConcurrentQueue<RemoteEdit>();
 }
 RemoteJob remote;
 RemoteSnapshot live;
 bool remoteTab;
 int remoteRow;
 T optional<T>(string name) where T:class {
  return GetProcAddress(vmDll,name)==IntPtr.Zero?null:vmFunction<T>(name);
 }
 static void statusCode(int code,string name){
  if(code!=0)throw new IOException(name+" 失败 ("+code+")");
 }
 // No mixer calls occur on the WPF dispatcher or the audio thread.
 void runRemote(RemoteJob job){
  bool loggedIn=false;VmCall logoutRemote=null;
  try{
   string dir=vmFolder();
   if(dir=="")throw new IOException("未找到已安装的 Voicemeeter");
   vmDll=LoadLibraryEx(Path.Combine(dir,"VoicemeeterRemote64.dll"),IntPtr.Zero,0x900);
   if(vmDll==IntPtr.Zero)throw new IOException("官方 Remote64 不可用");
   logoutRemote=vmFunction<VmCall>("VBVMR_Logout");
   var type=vmFunction<VmRead>("VBVMR_GetVoicemeeterType");
   var version=vmFunction<VmRead>("VBVMR_GetVoicemeeterVersion");
   var dirty=vmFunction<VmCall>("VBVMR_IsParametersDirty");
   var get=vmFunction<ReadF>("VBVMR_GetParameterFloat");
   var set=optional<WriteF>("VBVMR_SetParameterFloat");
   var readText=optional<ReadW>("VBVMR_GetParameterStringW");
   var writeText=optional<WriteW>("VBVMR_SetParameterStringW");
   var meterRead=optional<Level>("VBVMR_GetLevel");
   var batch=optional<Script>("VBVMR_SetParameters");
   int result=vmFunction<VmCall>("VBVMR_Login")();
   loggedIn=result==0||result==1;
   if(result==1)throw new IOException("请先打开官方面板再连接");
   statusCode(result,"登录");
   uint model,ver;
   statusCode(type(out model),"读取版本类型");statusCode(version(out ver),"读取版本号");
   if(model<1||model>3)throw new IOException("不支持此版本，请用官方面板");
   int phys=new[]{0,2,3,5}[model],virt=(int)model;
   int strips=phys+virt,aCount=model==1?1:phys,bCount=virt;
   var routes=Enumerable.Range(1,aCount).Select(i=>"A"+i).Concat(Enumerable.Range(1,bCount).Select(i=>"B"+i)).ToArray();
   string family=new[]{"","Standard","Banana","Potato"}[model]+" "+new Version((int)(ver>>24),(int)(ver>>16&255),(int)(ver>>8&255),(int)(ver&255));
   string feedback="已读取官方设置 · 仅手动操作会写入";
   int tick=0;bool refreshRemote=true;
   RemoteRow[] rows=null;
   while(!job.quit){
    int changed=dirty();
    if(changed<0)throw new IOException("连接中断 ("+changed+")");
    if(tick%10==0){
     uint current,revision;
     if(type(out current)!=0||version(out revision)!=0||current!=model||revision!=ver)throw new IOException("混音器已断开或版本已变更");
    }
    if(changed>0||refreshRemote||tick%25==0){
     var list=new List<RemoteRow>();
     for(int i=0;i<strips+routes.Length;i++){
      bool bus=i>=strips;
      int j=bus?i-strips:i;
      var r=new RemoteRow{key=(bus?"Bus[":"Strip[")+j+"]",bus=bus,caption=bus?"总线 "+routes[j]:i<phys?"硬件输入 "+(i+1):"虚拟输入 "+(i-phys+1),
       channel=bus?8*j:i<phys?2*i:2*phys+8*(i-phys),width=bus||i>=phys?8:2};
      var fields=bus?new[]{"Gain","Mute"}:new[]{"Gain","Mute","Solo"}.Concat(routes).ToArray();
      foreach(string k in fields){
       float f;int err=get(r.key+"."+k,out f);
       if(err==-2)throw new IOException("官方混音器断开");
       if(err==0&&!float.IsNaN(f)&&!float.IsInfinity(f))r.values[k]=f;
      }
      if(readText!=null){
       var value=new StringBuilder(1024);
       if(readText(r.key+".Label",value)==0){r.label=value.ToString();r.labelKey=r.key+".Label";}
      }
      if(r.values.Count>0)list.Add(r);
     }
     if(list.Count==0)throw new IOException("无可读通道，请核对 Remote 版本");
     rows=list.ToArray();refreshRemote=false;
    }
    RemoteEdit change;
    while(!job.quit&&job.pending.TryDequeue(out change)){
     var target=rows.FirstOrDefault(x=>x.key==change.key);
     if(target==null)continue;
     int code=-3;
     if(change.field=="Label"&&target.labelKey!=null&&writeText!=null)code=writeText(target.labelKey,change.text);
     else if(change.field=="Reset"&&batch!=null&&target.values.ContainsKey("Gain")&&target.values.ContainsKey("Mute"))
      code=batch(target.key+".Mute=1;"+target.key+".Gain=0;");
     else if(set!=null&&target.values.ContainsKey(change.field))code=set(target.key+"."+change.field,change.value);
     if(code==-2)throw new IOException("写入时断开连接");
     feedback=code==0?"指令已提交 · 以官方回读为准":"写入被拒绝 ("+code+") · 已重新读取";
     refreshRemote=true;
    }
    // Publish a new immutable view. Reading never enqueues a write.
    var visible=new List<RemoteRow>();
    foreach(var r in rows){
     float peak=-1;
     if(meterRead!=null)for(int k=0;k<r.width;k++){
      float f;
      if(meterRead(r.bus?3:2,r.channel+k,out f)==0&&f>=0&&f<float.MaxValue)peak=Math.Max(peak,f);
     }
     visible.Add(new RemoteRow{key=r.key,caption=r.caption,label=r.label,labelKey=r.labelKey,values=r.values,peak=peak,bus=r.bus});
    }
    job.view=new RemoteSnapshot{rows=visible.ToArray(),name=family,message=feedback,gains=set!=null,labels=writeText!=null,batch=batch!=null};
    tick++;Thread.Sleep(70);
   }
  }catch(IOException e){job.failure=e.Message;}
   catch{job.failure="官方 Remote 接口不可用，请核对安装和版本";}
  finally{
   if(loggedIn&&logoutRemote!=null)try{if(logoutRemote()!=0&&job.failure==null)job.failure="注销未确认";}catch{}
   if(vmDll!=IntPtr.Zero)FreeLibrary(vmDll);
   vmDll=IntPtr.Zero;
  }
 }
 void disconnectVm(){
  var job=remote;
  if(job==null)return;
  if(running)lockSend("官方控制断开，外发已关闭");
  job.quit=true;job.worker.Join();remote=null;vmLogin=false;live=null;vmInfo=job.failure??"已断开";
 }
 void connectVm(){
  if(remote!=null)disconnectVm();
  else{
   var job=new RemoteJob();
   job.worker=new Thread(()=>runRemote(job)){IsBackground=true,Name="VoxMorph Remote"};
   remote=job;vmInfo="连接中 · 正在读取当前通道";remoteRow=0;job.worker.Start();
  }
  render();
 }
 void remoteTick(){
  if(remote==null||clipBusy)return;
  if(remote.failure!=null){disconnectVm();render();return;}
  var next=remote.view;
  if(next==null||next==live)return;
  bool rebuild=live==null||live.rows.Length!=next.rows.Length;
  if(!rebuild)for(int i=0;i<live.rows.Length;i++){
   var a=live.rows[i];var b=next.rows[i];
   if(a.key!=b.key||!a.values.Keys.SequenceEqual(b.values.Keys)||(a.labelKey==null)!=(b.labelKey==null)){rebuild=true;break;}
  }
  live=next;vmLogin=true;vmInfo="已连接 · "+live.name;
  if(rebuild){if(!clipBusy)render();return;}
  if(page==4&&remoteTab&&showOfficial!=null)showOfficial();
 }
 Action showOfficial;
 F officialPane(){
  var join=btn(remote==null?"连接控制":"断开连接",connectVm,"accent");
  var top=row("* 12 150 10 130",T(vmInfo==""?"未连接 · 需已安装并打开官方面板":vmInfo,16,"primary",true),null,btn("打开官方面板",showVm),null,join);
  showOfficial=null;
  if(live==null)return box(stack(top,line(),T("连接后先读取官方通道。重连不会把场景推送给混音器。",15,"sub")));
  remoteRow=Math.Min(live.rows.Length-1,remoteRow);
  var initial=live.rows[remoteRow];
  string key=initial.key;
  var which=combo(live.rows.Select(r=>r.caption).ToArray(),initial.caption,x=>{remoteRow=Array.FindIndex(live.rows,r=>r.caption==x);render();});
  var description=T("",15,"sub");var peak=T("",16,"primary",true);
  var blocks=stack(top,line(),row("224 16 * 16 175",which,null,description,null,peak),gap());
  var actions=new List<Action<RemoteRow>>();
  Action<string,float,string> post=(k,v,t)=>{
   if(remote==null||live==null||live.rows[remoteRow].key!=key)return;
   if(!initial.bus&&((k.StartsWith("B")&&v>0)||(k=="Mute"&&v==0))&&MessageBox.Show("此操作可能把官方输入直接发送到外部，包括未经变声的声音。确认更改 "+k+"？","官方路由",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(remote==null||live==null||live.rows[remoteRow].key!=key)return;
   remote.pending.Enqueue(new RemoteEdit{key=key,field=k,value=v,text=t});
  };
  if(initial.labelKey!=null){
   var edit=editBox(initial.label,32);
   edit.IsEnabled=live.labels;

   var writeName=btn("写入名称",()=>post("Label",0,edit.Text));writeName.IsEnabled=live.labels;
   // Keep typed text through the focus transfer to the commit button.
   bool drafting=false;edit.GotKeyboardFocus+=delegate{drafting=true;};
   actions.Add(r=>{if(!drafting)edit.Text=r.label;});
   writeName.Click+=delegate{drafting=false;};
   blocks.Children.Add(row("104 * 10 136",T("通道标签"),edit,null,writeName));
   blocks.Children.Add(gap());
  }
  if(initial.values.ContainsKey("Gain")){
   var edit=editBox("",9);
   var gain=btn("设置增益",()=>{float f;if(float.TryParse(edit.Text,out f)&&f>=-60&&f<=12)post("Gain",f,null);else error="增益范围为 −60 到 +12 dB";});
   edit.Text=initial.values["Gain"].ToString("0.0");
   edit.IsEnabled=gain.IsEnabled=live.gains;
   var current=T("");
   bool entering=false;edit.GotKeyboardFocus+=delegate{entering=true;};
   gain.Click+=delegate{entering=false;};
   actions.Add(r=>{current.Text="当前 "+r.values["Gain"].ToString("0.0")+" dB";if(!entering)edit.Text=r.values["Gain"].ToString("0.0");});
   blocks.Children.Add(row("170 140 12 148 *",current,edit,null,gain,T("    −60 至 +12 dB",14,"sub")));
  }
  var controls=new WrapPanel();
  foreach(string field in initial.values.Keys.Where(x=>x!="Gain")){
   string k=field;
   string labelText=k=="Mute"?"静音":k=="Solo"?"独听":k;
   var button=btn("",()=>post(k,live.rows[remoteRow].values[k]>0?0:1,null));
   button.IsEnabled=live.gains;button.Margin=new Thickness(0,10,9,0);
   actions.Add(r=>{button.Content=labelText+(r.values[k]>0?"  开":"  关");button.Background=color(r.values[k]>0?"tint":"card");});
   controls.Children.Add(button);
  }
  if(live.batch&&initial.values.ContainsKey("Gain")&&initial.values.ContainsKey("Mute"))
   controls.Children.Add(pad(btn("静音并归零增益",()=>post("Reset",0,null)),0,10));
  blocks.Children.Add(controls);
  var noteLine=T("",14,"sub");
  blocks.Children.Add(gap());blocks.Children.Add(noteLine);
  blocks.Children.Add(line());
  var warningLine=T("此页直接控制官方混音条。VoxMorph 的关闭外发只管内部 B1/B2，不能阻断官方面板或其他应用的独立路由。缺失的接口会隐藏或禁用。",15,"bad");
  warningLine.TextWrapping=TextWrapping.Wrap;blocks.Children.Add(warningLine);
  showOfficial=()=>{
   var r=live.rows[remoteRow];
   description.Text=key+"   "+r.label;
   peak.Text=r.peak<0?"电平未知":r.peak==0?"−∞ dBFS":(20*Math.Log10(r.peak)).ToString("0.0")+" dBFS";
   foreach(var a in actions)a(r);
   noteLine.Text=live.message;
  };
  showOfficial();
  return box(blocks);
 }
}
