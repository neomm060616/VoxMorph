using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 [DllImport(dll)] static extern void interruptRender(int value);
 string refPath="",promptText="",resultLabel="";
 float[] validationResult;
 void forgetValidation(){
  refPath=promptText=resultLabel="";
  validationResult=null;
 }
 void selectResourceFolder(){
  using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="选择可信的本地资源目录（含 QwenTTS 或本地模型）。配音会运行该目录下的 Python。"}){
   if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   var path=picker.SelectedPath;
   if(!localFolder(path)||(!Directory.Exists(Path.Combine(path,"本地模型"))&&!File.Exists(Path.Combine(path,"QwenTTS","env","Scripts","python.exe")))){
    error="未找到本地模型或 QwenTTS 环境";return;
   }
   conf.resource082=path;save();render();
  }
 }
 string validationFolder(string name){
  if(!string.IsNullOrWhiteSpace(conf.resource082)&&Directory.Exists(Path.Combine(conf.resource082,name)))return Path.Combine(conf.resource082,name);
  string here=Path.Combine(rootDir,name);
  if(!Directory.Exists(here)&&!Directory.Exists(Path.Combine(rootDir,"..",name))){
   string legacy=Path.GetFullPath(Path.Combine(rootDir,"..","..","VoxMorph-0.8.1",name));
   if(Directory.Exists(legacy))return legacy;
  }
  return Directory.Exists(here)?here:Path.GetFullPath(Path.Combine(rootDir,"..",name));
 }
 float[] readSentence(float[] samples,string prompt,string sentence){
  string q=validationFolder("QwenTTS"),python=Path.Combine(q,"env","Scripts","python.exe");
  string script=Path.Combine(rootDir,"read_voice.py"),model=Path.Combine(q,"model");
  if(!File.Exists(python)||!File.Exists(script)||!File.Exists(Path.Combine(model,"model.safetensors")))
   throw new InvalidDataException("未找到本地 QwenTTS 环境或权重，请检查 "+q);
  string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"VoxMorph-"+Guid.NewGuid().ToString("N"))).FullName;
  try{
   string wav=Path.Combine(temp,"ref.wav"),request=Path.Combine(temp,"text.json"),output=Path.Combine(temp,"out.wav");
   writeClip(wav,samples);
   File.WriteAllText(request,json.Serialize(new[]{prompt,sentence}));
   var info=new ProcessStartInfo(python,string.Join(" ",new[]{script,model,wav,request,output}.Select(s=>"\""+s+"\""))){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=q
   };
   using(var p=Process.Start(info)){
    if(!p.WaitForExit(600000)){p.Kill();p.WaitForExit();throw new InvalidDataException("本地朗读超时");}
    if(p.ExitCode!=0||!File.Exists(output))throw new InvalidDataException("QwenTTS 朗读失败，请检查本地依赖、权重和显存");
   }
   return decode(output);
  }finally{Directory.Delete(temp,true);}
 }
 float[] validationConvert(float[] source,float[] target,string model){
  string runtime=Path.Combine(rootDir,"onnxruntime.dll");
  bool reference=model==null;
  string folder=reference?refDir:Path.Combine(validationFolder("本地模型"),model);
  string problem=reference?missingRef(true):missing(folder,rvcModels);
  if(problem!="")throw new InvalidDataException(problem);
  float[] id=reference?new float[256]:null;
  if(reference&&embedVoice(runtime,folder,target,target.Length,id)==0)
   throw new InvalidDataException("无法提取参考音色");
  var settings=reference?Mix.NewRef():new Mix();
  try{
   interruptRender(0);
   settings.id=id;settings.pitch=model=="Fp231"?8:0;
   return offline(source,settings,args,folder,reference);
  }finally{syncMix();}
 }
 void validateVoice(string route){
  if(referenceClip==null){error="请先导入本人录音";return;}
  var samples=selection();var input=trialClip;
  
  if(route=="ref"&&input==null){error="请导入输入原声";return;}
  string caption=route=="ref"?trialFile+" → 本人音色":"本人 → "+route;
  string label=caption+"  /  参考 "+Path.GetFileName(refPath)+" "+rangeText();
  float[] result=null;
  clipAction("正在本机生成，请稍候…",delegate{
   result=
    route=="ref"?validationConvert(input,samples,null):validationConvert(samples,null,route);
  },delegate{validationResult=lastTrial=result;resultLabel=label;});
 }
 F validationPage(){
  playingLabel=T(previewText(),14,"sub");
  var reference=box(stack(row("* 124 8 124 8 110",title("本人参考音  ·  2–15 秒"),
   btn("导入本人录音",()=>importClip(true),"accent"),null,
   btn("试听参考音",referenceClip==null?null:(Action)(()=>audition(selection(),"参考音"))),null,
   btn("清空录音",()=>{forgetClips();error="";render();})),gap(),
   referenceClip==null?wavePanel():stack(T(refFile,14,"sub"),wavePanel(),selectionPane())));
  acceptClip(reference,true);
  var input=box(stack(row("* 132 8 132 8 152",title("输入原声 → 本人音色"),
   btn("导入输入原声",()=>importClip(false)),null,
   btn("试听输入原声",trialClip==null?null:(Action)(()=>audition(trialClip,"输入原声"))),null,
   btn("转换为我的音色",()=>validateVoice("ref"),"main")),gap(6),
   T(trialClip==null?"选择男声或女声干声，每次 1–15 秒。":trialFile,14,"sub")));
  acceptClip(input,false);
  return stack(reference,gap(),
   assetPanel(),gap(),btn("本人音色说新话   ·   前往情感配音",()=>go(7),"accent"),gap(),
   input,gap(),box(row("* 186 8 186",title("本人选区 → 模型音色"),
    btn("男声 p226 · 同声别",()=>validateVoice("Mp226"),"accent"),null,
    btn("女声 p231 · 跨声别",()=>validateVoice("Fp231"),"accent"))),gap(),
   box(stack(row("* 124 8 124 8 124",title("最近成功结果"),
    btn("试听结果",validationResult==null?null:(Action)(()=>audition(validationResult,"生成结果"))),null,
    btn("停止试听",stopPreview),null,btn("导出 WAV",validationResult==null?null:(Action)(()=>{exportAudio(validationResult);}),"main")),
    gap(6),wrapNote(resultLabel),playingLabel)));
 }
}
