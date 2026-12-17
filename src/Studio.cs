using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Runtime.InteropServices;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int configure(float[] p,float[] id,string index);
 readonly string rootDir=AppDomain.CurrentDomain.BaseDirectory;
 bool refMode,expanded,solo;
 int tab;
 TextBlock runtimeLabel;
 string kind{get{return refMode?"MeanVC2":aiMode?"RVC":"DSP";}}
 bool validId(Mix m){return m!=null&&m.id!=null&&m.id.Length==256&&m.id.All(x=>Math.Abs(x)<10000)&&m.id.Any(x=>x!=0);}
 bool restart(Mix other){return new[]{18,19,23,24,25}.Any(i=>mix.k[i]!=other.k[i]);}
 string engineInfo(){
  if(!running)return kind+" · 未启动";
  if(aiMode&&phase<3)return kind+" · 预热中，静音";
  return kind+(aiMode?gpuActive()!=0?" · GPU ":" · CPU ":" · ")+(aiMode?workerMs:metrics[2]).ToString("0.00")+" ms 内部";
 }
 F dial(string caption,float value,int min,int max,float reset,string unit,Action<float> write,bool small=false,bool whole=false){
  var s=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=whole?1:.1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
  var t=new TextBox{Text=value.ToString("0.##"),Height=29,FontSize=14,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Background=color("field"),Foreground=color("ink"),BorderBrush=color("line"),CaretBrush=color("primary")};
  Action commit=()=>{double x;if(double.TryParse(t.Text,out x)&&x>=min&&x<=max)s.Value=whole?Math.Round(x):x;t.Text=s.Value.ToString("0.##");};
  t.LostKeyboardFocus+=delegate{commit();};
  t.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){commit();e.Handled=true;}};
  s.ValueChanged+=delegate{t.Text=s.Value.ToString("0.##");write((float)s.Value);};
  var resetBtn=btn("↺",()=>{s.Value=reset;});resetBtn.Height=28;resetBtn.Padding=new Thickness(0);
  resetBtn.ToolTip="恢复 "+reset+" "+unit;t.ToolTip=min+" ～ "+max+" "+unit;
  return row(small?"46 * 5 48 4 26":"114 * 10 62 54 31",T(caption,small?14:15),s,null,t,small?null:pad(T(unit,13,"sub"),5),resetBtn);
 }
 F knob(string name,int lo,int hi,int i,string unit,bool small=false,bool whole=false){
  var k=mix.k;
  return dial(name,k[i],lo,hi,(refMode?Mix.NewRef():new Mix()).k[i],unit,x=>{k[i]=x;syncMix();},small,whole);
 }
 F flag(string text,int i){
  bool on=mix.k[i]!=0;
  return btn(text+(on?"  ✓":"  关"),()=>{mix.k[i]=on?0:1;syncMix();render();},on?"selected":"");
 }
 F modeButton(int id,string text){
  return btn(text,()=>{tab=id;render();},tab==id?"selected":"");
 }
 void selectReference(string name){
  if(running){error="请先停止再切换参考声纹";render();return;}
  conf.reference=cloneMix(conf.refs[name]);conf.refName=name;error="";save();render();
 }
 F studioHeader(){
  runtimeLabel=T(engineInfo(),14,"sub");
  var presets=refMode?(conf.refs.Count>0?combo(conf.refs.Keys,conf.refName,selectReference):T(conf.refName,15,"sub")):
   aiMode?combo(new[]{"默认音色"}.Concat(conf.voices.Keys),conf.aiName,voice):combo(defaults.Keys.Concat(conf.presets.Keys),conf.selected,choose);
  return stack(row("156 8 156 8 156 22 * 124 10 122",modeButton(0,"变声参数"),null,modeButton(1,"混音与送麦"),null,modeButton(2,"参考音色"),null,runtimeLabel,btn("返回变声台",()=>go(0)),null,btn(running?"停止变声":needScan?"重新检测":"开始变声",toggle,"main")),
   gap(),box(row("94 6 100 6 115 14 * 8 104 8 110 8 78 8 78",
   btn("DSP",()=>selectEngine(false),aiMode?"":"selected"),null,btn("RVC",()=>selectEngine(true),aiMode&&!refMode?"selected":""),null,
   btn("参考复刻",()=>selectEngine(true,true),refMode?"selected":""),null,presets,null,btn("另存预设",storePreset),null,btn("恢复默认",resetBench),null,btn("导入",()=>exchange(false)),null,btn("导出",()=>exchange(true))),"card",12));
 }
 void exchange(bool export){
  try{
   if(export){
    if(refMode&&!validId(mix))throw new Exception("请先创建参考音色");
    var d=new Microsoft.Win32.SaveFileDialog{Filter="VoxMorph 预设|*.json",FileName=kind+".json"};
    if(d.ShowDialog()!=true)return;
    var item=new Preset{engine=kind,values=aiMode?null:val,mix=cloneMix(mix)};
    if(aiMode&&!refMode)item.mix.dir=conf.modelDir;
    File.WriteAllText(d.FileName,json.Serialize(item));error="已导出参数"+(refMode?"和声纹，请妥善保管":"");
   }else{
    if(running)throw new Exception("停止变声后再导入");
    var d=new Microsoft.Win32.OpenFileDialog{Filter="可信本地预设|*.json"};
    if(d.ShowDialog()!=true)return;
    if(new FileInfo(d.FileName).Length>65536)throw new Exception("文件过大");
    var p=json.Deserialize<Preset>(File.ReadAllText(d.FileName));var m=p.mix;
    if(p.schemaVersion!=1||!(new[]{"DSP","RVC","MeanVC2"}.Contains(p.engine))||m.k==null||m.k.Length!=26)throw new Exception("预设格式错误");
    int[] lo={0,0,-18,0,-12,-12,-12,0,-80,0,-48,1,0,-18,-8,0,-80,-80,0,1,250,0,0,2,1,0};
    int[] hi={1,1,12,1,12,12,12,1,-15,1,-3,12,1,0,8,100,0,0,2,12,605,1,100,10,3,200};
    for(int i=0;i<26;i++)if(!(m.k[i]>=lo[i]&&m.k[i]<=hi[i]))throw new Exception("参数越界");
    if(!new[]{m.input,m.send,m.ear}.All(x=>x>=-60&&x<=12)||!(Math.Abs(m.pitch)<=12&&m.blend>=10&&m.blend<=20&&m.gate>=-80&&m.gate<=-20)||!new float[]{0,90,110,140}.Contains(m.chunk))throw new Exception("参数越界");
    foreach(string path in new[]{m.dir,m.index})if(!string.IsNullOrEmpty(path)&&(path.Length<3||path[1]!=':'||path[2]!='\\'||!Path.IsPathRooted(path)))throw new Exception("只允许本地资源");
    if(p.engine=="DSP"){
     if(p.values==null||p.values.Length!=7||!p.values.Select((x,i)=>x>=new[]{-12,-8,0,0,0,-18,0}[i]&&x<=new[]{12,8,100,1,1,18,1}[i]).All(x=>x))throw new Exception("DSP 参数错误");
     conf.current.values=p.values;conf.current.mix=m;conf.selected="已导入";
    }else if(p.engine=="MeanVC2"){
     if(!validId(m))throw new Exception("缺少声纹");conf.reference=m;conf.refName="已导入";
    }else{conf.ai=m;conf.modelDir=m.dir??"";conf.aiName="已导入";}
    aiMode=p.engine!="DSP";refMode=p.engine=="MeanVC2";save();error="已导入 "+kind+" · 另存可加入列表";
   }
  }catch(Exception e){error=e.Message;}render();
 }
 F noise(int i,string name){
  var k=mix.k;bool on=k[i]!=0;
  return row("146 14 *",btn(name+(on?" ✓":" 关"),()=>{k[i]=on?0:-48;syncMix();render();},on?"selected":""),null,
   on?dial("衰减阈值",k[i],-80,-15,-48,"dB",x=>{k[i]=x;syncMix();}):T("低电平扩展 · 已旁路",14,"sub"));
 }
 F processors(){
  return row("* 14 *",
   box(stack(row("* 118",title("变声后 · 三段 EQ"),flag("均衡器",3)),line(),knob("低频",-12,12,4,"dB"),knob("中频",-12,12,5,"dB"),knob("高频",-12,12,6,"dB"),gap(),noise(16,"输入降噪"),gap(),noise(17,"输出降噪"))),null,
   box(stack(title("动态处理 · 变声后"),line(),row("* 8 * 8 *",flag("噪声门",7),null,flag("压缩",9),null,flag("限幅",12)),gap(),knob("门限",-80,-15,8,"dB"),knob("压缩阈值",-48,-3,10,"dB"),knob("压缩比",1,12,11,"×"),knob("限幅上限",-18,0,13,"dB"))));
 }
 F routingPane(){
  var hp=combo(heads,head,x=>{head=x;sync();});hp.IsEnabled=!running&&routed;
  var soloBtn=btn(solo?"结束独听":"耳返独听",()=>{solo=!solo;if(solo)listening=true;apply();render();},solo?"selected":"");soloBtn.IsEnabled=running&&head!=null;
  return row("* 14 *",deviceBox(false),null,box(stack(row("* 128",title("监听路由"),soloBtn),gap(),hp,gap(),
   T(running?"使用中   "+mic+"  →  "+(routed?dest.ToString():"仅本机"):"停止后可修改设备，下次启动应用",14,"sub"),gap(),
   T("独听只影响耳机，原声永不进入发送支路。",14,"sub"))));
 }
 F advancedPane(){
  var m=mix;var k=m.k;
  var backendChoices=new[]{"自动选择","CPU","DirectML · NVIDIA"};
  var sizes=new[]{"自动","90 ms","110 ms","140 ms"};
  var hw=stack(T("设备与推理 · 应用后生效，运行中请先停止",16,"ink",true),gap(),
   T("WASAPI · 内部 48 kHz 单声道 · 采集请求周期 5 ms",14,"sub"),
   knob("输出预填充",2,10,23,"块",false,true),
   aiMode?knob("额外缓冲",0,200,25,"ms",false,true):null,
   aiMode?knob("CPU 线程",1,12,19,"个",false,true):null,
   refMode?knob("流推理步数",1,3,24,"步",false,true):null,
   aiMode&&!refMode?row("114 * 14 96 *",T("计算后端"),combo(backendChoices,backendChoices[(int)k[18]],x=>k[18]=Array.IndexOf(backendChoices,x)),null,T("GPU 分块"),combo(sizes,m.chunk==0?"自动":m.chunk+" ms",x=>m.chunk=x=="自动"?0:int.Parse(x.Split(' ')[0]))):null);
  hw.IsEnabled=!running;
  return box(stack(hw,aiMode&&!refMode?stack(line(),dial("交叉淡化",m.blend,10,20,20,"ms",x=>{m.blend=x;syncMix();},false,true),knob("有效上下文",250,605,20,"ms",false,true),T("图输入固定 605 ms，左侧超出有效范围补零。CPU 固定 140 ms 分块。",14,"sub")):null));
 }
 void pickIndex(){
  var d=new Microsoft.Win32.OpenFileDialog{Filter="ContentVec 原始矩阵 768 × float32|*.f32"};
  if(d.ShowDialog()!=true)return;
  var n=new FileInfo(d.FileName).Length;
  if(n<=0||n%3072!=0||n>4096*3072){error="需 1–4096 个 768 维向量";return;}
  mix.index=d.FileName;save();render();
 }
 F parameterPane(){
  var m=mix;var k=m.k;
  var file=btn("选索引",pickIndex);var clear=btn("移除",()=>{m.index="";save();render();});file.IsEnabled=clear.IsEnabled=!running;
  var right=aiMode?box(stack(title(refMode?"参考复刻 · 手调":"RVC · 常用参数"),gap(),
   refMode?T("声纹控制音色，不提供独立基频或检索。",15,"sub"):row("114 *",T("音高算法"),combo(new[]{"PM","YIN"},k[21]>0?"YIN":"PM",v=>{k[21]=v=="YIN"?1:0;syncMix();})),
   refMode?null:dial("半音",m.pitch,-12,12,4,"半音",x=>{m.pitch=x;syncMix();}),
   refMode?null:dial("静音门限",m.gate,-80,-20,-54,"dB",x=>{m.gate=x;syncMix();}),
   knob("共振峰后处理",-8,8,14,"半音"),knob("响度跟随",0,100,15,"%"),knob("后级增益",-18,12,2,"dB"),
   refMode?null:stack(line(),row("* 100 8 78",T(string.IsNullOrEmpty(m.index)?"可选 .f32 索引 · 重开生效":Path.GetFileName(m.index),14,"sub"),file,null,clear),
   string.IsNullOrEmpty(m.index)?null:knob("检索比例",0,100,22,"%")))):deviceBox(false);
  return stack(row("* 14 *",effects(),null,right),gap(),
   box(stack(row("160 14 * 176",btn(expanded?"收起高级项":"展开高级项",()=>{expanded=!expanded;render();}),null,T("参数作用于实时变声和下次渲染，文件试听只进耳机。",15,"sub"),btn("EQ / 动态 / 降噪",()=>{tab=1;render();},"accent")),
   expanded?stack(gap(),advancedPane()):null)),gap(),comparison());
 }
}
