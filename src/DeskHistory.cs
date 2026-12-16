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
 string historyPath{get{return Path.Combine(home,"desk-"+deskMode+".json");}}
 string deskEngine{get{return refMode?"reference":aiMode?"rvc":"dsp";}}
 static readonly int[] deskLo={-18,0,-12,-12,-12,0,-80,0,-48,1,0,-18};
 static readonly int[] deskHi={12,1,12,12,12,1,-15,1,-3,12,1,0};
 bool validFrame(float[] x){
  return x!=null&&x.Length==12&&x.Select((v,i)=>v>=deskLo[i]&&v<=deskHi[i]&&(deskHi[i]!=1||v==0||v==1)).All(v=>v);
 }
 float[] postFrame(){return mix.k.Skip(2).Take(12).ToArray();}
 void openMemory(){
  deskMode=deskEngine;lastEdit=-1;draft=postFrame();liveBaseline=postFrame();
  memory=new DeskMemory();
  if(!File.Exists(historyPath))return;
  try{
   var m=json.Deserialize<DeskMemory>(File.ReadAllText(historyPath));
   if(m.shots.Count>24||m.shots.Count!=m.names.Count||m.undo.Count>80||m.redo.Count>80||
      !m.undo.Concat(m.redo).Concat(m.shots).All(validFrame)||m.a!=null&&!validFrame(m.a)||m.b!=null&&!validFrame(m.b))throw new InvalidDataException();
   memory=m;
  }catch{backupDesk(historyPath);}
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
  if(previewOnly){
   var temp=memory;
   deskWrite(historyPath,new DeskMemory{undo=savedUndo,redo=savedRedo,a=temp.a,b=temp.b,shots=temp.shots,names=temp.names});
  }else deskWrite(historyPath,memory);
  if(!previewOnly)save();
  lastEdit=-1;
 }
 static void appendFrame(List<float[]> list,float[] x){
  if(list.Count>=80)list.RemoveAt(0);
  list.Add((float[])x.Clone());
 }
 bool canEditDesk(){
  if(clipBusy||externalRvcActive||deskEngine!=deskMode||!liveBaseline.SequenceEqual(postFrame())){
   deskStatus.Text="会话已变化或正忙，等待同步";return false;
  }
  return true;
 }
 void sendFrame(){
  if(previewOnly){audition084(draft);return;}
  Array.Copy(draft,0,mix.k,2,12);liveBaseline=postFrame();
  configure(mix.k,refMode?mix.id:null,isRvc?mix.index:null);
  reportAB=null;
 }
 void editPost(int id,float value){
  if(float.IsNaN(value)||float.IsInfinity(value)||value<deskLo[id]||value>deskHi[id]||value==draft[id]||!canEditDesk())return;
  if(lastEdit!=id||(Mouse.LeftButton!=MouseButtonState.Pressed&&(DateTime.UtcNow-changedAt).TotalMilliseconds>450))
   appendFrame(memory.undo,draft);
  memory.redo.Clear();lastEdit=id;changedAt=DateTime.UtcNow;
  draft[id]=value;sendFrame();
 }
 void stepDesk(bool forward){
  if(!canEditDesk())return;
  var from=forward?memory.redo:memory.undo;
  if(from.Count==0)return;
  appendFrame(forward?memory.undo:memory.redo,draft);
  draft=from.Last();from.RemoveAt(from.Count-1);
  sendFrame();rememberDesk();refreshPanels();
 }
 void recallDesk(float[] x){
  if(x==null||!canEditDesk())return;
  appendFrame(memory.undo,draft);memory.redo.Clear();
  draft=(float[])x.Clone();sendFrame();rememberDesk();refreshPanels();
 }
 void setDryDesk(bool applyNow){
  if(!canEditDesk())return;
  if(previewOnly){
   restoreStacks();
   if(applyNow&&!draft.SequenceEqual(liveBaseline)){appendFrame(memory.undo,liveBaseline);memory.redo.Clear();sendFrame();}
   else draft=postFrame();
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
   if(memory.shots.Count>24){memory.shots.RemoveAt(24);memory.names.RemoveAt(24);}
   rememberDesk();refreshPanels();
  },"accent")));
  foreach(var j in Enumerable.Range(0,memory.shots.Count)){
   int id=j;s.Children.Add(gap(5));
   s.Children.Add(row("* 4 50",btn(memory.names[id],()=>recallDesk(memory.shots[id])),null,btn("×",delegate{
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
