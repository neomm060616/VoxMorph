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
 string projectFile{get{return Path.Combine(home,"Dubbing-084.json");}}
 string dubDir{get{return Path.Combine(home,"Dubbing-084");}}
 Asset asset(string id){return project.assets.FirstOrDefault(x=>x.id==id);}
 void loadProject(){
  var source=File.Exists(projectFile)?projectFile:Path.Combine(home,"Dubbing-082.json");
  if(!File.Exists(source))return;
  try{
   var d=json.Deserialize<Dub>(File.ReadAllText(source));
   if(d==null||d.lines==null||d.assets==null||d.assets.Any(x=>x==null||x.id==null||x.id.Length!=32||x.start<0||x.end<=x.start||x.end>60*clipRate)||
    d.lines.Any(x=>x==null||x.pause<0||x.pause>5000||Math.Abs(x.gain)>18))throw new InvalidDataException();
   project=d;if(source!=projectFile)saveProject();
  }catch{projectOk=false;error="配音项目无法读取，已保护原件，暂停项目写入";}
 }
 bool saveProject(){
  if(!projectOk){error="项目文件损坏，已停止写入";return false;}
  try{
   File.WriteAllText(projectFile+".tmp",json.Serialize(project));
   if(File.Exists(projectFile))File.Replace(projectFile+".tmp",projectFile,projectFile+".bak");
   else File.Move(projectFile+".tmp",projectFile);
   cleanupVocalExtract092();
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
   }else{listenSource=0;dryPath=item.path;dryStart=item.start;trialClip=audio;trialRate=clipRate;trialData=data;trialFile=item.name;}
   sameSpeech=false;lastTrial=null;
  });
 }
 TextBox activePrompt; int refOffset;
 void keepSelection(bool dry){
  if(referenceClip==null){error="请先导入录音";return;}
  if(string.IsNullOrEmpty(refPath)){error="收藏选区需要本地文件，请导入录音";return;}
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
  if(referenceClip==null||string.IsNullOrEmpty(refPath)||promptText.Trim()==""||cardName.Trim()==""){error="请导入参考，填写音色名和对应原文";return;}
  if(MessageBox.Show(this,"确认本人或已获授权，且原文与当前参考选区逐字对应？","保存音色卡",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  project.active=keepAsset(refPath,refOffset+a,refOffset+b,"参考复刻",cardName.Trim(),promptText.Trim(),isRvc?modelDir:"").id;
  category=0;editCard=false;saveProject();render();
 }
 Cue appendCue(string text){
  var c=new Cue{id=project.next++,text=text.Trim(),card=project.active};project.lines.Add(c);return c;
 }
 void splitDraft(){
  foreach(string s in System.Text.RegularExpressions.Regex.Split(project.draft,@"(?<=[。！？!?；;])|[\r\n]+"))
   if(s.Trim()!="")appendCue(s);
  if(project.lines.Count>0)selectedCue=project.lines.Last().id;listY=project.lines.Count*46;project.draft="";saveProject();render();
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
}
