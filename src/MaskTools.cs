using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using F=System.Windows.FrameworkElement;

partial class Config {
 public Dictionary<string,string> imports=new Dictionary<string,string>();
 public Dictionary<string,string> catalogs=new Dictionary<string,string>();
}
partial class MainWindow {
 [DllImport(dll)] static extern int takeStart(int dev);
 [DllImport(dll)] static extern int takeEnd([Out]float[] data,int size);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int readerPid(string id);
 [DllImport(dll)] static extern int wetBegin();
 [DllImport(dll)] static extern int wetEnd([Out]float[] data,int size);
 bool liveTake,draining;
 DispatcherTimer takeTimer;
 Button takeButton;
 TextBlock readers;
 DateTime nextReader;
 void updateReaders(){
  if(readers==null||DateTime.UtcNow<nextReader)return;
  nextReader=DateTime.UtcNow.AddSeconds(2);
  if(readback==null||!routed||viaMixer){readers.Text="识别录音应用需选择直连 CABLE Input";return;}
  int pid=readerPid(readback.id);
  string name="PID "+pid;
  if(pid>0)try{using(var proc=Process.GetProcessById(pid))name=proc.ProcessName;}catch{}
  readers.Text=pid==-2?"多个应用共用此输出，无法分别控制":pid<0?"无法枚举 CABLE Output 会话":pid==0?"未发现其他应用正在采集 CABLE Output":"正在采集 CABLE Output · "+name+"   /   对端未验证";
 }
 void finishTake(bool convert){
  if(takeButton==null)return;
  if(convert&&liveTake&&!draining){
   draining=true;takeTimer.Stop();takeButton.Content="等待尾音…";takeButton.ReleaseMouseCapture();
   takeTimer.Interval=TimeSpan.FromMilliseconds(600+(aiMode?mix.k[25]:0));takeTimer.Start();return;
  }
  takeTimer.Stop();var btn=takeButton;takeButton=null;draining=false;
  btn.ReleaseMouseCapture();btn.Content=captureSlot==1?"按住录制参考":"按住录一句";
  var samples=new float[clipRate*15];
  int n=liveTake?wetEnd(samples,samples.Length):takeEnd(samples,samples.Length);
  if(liveTake){
   liveTake=false;
   if(!convert||!running||!sendMuted||head==null||!heads.Contains(head))return;
   if(n<clipRate||!samples.Any(x=>Math.Abs(x)>.0001)){error="没有检测到变声输出，请等模型就绪后说话";return;}
   Array.Resize(ref samples,n);lastTrial=samples;
   if(playPreview(head.index,samples,n,(float)Math.Pow(10,mix.ear/20))==0){error="无法打开独立的监听设备";return;}
   playingClip="实时变声";previewDeadline=DateTime.UtcNow.AddSeconds((double)n/clipRate+.2);startPreviewTimer();return;
  }
  if(!convert)return;
  if(n<clipRate){error="请按住说话至少一秒";return;}
  Array.Resize(ref samples,n);
  if(captureSlot==1){
   if(n<2*clipRate){error="参考录音至少需要 2 秒";return;}
   forgetValidation();sameSpeech=false;reportAB=null;refOffset=a=0;b=n;
   referenceClip=samples;referenceRate=clipRate;refFile="麦克风参考录音";
   inspect();error=refData.clear?"":"请重新录制清晰的人声";render();return;
  }
  lastTrial=null;trialClip=samples;trialRate=clipRate;trialFile="麦克风试音";
  listenSource=0;sameSpeech=false;dryPath="";dryStart=0;trialData=Analysis.measure(samples,0,n);if(page==0||captureSlot==2){reportAB=null;render();}else renderTrial();
 }
 int captureSlot;
 F quickTake(bool reference,int slot=0){
  var hold=btn(slot==1?"按住录制参考":"按住录一句",delegate{},"accent");
  hold.IsEnabled=slot!=0?!running&&!externalRvcActive:(!running||sendMuted&&!listening)&&!externalRvcActive&&(page==0&&!running|| (reference?refMode:isRvc));
  hold.PreviewMouseLeftButtonDown+=(o,e)=>{
   e.Handled=true;
   if(takeButton!=null||clipBusy)return;
   if(running&&(listening||!sendMuted||phase!=3||muted)){error="请等待模型就绪，并关闭外发、监听和全局静音";return;}
   if(mic==null||head==null||head.cable||!heads.Contains(head)){error="请在设备与路由选择物理麦克风和耳机";return;}
   stopPreview();
   liveTake=running;
   if((liveTake?wetBegin():takeStart(mic.index))!=1){error="未能打开麦克风，请检查占用";return;}
   captureSlot=slot;takeButton=hold;
   if(!hold.CaptureMouse()){finishTake(false);return;}
   error="";hold.Content=slot!=0||page==0&&!running?"松开载入":"松开试听";
   takeTimer.Interval=TimeSpan.FromSeconds(liveTake?14:15);takeTimer.Start();
  };
  if(takeTimer==null){takeTimer=new DispatcherTimer();takeTimer.Tick+=delegate{finishTake(true);};}
  hold.PreviewMouseLeftButtonUp+=(o,e)=>{if(takeButton==hold){e.Handled=true;finishTake(true);}};
  hold.LostMouseCapture+=delegate{if(takeButton==hold&&!draining)finishTake(false);};
  readers=T("",14,"sub");nextReader=DateTime.MinValue;
  Func<int,string,Button> preset=(v,label)=>btn(label,()=>{conf.ai.pitch=v;if(isRvc)syncMix();save();render();},conf.ai.pitch==v?"selected":"");
  if(page==0||slot!=0)return hold;
  return box(stack(row("148 10 112 15 *",hold,null,btn("停止试听",stopPreview),null,wrapNote("切换到本页引擎，关闭外发与监听，按住说一句，松开仅在耳机试听。运行中直接录制变声后信号。")),
    gap(),readers,reference?null:gap(),reference?null:row("125 * 8 * 8 *",T("音高偏移"),preset(12,"男声 → 女声   +12"),null,preset(0,"同性别   0"),null,preset(-12,"女声 → 男声   −12"))),"card",12);
 }
 void attachVoice(string label,string dir){
  conf.modelDir=conf.ai.dir=dir;conf.ai.index="";
  string key=label;int i=1;while(conf.imports.ContainsKey(key)||key=="内置音色"||key=="自选目录")key=label+" "+(++i);conf.aiName=key;conf.imports[key]=dir;save();render();
 }
 void importOriginal(bool index){
  var file=new Microsoft.Win32.OpenFileDialog{Filter=index?"FAISS 索引|*.index":"RVC v2 · 40 kHz · 带 F0|*.pth"};
  if(file.ShowDialog(this)==true)convertOriginal(index,file.FileName);
 }
 void convertOriginal(bool index,string file,string display=null){
  if(!localFolder(Path.GetDirectoryName(file))||!File.Exists(file)){error="请选择本地文件";return;}
  string py=rvcPython(conf.rvcGuiRoot??"");
  if(!localFolder(conf.rvcGuiRoot)||!File.Exists(py)){
   error="需要本地 RVC Python 环境，在设备与路由指定 RVC 目录。内置音色和 ONNX 不需要 Python。";return;
  }
  if(new FileInfo(file).Length>(index?1024L:512L)*1024*1024){error="文件过大，请检查模型";return;}
  if(MessageBox.Show(this,"仅导入你信任且获授权的文件。将用本机环境转换，原文件保留。\n"+file+"\n"+py+
    (index?"\n索引将均匀提取最多 4096 个向量。请勿打开来源不明的 FAISS 文件。":"\n只支持 RVC v2 40 kHz 带 F0 的说话人 0。"),
    "本地格式转换",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  string dir=Path.Combine(home,"Imported",Guid.NewGuid().ToString("N"));
  string script=Path.Combine(rootDir,"import_voice.py");
  string result=Path.Combine(dir,index?"features.f32":"voice.onnx");
  clipAction("正在本地转换，首次导入需要加载 Python…",delegate{
   Directory.CreateDirectory(dir);
   var info=new ProcessStartInfo(py,"-I -B \""+script+"\" \""+file+"\" \""+dir+"\""){
    WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
   using(var p=Process.Start(info)){
    p.BeginErrorReadLine();
    if(!p.WaitForExit(180000)){p.Kill();throw new InvalidDataException("转换超过 180 秒，已中止");}
    if(p.ExitCode!=0||!File.Exists(result))throw new InvalidDataException(index?"需要 faiss-cpu 和可重建的 768 维 RVC v2 索引":"模型不兼容或本机缺少 torch / onnx / onnxruntime，请核对 v2、40 kHz、F0");
   }
   if(!index)File.Copy(Path.Combine(rootDir,"content.onnx"),Path.Combine(dir,"content.onnx"));
  },delegate{
   if(index){conf.ai.index=result;save();}
   else attachVoice(display??Path.GetFileNameWithoutExtension(file),dir);
   error="导入成功，启动 RVC 后生效";
  });
 }
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int profileVoice(string runtime,string dir,float[] samples,int count,int backend,[Out]float[] result);
 string measurement="";
 void measureVoice(){
  if(running||!isRvc){error="请先切换到 RVC 并停止实时变声";return;}
  if(trialClip==null){error="请按住录一句，或在文件变声中导入一条试音";return;}
  if((error=missingEngine())!="")return;
  syncMix();
  string path=modelDir,runtime=Path.Combine(rootDir,"onnxruntime.dll"),report="";
  int best=0;float fraction=1;float[] data=trialClip;
  clipAction("正在比较 CPU 与 DirectML 的 20 个稳态分块…",delegate{
   for(int engine=1;engine<=2;engine++){
    float[] v=new float[3];report+=engine==1?"CPU  ":"   /   DirectML  ";
    if(profileVoice(runtime,path,data,data.Length,engine,v)==0){report+="不可用";continue;}
    report+=v[0].ToString("F1")+" / "+v[1].ToString("F1")+" ms（块长 "+v[2]+" ms）";
    if(v[1]/v[2]<fraction){fraction=v[1]/v[2];best=engine;}
   }
  },delegate{
   measurement="上次推理 P50 / P95，非送麦延迟    "+report;
   if(best==0){error="没有可在分块时限内完成的后端，请检查模型或参数";return;}
   if(MessageBox.Show(this,measurement+"\n按 P95 占分块的比例，建议 "+(best==1?"CPU":"DirectML")+"。下次启动使用？","性能测试",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
    conf.ai.k[18]=best;save();
   }
  });
 }
 F profilePanel(){
  var run=btn("性能测试",measureVoice);
  var clear=btn("清除测速配置",()=>{measurement="";conf.ai.k[18]=0;save();render();});
  run.IsEnabled=clear.IsEnabled=!running&&isRvc;
  return row("116 8 138 14 *",run,null,clear,null,wrapNote(measurement==""?"切换至 RVC 后，使用一段干声试音比较推理后端。清除会恢复自动选择。":measurement));
 }
 F importBar(){
  var a=conf.imports;
  var current=a.Keys.FirstOrDefault(x=>a[x]==conf.modelDir)??"内置音色";
  var options=new[]{"内置音色"}.Concat(a.Keys).Distinct().ToList();
  if(current=="内置音色"&&!string.IsNullOrEmpty(conf.modelDir)){current="自选目录";options.Add(current);}
  var panel=row("96 * 10 155 8 160 8 116",T("本地音色"),combo(options,current,x=>{
   if(x=="自选目录")return;
   conf.ai.dir=conf.modelDir=x=="内置音色"?"":a[x];conf.aiName=x;conf.ai.index="";save();render();
  }),null,btn("导入 .pth",()=>importOriginal(false)),null,btn("导入 .index",()=>importOriginal(true)),null,btn("模型仓库",()=>{libraryTab(6);}));
  panel.IsEnabled=!running&&!externalRvcActive;return panel;
 }
}
