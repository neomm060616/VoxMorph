using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 [DllImport(dll)] static extern void interruptRender(int value);
 string refPath="",promptText="",newLine="",resultLabel="";
 float[] validationResult;
 void forgetValidation(){
  refPath=promptText=newLine=resultLabel="";
  validationResult=null;
 }
 string validationFolder(string name){
  string here=Path.Combine(rootDir,name);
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
   configure(settings.k,id,null);
   mixSettings(new float[]{0,0,0,model=="Fp231"?8:0,-54,0,20},1);
   var output=new float[source.Length];
   if(convertClip(source,source.Length,output,args,runtime,folder)==0||
      output.Any(x=>float.IsNaN(x)||float.IsInfinity(x))||!output.Any(x=>Math.Abs(x)>.0001))
    throw new InvalidDataException("转换失败或结果静音，请检查输入和模型");
   return output;
  }finally{syncMix();}
 }
 void validateVoice(string route){
  if(referenceClip==null){error="请先导入本人录音";return;}
  var samples=selection();var input=trialClip;
  string prompt=promptText.Trim(),sentence=newLine.Trim();
  if(route=="tts"&&(prompt==""||sentence==""||prompt==sentence)){error="请填写选区原文和不同的新句子";return;}
  if(route=="ref"&&input==null){error="请导入输入原声";return;}
  string caption=route=="tts"?"本人朗读 · "+sentence:route=="ref"?trialFile+" → 本人音色":"本人 → "+route;
  string label=caption+"  /  参考 "+Path.GetFileName(refPath)+" "+rangeText();
  float[] result=null;
  clipAction("正在本机生成，请稍候…",delegate{
   result=route=="tts"?readSentence(samples,prompt,sentence):
    route=="ref"?validationConvert(input,samples,null):validationConvert(samples,null,route);
  },delegate{validationResult=lastTrial=result;resultLabel=label;});
 }
 F validationPage(){
  playingLabel=T(previewText(),14,"sub");
  var prompt=editBox(promptText,300);prompt.TextChanged+=delegate{promptText=prompt.Text;};
  var sentence=editBox(newLine,120);sentence.TextChanged+=delegate{newLine=sentence.Text;};
  var reference=box(stack(row("* 124 8 124 8 110",title("本人参考音  ·  2–15 秒"),
   btn("导入本人录音",()=>importClip(true),"accent"),null,
   btn("试听参考音",referenceClip==null?null:(Action)(()=>audition(selection(),"参考音"))),null,
   btn("清空录音",()=>{forgetClips();error="";render();})),gap(),
   referenceClip==null?wavePanel():stack(T(refFile,14,"sub"),wavePanel(),selectionPane())));
  acceptClip(reference,true);
  var input=box(stack(row("* 132 8 132 8 152",title("2   输入原声 → 本人音色"),
   btn("导入输入原声",()=>importClip(false)),null,
   btn("试听输入原声",trialClip==null?null:(Action)(()=>audition(trialClip,"输入原声"))),null,
   btn("转换为我的音色",()=>validateVoice("ref"),"main")),gap(6),
   T(trialClip==null?"选择男声或女声干声，每次 1–15 秒。":trialFile,14,"sub")));
  acceptClip(input,false);
  return stack(reference,gap(),
   box(stack(row("* 150",title("1   本人音色说新话  ·  本地 QwenTTS"),btn("生成新话",()=>validateVoice("tts"),"main")),
    gap(8),row("96 *",T("选区原文"),prompt),gap(6),row("96 *",T("新句子"),sentence))),gap(),
   input,gap(),box(row("* 186 8 186",title("3   本人选区 → 模型音色"),
    btn("男声 p226 · 同声别",()=>validateVoice("Mp226"),"accent"),null,
    btn("女声 p231 · 跨声别",()=>validateVoice("Fp231"),"accent"))),gap(),
   box(stack(row("* 124 8 124 8 124",title("最近成功结果"),
    btn("试听结果",validationResult==null?null:(Action)(()=>audition(validationResult,"生成结果"))),null,
    btn("停止试听",stopPreview),null,btn("导出 WAV",validationResult==null?null:(Action)(()=>{lastTrial=validationResult;saveTrial();}),"main")),
    gap(6),wrapNote(resultLabel),playingLabel)));
 }
}

