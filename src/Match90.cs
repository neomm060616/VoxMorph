using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

class MatchPreset {
 public int schema=1,rate=48000,hop=240,fft,pairs;
 public string source,target,name,quality,owner="我",analysis="WORLD · 5 ms · 64 bands · DSP Match 0.9.0";
 public bool aligned;
 public float[] p=new float[80],suggestion;
 public bool[] locked=new bool[9];
 public double[] destination;
}
partial class Config {
 public Dictionary<string,MatchPreset> matches=new Dictionary<string,MatchPreset>();
 public int matchWater=2;
 public string matchName="",person90="我";
}
partial class MainWindow {
 [DllImport(dll)] static extern int worldFrames(float[] input,int n,[Out]float[] data,int capacity,out int fft);
 [DllImport(dll)] static extern void worldCalls([Out]int[] counts);
 [DllImport(dll)] static extern int render90(float[] input,int n,float[] settings,[Out]float[] output,[Out]double[] stats);
 [DllImport(dll)] static extern int start90(int mic,int head,int cable,float[] settings);
 [DllImport(dll)] static extern void stats90([Out]double[] stats);
 const string script90="清晨的阳光照进窗户，我们沿着河边的小路散步，听见远处传来清脆的鸟鸣。";
 static readonly string[] controls90={"音高","共振峰","音高动态范围","频谱包络","明亮度","气声比例","声带紧实度","清辅音保护","全局匹配强度"};
 static readonly int[] low90={-12,-6,50,0,-100,0,-100,0,0},high90={12,6,150,100,100,100,100,100,100};
 static readonly float[] neutral90={0,0,100,0,0,0,0,80,100};
 class Frame90 {
  public float f0,ap;
  public float[] db=new float[64],feature=new float[16];
 }
 class Voice90 {
  public List<Frame90> voiced=new List<Frame90>();
  public double[] quant;
  public string hash,warning;
  public float[] timeline;
  public int fft;
 }
 class Item90 {
  public string name,file,reason;
  public MatchPreset result;
  public float[] target;
 }
 static float bound90(double x,double lo,double hi){return (float)Math.Max(lo,Math.Min(hi,x));}
 static double median90(IEnumerable<double> values){var x=values.OrderBy(v=>v).ToArray();return x[x.Length/2];}
 Voice90 analyze90(float[] input,CancellationToken token){
  token.ThrowIfCancellationRequested();
  if(input==null||input.Length<48000||input.Length>720000)throw new InvalidDataException("请选用 1–15 秒人声");
  var v=new Voice90{hash=fingerprint(input)};
  double mean=input.Average(z=>(double)z);
  var clean=input.Select(z=>(float)(z-mean)).ToArray();
  var check=Analysis.measure(clean,0,clean.Length);
  if(!check.clear)throw new InvalidDataException("无可靠人声，请检查静音或改用清晰录音");
  v.warning=(check.clipped?"有削波风险 ":"")+(check.noisy?"底噪偏高 ":"");
  int frames=input.Length/240+1;
  v.timeline=new float[frames*68];
  int n=worldFrames(clean,clean.Length,v.timeline,frames,out v.fft);
  if(n!=frames)throw new InvalidDataException("WORLD 有声帧不足或谱维度无效 ("+n+")");
  token.ThrowIfCancellationRequested();
  for(int i=0;i<n;i++){
   int at=68*i;if(v.timeline[at+2]==0)continue;
   var f=new Frame90{f0=v.timeline[at+1],ap=v.timeline[at+3]};
   Array.Copy(v.timeline,at+4,f.db,0,64);
   double center=f.db.Average();
   for(int k=0;k<64;k++){f.db[k]-=(float)center;f.feature[k/4]+=f.db[k]*.25f;}
   double norm=Math.Sqrt(f.feature.Sum(a=>(double)a*a)+1e-10);
   for(int j=0;j<16;j++)f.feature[j]/=(float)norm;
   v.voiced.Add(f);
  }
  if(v.voiced.Count<40)throw new InvalidDataException("可靠有声段不足 200 ms");
  var hz=v.voiced.Select(f=>f.f0).OrderBy(x=>x).ToArray();
  v.quant=new[]{.1,.5,.9}.Select(q=>(double)hz[(int)(q*(hz.Length-1))]).ToArray();
  return v;
 }
 static float distance90(Frame90 a,Frame90 b){
  float cost=0;for(int i=0;i<16;i++){float d=a.feature[i]-b.feature[i];cost+=d*d;}return cost;
 }
 static List<Tuple<int,int>> align90(Voice90 a,Voice90 b,CancellationToken token){
  int n=a.voiced.Count,m=b.voiced.Count;
  var path=new byte[n+1,m+1];var prev=Enumerable.Repeat(1e9f,m+1).ToArray();prev[0]=0;
  var pairs=new List<Tuple<int,int>>();
  for(int i=1;i<=n;i++){
   token.ThrowIfCancellationRequested();
   var next=Enumerable.Repeat(1e9f,m+1).ToArray();
   for(int j=Math.Max(1,(int)(m*((double)i/n-.18)));j<=Math.Min(m,(int)(m*((double)i/n+.18))+1);j++){
    float best=prev[j-1];
    if(prev[j]+.06f<best){best=prev[j]+.06f;path[i,j]=1;}
    if(next[j-1]+.06f<best){best=next[j-1]+.06f;path[i,j]=2;}
    next[j]=best+distance90(a.voiced[i-1],b.voiced[j-1]);
   }
   prev=next;
  }
  for(int i=n,j=m;i>0&&j>0;){
   var step=path[i,j];
   if(distance90(a.voiced[i-1],b.voiced[j-1])<.52f)pairs.Add(Tuple.Create(i-1,j-1));
   if(step!=2)i--;if(step!=1)j--;
  }
  if(pairs.Count<Math.Max(30,Math.Min(n,m)/3))throw new InvalidDataException("同句配对置信度低，请重录或切换粗匹配");
  return pairs;
 }
 static double semi90(double ratio){return 12*Math.Log(ratio,2);}
 static MatchPreset fit90(Voice90 a,Voice90 b,bool same,string name,string owner,MatchPreset old,CancellationToken token){
  token.ThrowIfCancellationRequested();
  if(a.fft!=b.fft)throw new InvalidDataException("FFT 规格不一致");
  var pairs=same?align90(a,b,token):null;
  var r=new MatchPreset{name=name,owner=owner,source=a.hash,target=b.hash,fft=a.fft,destination=b.quant,aligned=same,pairs=same?pairs.Count:0,quality=a.warning+b.warning};
  var p=r.p;
  p[0]=bound90(semi90(b.quant[1]/a.quant[1]),-12,12);
  bool flat=a.quant[1]-a.quant[0]<1||a.quant[2]-a.quant[1]<1||b.quant[1]-b.quant[0]<1||b.quant[2]-b.quant[1]<1;
  for(int i=0;i<3;i++){
   p[9+i]=(float)a.quant[i];
   p[12+i]=flat?0:bound90(semi90(b.quant[i]/a.quant[i])-p[0],-12,12);
  }
  p[79]=same?bound90(pairs.Count/(double)Math.Max(a.voiced.Count,b.voiced.Count),0,1):.45f;
  p[2]=100;p[3]=same?85:55;p[7]=85;p[8]=80;
  var source=new double[64];var target=new double[64];var delta=new double[64];
  for(int k=0;k<64;k++){
   token.ThrowIfCancellationRequested();
   source[k]=median90(a.voiced.Select(f=>(double)f.db[k]));target[k]=median90(b.voiced.Select(f=>(double)f.db[k]));
   delta[k]=same?median90(pairs.Select(t=>(double)b.voiced[t.Item2].db[k]-a.voiced[t.Item1].db[k])):target[k]-source[k];
  }
  // Estimate the broad formant shift, then subtract its predicted effect from the residual EQ.
  Func<double,double> interp=x=>{x=Math.Max(0,Math.Min(63,x));int i=(int)x;return source[i]+(source[Math.Min(i+1,63)]-source[i])*(x-i);};
  double best=double.MaxValue,step=63*Math.Log(2)/12/Math.Log(100);
  for(int j=-12;j<=12;j++){
   double shift=j*.25,loss=shift*shift*12;
   for(int k=15;k<52;k++)loss+=Math.Pow(target[k]-interp(k-shift*step),2);
   if(loss<best){best=loss;p[1]=(float)shift;}
  }
  p[5]=bound90(25*(median90(b.voiced.Select(f=>(double)f.ap))-median90(a.voiced.Select(f=>(double)f.ap))),0,12);
  if(old!=null){
   r.locked=(bool[])old.locked.Clone();
   for(int i=0;i<9;i++)if(r.locked[i])p[i]=old.p[i];
  }
  for(int k=0;k<64;k++)delta[k]-=interp(k-p[1]*step)-source[k];
  double center=delta.Average();
  for(int k=0;k<64;k++)p[15+k]=bound90(delta.Skip(Math.Max(0,k-2)).Take(Math.Min(63,k+2)-Math.Max(0,k-2)+1).Average()-center,-6,6);
  r.suggestion=(float[])p.Clone();return r;
 }
 static void validate90(MatchPreset r){
  if(r==null||r.schema!=1||r.rate!=48000||r.hop!=240||r.fft!=4096||r.locked==null||r.locked.Length!=9||r.p==null||r.p.Length!=80||r.suggestion==null||r.suggestion.Length!=80||string.IsNullOrWhiteSpace(r.source)||string.IsNullOrWhiteSpace(r.target)||string.IsNullOrWhiteSpace(r.owner)||r.destination==null||r.destination.Length!=3||!r.destination.All(v=>v>=60&&v<=600))throw new InvalidDataException("匹配预设无效或版本不兼容");
  foreach(var p in new[]{r.suggestion,r.p}){
   for(int i=0;i<9;i++)if(!(p[i]>=low90[i]&&p[i]<=high90[i]))throw new InvalidDataException("参数越界");
   if(!(p[9]>=60&&p[9]<=p[10]&&p[10]<=p[11]&&p[11]<=600&&p[79]>=0&&p[79]<=1)||!p.Skip(12).Take(3).All(x=>Math.Abs(x)<=12)||!p.Skip(15).Take(64).All(x=>Math.Abs(x)<=6))throw new InvalidDataException("映射曲线无效");
  }
 }
 bool matchPage,matchMode;
 MatchPreset draft90,previous90,live90;
 string preset90="我的匹配",status90="先录制或导入 A，再选择目标。",personEdit90;
 List<Item90> results90=new List<Item90>();
 CancellationTokenSource cancel90;
 static readonly string[] names90={"zf_xiaobei","zf_xiaoni","zf_xiaoxiao","zf_xiaoyi","zm_yunjian","zm_yunxi","zm_yunxia","zm_yunyang"};
 string file90(string name){return Path.Combine(bankDir("参考人声"),name+".wav");}
 void open90(){
  if(!allowNavigation())return;
  navigateSection084(0,2);
 }
 void default90(string name){
  if(running||externalRvcActive||clipBusy){error="请先停止变声";return;}
  open90();if(!matchPage)return;
  readLocalClip(true,file90(name));
 }
 void restore90(){
  conf.matchWater=Math.Max(2,Math.Min(10,conf.matchWater));
  if(conf.matches==null)conf.matches=new Dictionary<string,MatchPreset>();
  if(conf.matches.ContainsKey(conf.matchName))try{
   var p=conf.matches[conf.matchName];validate90(p);
   if(p.owner==conf.person90){draft90=snapshot(p);preset90=conf.matchName;}
  }catch{error="上次匹配预设无效，请重新匹配";}
 }
 void load90(MatchPreset r,string name){
  if(running||clipBusy)return;
  validate90(r);previous90=draft90;draft90=snapshot(r);preset90=name;draft90.name=name;
  status90=description90(draft90);
  if(trialClip!=null&&fingerprint(trialClip)!=r.source)status90+="   ·   A 已变化，建议重新匹配。";
  render();
 }
 string description90(MatchPreset r){
  return r.name+"   ·   "+(r.aligned?"同句 DTW  "+r.pairs+" 对":"不同句粗匹配")+"   ·   "+r.p[10].ToString("0")+" → "+r.destination[1].ToString("0")+" Hz   ·   置信权重 "+r.p[79].ToString("P0")+"   "+r.quality;
 }
 void pick90(Item90 item){
  if(item.result==null||running||clipBusy)return;
  if(fingerprint(trialClip)!=item.result.source){error="A 已更换，请重新计算";return;}
  if(item.file!=null||referenceClip==null||fingerprint(selection())!=item.result.target){
  referenceClip=item.target;refFile=item.name;refPath=item.file??"";refOffset=a=0;b=referenceClip.Length;referenceRate=clipRate;
  promptText=string.IsNullOrEmpty(item.file)?"":script90;refData=Analysis.measure(referenceClip,0,b);
  }
  sameSpeech=item.result.aligned;reportAB=null;load90(item.result,item.name);
 }
 async void calculate90(bool batch,Item90 retry=null){
  if(clipBusy||running||externalRvcActive||takeButton!=null||trialClip==null){error="停止变声后先提供原声 A";return;}
  if(!batch&&retry==null&&referenceClip==null){error="请先导入本人或授权目标 B";return;}
  if(!batch&&retry==null&&MessageBox.Show(this,"确认目标录音来自本人或已获授权，可用于本地分析？","授权确认",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  var items=retry!=null?new List<Item90>{new Item90{name=retry.name,file=retry.file,target=retry.target}}:
   batch?names90.Select(n=>new Item90{name=n,file=file90(n)}).ToList():
   new List<Item90>{new Item90{name=Path.GetFileNameWithoutExtension(refFile),target=selection()}};
  var input=trialClip;var key=fingerprint();var old=draft90;bool same=sameSpeech;string owner=conf.person90;
  var cancel=new CancellationTokenSource();cancel90=cancel;var token=cancel.Token;
  stopPreview();error="";clipBusy=true;
  var progress=T("A   ·   分析原声",17,"primary",true);
  var dialog=new Window{Title="DSP Match",Owner=this,Width=490,Height=175,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=color("card"),Resources=Resources,ResizeMode=ResizeMode.NoResize};
  dialog.Content=pad(stack(progress,gap(),btn("取消匹配",()=>{cancel.Cancel();progress.Text="正在结束当前分析…";})),20,20,20,16);
  dialog.Closing+=(s,e)=>{if(clipBusy){e.Cancel=true;cancel.Cancel();}};
  IsEnabled=false;dialog.Show();
  try{
   var voice=await Task.Run(()=>analyze90(input,token));
   foreach(var item in items){
    token.ThrowIfCancellationRequested();progress.Text=(items.IndexOf(item)+1)+" / "+items.Count+"    "+item.name;
    try{
     await Task.Run(()=>{
      if(item.file!=null)item.target=decode(item.file);
      var target=analyze90(item.target,token);
      item.result=fit90(voice,target,same,item.name,owner,old,token);validate90(item.result);
     });
    }catch(InvalidDataException ex){item.result=null;item.reason=ex.Message;}
     catch(IOException){item.reason="目标文件不可读";}
   }
   token.ThrowIfCancellationRequested();
   if(key!=fingerprint()||owner!=conf.person90)throw new InvalidDataException("素材或配置已更改，结果已丢弃");
   if(retry==null)results90=items;else results90[results90.IndexOf(retry)]=items[0];
   var first=items.FirstOrDefault(z=>z.result!=null);
   clipBusy=false;
   if(first!=null)pick90(first);else status90=items[0].reason;
   int[] counts=new int[4];worldCalls(counts);note("WORLD "+string.Join(",",counts)+" FFT="+voice.fft+" completed="+items.Count(x=>x.result!=null));
  }catch(OperationCanceledException){status90="已取消，原预设和上次结果保留。";}
   catch(InvalidDataException ex){status90=ex.Message;}
   catch(Exception ex){status90="匹配失败，请检查 0.9.0 原生核心与音源。"+ex.Message;}
  finally{clipBusy=false;cancel90=null;IsEnabled=true;dialog.Close();cancel.Dispose();render();}
 }
 static float[] equal90(float[] x){
  double energy=0;int count=0;float peak=0;
  foreach(float f in x){peak=Math.Max(peak,Math.Abs(f));if(Math.Abs(f)>.002){energy+=f*f;count++;}}
  double ratio=Math.Min(.95/Math.Max(.001,peak),.09/Math.Sqrt(Math.Max(1e-9,energy/Math.Max(1,count))));
  return x.Select(f=>(float)(f*ratio)).ToArray();
 }
 void listen90(int which,MatchPreset preset=null){
  if(running||clipBusy||externalRvcActive)return;
  var x=which==1?referenceClip==null?null:selection():trialClip;
  if(x==null){error="请先载入录音";return;}
  previewClone(delegate{
   float[] audio=null;var stats=new double[6];
   var p=preset??draft90;
   clipAction("正在生成等响试听…",()=>{
    if(which>=2){
     validate90(p);var y=new float[x.Length];
     if(render90(x,x.Length,p.p,y,stats)==0)throw new InvalidDataException("Stretch 渲染失败，未切换算法");
     audio=equal90(y);
    }else audio=equal90(x);
   },()=>{if(which>=2)note("Stretch "+string.Join(",",stats));audition(audio,which==0?"原声 A":which==1?"目标 B":"匹配 C");});
  });
 }
 void apply90(MatchPreset preset){
  if(running||externalRvcActive||clipBusy||takeButton!=null){error="停止引擎后再应用，外发保持关闭";return;}
  try{
   validate90(preset);
   if(preset.owner!=conf.person90)throw new InvalidDataException("档案不同，请重新匹配");
   if(trialClip!=null&&fingerprint(trialClip)!=preset.source&&MessageBox.Show(this,"原声已改变，建议重新计算。仍要使用已保存的映射吗？","原声不同",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   selectEngine(false);if(aiMode)return;
   live90=snapshot(preset);matchMode=true;sendMuted=true;
   error="已载入匹配，确认设备后手动启动";navigateSection084(0,1);
  }catch(Exception ex){error=ex.Message;}
 }
 void save90(){
  if(draft90==null||string.IsNullOrWhiteSpace(preset90)){error="请输入预设名";return;}
  string name=preset90.Trim();
  if(conf.matches.ContainsKey(name)&&MessageBox.Show(this,"覆盖同名匹配预设？","保存匹配",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  draft90.name=name;conf.matchName=name;conf.matches[name]=snapshot(draft90);error="";save();status90="已保存到本机 · "+name;render();
 }
 void exchange90(bool export){
  try{
   if(export){
    validate90(draft90);var d=new Microsoft.Win32.SaveFileDialog{Filter="DSP Match|*.json",FileName="DSP-Match.json"};
    if(d.ShowDialog(this)==true)File.WriteAllText(d.FileName,json.Serialize(draft90));
   }else{
    var d=new Microsoft.Win32.OpenFileDialog{Filter="DSP Match|*.json"};
    if(d.ShowDialog(this)!=true)return;
    if(new FileInfo(d.FileName).Length>1048576)throw new InvalidDataException("文件过大");
    var r=json.Deserialize<MatchPreset>(File.ReadAllText(d.FileName));validate90(r);
    if(r.owner!=conf.person90){error="预设属于另一档案，请切换档案或重算";return;}
    load90(r,r.name);
   }
  }catch(Exception ex){error="预设操作失败 "+ex.Message;}
 }
 void profile90(){
  if(string.IsNullOrWhiteSpace(personEdit90)||personEdit90==conf.person90)return;
  if(MessageBox.Show(this,"切换使用者将清空当前录音与草稿。请用新使用者的原声重新匹配。","切换个人档案",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  conf.person90=personEdit90;conf.matchName="";matchMode=false;draft90=previous90=live90=null;results90.Clear();forgetClips();save();status90="已切换档案，请重新录制 A";render();
 }
 F presets90(bool apply){
  var names=conf.matches.Where(k=>k.Value.owner==conf.person90).Select(k=>k.Key).ToList();
  if(names.Count==0)return T("暂无已存匹配",14,"sub");
  string activeName=apply&&live90!=null?live90.name:preset90;
  var picker=combo(names,activeName,name=>{if(!conf.matches.ContainsKey(name))return;var r=conf.matches[name];if(apply)apply90(r);else load90(r,name);});
  picker.IsEnabled=!running;return picker;
 }
 F input90(bool target){
  var data=target?referenceClip==null?null:selection():trialClip;
  var graph=audioGraph(data);graph.Height=66;graph.ClipToBounds=true;
  if(data==null)graph=box(T(target?"从默认音源选择，或导入已授权人声":"按住录制 1–15 秒，或导入干声",14,"sub"),"field",14);
  var assets=project.assets.Where(x=>x.end-x.start<=(15*clipRate)&&x.end-x.start>=(target?2:1)*clipRate).ToArray();
  var options=new[]{"从库选择"}.Concat(names90).Concat(assets.Select(x=>x.display)).Distinct().ToArray();
  var library=combo(options,options[0],x=>{
   if(x==options[0])return;
   if(names90.Contains(x))readLocalClip(target,file90(x));else useAsset(assets.First(a=>a.display==x),target);
  });
  var card=box(stack(row("132 * 76",title(target?"B   授权目标":"A   我的原声"),T(data==null?"":(target?refFile:trialFile)+"  "+timeAt(data.Length)+" s",13,"sub"),btn("试听",data==null?null:(Action)(()=>listen90(target?1:0)))),gap(6),graph,gap(7),
   row("88 6 134 6 *",btn("导入",()=>importClip(target)),null,quickTake(target,target?1:2),null,library)),"card",12);
  acceptClip(card,target);return card;
 }
 F adjust90(int i){
  var r=draft90;float value=r==null?neutral90[i]:r.p[i];
  bool firstEdit=true;
  var d=dial(controls90[i],value,low90[i],high90[i],neutral90[i],i<2?"半音":i==4||i==6?"":"%",x=>{if(r!=null&&r.p[i]!=x){if(firstEdit){previous90=snapshot(r);firstEdit=false;}r.p[i]=x;stopPreview();}});
  var key=miniButton(r!=null&&r.locked[i]?"已锁":"锁定",()=>{r.locked[i]=!r.locked[i];render();},r!=null&&r.locked[i]);
  var panel=row("* 6 56",d,null,key);panel.IsEnabled=r!=null;
  return panel;
 }
 F matchBuffer90(){
  var picker=combo(speedNames,speedNames[currentSpeed()],x=>speed084(Array.IndexOf(speedNames,x)));
  picker.IsEnabled=!running;
  return row("95 * 70",T("输出缓冲",14),picker,T("   "+conf.matchWater+" 块",14,"sub"));
 }
 F strength90(){
  var slider=new Slider{Minimum=0,Maximum=100,Value=live90.p[8],IsEnabled=!running,IsMoveToPointEnabled=true};
  var value=T(live90.p[8].ToString("0")+"%",13,"primary");
  slider.ValueChanged+=delegate{live90.p[8]=(float)slider.Value;value.Text=slider.Value.ToString("0")+"%";};
  slider.ToolTip="停止变声后调节总强度";return row("34 * 39",T("强度",13),slider,value);
 }
 F matchEditor(){
  bool ready=draft90!=null;var r=draft90;
  if(running||externalRvcActive)return box(stack(title("智能音色匹配"),gap(),wrapNote("请先停止实时变声或关闭 RVC 原窗，再编辑和试听。"),gap(),btn("返回实时变声",()=>navigateSection084(0,1))));
  var results=new WrapPanel();
  foreach(var it in results90){
   var item=it;bool ok=item.result!=null;
   var button=btn(ok?item.name:"重试 "+item.name,()=>{if(ok)pick90(item);else calculate90(false,item);},ok?"accent":"");
   var card=stack(button,ok?miniButton("试听 C",()=>listen90(2,item.result)):wrapNote(item.reason,"bad"));card.Width=131;
   results.Children.Add(pad(card,0,4,6,0));
  }
  var tabs=row("74 128 6 88 12 * 8 104 8 104",T("个人档案",15),field(personEdit90??conf.person90,x=>personEdit90=x,20),null,btn("切换",profile90),null,presets90(false),null,btn("导入预设",()=>exchange90(false)),null,btn("导出预设",ready?(Action)(()=>exchange90(true)):null));
  var compare=row("* 7 * 7 * 7 85 7 108 7 88 7 166",btn("A   原声",()=>listen90(0)),null,btn("B   目标",()=>listen90(1)),null,btn("C   当前",ready?(Action)(()=>listen90(2)):null,"accent"),null,btn("停止",stopPreview),null,btn("试听建议",ready?(Action)(()=>{var q=snapshot(r);q.p=q.suggestion;listen90(2,q);}):null),null,btn("撤销",previous90==null?null:(Action)(()=>{var last=draft90;draft90=previous90;previous90=last;preset90=draft90.name;status90=description90(draft90);render();})),null,btn("应用到实时变声",ready?(Action)(()=>apply90(r)):null,"main"));
  var left=stack(title("基础音色"),gap(4));var right=stack(title("声音质感"),gap(4));
  for(int i=0;i<8;i++)(i<4?left:right).Children.Add(adjust90(i));
  var detail=ready?wrapNote("建议值   "+string.Join("   ",r.suggestion.Take(9).Select((v,i)=>controls90[i]+" "+v.ToString("0.#")))+"\n原声 P10 / P50 / P90   "+string.Join(" / ",r.p.Skip(9).Take(3).Select(x=>x.ToString("0.0")))+" Hz     目标   "+string.Join(" / ",r.destination.Select(x=>x.ToString("0.0")))+" Hz     FFT "+r.fft+"    包络 ±6 dB"):null;
  return stack(tabs,gap(8),wrapNote("照读一次    "+script90,"primary"),gap(8),row("* 12 *",input90(false),null,input90(true)),gap(8),
   row("205 8 152 8 170 12 *",btn(sameSpeech?"✓ 同台词 · 对齐":"不同句 · 粗匹配",()=>{sameSpeech=!sameSpeech;render();},sameSpeech?"selected":""),null,btn("自动分析并匹配",()=>calculate90(false),"main"),null,btn("批量匹配 8 个音源",()=>calculate90(true),"accent"),null,wrapNote(status90)),results,gap(8),
   row("* 12 *",box(left,"card",12),null,box(right,"card",12)),gap(8),box(adjust90(8),"card",10),gap(8),compare,gap(8),
   row("* 10 230 8 120 8 120",new Expander{Header="高级参数与建议",Foreground=color("ink"),Content=detail},null,field(preset90,x=>preset90=x,40),null,btn("保存预设",ready?(Action)save90:null),null,btn("恢复建议",ready?(Action)(()=>{previous90=snapshot(r);for(int i=0;i<9;i++)if(!r.locked[i])r.p[i]=r.suggestion[i];render();}):null)),gap(8),
   wrapNote("点击台词按钮切换同句或粗匹配。锁定保留单项值。试听按有效样本 RMS 对齐，仅走独立监听。总强度为零时禁止外发。"));
 }
}
