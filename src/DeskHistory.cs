using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 [DllImport(dll)] static extern void audition084(float[] data);
 public class DeskMemory {
  public string binding;public string[] keys;
  public List<float[]> undo=new List<float[]>(),redo=new List<float[]>();
  public float[] a,b;
  public List<float[]> shots=new List<float[]>();
  public List<string> names=new List<string>();
 }
 DeskMemory memory;
 List<float[]> savedUndo,savedRedo;
 void restoreStacks(){
  if(!previewOnly)return;
  memory.undo=savedUndo;memory.redo=savedRedo;
  previewOnly=false;audition084(null);
 }
 string deskMode;
 float[] draft,liveBaseline;
 bool previewOnly;
 int lastEdit=-1;
 DateTime changedAt;
 string historyPath{get{return Path.Combine(home,"desk-"+deskMode+"-"+modelToken+".json");}}
 string deskEngine{get{return matchMode?"match90":refMode?"reference":aiMode?"rvc":"dsp";}}
 static readonly int[] deskLo={-18,0,-12,-12,-12,0,-80,0,-48,1,0,-18};
 static readonly int[] deskHi={12,1,12,12,12,1,-15,1,-3,12,1,0};
 bool validFrame(float[] x){
  return x!=null&&(x.Length==12||x.Length==12+ext.Count)&&x.Skip(12).Select((v,i)=>ext[i].valid(v)).All(ok=>ok)&&x.Take(12).Select((v,i)=>v>=deskLo[i]&&v<=deskHi[i]&&(deskHi[i]!=1||v==0||v==1)).All(v=>v);
 }
 float[] postFrame(){return mix.k.Skip(2).Take(12).Concat(ext.Select(d=>d.get())).ToArray();}
 void openMemory(){
  deskMode=deskEngine;bindHistory();lastEdit=-1;draft=postFrame();liveBaseline=postFrame();
  memory=new DeskMemory();
  string source=File.Exists(historyPath)?historyPath:Path.Combine(home,"desk-"+deskMode+".json");
  if(!File.Exists(source))return;
  try{
   var m=json.Deserialize<DeskMemory>(File.ReadAllText(source));
   if(source==historyPath&&(m.binding!=modelToken||m.keys==null||!m.keys.SequenceEqual(ext.Select(p=>p.id))))throw new InvalidDataException();
   if(source!=historyPath&&m.undo.Concat(m.redo).Concat(m.shots).Concat(new[]{m.a,m.b}).Any(x=>x!=null&&x.Length!=12))throw new InvalidDataException();
   if(m.shots.Count>24||m.shots.Count!=m.names.Count||m.undo.Count>80||m.redo.Count>80||
      !m.undo.Concat(m.redo).Concat(m.shots).All(validFrame)||m.a!=null&&!validFrame(m.a)||m.b!=null&&!validFrame(m.b))throw new InvalidDataException();
   memory=m;
  }catch{backupDesk(source);}
 }
 void backupDesk(string file){
  try{File.Copy(file,file+"."+DateTime.UtcNow.Ticks+".bad");}catch{}
  error="工作区文件异常，已恢复默认";
 }
 void deskWrite(string file,object data){
  try{
   File.WriteAllText(file+".tmp",json.Serialize(data));
   if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);
  }catch(Exception ex){error="工作区保存失败 "+ex.Message;}
 }
 void rememberDesk(){
  memory.binding=modelToken;memory.keys=ext.Select(x=>x.id).ToArray();
  if(previewOnly){
   var temp=memory;
   deskWrite(historyPath,new DeskMemory{binding=modelToken,keys=memory.keys,undo=savedUndo,redo=savedRedo,a=temp.a,b=temp.b,shots=temp.shots,names=temp.names});
  }else deskWrite(historyPath,memory);
  if(!previewOnly)save();
  lastEdit=-1;
 }
 static void appendFrame(List<float[]> list,float[] x){
  if(list.Count>=80)list.RemoveAt(0);
  list.Add((float[])x.Clone());
 }
 bool canEditDesk(){
  if(clipBusy||externalRvcActive||!sameContext()||!liveBaseline.SequenceEqual(postFrame())){
   deskStatus.Text="会话已变化或正忙，等待同步";return false;
  }
  return true;
 }
 bool rejectHostNext084; // Tests only: simulate one host rejection without touching audio.
 bool applyDeskCandidate(float[] candidate){
  if(previewOnly){audition084(candidate);return true;}
  var before=(float[])liveBaseline.Clone();
  bool changedExt=!candidate.Skip(12).SequenceEqual(before.Skip(12));
  Array.Copy(candidate,0,mix.k,2,12);
  for(int i=0;i<ext.Count;i++)ext[i].set(candidate[i+12]);
  bool accepted;
  if(rejectHostNext084){rejectHostNext084=false;accepted=false;}
  else if(changedExt){
   if(!aiMode&&!sendMuted&&Math.Abs(val[0])<.05&&Math.Abs(val[1])<.05)
    lockSend("已关闭发送，DSP 参数接近原声");
   accepted=apply();
  }else accepted=configure(mix.k,refMode?mix.id:null,isRvc?mix.index:null)!=0;
  if(!accepted){
   Array.Copy(before,0,mix.k,2,12);
   for(int i=0;i<ext.Count;i++)ext[i].set(before[i+12]);
   bool restored=apply();
   liveBaseline=postFrame();
   reportAB=null;
   if(!restored){lockSend("参数回滚失败，发送已关闭");}
   notice084("参数未被主机接受，已保留原值");
   return false;
  }
  liveBaseline=postFrame();reportAB=null;
  return true;
 }
 void editPost(int id,float value){
  if(id<0||id>=draft.Length||value==draft[id]||!canEditDesk())return;
  var candidate=(float[])draft.Clone();candidate[id]=value;
  if(!safeTarget(candidate))return;
  bool newGesture=lastEdit!=id||(Mouse.LeftButton!=MouseButtonState.Pressed&&(DateTime.UtcNow-changedAt).TotalMilliseconds>450);
  if(!applyDeskCandidate(candidate))return;
  if(newGesture)appendFrame(memory.undo,draft);
  memory.redo.Clear();lastEdit=id;changedAt=DateTime.UtcNow;
  draft=candidate;
 }
 void stepDesk(bool forward){
  if(!canEditDesk())return;
  if(currentToken()!=modelToken){notice084("模型文件已变化，请重新选择模型");return;}
  var from=forward?memory.redo:memory.undo;
  if(from.Count==0)return;
  var next=normalize084(from.Last());
  if(!safeTarget(next))return;
  if(!applyDeskCandidate(next))return;
  appendFrame(forward?memory.undo:memory.redo,draft);
  from.RemoveAt(from.Count-1);draft=next;
  rememberDesk();refreshPanels();
 }
 void recallDesk(float[] x){
  if(x==null||!canEditDesk())return;
  if(currentToken()!=modelToken){notice084("模型文件已变化，请重新选择模型");return;}
  x=normalize084(x);
  if(!safeTarget(x)||draft.SequenceEqual(x))return;
  if(!applyDeskCandidate(x))return;
  appendFrame(memory.undo,draft);memory.redo.Clear();
  draft=(float[])x.Clone();rememberDesk();refreshPanels();
 }
 void setDryDesk(bool applyNow){
  if(!canEditDesk())return;
  if(previewOnly){
   if(applyNow&&!draft.SequenceEqual(liveBaseline)){
    var previewDraft=(float[])draft.Clone();
    var previewUndo=memory.undo;var previewRedo=memory.redo;
    var realUndo=savedUndo;var realRedo=savedRedo;
    var oldLive=(float[])liveBaseline.Clone();
    audition084(null);previewOnly=false;
    if(!applyDeskCandidate(previewDraft)){
     previewOnly=true;memory.undo=previewUndo;memory.redo=previewRedo;
     savedUndo=realUndo;savedRedo=realRedo;draft=previewDraft;
     audition084(draft);rememberDesk();refreshPanels();return;
    }
    memory.undo=realUndo;memory.redo=realRedo;
    appendFrame(memory.undo,oldLive);memory.redo.Clear();draft=previewDraft;
   }else{
    restoreStacks();draft=postFrame();
   }
  }else{
   savedUndo=memory.undo;savedRedo=memory.redo;
   memory.undo=new List<float[]>();memory.redo=new List<float[]>();
   previewOnly=true;audition084(draft);
  }
  rememberDesk();refreshPanels();
 }
 F historyPanel(){
  var s=stack(row("* 6 *",btn("撤销 "+memory.undo.Count,()=>stepDesk(false)),null,btn("重做 "+memory.redo.Count,()=>stepDesk(true))),gap());
  foreach(bool a in new[]{true,false}){
   bool first=a;string name=a?"A":"B";
   float[] stored=a?memory.a:memory.b;
   s.Children.Add(row("* 6 *",btn("存入 "+name,delegate{
    if(first)memory.a=(float[])draft.Clone();else memory.b=(float[])draft.Clone();
    rememberDesk();refreshPanels();
   }),null,btn("切换 "+name,stored==null?null:(Action)(()=>recallDesk(stored)))));
   s.Children.Add(gap(6));
  }
  var input=new TextBox{ToolTip="快照名称（可选）",Background=color("field"),Foreground=color("ink"),CaretBrush=color("primary"),BorderBrush=color("line"),Padding=new Thickness(6),MaxLength=32,VerticalContentAlignment=VerticalAlignment.Center};
  s.Children.Add(row("* 6 98",input,null,btn("存快照",delegate{
   memory.shots.Insert(0,(float[])draft.Clone());
   memory.names.Insert(0,DateTime.Now.ToString("MM/dd HH:mm:ss")+" "+input.Text.Trim());
   if(memory.shots.Count>24){notice084("已达 24 份，最早快照已移除");memory.shots.RemoveAt(24);memory.names.RemoveAt(24);}
   rememberDesk();refreshPanels();
  },"accent")));
  foreach(var j in Enumerable.Range(0,memory.shots.Count)){
   int id=j;s.Children.Add(gap(5));
   s.Children.Add(row("* 4 50",btn(memory.names[id],()=>recallDesk(memory.shots[id])),null,btn("×",delegate{
    if(MessageBox.Show(visual,"删除所选快照？","删除快照",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    memory.names.RemoveAt(id);memory.shots.RemoveAt(id);rememberDesk();refreshPanels();
   })));
  }
  return s;
 }
 F postControl(int i,string labelName){
  if(deskHi[i]==1)return btn(labelName+(draft[i]==1?"  开":"  关"),delegate{editPost(i,1-draft[i]);rememberDesk();refreshPanels();},draft[i]==1?"selected":"");
  return dial(labelName,draft[i],deskLo[i],deskHi[i],new Mix().k[i+2],i==9?"×":"dB",x=>editPost(i,x),true);
 }
}
