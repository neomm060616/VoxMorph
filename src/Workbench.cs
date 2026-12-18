using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

class Mix {
 public float input=0,send=0,ear=0,pitch=4,gate=-54,chunk=0,blend=20;
 public string dir="",index="";
 public float[] id=null;
 // The 80 ms AI reserve is the shipped default for RVC; the baseline 70 ms margin under-ran at 5-23 s.
 public float[] k=new float[]{0,0,0,0,0,0,0,0,-48,0,-18,3,0,-1,0,0,0,0,0,6,605,0,0,4,2,80};
 public static Mix NewRef(){var m=new Mix();m.k[19]=1;m.k[25]=0;return m;}
}
partial class MainWindow {
 [DllImport(dll)] static extern void mixSettings(float[] values,int off);
 [DllImport(dll)] static extern void readMeters([Out]float[] levels);
 [DllImport(dll)] static extern int beginCheck();
 [DllImport(dll)] static extern int checkState([Out]float[] data);
 Mix mix {get{return refMode?conf.reference:aiMode?conf.ai:conf.current.mix;}}
 Mix cloneMix(Mix m){return json.Deserialize<Mix>(json.Serialize(m));}
 bool sendMuted=true,freezeMeters;
 TextBlock pathStatus,checkInput,checkEngine,checkCable,backend;
 TextBlock[] db=new TextBlock[4];
 Border[] bars=new Border[4];
 float[] taps=new float[8],seen=new float[3];
 bool syncMix(){
  var m=mix;
  syncConsole();
  var settings=m.k;
  if(matchMode){settings=(float[])m.k.Clone();settings[23]=Math.Max(2,Math.Min(10,conf.matchWater));}
  if(configure(settings,refMode?m.id:null,aiMode&&!refMode?m.index:null)==0){error="音频主机拒绝当前参数";return false;}
  mixSettings(new[]{m.input,m.send,m.ear,m.pitch,m.gate,m.chunk,m.blend},sendMuted?1:0);
  return true;
 }
 void voice(string name){
  var m=name=="默认音色"?new Mix():cloneMix(conf.voices[name]);
  if(running&&(m.dir!=conf.modelDir||m.chunk!=mix.chunk||m.index!=mix.index||restart(m))){
   error="模型或分块不同，请先停止变声再应用";render();return;
  }
  conf.ai=m;conf.modelDir=m.dir;conf.aiName=name;error="";syncMix();save();render();
 }
 void resetBench(){
  if(running){error="停止后再恢复默认";return;}
  if(refMode){var id=mix.id;conf.reference=Mix.NewRef();mix.id=id;save();render();return;}
  if(aiMode){voice("默认音色");return;}
  conf.current.mix=new Mix();choose("自然男声");
 }
 F fader(string caption,float value,int min,int max,string unit,Action<float> set){
  return dial(caption,value,min,max,0,unit,x=>{set(x);syncMix();},true);
 }
 F strip(int i,string name,F control){
  bars[i]=new Border{Height=10,Width=0,HorizontalAlignment=HorizontalAlignment.Left,Background=color(i<2?"primary":"ok"),CornerRadius=new CornerRadius(5)};
  db[i]=T("",14,"sub");
  return stack(T(name,17,"ink",true),gap(),new Border{Background=color("line"),CornerRadius=new CornerRadius(5),Child=bars[i]},gap(6),db[i],gap(9),control);
 }
 F workbench(){
  var m=mix;
  var top=studioHeader();
  if(tab!=1)return stack(top,gap(),tab==0?parameterPane():referencePane());
  backend=T("",15,"primary",true);
  var compare=btn(raw?"切回效果":"试听原声",()=>{raw=!raw;apply();render();},raw?"selected":"");compare.IsEnabled=listening;
  var send=btn(sendMuted?"开启外发":"关闭外发",sendSwitch,sendMuted?"selected":"");
  send.IsEnabled=running&&hasSend()&&!externalRvcActive;
  var mixer=box(stack(row("* * 138",title("电平与混音"),backend,btn(freezeMeters?"恢复电平":"暂停电平",()=>{freezeMeters=!freezeMeters;render();},"accent")),line(),
   row("* 28 * 28 * 28 *",
    strip(0,"01   麦克风输入",fader("输入增益",m.input,-60,12,"dB",x=>m.input=x)),null,
    strip(1,"02   变声后",knob("后级",-18,12,2,"dB",true)),null,
    strip(2,"03   B1 电平 · 外发总增益",fader("发送音量",m.send,-60,12,"dB",x=>m.send=x)),null,
    strip(3,"04   A1 电平 · 监听总增益",fader("耳返音量",m.ear,-60,12,"dB",x=>m.ear=x))),gap(6),
   row("* 28 * 28 * 28 *",flag("输入静音",0),null,flag("变声后静音",1),null,send,null,row("* 6 *",listenButton(),null,compare))));
  pathStatus=T("",15,"sub");checkInput=T("",16);checkEngine=T("",16);checkCable=T("",16);
  var check=btn("试音并检查送麦",delegate{
   if(!running){error="请先开始变声";return;}
   if(muted){error="请先在变声台解除全局静音";return;}
   if(viaMixer){error="混音路线请在官方面板和最终发布端确认";return;}
   if(!routed||!openBus(3)||sendMuted||mix.send<=-60||mix.input<=-60||mix.k[0]!=0||mix.k[1]!=0){error="请选 CABLE Input 并解除静音，调高发送音量";return;}
   if(((int)board.channels[1][4]&8)==0||board.channels[1][2]!=0){error="请先将变声通道送入 B1";return;}
   if(aiMode&&phase<3){error="请等模型加载完毕";return;}
   if(checkState(seen)==1)return;
   error=beginCheck()==0?"无法启动读回，请检查 CABLE Output":"";
  },"accent");
  check.IsEnabled=!viaMixer;
  var diagnosis=box(stack(row("185 20 * 130",check,null,pathStatus,T("对端未验证",15,"sub")),gap(),row("* * 1.2*",checkInput,checkEngine,checkCable)));
  return stack(top,gap(),mixer,gap(),diagnosis,gap(),routingPane(),gap(),processors());
 }
 string decibel(float x){return x<=0?"−∞":x<.001?"<−60":(20*Math.Log10(x)).ToString("0.0");}
 void updateBench(){
  if(runtimeLabel!=null)runtimeLabel.Text=engineInfo();
  if(tab!=1)return;
  if(!freezeMeters)readMeters(taps);
  for(int i=0;i<4;i++){
   bool off=!running||(i>0&&muted)||(i==2&&(sendMuted||!routed))||(i==3&&!listening);
   float rms=off?0:taps[2*i],peak=off?0:taps[2*i+1];
   bars[i].Width=((Border)bars[i].Parent).ActualWidth*Math.Max(0,Math.Min(1,1+Math.Log10(Math.Max(.001,rms))/3));
   db[i].Text=decibel(rms)+" dBFS    峰 "+decibel(peak)+(peak>=1?"  削波":" dBFS");
   db[i].Foreground=color(peak>=.99?"bad":"sub");
  }
  backend.Text=engineInfo();
  int k=running?checkState(seen):0;
  string status=routeText();
  pathStatus.Text=status+(k==1?"   ·   请连续说话约 4 秒":k==2?"   ·   60 秒内匹配 "+seen[2].ToString("P0"):"");
  checkInput.Text="麦克风  ·  "+(k==0?"待检查":seen[0]>0?"有输入":k==1?"等待说话":"未检出输入");
  checkEngine.Text="变声引擎  ·  "+(k==0?"待检查":seen[1]>0?"有出声":k==1?"监听中":"未检出声音");
  checkCable.Text=viaMixer?"混音路线 · 请核对最终发布端":"CABLE Output  ·  "+(k==0?"待检查":k==1?"读回中":k==2?"上次已读回":k<0?"设备不可用":"未匹配到信号");
  checkCable.Foreground=color(k==2?"ok":k==3||k<0?"bad":"sub");
 }
}
