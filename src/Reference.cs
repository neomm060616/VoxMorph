using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 const int clipRate=48000;
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int fileRate(string name);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int decodeFile(string name,[Out]float[] data,int count);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int embedVoice(string runtime,string dir,float[] samples,int n,[Out]float[] id);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int convertClip(float[] samples,int n,[Out]float[] output,float[] parameters,string runtime,string dir);
 [DllImport(dll)] static extern int playPreview(int device,float[] data,int count,float gain);
 [DllImport(dll,EntryPoint="stopPreview")] static extern void stopPreviewDevice();
 DateTime previewDeadline;

 // All sample positions refer to the same mono 48 kHz stream used by VoiceCore.
 float[] referenceClip,trialClip;
 string refFile="",trialFile="",playingClip="";
 int a,b,referenceRate,trialRate;
 Analysis refData,trialData;
 bool clipBusy;
 DispatcherTimer playbackPoll;
 TextBlock playingLabel;
 Action revertSuggestion;
 Mix suggestionMix;
 float[] suggestionValues;
 string suggestionKind;

 class Analysis {
  public double[] pitch,spectrum=new double[256];
  public double voiced,median,low,high,rms;
  public bool clipped,clear,noisy;
  public int jumps;
  public string pitchText {get{return clear?median.ToString("0")+" Hz   ·   P10–90   "+low.ToString("0")+"–"+high.ToString("0")+" Hz":"基频不稳定";}}
  public string dbText {get{return clear?rms.ToString("0.0")+" dBFS":"—";}}
  public string ratioText {get{return voiced.ToString("P0")+(clear?"":" · 低置信");}}

  // A Hann-windowed periodogram, averaged on voiced frames. This is a file
  // analysis view, never computed in the real-time audio callback.
  static void spectrumFrame(double[] x,double[] power,double[] re,double[] im) {
   int n=re.Length;
   for(int i=0,j=0;i<n;i++) {
    re[j]=i<x.Length?x[i]*(.5-.5*Math.Cos(2*Math.PI*i/(x.Length-1))):0;
    im[j]=0;
    int bit=n/2;
    while(bit>0&&(j&bit)!=0){j^=bit;bit>>=1;}
    j|=bit;
   }
   for(int half=1;half<n;half*=2){
    double wr=Math.Cos(Math.PI/half),wi=-Math.Sin(Math.PI/half);
    for(int start=0;start<n;start+=2*half) {
     double cr=1,ci=0;
     for(int k=start;k<start+half;k++){
      int l=k+half;
      double r=cr*re[l]-ci*im[l],v=ci*re[l]+cr*im[l];
      re[l]=re[k]-r;im[l]=im[k]-v;re[k]+=r;im[k]+=v;
      double next=cr*wr-ci*wi;ci=ci*wr+cr*wi;cr=next;
     }
    }
   }
   for(int j=0;j<power.Length;j++)power[j]+=re[j]*re[j]+im[j]*im[j];
  }
  // 40 ms windows every 20 ms. Score only periodic frames above the floor.
  // Never include silence or an unvoiced consonant as a zero-Hz observation.
  public static Analysis measure(float[] samples,int start,int end) {
   const int frame=480,step=960,rate=12000;
   int count=Math.Max(0,1+(end-start-frame*4)/step);
   var info=new Analysis{pitch=new double[count]};var levels=new double[count];
   var x=new double[frame];var correlation=new double[188];
   var re=new double[512];var im=new double[512];
   double peak=0,energy=0;int clipped=0;
   for(int i=start;i<end;i++){
    double abs=Math.Abs(samples[i]);peak=Math.Max(peak,abs);
    if(abs>=.999)clipped++;
   }
   info.clipped=clipped>(end-start)*.001;
   double floor=Math.Max(.0018,peak*.008);
   for(int f=0;f<count;f++){
    int pos=start+f*step;double mean=0,sum=0;
    for(int i=0;i<frame;i++,pos+=4){
     x[i]=.25*(samples[pos]+samples[pos+1]+samples[pos+2]+samples[pos+3]);mean+=x[i];
    }
    mean/=frame;
    for(int i=0;i<frame;i++){x[i]-=mean;sum+=x[i]*x[i];}
    levels[f]=sum/frame;
    if(sum<floor*floor*frame)continue;
    double left=sum,right=sum,best=0;
    for(int lag=1;lag<correlation.Length;lag++){
     left-=x[frame-lag]*x[frame-lag];right-=x[lag-1]*x[lag-1];
     if(lag<24)continue;
     double product=0;
     for(int i=0;i<frame-lag;i++)product+=x[i]*x[i+lag];
     correlation[lag]=product/Math.Sqrt(Math.Max(1e-18,left*right));
     best=Math.Max(best,correlation[lag]);
    }
    // First strong local maximum reduces harmonic octave errors.
    for(int lag=25;lag<correlation.Length-1;lag++) {
     double c=correlation[lag],prev=correlation[lag-1],next=correlation[lag+1];
     if(c<Math.Max(.60,.90*best)||c<=prev||c<next)continue;
     info.pitch[f]=rate/(lag+.5*(prev-next)/(prev-2*c+next));
     energy+=sum;
     spectrumFrame(x,info.spectrum,re,im);break;
    }
   }
   var voiced=info.pitch.Where(v=>v>0).OrderBy(v=>v).ToArray();
   int n=voiced.Length;
   info.voiced=(double)n/Math.Max(1,count);
   info.clear=n>=10&&info.voiced>=.10;
   if(info.clear){
    info.median=voiced[n/2];info.low=voiced[n/10];info.high=voiced[9*n/10];
    info.rms=10*Math.Log10(energy/(frame*n));
    Array.Sort(levels);info.noisy=levels[count/10]>energy/(frame*n)*.08;
    for(int j=1;j<count;j++)if(info.pitch[j]>0&&info.pitch[j-1]>0&&Math.Abs(Math.Log(info.pitch[j]/info.pitch[j-1]))>.47)info.jumps++;
   }
   return info;
  }
 }

 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int decodeM4a(string name,[Out]float[] samples,int count,out int hz);
 float[] decode(string path){int unused;return decode(path,out unused);}
 float[] decode(string path,out int hz){
  var data=new float[60*clipRate+1];
  int n;
  if(Path.GetExtension(path).Equals(".m4a",StringComparison.OrdinalIgnoreCase)){
   n=decodeM4a(path,data,data.Length,out hz);
   if(n<=0)throw new InvalidDataException("Windows 无法解码 M4A，请检查 AAC 编码或媒体功能包");
  }else{n=decodeFile(path,data,data.Length);hz=fileRate(path);}
  if(n<=0)throw new InvalidDataException("无法解码，请选择未损坏的 WAV、MP3 或 FLAC");
  if(n==data.Length)throw new InvalidDataException("请先将文件剪至 60 秒以内");
  Array.Resize(ref data,n);return data;
 }
 void inspect(){refData=Analysis.measure(referenceClip,a,b);}
 float[] selection(){
  var data=new float[b-a];Array.Copy(referenceClip,a,data,0,data.Length);return data;
 }
 void stopPreview(){
  if(playbackPoll!=null)playbackPoll.Stop();
  stopPreviewDevice();playingClip="";
  if(playingLabel!=null)playingLabel.Text=previewText();
 }
 void leavePreview(){stopPreview();playingLabel=null;}
 void forgetClips(){
  leavePreview();forgetValidation();lastTrial=null;referenceClip=trialClip=null;refData=trialData=null;
  a=b=referenceRate=trialRate=0;refFile=trialFile="";
  revertSuggestion=null;suggestionMix=null;suggestionValues=null;
 }
 string previewText(){
  if(head==null||head.cable||!heads.Contains(head))return "未选择监听设备，请在设备与路由中选择耳机";
  return (playingClip.Length==0?"仅本机试听":"正在试听 "+playingClip)+"   ·   "+head.name;
 }
 void audition(float[] clip,string label){
  stopPreview();
  if(running||externalRvcActive||clip==null||head==null||head.cable||!heads.Contains(head)||(routed&&dest.id==head.id)){
   error="请先停止实时变声，选择独立的监听耳机";return;
  }
  if(mix.ear<=-60){error="请在混音页调高耳返音量";return;}
  if(playPreview(head.index,clip,clip.Length,(float)Math.Pow(10,mix.ear/20))==0){
   error="监听设备不可用，请检查占用或重新检测";return;
  }
  error="";playingClip=label;
  if(playingLabel!=null)playingLabel.Text=previewText();
  previewDeadline=DateTime.UtcNow.AddSeconds((double)clip.Length/clipRate+.2);
  startPreviewTimer();
 }
 void startPreviewTimer(){
  if(playbackPoll==null){
   playbackPoll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
   playbackPoll.Tick+=delegate{if(DateTime.UtcNow>=previewDeadline)stopPreview();};
  }
  playbackPoll.Start();
 }
 // Snapshot controls before dispatch. Prevent edits, starts and additional
 // conversions until the isolated one-shot native operation returns.
 async void clipAction(string message,Action background,Action complete){
  if(clipBusy||running||externalRvcActive){error="请先停止实时变声";return;}
  stopPreview();clipBusy=true;IsEnabled=false;error=message;
  try{
   await Task.Run(background);
   error="";clipBusy=false;complete();
  }catch(InvalidDataException e){error=e.Message;}
   catch(EntryPointNotFoundException){error="音频组件版本不符，请检查 VoiceCore.dll";}
   catch(Exception){error="本地处理失败，请检查文件权限和模型版本";}
  finally{clipBusy=false;IsEnabled=true;render();}
 }
 void importClip(bool reference){
  if(running||clipBusy)return;
  stopPreview();
  var dialog=new Microsoft.Win32.OpenFileDialog{Title=reference?"选择本人或已获授权的参考录音":"选择未经变声的试音录音",Filter="本地音频|*.m4a;*.wav;*.mp3;*.flac"};
  if(dialog.ShowDialog(this)!=true)return;
  readLocalClip(reference,dialog.FileName);
 }
 void readLocalClip(bool reference,string path){
  if(running||clipBusy||externalRvcActive)return;
  if(!File.Exists(path)||!new[]{".m4a",".wav",".mp3",".flac"}.Contains(Path.GetExtension(path).ToLowerInvariant())){error="请选择本地录音";return;}
  if(!localFolder(Path.GetDirectoryName(path))){error="请先将录音存放在本机磁盘";return;}
  int hz=0,end=0;float[] samples=null;Analysis data=null;
  clipAction("正在解码并分析有声片段…",delegate{
   samples=decode(path,out hz);
   if(samples.Length<clipRate*(reference?2:1))throw new InvalidDataException(reference?"参考录音至少需要 2 秒":"试音至少需要 1 秒");
   if(!reference&&samples.Length>clipRate*15)throw new InvalidDataException("试音请使用 1 到 15 秒的干声文件");
   end=Math.Min(samples.Length,clipRate*15);
   data=Analysis.measure(samples,0,end);
  },delegate{
   if(reference){
    referenceClip=samples;referenceRate=hz;refPath=path;promptText="";refFile=Path.GetFileName(path);
    a=0;b=end;refData=data;
   }else{
    lastTrial=null;trialClip=samples;trialRate=hz;trialFile=Path.GetFileName(path);trialData=data;
   }
   if(!data.clear)error="未检测到足够清晰的人声，请换一段安静环境下的连续说话录音";
  });
 }

 void createVoice(){
  if(running||clipBusy)return;
  if(refData==null||!refData.clear){error="请重新分析并选择一段清晰的人声";return;}
  string missing=missingRef(true);
  if(!string.IsNullOrEmpty(missing)){error=missing;return;}
  if(MessageBox.Show(this,"请确认录音来自本人，或已取得说话人的授权。\n将提取音色特征并保存为本机当前音色，原录音不会复制。继续吗？","创建参考音色",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  var samples=selection();var id=new float[256];
  string runtime=Path.Combine(rootDir,"onnxruntime.dll"),models=refDir;
  clipAction("正在本机提取音色…",delegate{
   if(embedVoice(runtime,models,samples,samples.Length,id)==0||!validId(new Mix{id=id}))
    throw new InvalidDataException("音色提取失败，请检查 speaker.onnx 版本与运行库");
  },delegate{
   var next=cloneMix(conf.reference);
   next.id=id;conf.reference=next;
   string name="新建音色";int index=1;
   while(conf.refs.ContainsKey(name))name="新建音色 "+(++index);
   conf.refName=name;conf.refs[name]=cloneMix(next);
   if(!refMode&&!externalRvcActive)selectEngine(true,true);
   error="已提取音色，点击另存预设可为它命名";
   save();
  });
 }
 void renderTrial(){
  if(running||clipBusy||trialClip==null)return;
  if(head==null||head.cable||!heads.Contains(head)){error="请在设备与路由中选择监听耳机";return;}
  if(refMode){
   if(!validId(mix)){error="请先提取或载入参考音色";return;}
   string missing=missingRef(false);
   if(!string.IsNullOrEmpty(missing)){error=missing;return;}
  }
  if((error=missingEngine())!="")return;
  if(mix.k[0]!=0||mix.k[1]!=0||mix.input<=-60||mix.ear<=-60){error="请先解除输入、变声后或耳返静音";return;}
  syncMix();
  string dir=refMode?refDir:aiMode?modelDir:null;
  string runtime=Path.Combine(rootDir,"onnxruntime.dll"),label=kind+" 转换结果";
  float[] parameters=args,input=trialClip,output=new float[trialClip.Length];
  clipAction("正在按当前参数转换试音…",delegate{
   if(convertClip(input,input.Length,output,parameters,runtime,dir)==0||output.Any(v=>float.IsNaN(v)||float.IsInfinity(v)))
    throw new InvalidDataException("试音转换失败，请检查模型、运行库和计算后端");
   if(!output.Any(v=>Math.Abs(v)>.0001))throw new InvalidDataException("转换结果近乎静音，请检查输入增益与噪声门");
  },()=>{lastTrial=output;audition(output,label);});
 }

 static string timeAt(int position){return ((double)position/clipRate).ToString("0.00");}
 string rangeText(){return timeAt(a)+"–"+timeAt(b)+" 秒";}
 string fileInfo(string name,int rate,float[] clip){
  return name+"   ·   "+(rate>0?rate.ToString()+" Hz":"原采样率未知")+"   ·   "+timeAt(clip.Length)+" 秒";
 }
 // Draw in data coordinates. A missing pitch observation breaks the curve.
 F traceView(double[] values,bool spectrum){
  var drawing=new DrawingGroup();
  var gridPen=new Pen(color("line"),1);
  var curve=new Pen(color(spectrum?"ok":"primary"),2);
  double max=spectrum?Math.Max(1e-15,values.Max()):1;
  using(var dc=drawing.Open()){
   dc.DrawRectangle(color("field"),null,new Rect(0,0,480,76));
   for(int i=1;i<4;i++)dc.DrawLine(gridPen,new Point(0,i*19),new Point(480,i*19));
   Point? last=null;
   for(int i=0;i<values.Length;i++){
    if(!spectrum&&values[i]<=0){last=null;continue;}
    double fraction=spectrum?1+10*Math.Log10(Math.Max(1e-8,values[i]/max))/60:(values[i]-60)/420;
    var pnt=new Point(479.0*i/Math.Max(1,values.Length-1),74-72*Math.Min(1,Math.Max(0,fraction)));
    if(last.HasValue)dc.DrawLine(curve,last.Value,pnt);
    else dc.DrawEllipse(curve.Brush,null,pnt,1.4,1.4);
    last=pnt;
   }
  }
  drawing.Freeze();
  return new Image{Source=new DrawingImage(drawing),Stretch=Stretch.Fill,Height=76};
 }
 F summaryView(Analysis info){
  if(!info.clear)return box(T("人声不清晰，无法可靠估计基频或电平。请选连续说话的片段。",14,"bad"),"warn",10);
  return stack(info.noisy?wrapNote("弱声与人声音量差小，可能有持续底噪，建议换一段带短暂停顿的录音。","bad"):null,
   info.jumps>Math.Max(4,info.pitch.Length/15)?wrapNote("基频频繁跳变，请检查是否有多人混说、音乐或跟踪误差。","bad"):null,
   row("* *",T("估计有声占比   "+info.ratioText,15),T("有声帧 RMS   "+info.dbText,15)),gap(7),
   row("* Auto",T("基频中位数   "+info.pitchText,15),T(info.clipped?"有削波风险":"",14,"bad")),gap(10),
   T("基频曲线   ·   60–480 Hz，横轴为所选时间",14,"sub"),gap(5),traceView(info.pitch,false),gap(9),
   T("有声平均频谱   ·   0–6 kHz，相对峰值 −60 至 0 dB",14,"sub"),gap(5),traceView(info.spectrum,true));
 }
 F selectionPane(){
  int end=referenceClip.Length;double duration=(double)end/clipRate;
  var startSlider=new Slider{Minimum=0,Maximum=duration-2,Value=(double)a/clipRate,SmallChange=.05,LargeChange=.5,IsMoveToPointEnabled=true};
  var endSlider=new Slider{Minimum=2,Maximum=duration,Value=(double)b/clipRate,SmallChange=.05,LargeChange=.5,IsMoveToPointEnabled=true};
  var span=T(rangeText()+"   ·   共 "+timeAt(b-a)+" 秒",15,"primary",true);
  var startText=T(timeAt(a)+" s",14,"sub");var endText=T(timeAt(b)+" s",14,"sub");
  var report=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=refData==null?T("所选区间已变更，请重新分析。",15,"bad"):summaryView(refData)};
  bool changing=false;
  Action<bool> move=delegate(bool first){
   if(changing)return;
   changing=true;
   if(first){
    a=Math.Min(end-2*clipRate,(int)Math.Round(startSlider.Value*clipRate));
    b=Math.Min(a+15*clipRate,Math.Max(a+2*clipRate,b));endSlider.Value=(double)b/clipRate;
   }else{
    b=Math.Min(end,(int)Math.Round(endSlider.Value*clipRate));
    a=Math.Max(b-15*clipRate,Math.Min(b-2*clipRate,a));startSlider.Value=(double)a/clipRate;
   }
   changing=false;
   if(playingClip!="")stopPreview();
   refData=null;
   span.Text=rangeText()+"   ·   共 "+timeAt(b-a)+" 秒";
   startText.Text=timeAt(a)+" s";endText.Text=timeAt(b)+" s";
   report.Content=T("所选区间已变更，请重新分析后提取音色或应用建议。",14,"bad");
   if(suggestLabel!=null)suggestLabel.Text="区间已修改，请重新分析。";
   if(applyButton!=null)applyButton.IsEnabled=false;
  };
  startSlider.ValueChanged+=delegate{move(true);};
  endSlider.ValueChanged+=delegate{move(false);};
  var analyze=btn("重新分析",()=>clipAction("正在分析所选区间…",inspect,delegate{
   if(!refData.clear)error="未检测到清晰人声，请更换区间";
  }),"accent");
  startSlider.IsEnabled=endSlider.IsEnabled=analyze.IsEnabled=!running;
  return stack(row("* 120",span,analyze),gap(7),row("54 * 12 72",T("起点",14),startSlider,null,startText),
   row("54 * 12 72",T("终点",14),endSlider,null,endText),line(),report);
 }

 static float suggested(double value){return (float)Math.Round(Math.Max(-6,Math.Min(6,value)),1);}
 TextBlock suggestLabel;
 Button applyButton;
 F tuningAdvice(){
  bool ready=refData!=null&&trialData!=null&&refData.clear&&trialData.clear;
  float pitch=ready?suggested(12*Math.Log(refData.median/trialData.median,2)):0;
  float gain=ready?suggested(refData.rms-trialData.rms):0;
  string advice=ready?(refMode?"":"移调 "+pitch.ToString("+0.0;-0.0;0.0")+" 半音    ")+
   "后级增益 "+gain.ToString("+0.0;-0.0;0.0")+" dB":"导入参考录音与干声试音后可计算建议。";
  suggestLabel=T(advice,15,ready?"primary":"sub",true);
  applyButton=btn("应用建议",delegate{
   if(running||refData==null||trialData==null)return;
   var m=mix;var values=val;bool isAI=aiMode,isRef=refMode;
   float previousPitch=isAI?m.pitch:values[0],previousGain=m.k[2];
   suggestionMix=m;suggestionValues=values;suggestionKind=kind;
   revertSuggestion=delegate{
    if(!isRef){if(isAI)m.pitch=previousPitch;else values[0]=previousPitch;}
    m.k[2]=previousGain;
   };
   if(!isRef){if(isAI)m.pitch=pitch;else values[0]=pitch;}
   m.k[2]=gain;
   apply();save();render();
  },"accent");
  applyButton.IsEnabled=ready&&!running;
  var undo=btn("撤回",delegate{revertSuggestion();revertSuggestion=null;apply();save();render();});
  undo.IsEnabled=!running&&revertSuggestion!=null&&suggestionMix==mix&&suggestionKind==kind&&(aiMode||suggestionValues==val);
  return stack(T(kind+"   ·   建议起点",16,"ink",true),gap(7),suggestLabel,gap(6),
   T(refMode?"根据有声帧 RMS 差调整，音色由已提取的特征控制。":"根据有声帧基频中位数和 RMS 差估计，各限 ±6。",14,"sub"),
   ready?pad(T("参考 "+rangeText()+"   /   试音 0–"+timeAt(trialClip.Length)+" 秒",14,"sub"),0,6):null,
   gap(10),row("* 10 105",applyButton,null,undo));
 }

 F comparison(){
  playingLabel=T(previewText(),14,"sub");
  var load=btn("导入试音",()=>importClip(false),"accent");
  var refPlay=btn("试听参考",()=>audition(selection(),"参考录音"));
  var rawPlay=btn("试听干声",()=>audition(trialClip,"干声试音"));
  var convert=btn("转换并试听",renderTrial,"main");
  var clear=btn("清空录音",delegate{forgetClips();error="";render();});
  clear.IsEnabled=referenceClip!=null||trialClip!=null;
  bool enabled=!running&&!externalRvcActive;
  refPlay.IsEnabled=enabled&&referenceClip!=null;
  rawPlay.IsEnabled=convert.IsEnabled=enabled&&trialClip!=null;
  load.IsEnabled=enabled;
  return box(stack(
   row("* 108 8 108",title("试音对比"),load,null,clear),gap(7),playingLabel,gap(7),
   T(trialClip==null?"导入 1–15 秒未经变声的录音，按当前参数试听。文件不送入虚拟麦克风。":
     fileInfo(trialFile,trialRate,trialClip)+"   ·   干声 "+(trialData.clear?trialData.median.ToString("0")+" Hz   /   "+trialData.dbText:"基频不稳定"),14,"sub"),
   gap(11),row("* 10 * 10 * 10 *",refPlay,null,rawPlay,null,convert,null,btn("停止试听",stopPreview)),
   enabled?null:pad(T("请先停止实时变声或关闭 RVC 原窗，再使用文件试听。",14,"bad"),0,10)));
 }
 F referencePane(){
  var load=btn("导入参考",()=>importClip(true),"accent");
  var make=btn("提取并使用音色",createVoice,"main");
  var store=btn("另存预设",storePreset);
  load.IsEnabled=!running&&!externalRvcActive;
  make.IsEnabled=load.IsEnabled&&referenceClip!=null;
  store.IsEnabled=refMode&&validId(mix);
  bool missingFiles=missingRef(true)!="";
  var left=box(stack(row("* 125",title("参考录音"),load),gap(10),
   T("选择本人或已获授权的录音，截取 2–15 秒清晰独白。",15,"sub"),
   referenceClip==null?stack(gap(14),box(stack(T("支持 M4A、WAV、MP3、FLAC，文件最长 60 秒。",15),
    gap(7),T("导入后可拖动起点和终点，查看基频与频谱。",14,"sub")),"tint",14)):
    stack(gap(9),T(fileInfo(refFile,referenceRate,referenceClip),14,"sub"),line(),selectionPane())));
  var voice=box(stack(row("150 *",title("MeanVC2"),T(validId(conf.reference)?"当前音色   ·   "+conf.refName:"尚未创建音色",15,"primary",true)),
   gap(9),T("提取后切换到参考模式。仅在本机保存特征，不复制录音。",14,"sub"),gap(12),
   row("* 10 138",make,null,store)));
  var right=stack(voice,gap(),comparison(),gap(),box(tuningAdvice()));
  acceptClip(left,true);acceptClip(right,false);
  var body=row("* 14 *",left,null,right);
  return missingFiles?stack(refResources(),gap(),body):stack(body,gap(),refResources());
 }
}

