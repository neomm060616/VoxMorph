using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 class Comparison {
  public float[] before,after;
  public Analysis measured,proposed;
  public string key,source,why;
  public float pitch,gain,wasPitch,wasGain;
  public bool canPitch,canGain;
 }
 Comparison reportAB;
 bool sameSpeech,lockPitch,lockGain,showAnalysis,liveExpanded;
 void resetAB(){reportAB=null;sameSpeech=false;dryPath="";dryStart=refOffset=0;}
 static long modelStamp(string dir,string name){try{return File.GetLastWriteTimeUtc(Path.Combine(dir,name)).Ticks;}catch{return 0;}}
 string fingerprint(){
  return json.Serialize(new object[]{kind,modelDir,refDir,mix,args,trialClip==null?0:trialClip.GetHashCode(),
   referenceClip==null?0:referenceClip.GetHashCode(),a,b,sameSpeech,lockPitch,lockGain,
   modelStamp(modelDir,"voice.onnx"),modelStamp(modelDir,"content.onnx"),modelStamp(refDir,"dit_40ms.onnx"),modelStamp(refDir,"vocoder.onnx"),modelStamp(refDir,"content_80ms.onnx")});
 }
 void chooseLocal(string name){
  if(running||externalRvcActive||clipBusy||rec){error="请先停止实时引擎和录音";return;}
  var dir=Path.Combine(validationFolder("本地模型"),name);
  if((error=missing(dir,rvcModels))!="")return;
  selectEngine(true);if(!isRvc)return;
  conf.modelDir=conf.ai.dir=dir;conf.ai.index="";conf.aiName=name;if(!conf.imports.ContainsValue(dir)){
   string key=name;int i=2;while(conf.imports.ContainsKey(key))key=name+" "+i++;
   conf.imports[key]=dir;
  }
  apply();save();render();
 }
 float[] offline(float[] source,Mix settings,float[] parameters,string dir,bool reference){
  var output=new float[source.Length];
  configure(settings.k,reference?settings.id:null,dir==null||reference?null:settings.index);
  mixSettings(new[]{settings.input,settings.send,settings.ear,settings.pitch,settings.gate,settings.chunk,settings.blend},1);
  if(convertClip(source,source.Length,output,parameters,Path.Combine(rootDir,"onnxruntime.dll"),dir)==0)
   throw new InvalidDataException("文件转换失败，请检查所选模型、索引和计算后端");
  if(output.Any(x=>float.IsNaN(x)||float.IsInfinity(x))||!output.Any(x=>Math.Abs(x)>.0001))
   throw new InvalidDataException("结果无效或静音，请检查输入电平和静音开关");
  return output;
 }
 void compareNow(){
  if(trialClip==null){error="请导入或录制原声";return;}
  if((error=missingEngine())!="")return;
  if(refMode&&!validId(mix)){error="请先在参考音色面板提取或选择声纹";return;}
  var input=trialClip;var m=cloneMix(mix);var p=args;
  string dir=refMode?refDir:aiMode?modelDir:null;
  var r=new Comparison{key=fingerprint(),source=kind+" · "+(isRvc?modelDir:refMode?conf.refName:conf.selected)+" · "+trialFile+
   " "+timeAt(dryStart)+"–"+timeAt(dryStart+input.Length)+" s → "+(referenceClip==null?"无目标":refFile+" "+timeAt(refOffset+a)+"–"+timeAt(refOffset+b)+" s"),
   wasPitch=aiMode?m.pitch:p[0],wasGain=m.k[2]};
  r.pitch=r.wasPitch;r.gain=r.wasGain;
  var target=refData;
  clipAction("正在生成同段对比，参数暂不写入…",()=>{
   try{
    interruptRender(0);
    r.before=offline(input,m,p,dir,refMode);
    var z=r.measured=Analysis.measure(r.before,0,input.Length);
    if(target==null||!sameSpeech||!target.clear||!trialData.clear||!z.clear||target.clipped||trialData.clipped||target.noisy||trialData.noisy){
     r.why="依据不足 · 请确认同台词、相近录音条件和清晰选区。当前结果可独立试听。";return;
    }
    if(z.jumps>Math.Max(4,z.pitch.Length/15)){
     r.why="输出基频频繁跳变，先检查模型、音高算法与转换参数，再考虑后处理。";return;
    }
    r.why="目标 "+target.pitchText+" · "+target.dbText+"。依据输出与目标有声帧的基频中位数和 RMS 差值，每项最多调整 6。音高只作起点；若听到金属感，优先检查模型与音高算法。";
    if(!refMode&&!lockPitch){
     int limit=isRvc?24:12;
     r.pitch=Math.Max(-limit,Math.Min(limit,r.wasPitch+suggested(12*Math.Log(target.median/z.median,2))));
     r.canPitch=Math.Abs(r.pitch-r.wasPitch)>=.1f;
     if(r.canPitch){if(isRvc)m.pitch=r.pitch;else p[0]=r.pitch;}else r.pitch=r.wasPitch;
    }
    if(!lockGain){
     double headroom=-1-20*Math.Log10(r.before.Max(x=>Math.Abs(x)));
     r.gain=Math.Max(-18,Math.Min(12,r.wasGain+suggested(Math.Min(target.rms-z.rms,Math.Max(z.clipped?-6:0,headroom)))));
     r.canGain=Math.Abs(r.gain-r.wasGain)>=.1f;
     if(r.canGain)m.k[2]=r.gain;else r.gain=r.wasGain;
    }
    if(!r.canPitch&&!r.canGain){r.why+=" 当前无需调整或可用项已锁定。";return;}
    r.after=offline(input,m,p,dir,refMode);
    r.proposed=Analysis.measure(r.after,0,input.Length);
    if(!r.proposed.clear||r.proposed.clipped||r.proposed.jumps>Math.Max(4,r.proposed.pitch.Length/15)){
     r.why+=" 建议版存在不稳定或削波风险，已停止应用。";r.canPitch=r.canGain=false;
    }
   }finally{syncMix();}
  },()=>{reportAB=r;lastTrial=r.before;});
 }
 void commitAB(bool pitch,bool gain){
  var r=reportAB;
  if(r==null||r.after==null||r.key!=fingerprint()||running||externalRvcActive||clipBusy){error="配置或素材已变化，请重新对比";return;}
  if(pitch&&r.canPitch&&!lockPitch&&!refMode){if(isRvc)mix.pitch=r.pitch;else val[0]=r.pitch;}
  if(gain&&r.canGain&&!lockGain)mix.k[2]=r.gain;
  apply();save();render();
 }
 static float[] matched(float[] src,float[] other){
  if(other==null)return src;
  double ratio=Math.Min(1,Math.Sqrt(other.Sum(x=>(double)x*x)/Math.Max(1e-12,src.Sum(x=>(double)x*x))));
  return src.Select(x=>(float)(x*ratio)).ToArray();
 }
 F abView(){
  var r=reportAB;
  if(r==null)return wrapNote("未生成对比。可不选目标直接试音。后处理前独立输出暂不可用。");
  bool fresh=r.key==fingerprint()&&!running&&!externalRvcActive;
  var top=stack(wrapNote((fresh?"当前报告":"历史报告 · 重新转换后可应用")+"   /   "+r.source),gap(6),
   wrapNote("A  "+r.measured.pitchText+" · "+r.measured.dbText+(r.proposed==null?"":"     B  "+r.proposed.pitchText+" · "+r.proposed.dbText)),gap(6),wrapNote(r.why),gap(),
   row("* 8 * 8 * 8 * 8 *",btn("A  当前试听",()=>audition(matched(r.before,r.after),"A 当前")),null,
    btn("B  建议试听",r.after==null?null:(Action)(()=>audition(matched(r.after,r.before),"B 建议")),"accent"),null,
    btn("导出 A",()=>exportAudio(r.before)),null,btn("导出 B",r.after==null?null:(Action)(()=>exportAudio(r.after))),null,btn("停止试听",stopPreview)),gap(8),
   wrapNote("A/B 试听按整段 RMS 衰减匹配，导出保留原电平。独立后处理前输出不可用。"),gap(8),
   row("* 118 12 * 118 12 138",T("音高 "+r.wasPitch.ToString("0.0")+" → "+r.pitch.ToString("0.0")+" 半音",15),
    btn("应用音高",fresh&&r.canPitch?(Action)(()=>commitAB(true,false)):null),null,
    T("增益 "+r.wasGain.ToString("0.0")+" → "+r.gain.ToString("0.0")+" dB",15),
    btn("应用增益",fresh&&r.canGain?(Action)(()=>commitAB(false,true)):null),null,
    btn("应用可用项",fresh&&(r.canGain||r.canPitch)?(Action)(()=>commitAB(true,true)):null,"main")));
  return top;
 }
 F tuningPage(){
  playingLabel=T(previewText(),14,"sub");
  var deskView=desk();
  var sources=stack(row("* 122 8 124 8 122 8 122 8 124",title("离线调音  ·  "+kind),btn("导入原声",()=>importClip(false)),null,quickTake(refMode),null,
    btn("导入目标",()=>importClip(true)),null,btn("清空会话",()=>{forgetClips();render();}),null,btn("转换与对比",compareNow,"main")),line(),
   row("* 128 16 * 128",T("原声  ·  "+(trialClip==null?"未选":trialFile),15),btn("听原声",trialClip==null?null:(Action)(()=>audition(trialClip,"原声"))),null,
    T("目标  ·  "+(referenceClip==null?"可选，仅供比较":refFile+" "+rangeText()),15),btn("听目标",referenceClip==null?null:(Action)(()=>audition(selection(),"目标")))),gap(),
   row("* 10 135 10 135 10 152",btn(sameSpeech?"已确认同台词、相近录音条件":"确认同台词、相近录音条件",()=>{sameSpeech=!sameSpeech;render();},sameSpeech?"selected":""),null,
    btn(lockPitch?"音高已锁定":"锁定音高",()=>{lockPitch=!lockPitch;render();}),null,
    btn(lockGain?"增益已锁定":"锁定增益",()=>{lockGain=!lockGain;render();}),null,
    btn(showAnalysis?"收起分析":"选区与分析",()=>{showAnalysis=!showAnalysis;render();},"accent")),gap(),playingLabel,line(),abView());
  return stack(row("* 10 124 8 124 8 124 8 124 8 138",title("当前  ·  "+kind+"  "+(isRvc?new DirectoryInfo(modelDir).Name:"")),null,
   btn("DSP",()=>selectEngine(false)),null,btn("RVC p226",()=>chooseLocal("Mp226")),null,btn("RVC p231",()=>chooseLocal("Fp231")),null,
   btn("参考音色",()=>{maskTab=3;go(6);}),null,btn(running?"实时运行中":liveExpanded?"收起实时区":"实时变声",()=>{liveExpanded=!liveExpanded;render();},"accent")),gap(),
   liveExpanded||running?deskView:null,gap(4),box(sources),gap(),assetPanel(),gap(),
   showAnalysis?box(stack(title("选区与分析"),gap(),wavePanel(),referenceClip==null?null:selectionPane(),line(),
    trialData==null?null:stack(title("原声"),summaryView(trialData)),
    reportAB==null?null:stack(line(),title("A · 当前输出"),summaryView(reportAB.measured)),
    reportAB==null||reportAB.proposed==null?null:stack(line(),title("B · 建议输出"),summaryView(reportAB.proposed)))):null,
   gap(),box(row("* 132 8 124 8 120",wrapNote("应用后同步当前参数。后端与线程设置需重启引擎，配音文本或音色更改需重生成。"),
    btn("另存当前预设",storePreset),null,btn("专业参数",()=>go(3)),null,btn("调音台",()=>go(4)))));
 }
}
