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
  if(externalRvcActive)return "RVC 原窗独立管理";
  if(!running)return kind+" · 未启动";
  if(aiMode&&phase<3)return kind+" · 预热中，静音";
  return kind+(aiMode?gpuActive()!=0?" · GPU ":" · CPU ":" · ")+(aiMode?workerMs:metrics[2]).ToString("0.00")+" ms 内部";
 }
 F dial(string caption,float value,double min,double max,float reset,string unit,Action<float> write,bool small=false,bool whole=false){
  var s=new Slider{Minimum=min,Maximum=max,Value=value,SmallChange=whole?1:.1,LargeChange=whole?5:1,TickFrequency=whole?1:.1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
  var t=new TextBox{Text=value.ToString("0.##"),Height=29,FontSize=14,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Background=color("field"),Foreground=color("ink"),BorderBrush=color("line"),CaretBrush=color("primary")};
  Action commit=()=>{double x;if(double.TryParse(t.Text,out x)&&x>=min&&x<=max)s.Value=whole?Math.Round(x):Math.Round(x,1);t.Text=s.Value.ToString("0.##");};
  t.LostKeyboardFocus+=delegate{commit();};
  t.TextChanged+=delegate{t.Foreground=color(t.Text==s.Value.ToString("0.##")?"ink":"bad");};
  t.KeyDown+=(o,e)=>{
   if(e.Key==Key.Escape){t.Text=s.Value.ToString("0.##");e.Handled=true;}
   if(e.Key==Key.Enter){commit();e.Handled=true;}
  };
  s.ValueChanged+=delegate{t.Text=s.Value.ToString("0.##");write((float)s.Value);};
  s.MouseDoubleClick+=delegate{s.Value=reset;};
  var resetBtn=btn("↺",()=>{s.Value=reset;});resetBtn.MinHeight=28;resetBtn.Height=28;resetBtn.Padding=new Thickness(0);
  resetBtn.ToolTip="恢复 "+reset+" "+unit;t.ToolTip=min+" ～ "+max+" "+unit;
  F input=conf.controlStyle==1?rotary084(s):conf.controlStyle==2?step084(s):s;
  return row(small?"68 * 5 48 4 26":"114 * 10 62 54 31",T(caption,small?14:15),input,null,t,small?null:pad(T(unit,13,"sub"),5),resetBtn);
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
  return btn(text,()=>{leavePreview();tab=id;render();},tab==id?"selected":"");
 }
 void selectReference(string name){
  if(running){error="请先停止再切换参考声纹";render();return;}
  leavePreview();
  conf.reference=cloneMix(conf.refs[name]);conf.refName=name;error="";save();render();
 }
 F studioHeader(){
  runtimeLabel=T(engineInfo(),14,"sub");
  var presets=refMode?(conf.refs.Count>0?combo(conf.refs.Keys.Concat(new[]{conf.refName}).Distinct(),conf.refName,x=>{if(conf.refs.ContainsKey(x))selectReference(x);}):T(conf.refName,15,"sub")):
   aiMode?combo(new[]{"默认音色"}.Concat(conf.voices.Keys).Concat(new[]{conf.aiName}).Distinct(),conf.aiName,x=>{if(x=="默认音色"||conf.voices.ContainsKey(x))voice(x);}):combo(defaults.Keys.Concat(conf.presets.Keys).Concat(new[]{conf.selected}).Distinct(),conf.selected,x=>{if(defaults.ContainsKey(x)||conf.presets.ContainsKey(x))choose(x);});
  return stack(row("156 8 156 8 156 22 * 124 10 122",modeButton(0,"变声参数"),null,modeButton(1,"混音与送麦"),null,modeButton(2,"参考音色"),null,runtimeLabel,btn("返回变声台",()=>go(0)),null,btn(running?"停止变声":needScan?"重新检测":"开始变声",toggle,"main")),
   gap(),box(row("94 6 100 6 115 14 * 8 104 8 110 8 78 8 78",
   btn("DSP",()=>selectEngine(false),aiMode?"":"selected"),null,btn("RVC",()=>selectEngine(true),aiMode&&!refMode?"selected":""),null,
   btn("参考音色",()=>selectEngine(true,true),refMode?"selected":""),null,presets,null,btn("另存预设",storePreset),null,btn("恢复默认",resetBench),null,btn("导入",()=>exchange(false)),null,btn("导出",()=>exchange(true))),"card",12));
 }
 void validatePreset(Preset p){
  if(p==null||(p.schemaVersion!=1&&p.schemaVersion!=2)||!new[]{"DSP","RVC","MeanVC2"}.Contains(p.engine))throw new Exception("预设版本或引擎不支持");
  validateMix(p.mix);
  if(p.engine=="DSP"&&(p.values==null||p.values.Length!=7||!p.values.Select((x,i)=>x>=new[]{-12,-8,0,0,0,-18,0}[i]&&x<=new[]{12,8,100,1,1,18,1}[i]).All(x=>x)))throw new Exception("DSP 参数错误");
 }
 void validateMix(Mix m){
  if(m==null||m.k==null||m.k.Length!=26||(m.id!=null&&!validId(m)))throw new Exception("参数或音色特征格式错误");
  int[] lo={0,0,-18,0,-12,-12,-12,0,-80,0,-48,1,0,-18,-8,0,-80,-80,0,1,250,0,0,2,1,0};
  int[] hi={1,1,12,1,12,12,12,1,-15,1,-3,12,1,0,8,100,0,0,2,12,605,1,100,10,3,200};
  for(int i=0;i<26;i++)if(!(m.k[i]>=lo[i]&&m.k[i]<=hi[i]))throw new Exception("参数越界");
  foreach(int i in new[]{0,1,3,7,9,12,18,19,20,21,23,24,25})if(m.k[i]!=Math.Round(m.k[i]))throw new Exception("整数参数无效");
  if(!new[]{m.input,m.send,m.ear}.All(x=>x>=-60&&x<=12)||!(Math.Abs(m.pitch)<=24&&m.blend>=10&&m.blend<=20&&m.gate>=-80&&m.gate<=-20)||!new float[]{0,90,110,140}.Contains(m.chunk))throw new Exception("参数越界");
 }
 string fingerprint(float[] v){
  if(v==null)return null;
  var b=new byte[v.Length*4];Buffer.BlockCopy(v,0,b,0,b.Length);
  using(var h=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(h.ComputeHash(b));
 }
 Preset portablePreset(bool includeFeature){
  var item=new Preset{schemaVersion=2,engine=kind,values=aiMode?null:val,mix=cloneMix(mix)};
  item.mix.dir=item.mix.index="";item.mix.id=null;
  if(refMode){
   item.modelId="MeanVC2-40ms-efb0d9b";item.featureKey=fingerprint(mix.id);
   if(includeFeature)item.mix.id=mix.id;
  }else if(aiMode){
   item.modelId=string.IsNullOrEmpty(conf.modelDir)?"@VCTK-40k":new DirectoryInfo(modelDir).Name;
   if(!string.IsNullOrEmpty(mix.index))item.indexId=Path.GetFileName(mix.index);
  }else item.modelId="DSP-48k";
  return item;
 }
 void loadPortable(Preset p){
  validatePreset(p);
  var m=p.mix;
  bool custom=!string.IsNullOrEmpty(m.dir)||(p.schemaVersion==2&&p.modelId!="@VCTK-40k");
  bool wantIndex=!string.IsNullOrEmpty(m.index)||!string.IsNullOrEmpty(p.indexId);
  m.dir=m.index="";
  if(p.engine=="MeanVC2"){
   if(m.id==null){
    var local=conf.refs.Values.Concat(new[]{conf.reference}).FirstOrDefault(x=>validId(x)&&fingerprint(x.id)==p.featureKey);
    if(local==null)throw new Exception("本地没有匹配的音色，请先从同一授权录音提取，或导入含特征的预设");
    m.id=(float[])local.id.Clone();
   }
   if(!validId(m)||(p.featureKey!=null&&fingerprint(m.id)!=p.featureKey))throw new Exception("音色特征校验失败");
   conf.reference=m;conf.refName="已导入";
  }else if(p.engine=="RVC"){
   if(custom){
    using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="请重新匹配本地模型 "+p.modelId}){
     if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)throw new Exception("已取消，未更换模型");
     if(!localFolder(picker.SelectedPath)||missing(picker.SelectedPath,rvcModels)!="")throw new Exception("缺少本地 content.onnx 或 voice.onnx");
     m.dir=picker.SelectedPath;
    }
   }
   if(wantIndex){
    var index=new Microsoft.Win32.OpenFileDialog{Title="重新匹配本地索引 "+p.indexId,Filter="ContentVec|*.f32"};
    if(index.ShowDialog()!=true||!localFolder(Path.GetDirectoryName(index.FileName)))throw new Exception("未匹配本地索引，已取消");
    m.index=index.FileName;
   }
   m.id=null;conf.ai=m;conf.modelDir=m.dir;conf.aiName="已导入";
  }else{
   m.id=null;conf.current.values=p.values;conf.current.mix=m;conf.selected="已导入";
  }
  aiMode=p.engine!="DSP";refMode=p.engine=="MeanVC2";
 }
 void exchange(bool export){
  try{
   if(export){
    if(refMode&&!validId(mix))throw new Exception("请先创建参考音色");
    bool include=false;
    if(refMode){
     var answer=MessageBox.Show("是否附上 256 维音色特征？\n“否”仅保存参数和特征标识，另一台电脑需要重新匹配。\n“是”会包含可复用的个人音色特征，请仅交给可信的人。两种方式均不含原始录音。","导出参考预设",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.No);
     if(answer==MessageBoxResult.Cancel)return;
     include=answer==MessageBoxResult.Yes;
    }
    var d=new Microsoft.Win32.SaveFileDialog{Filter="VoxMorph 预设|*.json",FileName=kind+".json"};
    if(d.ShowDialog()!=true)return;
    File.WriteAllText(d.FileName,json.Serialize(portablePreset(include)));error=include?"已导出参数和音色特征，请妥善保管":"已导出参数，未附音色特征或录音";
   }else{
    if(running||externalRvcActive)throw new Exception("停止变声并关闭原窗后再导入");
    var d=new Microsoft.Win32.OpenFileDialog{Filter="可信本地预设|*.json"};
    if(d.ShowDialog()!=true)return;
    if(new FileInfo(d.FileName).Length>65536)throw new Exception("文件过大");
    leavePreview();loadPortable(json.Deserialize<Preset>(File.ReadAllText(d.FileName)));
    error="已导入 "+kind+" · 另存可加入列表";save();
   }
  }catch(Exception e){error=e.Message;}render();
 }
 F noise(int i,string name){return noiseFor(mix,i,name);}
 F noiseFor(Mix m,int i,string name){
  var k=m.k;bool on=k[i]!=0;
  return row("146 14 *",btn(name+(on?" ✓":" 关"),()=>{k[i]=on?0:-48;syncMix();render();},on?"selected":""),null,
   on?dial("衰减阈值",k[i],-80,-15,-48,"dB",x=>{k[i]=x;syncMix();}):T("低电平扩展 · 已旁路",14,"sub"));
 }
 F processors(bool showNoise=true){
  return row("* 14 *",
   box(stack(row("* 118",title("变声后 · 三段 EQ"),flag("均衡器",3)),line(),knob("低频",-12,12,4,"dB"),knob("中频",-12,12,5,"dB"),knob("高频",-12,12,6,"dB"),gap(),showNoise?noise(16,"输入降噪"):null,gap(),showNoise?noise(17,"输出降噪"):null)),null,
   box(stack(title("动态处理 · 变声后"),line(),row("* 8 * 8 *",flag("噪声门",7),null,flag("压缩",9),null,flag("限幅",12)),gap(),knob("门限",-80,-15,8,"dB"),knob("压缩阈值",-48,-3,10,"dB"),knob("压缩比",1,12,11,"×"),knob("限幅上限",-18,0,13,"dB"))));
 }
 F routingPane(){
  var hp=combo(heads,head,x=>{leavePreview();head=x;sync();});hp.IsEnabled=!running&&routed;
  var soloBtn=btn(solo?"结束独听":"效果独听",()=>{solo=!solo;listening=solo;raw=false;apply();render();},solo?"selected":"");soloBtn.IsEnabled=running&&head!=null;
  return row("* 14 *",deviceBox(false),null,box(stack(row("* 128",title("监听路由"),soloBtn),gap(),hp,gap(),
   T(running?"使用中   "+mic+"  →  "+(routed?dest.ToString():"仅本机"):"停止后可修改设备，下次启动时生效",14,"sub"),gap(),
   T("独听只影响耳机，原声对比不会送到虚拟麦克风。",14,"sub"))));
 }
 F advancedPane(){
  var m=mix;var k=m.k;
  var backendChoices=new[]{"自动选择","CPU","DirectML · NVIDIA"};
  var sizes=new[]{"自动","90 ms","110 ms","140 ms"};
  var hw=stack(T("设备与推理 · 下次启动生效，运行中请先停止",16,"ink",true),gap(),
   T("WASAPI · 内部 48 kHz 单声道 · 采集请求周期 5 ms",14,"sub"),
   knob("输出预填充",2,10,23,"块",false,true),
   aiMode?knob("额外缓冲",0,200,25,"ms",false,true):null,
   aiMode?knob("CPU 线程",1,12,19,"个",false,true):null,
   refMode?knob("流推理步数",1,3,24,"步",false,true):null,
   aiMode&&!refMode?row("114 * 14 96 *",T("计算后端"),combo(backendChoices,backendChoices[(int)k[18]],x=>k[18]=Array.IndexOf(backendChoices,x)),null,T("GPU 分块"),combo(sizes,m.chunk==0?"自动":m.chunk+" ms",x=>m.chunk=x=="自动"?0:int.Parse(x.Split(' ')[0]))):null);
  hw.IsEnabled=!running;
  return box(stack(hw,aiMode&&!refMode?stack(line(),dial("交叉淡化",m.blend,10,20,20,"ms",x=>{m.blend=x;syncMix();},false,true),knob("有效上下文",250,605,20,"ms",false,true),T("图输入固定 605 ms，左侧超出有效范围补零。CPU 固定 140 ms 分块。",14,"sub")):null));
 }
 void pickIndex(){pickIndexFor(mix);}
 void pickIndexFor(Mix target){
  var d=new Microsoft.Win32.OpenFileDialog{Filter="ContentVec 原始矩阵 768 × float32|*.f32"};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地索引";return;}
  var n=new FileInfo(d.FileName).Length;
  if(n<=0||n%3072!=0||n>4096*3072){error="需 1–4096 个 768 维向量";return;}
  target.index=d.FileName;save();render();
 }
 F parameterPane(){
  var m=mix;var k=m.k;
  var file=btn("选索引",pickIndex);var clear=btn("移除",()=>{m.index="";save();render();});file.IsEnabled=clear.IsEnabled=!running;
  var right=aiMode?box(stack(title(refMode?"参考音色 · 手调":"RVC · 常用参数"),gap(),
   refMode?(F)T("声纹控制音色，不提供独立基频或检索。",15,"sub"):row("114 *",T("音高算法"),combo(new[]{"PM","YIN"},k[21]>0?"YIN":"PM",v=>{k[21]=v=="YIN"?1:0;syncMix();})),
   refMode?null:dial("半音",m.pitch,-24,24,4,"半音",x=>{m.pitch=x;syncMix();}),
   refMode?null:dial("静音门限",m.gate,-80,-20,-54,"dB",x=>{m.gate=x;syncMix();}),
   knob("共振峰后处理",-8,8,14,"半音"),knob("响度跟随",0,100,15,"%"),knob("后级增益",-18,12,2,"dB"),
   refMode?null:stack(line(),row("* 100 8 78",T(string.IsNullOrEmpty(m.index)?"可选 .f32 索引 · 重开生效":Path.GetFileName(m.index),14,"sub"),file,null,clear),
   string.IsNullOrEmpty(m.index)?null:knob("检索比例",0,100,22,"%")))):deviceBox(false);
  return stack(row("* 14 *",effects(),null,right),gap(),
   box(stack(row("160 14 * 176",btn(expanded?"收起高级项":"展开高级项",()=>{expanded=!expanded;render();}),null,T("参数作用于实时变声和下次渲染，文件试听只进耳机。",15,"sub"),btn("EQ / 动态 / 降噪",()=>{tab=1;render();},"accent")),
   expanded?stack(gap(),advancedPane()):null)),gap(),comparison());
 }
}
