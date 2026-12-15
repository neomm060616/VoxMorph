using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

class Mix {
 public float input=0,send=0,ear=0,pitch=4,gate=-54,chunk=0,blend=20;
 public string dir="";
}
partial class MainWindow {
 [DllImport(dll)] static extern void mixSettings(float[] values,int off);
 [DllImport(dll)] static extern void readMeters([Out]float[] levels);
 [DllImport(dll)] static extern int beginCheck();
 [DllImport(dll)] static extern int checkState([Out]float[] data);
 Mix mix {get{return aiMode?conf.ai:conf.current.mix;}}
 Mix cloneMix(Mix m){return json.Deserialize<Mix>(json.Serialize(m));}
 bool sendMuted,aiAdvanced;
 TextBlock pathStatus,checkInput,checkEngine,checkCable,backend;
 TextBlock[] db=new TextBlock[4];
 Border[] bars=new Border[4];
 float[] taps=new float[8],seen=new float[3];
 void syncMix(){
  var m=mix;
  mixSettings(new[]{m.input,m.send,m.ear,m.pitch,m.gate,m.chunk,m.blend},sendMuted?1:0);
 }
 void voice(string name){
  var m=name=="默认音色"?new Mix():cloneMix(conf.voices[name]);
  if(running&&(m.dir!=conf.modelDir||m.chunk!=mix.chunk)){
   error="模型或分块不同，请先停止变声再应用";render();return;
  }
  conf.ai=m;conf.modelDir=m.dir;conf.aiName=name;error="";syncMix();save();render();
 }
 void resetBench(){
  if(aiMode){voice("默认音色");return;}
  conf.current.mix=new Mix();choose("自然男声");
 }
 F fader(string caption,float value,int min,int max,string unit,Action<float> set){
  var number=T("",15,"primary",true);number.HorizontalAlignment=HorizontalAlignment.Right;
  var s=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
  Action display=()=>number.Text=s.Value<=-60&&min==-60?"−∞ dB":s.Value.ToString("0")+" "+unit;
  display();s.ValueChanged+=delegate{display();set((float)s.Value);syncMix();};
  return row("87 * 75",T(caption,15),s,number);
 }
 F aiControls(){
  var m=mix;
  var sizes=new[]{"自动","90 ms","110 ms","140 ms"};
  var choice=combo(sizes,m.chunk==0?sizes[0]:m.chunk+" ms",s=>{m.chunk=s=="自动"?0:int.Parse(s.Split(' ')[0]);save();});
  choice.IsEnabled=!running;
  return box(stack(row("* 200",title("音色参数"),T("音高提取   PM · 自相关",15,"sub")),gap(16),
   fader("音高",m.pitch,-12,12,"半音",x=>m.pitch=x),gap(12),
   fader("静音门限",m.gate,-80,-20,"dB",x=>m.gate=x),line(),
   row("140 *",btn(aiAdvanced?"⌃  收起参数":"⌄  高级参数",()=>{aiAdvanced=!aiAdvanced;render();}),pad(T("GPU 分块 · 交叉淡化",14,"sub"),15)),
   aiAdvanced?stack(gap(),row("100 122 *",T("GPU 分块"),choice,pad(T("停止后调整，下次启动应用",14,"sub"),12)),gap(),fader("交叉淡化",m.blend,10,20,"ms",x=>m.blend=x)):null));
 }
 F strip(int i,string name,F control){
  bars[i]=new Border{Height=10,Width=0,HorizontalAlignment=HorizontalAlignment.Left,Background=color(i<2?"primary":"ok"),CornerRadius=new CornerRadius(5)};
  db[i]=T("",14,"sub");
  return stack(T(name,17,"ink",true),gap(),new Border{Background=color("line"),CornerRadius=new CornerRadius(5),Child=bars[i]},gap(6),db[i],gap(9),control);
 }
 F workbench(){
  var m=mix;
  var presets=aiMode?combo(new[]{"默认音色"}.Concat(conf.voices.Keys),conf.aiName,voice):combo(defaults.Keys.Concat(conf.presets.Keys),conf.selected,choose);
  var top=box(row("148 8 148 24 * 10 112 10 112 20 136",
   btn("低延迟 DSP",()=>selectEngine(false),aiMode?"":"selected"),null,btn("自然音色 AI",()=>selectEngine(true),aiMode?"selected":""),null,
   presets,null,btn("保存预设",storePreset),null,btn("恢复默认",resetBench),null,btn(running?"停止变声":needScan?"重新检测":"开始变声",toggle,"main")),"card",14);
  backend=T("",15,"primary",true);
  var compare=btn(raw?"切回效果":"试听原声",()=>{raw=!raw;apply();render();},raw?"selected":"");compare.IsEnabled=listening;
  var solo=btn(sendMuted?"恢复发送":"发送静音",()=>{sendMuted=!sendMuted;syncMix();render();},sendMuted?"selected":"");
  var mixer=box(stack(row("* * 138",title("电平与混音"),backend,btn("返回变声台",()=>go(0),"accent")),line(),
   row("* 28 * 28 * 28 *",
    strip(0,"01   麦克风输入",fader("输入增益",m.input,-60,12,"dB",x=>m.input=x)),null,
    strip(1,"02   变声后",T(aiMode?"RVC v2  /  40 kHz":"DSP  /  48 kHz",15,"sub")),null,
    strip(2,"03   虚拟麦克风发送",fader("发送音量",m.send,-60,12,"dB",x=>m.send=x)),null,
    strip(3,"04   耳返",fader("耳返音量",m.ear,-60,12,"dB",x=>m.ear=x))),gap(6),
   row("* 28 * 28 * 28 *",T(mic==null?"未找到麦克风":mic.name,14,"sub"),null,T("录音取自变声后信号",14,"sub"),null,solo,null,row("* 6 *",listenButton(),null,compare))));
  pathStatus=T("",15,"sub");checkInput=T("",16);checkEngine=T("",16);checkCable=T("",16);
  var check=btn("试音并检查送麦",delegate{
   if(!running){error="请先开始变声";return;}
   if(muted){error="请先在变声台解除全局静音";return;}
   if(!routed||sendMuted||mix.send<=-60){error="请选 CABLE Input 并解除静音，调高发送音量";return;}
   if(aiMode&&phase<3){error="请等模型加载完毕";return;}
   if(checkState(seen)==1)return;
   error=beginCheck()==0?"无法启动读回，请检查 CABLE Output":"";
  },"accent");
  var diagnosis=box(stack(row("185 20 * 130",check,null,pathStatus,T("对端未验证",15,"sub")),gap(),row("* * 1.2*",checkInput,checkEngine,checkCable)));
  return stack(top,gap(),aiMode?row("* 14 *",effects(),null,aiControls()):row("* 14 *",effects(),null,deviceBox(false)),gap(),mixer,gap(),diagnosis);
 }
 string decibel(float x){return x<=0?"−∞":x<.001?"<−60":(20*Math.Log10(x)).ToString("0.0");}
 void updateBench(){
  readMeters(taps);
  for(int i=0;i<4;i++){
   bool off=!running||(i>0&&muted)||(i==2&&(sendMuted||!routed))||(i==3&&!listening);
   float rms=off?0:taps[2*i],peak=off?0:taps[2*i+1];
   bars[i].Width=((Border)bars[i].Parent).ActualWidth*Math.Max(0,Math.Min(1,1+Math.Log10(Math.Max(.001,rms))/3));
   db[i].Text=decibel(rms)+" dBFS    峰值 "+decibel(peak)+" dBFS";
   db[i].Foreground=color(peak>=.99?"bad":"sub");
  }
  backend.Text=!aiMode?"DSP · 48 kHz":!running?"AI · 模型未加载":phase<3?"AI · 加载或缓冲中，保持静音":gpuActive()==1?"AI · DirectML GPU":"AI · CPU";
  int k=running?checkState(seen):0;
  string status=!hasCable?"缺少 VB-CABLE · 可本地监听和录音":!routed?"仅本机 · 请选 CABLE Input":!running?"尚未发送":muted||sendMuted||mix.send<=-60?"发送静音":aiMode&&phase<3?"预备中":"正在写入 CABLE Input";
  pathStatus.Text=status+(k==1?"   ·   请连续说话约 4 秒":k==2?"   ·   上次波形匹配 "+seen[2].ToString("P0"):"");
  checkInput.Text="麦克风  ·  "+(k==0?"待检查":seen[0]>0?"有输入":k==1?"等待说话":"未检出输入");
  checkEngine.Text="变声引擎  ·  "+(k==0?"待检查":seen[1]>0?"有出声":k==1?"监听中":"未检出声音");
  checkCable.Text="CABLE Output  ·  "+(k==0?"待检查":k==1?"读回中":k==2?"上次已读回":k<0?"设备不可用":"未匹配到信号");
  checkCable.Foreground=color(k==2?"ok":k==3||k<0?"bad":"sub");
 }
}
