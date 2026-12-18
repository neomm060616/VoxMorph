using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 class HistParam {
  public string id,label,unit;
  public int min,max;
  public float reset;
  public bool integral,restart;
  public Func<float> get;
  public Action<float> set;
  public string[] options;
  public float[] codes;
  public bool valid(float x){
   return x>=min&&x<=max&&(!integral||Math.Round(x)==x)&&(codes==null||codes.Contains(x));
  }
 }
 List<HistParam> ext;
 string context084,modelToken;
 string historyNotice="";
 DateTime noticeUntil;
 void notice084(string message){historyNotice=message;noticeUntil=DateTime.UtcNow.AddSeconds(5);}
 string modelContext(){
  if(matchMode)return "match90";
  if(!aiMode)return "dsp";
  return refMode?"ref|"+refDir+"|"+conf.refName+"|"+fingerprint(mix.id):
   "rvc|"+modelDir+"|"+mix.index;
 }
 string currentToken(){
  string dir=refMode?refDir:modelDir;
  string key=modelContext();
  if(aiMode){
   foreach(string file in refMode?new[]{"speaker.onnx","dit_40ms.onnx","content_80ms.onnx","vocoder.onnx"}:new[]{"voice.onnx","content.onnx"})
    key+="|"+modelStamp(dir,file);
   if(isRvc&&!string.IsNullOrEmpty(mix.index))key+="|"+modelStamp("",mix.index);
  }
  using(var sha=System.Security.Cryptography.SHA256.Create())
   return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("2|"+key))).Replace("-","").Substring(0,24);
 }
 void addParam(string key,string text,string unit,int low,int high,float def,Func<float> read,Action<float> write,bool whole=false,bool cold=false,string[] labels=null,float[] choices=null){
  ext.Add(new HistParam{id=key,label=text,unit=unit,min=low,max=high,reset=def,get=read,set=write,integral=whole,restart=cold,options=labels,codes=choices});
 }
 void addKnob(int i,string key,string text,string unit,int low,int high,bool whole=false,bool cold=false,string[] names=null){
  addParam(key,text,unit,low,high,(refMode?Mix.NewRef():new Mix()).k[i],()=>mix.k[i],v=>mix.k[i]=v,whole,cold,names);
 }
 void bindHistory(){
  context084=modelContext();modelToken=currentToken();
  ext=new List<HistParam>();
  if(!aiMode){
   addParam("dsp.pitch","音高","st",-12,12,0,()=>val[0],v=>val[0]=v);
   addParam("dsp.formant","共振峰","st",-8,8,0,()=>val[1],v=>val[1]=v);
  }else{
   if(isRvc){
    addParam("rvc.pitch","移调","st",-24,24,4,()=>mix.pitch,v=>mix.pitch=v);
    addParam("rvc.gate","静音门限","dB",-80,-20,-54,()=>mix.gate,v=>mix.gate=v);
    addKnob(21,"rvc.f0","音高算法","",0,1,true,false,new[]{"PM","YIN"});
    if(!string.IsNullOrEmpty(mix.index))addKnob(22,"rvc.retrieval","检索比例","%",0,100);
    addParam("rvc.blend","交叉淡化","ms",10,20,20,()=>mix.blend,v=>mix.blend=v,true);
    addKnob(20,"rvc.context","上下文","ms",250,605,true);
   }
   addKnob(14,"voice.formant","共振峰","st",-8,8);
   addKnob(15,"voice.follow","响度跟随","%",0,100);
  }
  addKnob(16,"noise.in","输入降噪","dB",-80,0);
  addKnob(17,"noise.out","输出降噪","dB",-80,0);
  if(matchMode)addParam("match.water","匹配预填充","块",2,10,2,()=>conf.matchWater,v=>conf.matchWater=(int)v,true,true);
  else addKnob(23,"stream.water","预填充","块",2,10,true,true);
  if(aiMode){
   addKnob(19,"ai.threads","线程","个",1,12,true,true);
   addKnob(25,"ai.reserve","额外缓冲","ms",0,200,true,true);
   if(refMode)addKnob(24,"ref.steps","流推理","步",1,3,true,true);
   else{
    addKnob(18,"rvc.backend","后端","",0,2,true,true,new[]{"自动","CPU","DirectML"});
    addParam("rvc.chunk","GPU 分块","ms",0,140,0,()=>mix.chunk,v=>mix.chunk=v,true,true,
     new[]{"自动","90 ms","110 ms","140 ms"},new float[]{0,90,110,140});
   }
  }
 }
 bool sameContext(){return deskEngine==deskMode&&context084==modelContext();}
 float[] normalize084(float[] x){
  if(x==null)return null;
  if(x.Length==12)return x.Concat(liveBaseline.Skip(12)).ToArray();
  return (float[])x.Clone();
 }
 bool safeTarget(float[] next){
  if(!validFrame(next)||!sameContext()){notice084("上下文或参数无效");return false;}
  for(int i=0;i<ext.Count;i++){
   if(next[i+12]==liveBaseline[i+12])continue;
   if(previewOnly){notice084("仅耳返只支持后级。请先退出草稿。");return false;}
   if(running&&ext[i].restart){notice084("请先停止引擎再恢复 "+ext[i].label);return false;}
  }
  return true;
 }
 F engineHistoryPanel(){
  var s=stack(T("引擎参数 · "+kind,15,"primary",true),gap(5));
  if(refMode)s.Children.Add(T("参考转换无独立移调或检索",13,"sub"));
  if(isRvc&&string.IsNullOrEmpty(mix.index))s.Children.Add(T("无索引，检索比例不可用",13,"sub"));
  bool first=true;
  foreach(var elem in ext){
   var d=elem;int id=12+ext.IndexOf(d);
   if(first&&d.restart){first=false;s.Children.Add(T("下次启动生效 · 运行中锁定",13,"sub"));}
   F control;
   if(d.options!=null){
    int current=d.codes==null?(int)draft[id]:Array.IndexOf(d.codes,draft[id]);
    control=row("100 *",T(d.label,14),combo(d.options,d.options[current],x=>{
     int j=Array.IndexOf(d.options,x);if(j>=0)editPost(id,d.codes==null?j:d.codes[j]);
    }));
   }else control=dial(d.label,draft[id],d.min,d.max,d.reset,d.unit,x=>editPost(id,x),true,d.integral);
   control.ToolTip=d.label+" "+d.unit+" · "+d.id;
   control.IsEnabled=!previewOnly&&(!running||!d.restart)&&!externalRvcActive;
   s.Children.Add(control);s.Children.Add(gap(6));
  }
  if(previewOnly)s.Children.Insert(0,T("仅耳返期间锁定引擎参数",13,"bad"));
  return s;
 }
}
