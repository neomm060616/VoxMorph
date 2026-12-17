using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 public class Asset {
  public string id=Guid.NewGuid().ToString("N"),path,source,prompt="",name="",model="";
  public int start,end;
  public long stamp;
  public string display{get{return name+" · "+source+" · "+timeAt(start)+"–"+timeAt(end)+" s · "+id.Substring(0,5);}}
 }
 public class Cue {
  public int id,pause=300;
  public string text="",role="旁白",card="",note="",audio="",old="",version="",failure="";
  public bool locked;
  public float gain;
 }
 public class Dub {
  public int next=1;
  public List<Asset> assets=new List<Asset>();
  public List<Cue> lines=new List<Cue>();
  public string active="",draft="",review="";
 }
 Dub project=new Dub();
 bool projectOk=true,dubbing;
 int workingCue;
 string dryPath="",cardName="";
 int dryStart;
 string projectFile{get{return Path.Combine(home,"Dubbing-082.json");}}
 string dubDir{get{return Path.Combine(home,"Dubbing-082");}}
 Asset asset(string id){return project.assets.FirstOrDefault(x=>x.id==id);}
 void loadProject(){
  if(!File.Exists(projectFile))return;
  try{
   var d=json.Deserialize<Dub>(File.ReadAllText(projectFile));
   if(d==null||d.lines==null||d.assets==null||d.assets.Any(x=>x==null||x.id==null||x.id.Length!=32||x.start<0||x.end<=x.start||x.end>60*clipRate)||
    d.lines.Any(x=>x==null||x.pause<0||x.pause>5000||Math.Abs(x.gain)>18))throw new InvalidDataException();
   project=d;
  }catch{projectOk=false;error="配音项目无法读取，已保护原件，暂停项目写入";}
 }
 bool saveProject(){
  if(!projectOk){error="项目文件损坏，已停止写入";return false;}
  try{
   File.WriteAllText(projectFile+".tmp",json.Serialize(project));
   if(File.Exists(projectFile))File.Replace(projectFile+".tmp",projectFile,projectFile+".bak");
   else File.Move(projectFile+".tmp",projectFile);
   return true;
  }catch(Exception e){error="项目保存失败 · "+e.Message;return false;}
 }
 Asset keepAsset(string path,int start,int end,string source,string name,string prompt="",string model=""){
  long stamp=File.GetLastWriteTimeUtc(path).Ticks;
  var item=project.assets.FirstOrDefault(x=>x.path==path&&x.start==start&&x.end==end&&x.prompt==prompt&&x.stamp==stamp&&x.source==source&&x.name==name&&x.model==model);
  if(item==null){
   item=new Asset{path=path,start=start,end=end,source=source,name=name,prompt=prompt,stamp=stamp,model=model};
   project.assets.Add(item);
  }
  return item;
 }
 void registerClip(bool reference,string path,int start,int end){
  chosenAsset=keepAsset(path,start,end,reference?"参考":"原声",Path.GetFileName(path)).id;saveProject();
 }
 float[] readAsset(Asset x){
  if(x==null||!File.Exists(x.path)||!localFolder(Path.GetDirectoryName(x.path)))throw new InvalidDataException("找不到本地素材，请重新导入");
  if(x.stamp!=File.GetLastWriteTimeUtc(x.path).Ticks)throw new InvalidDataException("源文件已变化，请重新导入确认选区");
  var audio=decode(x.path);
  if(x.end>audio.Length)throw new InvalidDataException("选区超出录音长度");
  var part=new float[x.end-x.start];Array.Copy(audio,x.start,part,0,part.Length);return part;
 }
 void useAsset(Asset item,bool reference){
  if(item==null)return;
  int len=item.end-item.start;
  if(len<(reference?2:1)*clipRate||len>15*clipRate){error="请先将录音选至 "+(reference?"2":"1")+"–15 秒";return;}
  float[] audio=null;Analysis data=null;
  clipAction("载入本地选区…",()=>{audio=readAsset(item);data=Analysis.measure(audio,0,len);},()=>{
   if(reference){
    refPath=item.path;refFile=item.name;referenceClip=audio;referenceRate=clipRate;refOffset=item.start;
    a=0;b=len;refData=data;promptText=item.prompt;
   }else{dryPath=item.path;dryStart=item.start;trialClip=audio;trialRate=clipRate;trialData=data;trialFile=item.name;}
   sameSpeech=false;lastTrial=null;
  });
 }
 TextBox activePrompt; int refOffset;
 void keepSelection(bool dry){
  if(referenceClip==null){error="请先导入录音";return;}
  var item=keepAsset(refPath,refOffset+a,refOffset+b,"选区",Path.GetFileName(refPath));
  chosenAsset=item.id;saveProject();if(dry)useAsset(item,false);else render();
 }
 void keepDry(){
  if(trialClip==null)return;
  if(dryPath==""){
   try{Directory.CreateDirectory(dubDir);string file=Path.Combine(dubDir,Guid.NewGuid().ToString("N")+".wav");writeClip(file,trialClip);dryPath=file;}
   catch(Exception e){error=e.Message;return;}
  }
  var x=keepAsset(dryPath,dryStart,dryStart+trialClip.Length,"原声",trialFile);saveProject();useAsset(x,true);
 }
 string chosenAsset="";
 F assetPanel(){
  var all=project.assets.AsEnumerable().Reverse().ToArray();
  if(asset(chosenAsset)==null&&all.Length>0)chosenAsset=all[0].id;
  return box(stack(row("122 * 8 114 8 114 8 132",title("共用素材"),all.Length==0?(F)T("导入后可跨页复用",14,"sub"):
   combo(all.Select(x=>x.display),asset(chosenAsset).display,s=>chosenAsset=all.First(x=>x.display==s).id),null,
   btn("作原声",()=>useAsset(asset(chosenAsset),false)),null,btn("作参考",()=>useAsset(asset(chosenAsset),true)),null,
   btn("选区作原声",()=>keepSelection(true))),gap(6),
   row("* 128 8 140 8 128",wrapNote("录音只引用本地文件。长原声可先从参考入口框选，再作为原声。"),
    btn("收藏选区",()=>keepSelection(false)),null,btn("原声作参考",keepDry),null,btn("资源目录",selectResourceFolder))));
 }
 void bindCard(){
  if(referenceClip==null||promptText.Trim()==""||cardName.Trim()==""){error="请导入参考，填写音色名和对应原文";return;}
  if(MessageBox.Show(this,"确认本人或已获授权，且原文与当前参考选区逐字对应？","保存音色卡",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  project.active=keepAsset(refPath,refOffset+a,refOffset+b,"参考复刻",cardName.Trim(),promptText.Trim(),isRvc?modelDir:"").id;
  saveProject();render();
 }
 Cue appendCue(string text){
  var c=new Cue{id=project.next++,text=text.Trim(),card=project.active};project.lines.Add(c);return c;
 }
 void splitDraft(){
  foreach(string s in System.Text.RegularExpressions.Regex.Split(project.draft,@"(?<=[。！？!?；;])|[\r\n]+"))
   if(s.Trim()!="")appendCue(s);
  project.draft="";saveProject();render();
 }
 void mergeCue(Cue c){
  var n=project.lines.Skip(project.lines.IndexOf(c)+1).FirstOrDefault();
  if(c.locked||n==null||n.locked||n.card!=c.card||n.role!=c.role){error="只能合并相邻、同角色同音色且未锁定的句子";return;}
  c.text+=n.text;c.pause=n.pause;c.note=(c.note+" "+n.note).Trim();c.failure="";
  project.lines.Remove(n);saveProject();render();
 }
 string cueKey(Cue c){return json.Serialize(new[]{c.card,c.text.Trim()});}
 string cueState(Cue c){
  if(c.id==workingCue)return "生成中";
  if(c.failure!="")return "失败 · "+c.failure;
  if(c.audio=="")return "待生成";
  var x=asset(c.card);if(x==null||!File.Exists(x.path)||File.GetLastWriteTimeUtc(x.path).Ticks!=x.stamp)return "参考已变化，请重选音色";
  if(!File.Exists(c.audio))return "失败 · 输出文件丢失";
  return cueKey(c)==c.version?"已生成":"修改后需重生成";
 }
 void buildCue(Cue c){
  var x=asset(c.card);
  if(x==null||x.prompt==""||c.text.Trim()==""||x.prompt.Trim()==c.text.Trim())throw new InvalidDataException("请选择参考复刻卡，填写不同于原文的新句子");
  var samples=readAsset(x);
  var audio=readSentence(samples,x.prompt,c.text.Trim());
  Directory.CreateDirectory(dubDir);
  string file=Path.Combine(dubDir,c.id+"-"+Guid.NewGuid().ToString("N")+".wav");
  writeClip(file,audio);
  if(c.audio!="")c.old=c.audio;
  c.audio=file;c.version=cueKey(c);c.failure="";
  keepAsset(file,0,audio.Length,"生成","#"+c.id+" "+c.role);
 }
 async void generateCues(Cue one){
  if(dubbing||clipBusy||running||externalRvcActive||!saveProject()){if(running||externalRvcActive)error="请先停止实时引擎";return;}
  var queue=project.lines.Where(c=>!c.locked&&(one==null?cueState(c)!="已生成":c==one)).ToArray();
  if(queue.Length==0){error="没有需要生成的未锁句子";return;}
  stopPreview();dubbing=clipBusy=true;error="";
  try{
   foreach(var c in queue){
    workingCue=c.id;render();IsEnabled=false;
    try{await Task.Run(()=>buildCue(c));}
    catch(Exception e){c.failure=e.Message;error="第 "+c.id+" 句 · "+e.Message;}
    if(!saveProject())break;
   }
  }finally{IsEnabled=true;workingCue=0;dubbing=clipBusy=false;render();}
 }
 float[] assembleCues(Cue[] lines,bool old=false){
  var output=new List<float>();int pause=0;
  foreach(var c in lines){
   string path=old?c.old:c.audio;
   if(!File.Exists(path))throw new InvalidDataException("第 "+c.id+" 句尚无可试听结果");
   var samples=decode(path);double gain=Math.Pow(10,c.gain/20);
   if(output.Count+samples.Length>clipRate*600)throw new InvalidDataException("合成超过 10 分钟，请分段导出");
   if(pause>0)output.AddRange(new float[48*pause]);pause=c.pause;
   for(int i=0;i<samples.Length;i++){
    double edge=lines.Length==1?1:Math.Min(1,Math.Min(i,samples.Length-1-i)/240.0);
    output.Add((float)Math.Max(-1,Math.Min(1,samples[i]*gain*edge)));
   }
  }
  return output.ToArray();
 }
 void playDub(Cue c,bool export=false,bool old=false){
  var lines=c==null?project.lines.ToArray():new[]{c};
  if(lines.Length==0||c==null&&lines.Any(x=>cueState(x)!="已生成")){error="请先完成所有句子的更新";return;}
  float[] data=null;
  clipAction("读取音频…",()=>data=assembleCues(lines,old),()=>{if(export)exportAudio(data);else audition(data,c==null?"全篇":old?"上一版":"最近成功版");});
 }
 F field(string value,Action<string> change,int limit=160){
  var t=editBox(value,Math.Max(limit,value.Length));t.TextChanged+=delegate{change(t.Text);};return t;
 }
 F cueView(Cue c,Asset[] cards){
  var status=T(cueState(c),14,"primary");status.ToolTip=c.failure;
  Action dirty=()=>{c.failure="";status.Text=cueState(c);};
  var card=asset(c.card);
  var words=editBox(c.text,Math.Max(300,c.text.Length));words.TextChanged+=delegate{c.text=words.Text;dirty();};
  var fields=stack(row("54 116 12 60 * 12 84 *",T("角色"),field(c.role,x=>c.role=x,24),null,T("音色"),cards.Length==0?(F)T("先保存音色卡"):
    combo(cards.Select(x=>x.display),card==null?null:card.display,x=>{c.card=cards.First(y=>y.display==x).id;dirty();}),null,T("表达备注"),field(c.note,x=>c.note=x)),gap(7),
    row("54 * 8 98 8 98",T("台词"),words,null,btn("光标拆句",()=>{
     int pos=words.CaretIndex;if(pos<=0||pos>=c.text.Length){error="请将光标放在句子中间";return;}
     var n=new Cue{id=project.next++,card=c.card,text=c.text.Substring(pos),role=c.role,note=c.note,gain=c.gain,pause=c.pause};
     c.text=c.text.Substring(0,pos);project.lines.Insert(project.lines.IndexOf(c)+1,n);dirty();saveProject();render();
    }),null,btn("合并下句",()=>mergeCue(c))),gap(7),
    row("* 20 *",dial("句后停顿",c.pause,0,5000,300,"ms",x=>c.pause=(int)x,false,true),null,dial("片段音量",c.gain,-18,12,0,"dB",x=>c.gain=x)));
  fields.IsEnabled=!c.locked;
  return box(stack(row("90 * 100 8 122 8 128 8 110 8 96",title("#"+c.id),status,
   btn(c.locked?"解锁":"锁定",()=>{c.locked=!c.locked;saveProject();render();}),null,
   btn("生成本句",c.locked?null:(Action)(()=>generateCues(c)),"accent"),null,
   btn("听最近成功版",c.audio==""?null:(Action)(()=>playDub(c))),null,
   btn("听上一版",c.old==""?null:(Action)(()=>playDub(c,false,true))),null,
   btn("导出单句",c.audio==""?null:(Action)(()=>playDub(c,true)))),line(),fields));
 }
 F dubPage(){
  var cards=project.assets.Where(x=>x.prompt!="").ToArray();var current=asset(project.active);
  playingLabel=T(previewText(),14,"sub");
  var reference=stack(row("* 124 8 124 8 124",title("01   参考音色  ·  "+(referenceClip==null?"未载入":refFile)),btn("导入参考",()=>importClip(true)),null,
    btn("试听选区",referenceClip==null?null:(Action)(()=>audition(selection(),"参考选区"))),null,btn("停止试听",stopPreview)),gap(8),
    referenceClip==null?wavePanel():stack(wavePanel(),selectionPane()));
  acceptClip(reference,true);
  var prompt=activePrompt=editBox(promptText,500);prompt.TextChanged+=delegate{promptText=prompt.Text;};
  var draft=editBox(project.draft,6000);draft.Height=72;draft.AcceptsReturn=true;draft.TextWrapping=TextWrapping.Wrap;draft.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;draft.TextChanged+=delegate{project.draft=draft.Text;};
  var lines=stack();foreach(var c in project.lines){lines.Children.Add(cueView(c,cards));lines.Children.Add(gap());}
  return stack(assetPanel(),gap(),box(stack(reference,gap(),row("84 * 10 88 160 10 124",T("选区原文"),prompt,null,T("音色名称"),field(cardName,x=>cardName=x,32),null,btn("保存音色卡",bindCard,"accent")),
   gap(6),wrapNote("原文须与选区逐字一致。已保存的卡引用固定选区，调整选区后请另存。QwenTTS Base 支持参考复刻，表达备注不进入推理。文字造声、全文规划和韵律曲线待开发。"))),gap(),
   box(stack(row("210 * 10 110 10 124",title("02   新台词 · 默认卡"),cards.Length==0?(F)T("请先保存音色卡"):combo(cards.Select(x=>x.display),current==null?null:current.display,s=>{project.active=cards.First(x=>x.display==s).id;render();}),null,
    btn("载入此卡",()=>useAsset(asset(project.active),true)),null,btn("拆句并追加",splitDraft,"accent")),gap(),draft,gap(),
    row("* 124 8 136 8 112 8 112",playingLabel,btn("保存项目",()=>{if(saveProject())error="已保存本机项目";}),null,btn("生成待更新句",()=>generateCues(null),"main"),null,btn("全篇试听",()=>playDub(null)),null,btn("导出全篇",()=>playDub(null,true))),
    gap(),wrapNote("停顿和音量只在试听、导出时处理。修改台词或音色需重生成。锁定句跳过更新，数字为稳定编号。"),
    gap(),row("225 *",T("听感记录 · 相似度 / 清晰度 / 语气",14),field(project.review,x=>project.review=x,500)))),gap(),lines);
 }
}
