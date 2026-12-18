using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;

class Board {
 public string[] names={"麦克风","变声","系统声音","伴奏","音效"};
 // gain, pan, mute, solo, routes, FX, HP, LP, bell Hz/Q/dB, AGC, de-ess, room, delay ms/%, gate, ratio
 public static float[] strip(int mask){return new float[]{0,0,0,0,mask,0,0,20000,1500,1,0,0,0,0,220,0,-80,1};}
 public float[][] channels={strip(0),strip(25),strip(0),strip(1),strip(1)};
 public float[] gains={0,-12,-12,0,0};
 public bool[] cuts={false,true,true,false,true};
 public string a2="",a3="",b2="",loop="",music="",effect="",publish2="";
 public bool repeat,exclusive,micExclusive;
 public string aux="",virtualIn="";
 public bool[] mono=new bool[10];
 public float[] enhance=new float[2];
 public float[] tone=new float[3];
 public int tap=1,listen;
}
partial class Config {
 public Board board=new Board();
 public Dictionary<string,Scene> scenes=new Dictionary<string,Scene>();
 public string scene="自定义";
}
partial class MainWindow {
 [DllImport(dll)] static extern void matrixSet080(float[] data);
 [DllImport(dll)] static extern void inputPlan(int aux,int virtualIn,int exclusiveMic);
 [DllImport(dll)] static extern void matrixRead([Out]double[] data);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int matrixPlan(int[] ids,string track,string sample);
 [DllImport(dll)] static extern void publish(int open);
 [DllImport(dll)] static extern void transport(int file,int command,int repeat);
 [DllImport(dll)] static extern void matrixStereo086([Out]double[] data);
 readonly double[] stereo086=new double[40];
 bool stereoAvailable=true;
 readonly double[] boardMeters=new double[43];
 readonly string[] buses={"A1","A2","A3","B1","B2"};
 string[] channels{get{return new[]{"麦克风","变声后",string.IsNullOrEmpty(board.virtualIn)?"系统声音":"虚拟输入",string.IsNullOrEmpty(board.aux)?"伴奏":"硬件输入 2","音效"};}}
 Board board{get{return conf.board;}}
 readonly int[] lower={-60,-100,0,0,0,0,0,800,40,0,-15,0,0,0,1,0,-80,1};
 readonly int[] upper={12,100,1,1,31,1,500,20000,16000,10,15,1,100,100,999,90,0,12};
 void validateBoard(Board b){
  if(b==null||b.names==null||b.names.Length!=5||b.channels==null||b.channels.Length!=5||b.gains==null||b.gains.Length!=5||b.cuts==null||b.cuts.Length!=5||b.listen<0||b.listen>2||b.tap<0||b.tap>9)throw new InvalidDataException("混音参数不完整");
  if(b.enhance==null||b.enhance.Length!=2||!b.enhance.All(x=>x>=0&&x<=10))throw new InvalidDataException("人声增强参数无效");
  if(b.mono==null||b.mono.Length!=10||b.tone==null||b.tone.Length!=3||!b.tone.All(x=>Math.Abs(x)<=12))throw new InvalidDataException("通道数据无效");
  for(int i=0;i<5;i++){
   var v=b.channels[i];
   if(v==null||v.Length!=18||string.IsNullOrWhiteSpace(b.names[i])||b.names[i].Length>24||!(b.gains[i]>=-60&&b.gains[i]<=12))throw new InvalidDataException("通道格式无效");
   for(int j=0;j<18;j++)if(!(v[j]>=lower[j]&&v[j]<=upper[j]))throw new InvalidDataException("通道参数越界");
   foreach(int k in new[]{2,3,4,5,11})if(v[k]!=Math.Round(v[k]))throw new InvalidDataException("路由标记无效");
   if(v[9]<.2)throw new InvalidDataException("均衡带宽无效");
   if(i==0)v[4]=(int)v[4]&7;
  }
 }
 Device byId(IEnumerable<Device> list,string id){return list==null||string.IsNullOrEmpty(id)?null:list.FirstOrDefault(x=>x.id==id);}
 IEnumerable<Device> sends{get{return outputs.Where(x=>x.vm||x.cable);}}
 Device[] targets(){
  return new[]{head,byId(heads,board.a2),byId(heads,board.a3),routed?dest:null,byId(sends,board.b2)};
 }
 bool usesVm(){return viaMixer||(outputs!=null&&targets()[4]!=null&&targets()[4].vm);}
 bool hasSend(){return routed||!string.IsNullOrEmpty(board.b2);}
 bool hasMonitor(){return targets().Take(3).Any(x=>x!=null);}
 void syncConsole(){
  float[] packed=new float[115];
  for(int i=0;i<5;i++){
   Array.Copy(board.channels[i],0,packed,18*i,18);
   // Linked values only override the snapshot. Manual rack settings stay intact.
   if(i<2&&board.enhance[i]>0){
    float amount=board.enhance[i];
    packed[18*i+5]=1;
    packed[18*i+16]=-80+4.5f*amount;
    packed[18*i+17]=1+.5f*amount;
   }
   packed[90+i*2]=board.gains[i];packed[91+i*2]=board.cuts[i]?1:0;
  }
  packed[100]=board.tap;packed[101]=solo?2:board.listen;
  for(int i=0;i<10;i++)packed[102+i]=board.mono[i]?1:0;
  Array.Copy(board.tone,0,packed,112,3);matrixSet080(packed);
 }
 void lockSend(string why){
  sendMuted=true;publish(0);syncMix();
  if(why!="")error=why;
 }
 bool openBus(int b){return targets()[b]!=null&&!board.cuts[b]&&board.gains[b]>-60;}
 [DllImport(dll)] static extern void emergencySend(int stop);
 bool emergency;
 void emergencyAction(bool release){
  if(release && (!emergency || System.Windows.MessageBox.Show(this,
    "解除内置外发急停？解除后仍需手动开启发送。","解除急停",MessageBoxButton.YesNo,
    MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes))return;
  emergencySend(release?0:1);
  emergency=!release;
  lockSend(release?"急停已解除，发送仍关闭":"内置发送已急停 · 不控制第三方外发");
  render();
 }
 void sendSwitch(){
  if(emergency){error="请先解除内置外发急停";return;}
  finishTake(false);stopPreview();
  if(!sendMuted){lockSend("");render();return;}
  if(!running||externalRvcActive){error="启动内置引擎后再开启发送";return;}
  if(muted||mix.send<=-60){error="请解除全局静音并调高发送总增益";return;}
  if(laneActive084||fxApplying084||fxUnsafe084){error=local084("插件预设尚未确认，请等待或重新启动引擎");return;}
  if(effectState084()<0){error="请等待 VST3 加载完成";return;}
  if(aiMode&&phase!=3){error="请等待推理就绪";return;}
  if(usesVm()&&vmInstance(false)==""){error="混音器未运行，发送保持关闭";return;}
  if(matchMode&&(live90==null||live90.p[8]*Math.Max(Math.Abs(live90.p[0]),Math.Abs(live90.p[1]))<5)){error="匹配强度或变调不足，禁止原声外发";return;}
  if(!matchMode&&!aiMode&&Math.Abs(val[0])<.05&&Math.Abs(val[1])<.05){error="请先设置 DSP 音高或共振峰，禁止直接发送原声";return;}
  var chosen=new List<string>();bool loopOut=false;
  for(int i=3;i<5;i++)if(openBus(i)){
   var labels=new List<string>();
   for(int k=1;k<5;k++)if((((int)board.channels[k][4])&(1<<i))!=0&&board.channels[k][2]==0){
    if(k==2){if(string.IsNullOrEmpty(board.loop)&&string.IsNullOrEmpty(board.virtualIn))continue;loopOut=true;}
    if(k==3&&string.IsNullOrEmpty(board.music)||k==4&&string.IsNullOrEmpty(board.effect))continue;
    labels.Add(channels[k]);
   }
   if(!string.IsNullOrEmpty(board.loop)&&(((int)board.channels[2][4]&(1<<i))!=0))loopOut=true;
   if(labels.Count>0)chosen.Add(buses[i]+"   "+string.Join("、",labels)+" → "+targets()[i].name);
  }
  if(chosen.Count==0){error="请先选择并启用 B 总线，分配需要发送的通道";return;}
  string msg=string.Join("\n",chosen);
  if(!matchMode&&!aiMode&&val[2]<100)msg+="\n将 DSP 效果强度调至 100% 后发送，避免混入干声。";
  if(loopOut)msg+="\n系统声音也将外发，请确保该设备不播放通话对端的声音。";
  if(usesVm())msg+="\n官方面板的其他输入与总线不由本开关控制。";
  if(MessageBox.Show(this,msg+"\n确认开启以上发送？","确认发送目标",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  if(laneActive084||fxApplying084||fxUnsafe084||!running||externalRvcActive||muted||needScan||usesVm()&&vmInstance(false)=="")return;
  if(!matchMode&&!aiMode)val[2]=100;
  sendMuted=false;error="";apply();publish(1);matrixRead(boardMeters);
  if(boardMeters[37]!=0)lockSend("尚未就绪，发送保持关闭");
  render();
 }
 void editRoute(){
  if(!sendMuted)lockSend("路由变更，请重新确认发送");
  syncConsole();save();render();
 }
 string validatePlan(){
  var t=targets();
  if(routed&&head==null&&!string.IsNullOrEmpty(conf.current.head))return "A1 设备已失效，请重选或移除";
  if(!string.IsNullOrEmpty(board.a2)&&t[1]==null)return "A2 设备已失效，请重选或移除";
  if(!string.IsNullOrEmpty(board.a3)&&t[2]==null)return "A3 设备已失效，请重选或移除";
  if(!string.IsNullOrEmpty(board.b2)&&t[4]==null)return "B2 设备已失效，请重选或移除";
  if(t[4]!=null&&t[4].vm&&byId(publications,board.publish2)==null)return "请选择 B2 的最终发布端";
  if(t[4]!=null&&routed&&((t[4].vm?board.publish2:readback.id)==(viaMixer?conf.publishId:readback.id)))return "B1 和 B2 指向同一发布端，请分开";
  if(usesVm()&&vmInstance(false)=="")return "请打开 Voicemeeter 官方面板，或改选直连和本地输出";
  var used=t.Where(x=>x!=null).Select(x=>x.id).ToArray();
  if(used.Distinct().Count()!=used.Length)return "多个总线共用同一设备，请移除重复输出";
  if(!string.IsNullOrEmpty(board.aux)){
   var other=byId(inputs,board.aux);
   if(other==null||other==mic)return "第二硬件输入不可用或与主麦重复";
   if(!string.IsNullOrEmpty(board.music))return "第二输入与伴奏共用一条通道，请先移除其中一路";
  }
  if(!string.IsNullOrEmpty(board.virtualIn)){
   var input=byId(publications,board.virtualIn);
   if(input==null||!string.IsNullOrEmpty(board.loop))return "请重选虚拟输入，不能与系统环回共用通道";
   if(t.Skip(3).Any(x=>x!=null&&x.vm==input.vm))return "虚拟输入与发送端可能回路，请改用独立设备";
  }
  if(!string.IsNullOrEmpty(board.loop)){
   if(byId(heads,board.loop)==null)return "系统声源已失效，请重新选择";
   if(used.Contains(board.loop))return "系统环回不能采集监听或发送设备，请选择独立播放端";
  }
  foreach(string p in new[]{board.music,board.effect})if(!string.IsNullOrEmpty(p)&&(!localFolder(Path.GetDirectoryName(p))||!File.Exists(p)))return "伴奏或音效文件已失效，请重新选择或移除";
  return "";
 }
 void plan(){
  var loop=byId(heads,board.loop);
  var ids=targets().Select(x=>x==null?-1:x.index).Concat(new[]{loop==null?-1:loop.index,board.exclusive?1:0}).ToArray();
  var aux=byId(inputs,board.aux);var virt=byId(publications,board.virtualIn);
  inputPlan(aux==null?-1:aux.index,virt==null?-1:virt.index,board.micExclusive?1:0);
  matrixPlan(ids,board.music,board.effect);
  syncConsole();
 }
 string openError(int code){
  if(code>=10&&code<=14)return buses[code-10]+" 无法打开 · "+targets()[code-10]+"，请核对设备和占用";
  if(code==15)return "第二硬件输入无法打开，请检查设备或移除";
  if(code==6)return "系统声音环回端点不可用";
  if(code==7||code==8)return (code==7?"伴奏":"音效")+" 解码失败，检查文件格式和权限";
  if(code==1)return (board.micExclusive?"独占失败，可切回共享模式 · ":"无法打开 ")+mic+"，请检查权限或占用";
  return code==5?"无法创建推理工作线程":"音频流未启动，检查设备和系统权限";
 }
 string busInfo(int i){
  if(!running)return targets()[i]==null?"未选择":"已选择";
  int v=(int)boardMeters[20+i];
  return v==0?"未打开":v==1?"静音":v==2?"等待音频":"写入中";
 }
 TextBox editBox(string value,int limit){
  return new TextBox{Text=value??"",MaxLength=limit,Height=32,FontSize=15,VerticalContentAlignment=VerticalAlignment.Center,
   Foreground=color("ink"),Background=color("field"),BorderBrush=color("line"),CaretBrush=color("primary"),Padding=new Thickness(6,1,6,1)};
 }
 void tickMatrix(){
  if(running){
   matrixRead(boardMeters);
   if(stereoAvailable)try{matrixStereo086(stereo086);}catch(EntryPointNotFoundException){stereoAvailable=false;render();}
   if(!sendMuted&&boardMeters[37]!=0){lockSend("发送已静音，请检查推理欠载或 DSP 强度后重新开启");render();}
  }
  if(page==4&&refreshBoard!=null)refreshBoard();
 }
}
