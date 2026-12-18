using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 TextBlock moduleState,moduleRoute;
 Button moduleSend;
 int maskTab=8;
 bool isRvc{get{return aiMode&&!refMode;}}
 void updateModule(){
  if(moduleState==null)return;
  moduleState.Text=engineInfo()+(running&&aiMode&&metrics[6]>=0?" · 曾欠载":"");updateReaders();
  moduleRoute.Text=routeText();moduleRoute.ToolTip=moduleRoute.Text;
  moduleSend.IsEnabled=running&&hasSend()&&(!aiMode||phase==3)&&!externalRvcActive;
 }
 F wrapNote(string message,string key="sub"){
  var t=T(message,14,key);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;return t;
 }
 F liveControls(){
  moduleState=T("",15,"primary",true);moduleRoute=T("",14,"sub");
  bool specific=page==5||page==6&&(maskTab==0||maskTab==1||maskTab==3);
  bool wantAi=page==5||maskTab!=1,wantRef=page==6&&maskTab==3;
  string requested=specific?(wantRef?"MeanVC2":wantAi?"RVC":"DSP"):kind;
  var run=btn(running?"停止 "+kind:needScan?"重新检测":"启动 "+requested,()=>{
   if(specific&&!running&&!needScan){selectEngine(wantAi,wantRef);if(aiMode!=wantAi||refMode!=wantRef)return;}
   toggle();
  },"main");
  run.IsEnabled=!externalRvcActive;
  moduleSend=btn(sendMuted?"开启外发":"关闭外发",sendSwitch,"accent");
  if(page==6&&maskTab==3){
   var controls=new WrapPanel();
   foreach(var control in new F[]{btn("实时变声",()=>navigateSection084(0,1)),moduleSend,listenButton(),btn("送麦检查",()=>navigateSection084(3,1)),btn("调音台",()=>go(4))})
    controls.Children.Add(pad(control,0,4,6,0));
   return box(stack(moduleState,moduleRoute,controls,running&&refMode?quickTake(true):null),"card",12);
  }
  return box(row("* 10 154 8 118 8 118 8 130 8 116",stack(moduleState,moduleRoute),null,
    run,null,moduleSend,null,listenButton(),null,btn("送麦检查",()=>{navigateSection084(3,1);}),null,btn("调音台",()=>go(4))),"card",12);
 }
 F selectionBar(bool useAI,bool reference,string caption){
  bool selected=useAI==aiMode&&reference==refMode;
  var switcher=btn(selected?"当前引擎":"切换到 "+caption,()=>selectEngine(useAI,reference),"main");
  switcher.IsEnabled=!selected&&!externalRvcActive;
  F presets;
  if(!selected)presets=wrapNote("当前为 "+kind+"。切换引擎后可载入和保存预设，切页不会切换引擎。");
  else if(reference)presets=combo(conf.refs.Keys.Concat(new[]{conf.refName}).Distinct(),conf.refName,x=>{if(conf.refs.ContainsKey(x))selectReference(x);});
  else if(useAI)presets=combo(new[]{"默认音色"}.Concat(conf.voices.Keys).Concat(new[]{conf.aiName}).Distinct(),conf.aiName,x=>{if(x=="默认音色"||conf.voices.ContainsKey(x))voice(x);});
  else presets=combo(defaults.Keys.Concat(conf.presets.Keys).Concat(new[]{conf.selected}).Distinct(),conf.selected,x=>{if(defaults.ContainsKey(x)||conf.presets.ContainsKey(x))choose(x);});
  var actions=row("116 8 116 8 80 8 80",btn("另存预设",storePreset),null,btn("恢复默认",resetBench),null,btn("导入",()=>exchange(false)),null,btn("导出",()=>exchange(true)));
  actions.IsEnabled=selected;
  return box(row("158 14 * 16 416",switcher,null,presets,null,actions),"card",12);
 }
 void chooseModel(){
  using(var picker=new System.Windows.Forms.FolderBrowserDialog{SelectedPath=modelDir,Description="本地 RVC v2 目录 · content.onnx 和 voice.onnx"}){
   if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   if(!localFolder(picker.SelectedPath)||(error=missing(picker.SelectedPath,rvcModels))!=""){error="请选择本地兼容目录，需 content.onnx 和 voice.onnx";return;}
   error="";attachVoice(new DirectoryInfo(picker.SelectedPath).Name,picker.SelectedPath);
  }
 }
 F rvcFiles(){
  var m=conf.ai;
  var path=T(modelDir,14,"sub");path.ToolTip=path.Text;
  var ix=T(string.IsNullOrEmpty(m.index)?"未选择 · 可选 768 维 .f32":m.index,14,"sub");ix.ToolTip=ix.Text;
  var choose=stack(row("96 * 8 126 8 84",T("模型目录"),path,null,btn("导入模型",chooseModel),null,btn("内置",()=>{conf.ai.dir=conf.modelDir="";conf.aiName="默认音色";m.index="";save();render();})),
   gap(5),row("96 * 8 126 8 84",T("检索索引"),ix,null,btn("选择索引",()=>pickIndexFor(m)),null,btn("移除",()=>{m.index="";save();render();})));
  choose.IsEnabled=!running&&!externalRvcActive;
  return box(stack(row("160 *",title("模型与索引"),T("RVC v2 · 40 kHz ONNX   /   .pth 与 .index 经本地转换，下次启动生效",14,"sub")),gap(8),importBar(),gap(),choose,line(),profilePanel()),"card",14);
 }
 F rvcControls(){
  var m=conf.ai;var k=m.k;
  Action touch=()=>{if(isRvc)syncMix();};
  Func<int,string,int,int,string,F> param=(i,s,l,h,u)=>dial(s,k[i],l,h,new Mix().k[i],u,x=>{k[i]=x;touch();},false,i==19||i==20||i==23||i==25);
  var left=box(stack(title("常规设置"),line(),
   dial("静音门限",m.gate,-80,-20,-54,"dB",x=>{m.gate=x;touch();}),
   dial("音高偏移",m.pitch,-24,24,4,"半音",x=>{m.pitch=x;touch();}),
   param(14,"共振峰后处理",-8,8,"半音"),
   string.IsNullOrEmpty(m.index)?pad(T("检索比例   ·   选取索引后可调",14,"sub"),0,6,0,6):param(22,"检索比例",0,100,"%"),
   param(15,"响度跟随",0,100,"%"),param(2,"音量增益",-18,12,"dB"),gap(8),
   row("114 * 8 *",T("音高算法"),btn("PM",()=>{k[21]=0;touch();render();},k[21]==0?"selected":""),null,btn("YIN",()=>{k[21]=1;touch();render();},k[21]==1?"selected":""))));
  var modes=new[]{"自动选择","CPU","DirectML · NVIDIA"};
  var sizes=new[]{"自动 90 ms","90 ms","110 ms","140 ms"};
  var chunk=combo(sizes,m.chunk==0?sizes[0]:m.chunk+" ms",x=>{m.chunk=x==sizes[0]?0:int.Parse(x.Split(' ')[0]);save();});
  chunk.IsEnabled=k[18]!=1;
  var reload=stack(row("114 * 8 82 *",T("推理后端"),combo(modes,modes[(int)k[18]],x=>{k[18]=Array.IndexOf(modes,x);save();render();}),null,T("GPU 分块",14),chunk),
   param(19,"CPU 线程",1,12,"个"),param(23,"输出预填充",2,10,"块"),param(25,"额外缓冲",0,200,"ms"));
  reload.IsEnabled=!running;
  var right=box(stack(title("性能设置"),line(),reload,T("以上下次启动生效 · CPU 分块固定 140 ms",14,"sub"),line(),
   dial("交叉淡化",m.blend,10,20,20,"ms",x=>{m.blend=x;touch();},false,true),
   param(20,"有效上下文",250,605,"ms"),wrapNote("ONNX 输入窗为 605 ms，超出所选范围的历史帧补零。")));
  return stack(row("* 12 *",left,null,right),gap(10),box(row("* 18 *",noiseFor(m,16,"输入降噪"),null,noiseFor(m,17,"输出降噪")),"card",12));
 }
 F rvcPage(){
  var ex=btn(board.exclusive?"外发优先独占":"外发共享",()=>{board.exclusive=!board.exclusive;save();render();});
  var cap=btn(board.micExclusive?"麦克风独占":"麦克风共享",()=>{board.micExclusive=!board.micExclusive;save();render();});
  ex.IsEnabled=cap.IsEnabled=!running&&!externalRvcActive;
  var dev=box(stack(row("* 132 8 145",title("音频设备"),cap,null,ex),line(),wrapNote("WASAPI  ·  48 kHz 固定混音，设备格式自动转换。更改下次启动生效。麦克风独占失败时不自动切换。"),gap(),btn("监听与发布设备",()=>go(1))));
  return stack(selectionBar(true,false,"RVC"),gap(),quickTake(false),gap(10),rvcFiles(),gap(10),row("* 12 *",deviceBox(false),null,dev),gap(10),rvcControls(),gap(),processorsForRvc(),gap(10),liveControls());
 }
 F wavePanel(){
  if(referenceClip==null)return wrapNote("拖入本人或已获授权的 M4A / WAV / MP3 / FLAC。选择 2–15 秒干净的单人录音。");
  double len=referenceClip.Length;
  var g=new DrawingGroup();
  using(var dc=g.Open()){
   dc.DrawRectangle(color("field"),null,new Rect(0,0,600,64));
   dc.DrawRectangle(color("tint"),null,new Rect(600*a/len,0,600*(b-a)/len,64));
   var pen=new Pen(color("primary"),1);
   for(int i=0;i<600;i++){
    float top=0;for(int j=(int)(i*len/600);j<(int)((i+1)*len/600);j++)top=Math.Max(top,Math.Abs(referenceClip[j]));
    double h=Math.Min(31,top*65+.5);dc.DrawLine(pen,new Point(i,32-h),new Point(i,32+h));
   }
  }
  var wave=new Image{Source=new DrawingImage(g),Height=65,Stretch=Stretch.Fill,Cursor=Cursors.Cross,ToolTip="按住左键框选，松开重新分析"};
  int start=0;
  Func<int> pos=()=>Math.Max(0,Math.Min((int)len,(int)(Mouse.GetPosition(wave).X*len/Math.Max(1,wave.ActualWidth))));
  wave.MouseLeftButtonDown+=delegate{if(!running){start=pos();wave.CaptureMouse();}};
  wave.MouseLeftButtonUp+=delegate{
   if(!wave.IsMouseCaptured)return;
   int end=pos();wave.ReleaseMouseCapture();if(running)return;
   if(Math.Abs(start-end)<2*clipRate){error="请框选至少两秒";return;}
   sameSpeech=false;promptText="";a=Math.Min(start,end);b=Math.Min(Math.Max(start,end),a+15*clipRate);refData=null;
   clipAction("正在分析选区…",inspect,delegate{});
  };
  return wave;
 }
 void acceptClip(F area,bool reference){
  area.AllowDrop=true;
  area.PreviewDragOver+=(s,e)=>{e.Effects=!running&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  area.Drop+=(s,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null&&files.Length==1)readLocalClip(reference,files[0],true);e.Handled=true;};
 }
 F cloneColumns(F left,F right){
  var layout=row("* 14 *",left,null,right);
  layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  layout.SizeChanged+=delegate{
   bool narrow=layout.ActualWidth<890;
   Grid.SetColumnSpan(left,narrow?3:1);
   Grid.SetColumn(right,narrow?0:2);Grid.SetColumnSpan(right,narrow?3:1);
   Grid.SetRow(right,narrow?1:0);right.Margin=new Thickness(0,narrow?12:0,0,0);
  };
  return layout;
 }
 void useClone(string name,bool live){
  if(running||externalRvcActive||clipBusy||takeButton!=null){error="请先停止变声或结束录音";return;}
  if(name!=null&&(!conf.refs.ContainsKey(name)||!validId(conf.refs[name]))){error="音色特征无效，请重新提取";return;}
  selectEngine(true,true);
  if(!refMode)return;
  if(name!=null)selectReference(name);
  if(!live||!validId(mix))return;
  sendMuted=true;error="请确认输出设备，再点击开始变声";
  navigateSection084(0,1);
 }
 string confirmedMonitor;
 void previewClone(Action play){
  if(head==null||head.cable||head.vm||!heads.Contains(head)||(routed&&dest.id==head.id)){
   error="请先在设备与路由中选择独立监听耳机";return;
  }
  if(confirmedMonitor!=head.id){
   if(MessageBox.Show(this,"当前监听设备为 "+head.name+"。请确认已连接耳机，且该设备未送入通话。继续试听？","确认耳机",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   confirmedMonitor=head.id;
  }
  play();
 }
 F matching(){
  bool idle=!running&&!externalRvcActive;
  bool ready=validId(conf.reference);
  bool active=ready&&refMode&&idle;
  var load=btn("导入音频文件",()=>importClip(true),"accent");
  load.IsEnabled=idle;
  var take=quickTake(true,1);take.ToolTip="按住录制 2–15 秒，松开后分析";
  var source=box(stack(T("01    提供声音",18,"ink",true),gap(),
   row("* 8 * 8 *",load,null,take,null,btn("默认音源",()=>{category=4;editCard=false;libraryTab(8);})),gap(8),wrapNote("可拖入 WAV、MP3、M4A 或 FLAC，建议选用 2–15 秒单人清晰录音。")));
  acceptClip(source,true);
  var play=btn("播放选段",()=>previewClone(()=>audition(selection(),"参考录音")));play.IsEnabled=idle&&referenceClip!=null;
  var make=btn("提取并创建音色",createVoice,"main");make.Height=44;make.IsEnabled=idle&&referenceClip!=null;
  var recording=box(stack(row("* 108",title("02    参考录音"),play),gap(),
   referenceClip==null?(F)box(stack(gap(14),T("等待导入或录制参考声音",16,"primary",true),gap(6),wrapNote("载入后在波形上拖动，框选需要复刻的片段。"),gap(14)),"field",15):
   stack(T(refFile+"   /   "+timeAt(referenceClip.Length)+" 秒",14,"sub"),gap(6),wavePanel(),gap(8),selectionPane(true)),
   gap(),make,gap(7),wrapNote("提取前需确认授权。本机只保存音色特征，不复制原录音。")));
  acceptClip(recording,true);
  var test=btn("导入试音",()=>importClip(false));test.IsEnabled=idle;
  var rawPlay=btn("A   原声试听",()=>previewClone(()=>audition(trialClip,"原声")));rawPlay.IsEnabled=idle&&trialClip!=null;
  var wet=btn("B   变声试听",()=>previewClone(renderTrial),"main");wet.IsEnabled=active&&trialClip!=null;
  var applyVoice=btn("用于实时变声",()=>useClone(null,true),"accent");applyVoice.IsEnabled=ready&&idle;
  var store=btn("另存预设",storePreset);store.IsEnabled=active;
  var clear=btn("清空录音",()=>{forgetClips();error="";render();});clear.IsEnabled=idle&&(referenceClip!=null||trialClip!=null);
  playingLabel=T(previewText(),13,"sub");playingLabel.ToolTip=playingLabel.Text;
  var current=box(stack(row("* Auto",T(ready?conf.refName:"尚未创建音色",18,"ink",true),
    T(!ready?"待提取":!refMode?"待载入":missingRef(false)==""?"MeanVC2 已就绪":"模型缺失",14,"primary",true)),gap(6),
    !idle?wrapNote("请先停止实时变声或关闭 RVC 原窗。","bad"):!ready?wrapNote("先导入或录制参考声音，再提取音色。"):!refMode?btn("载入当前音色",()=>useClone(null,false),"accent"):wrapNote("导入干声或录一句话，对比同一句话的转换效果。")),"tint",15);
  var trial=box(stack(row("* 102",title("03    转换效果"),clear),gap(),current,gap(),
   row("* 10 *",test,null,quickTake(false,2)),gap(8),
   T(trialClip==null?"试音需 1–15 秒，仅通过监听耳机播放":trialFile+"   /   "+timeAt(trialClip.Length)+" 秒",14,"sub"),gap(),
   row("* 8 * 8 80",rawPlay,null,wet,null,btn("停止",stopPreview)),gap(8),row("* 104",playingLabel,btn("选择耳机",()=>go(1))),line(),
   row("* 10 *",store,null,applyVoice),gap(7),wrapNote("切换后请确认输出设备，手动启动实时变声。")));
  acceptClip(trial,false);
  var saved=stack(row("* 110",title("我的复刻音色"),btn("＋ 新建音色",idle?(Action)(()=>importClip(true)):null,"accent")));
  if(conf.refs.Count==0){saved.Children.Add(gap());saved.Children.Add(wrapNote("创建后，音色会自动出现在这里。"));}
  foreach(var key in conf.refs.Keys){
   string name=key;
   var item=btn(T(name,15,refMode&&name==conf.refName?"primary":"ink"),()=>useClone(name,false),refMode&&name==conf.refName?"selected":"");
   item.ToolTip=name;
   var use=btn("用于实时变声",()=>useClone(name,true),"accent");
   item.IsEnabled=use.IsEnabled=idle&&validId(conf.refs[name]);
   saved.Children.Add(gap(7));saved.Children.Add(row("* 8 136",item,null,use));
  }
  var advanced=stack(gap(),refMode?(F)stack(knob("共振峰",-8,8,14,"半音",true),knob("增益 dB",-18,12,2,"dB",true),knob("跟随 %",0,100,15,"%",true),flag("三段 EQ",3),knob("低频 dB",-12,12,4,"dB",true),knob("中频 dB",-12,12,5,"dB",true),knob("高频 dB",-12,12,6,"dB",true),btn("恢复默认",resetBench)):btn("切换到 MeanVC2",()=>useClone(null,false)),gap(),btn("降噪与动态",()=>navigateSection084(3,1)));
  var presetTools=row("* 8 *",btn("导入预设",()=>exchange(false)),null,btn("导出预设",()=>exchange(true)));presetTools.IsEnabled=refMode&&idle;
  advanced.Children.Add(gap());advanced.Children.Add(presetTools);
  var tools=box(stack(row("* 8 *",btn("双向验证",()=>libraryTab(7)),null,btn("同段对比与参数建议",()=>navigateSection084(0,0))),gap(),
   new Expander{Header="高级参数与预设",Foreground=color("ink"),Content=advanced}),"card",14);
  return stack(wrapNote("无需训练，用本人或已获授权的录音创建音色"),gap(),
   !idle?btn("返回实时变声与设备控制",()=>navigateSection084(0,1),"accent"):null,
   cloneColumns(stack(source,gap(),recording,gap(),tools),stack(trial,gap(),box(saved))),gap(),refResources(),gap(),page==6?(F)new Expander{Header="混音与送麦",Foreground=color("ink"),Content=liveControls()}:btn("混音与送麦",()=>navigateSection084(3,1)));
 }
 F maskPage(){
  readers=null;
  if(maskTab>=8)return library();
  var nav=gap(0);
  F body;
  if(maskTab==7)return validationPage();
  if(maskTab==0)return rvcPage();
  else if(maskTab==1)body=stack(selectionBar(false,false,"DSP"),gap(),aiMode?wrapNote("切换到 DSP 后使用普通变声预设。"):row("* 12 *",effects(),null,deviceBox(false)));
  else if(maskTab==2)body=stack(deviceBox(true),gap(),processors(),gap(),wrapNote("直连 VB-CABLE 时通话应用选择 CABLE Output。发送使用变声后通道，麦克风干声仅供本地监听。"));
  else if(maskTab==3)return matching();
  else if(maskTab==4)return tuningPage();
  else if(maskTab==6)body=catalogPage();
  else body=stack(box(stack(title("本地音效与伴奏"),line(),sourceBox(4,null),gap(),sourceBox(3,null),gap(),wrapNote("启动后在调音台播放、重播或循环。要发送请分配 B 总线并确认外发。"),gap(),btn("混音与播放",()=>{boardView=0;go(4);},"accent"))));
  return stack(nav,gap(),liveControls(),gap(),body);
 }
 F processorsForRvc(){return isRvc?processors(false):wrapNote("选择 RVC 后可继续调节后期效果。");}
 float[] lastTrial;
 void saveTrial(){exportAudio(lastTrial);}
 void exportAudio(float[] lastTrial){
  if(lastTrial==null){error="请先转换试音";return;}
  var d=new Microsoft.Win32.SaveFileDialog{Filter="PCM WAV|*.wav",FileName="VoxMorph.wav"};
  if(d.ShowDialog(this)!=true)return;
  try{
   writeClip(d.FileName,lastTrial);error="已保存 WAV";
  }catch(Exception ex){error=ex.Message;}
 }
 static void writeClip(string dest,float[] lastTrial){
   using(var w=new BinaryWriter(File.Create(dest))){
    w.Write(0x46464952);w.Write(36+lastTrial.Length*2);w.Write(0x45564157);w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)1);
    w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write(lastTrial.Length*2);
    foreach(var x in lastTrial)w.Write((short)Math.Round(Math.Min(1,Math.Max(-1,x))*32767));
   }
 }
}
