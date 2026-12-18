using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

class Scene {
 public int version=1;
 public Board board;
 public Preset settings;
 public string mic="",head="",dest="",publish="",modelFolder="",indexFile="",referenceFolder="";
 public string trackName="",effectName="";
 public bool wantsMonitor;
}
partial class MainWindow {
 readonly string[] factory={"游戏开黑","日常语音","AI 女声","AI 男声","直播","唱歌","伴奏混音","录音","仅本地试听","自定义"};
 TItem snapshot<TItem>(TItem obj){return json.Deserialize<TItem>(json.Serialize(obj));}
 Scene takeScene(){
  if(refMode&&!validId(mix))throw new InvalidDataException("请先提取音色再保存参考场景");
  return new Scene{board=snapshot(board),settings=snapshot(portablePreset(false)),
   mic=mic==null?conf.current.mic??"":mic.id,head=head==null?conf.current.head??"":head.id,dest=dest==null?conf.current.output??"":dest.id,publish=conf.publishId,
   modelFolder=aiMode&&!refMode?conf.modelDir:"",indexFile=aiMode&&!refMode?mix.index:"",
   referenceFolder=refMode?conf.referenceDir:"",wantsMonitor=listening};
 }
 Scene fromFactory(int i){
  var b=new Board();
  var p=new Preset{schemaVersion=2,engine="DSP",modelId="DSP-48k",values=(float[])defaults["自然男声"].Clone(),mix=new Mix()};
  p.values[2]=100;
  var s=new Scene{board=b,settings=p,mic=mic==null?conf.current.mic??"":mic.id,head=head==null?conf.current.head??"":head.id,dest=dest==null?conf.current.output??"":dest.id,publish=conf.publishId};
  var voice=b.channels[1];var input=b.channels[0];
  switch(i){
   case 0:input[5]=1;input[6]=85;input[16]=-46;p.mix.k[9]=p.mix.k[12]=1;break;
   case 1:p.values[0]=2;p.values[1]=1;input[5]=1;input[6]=65;input[12]=25;break;
   case 2:case 3:
    p.engine="RVC";p.modelId="@VCTK-40k";p.values=null;
    p.mix.pitch=i==2?4:-5;p.mix.k[14]=i==2?1:-4;break;
   case 4:
    b.b2=board.b2;b.publish2=board.publish2;b.cuts[4]=false;b.tap=9;
    p.mix.k[3]=p.mix.k[9]=p.mix.k[12]=1;p.mix.k[5]=2;break;
   case 5:
    voice[5]=1;voice[13]=24;voice[14]=175;voice[15]=12;
    input[5]=1;input[12]=30;p.values[0]=1;break;
   case 6:
    b.music=board.music;b.repeat=true;b.channels[3][0]=-12;b.channels[3][4]=25;b.tap=8;break;
   case 7:b.tap=1;b.cuts[3]=b.cuts[4]=true;p.mix.k[12]=1;break;
   case 8:b.cuts[3]=b.cuts[4]=true;b.listen=2;s.wantsMonitor=true;s.dest=s.head;break;
   case 9:b.channels[1][4]=1;b.cuts[3]=b.cuts[4]=true;break;
  }
  return s;
 }
 void validateScene(Scene s){
  if(s==null||s.settings==null||s.version!=1)throw new InvalidDataException("不支持的场景版本");
  validateBoard(s.board);validatePreset(s.settings);
  if(s.settings.mix.id!=null)throw new InvalidDataException("请单独从工作台导入音色特征");
  if(s.settings.engine=="MeanVC2"&&string.IsNullOrEmpty(s.settings.featureKey))throw new InvalidDataException("缺少本地音色标识");
  if(s.settings.engine=="RVC"&&string.IsNullOrWhiteSpace(s.settings.modelId))throw new InvalidDataException("缺少模型标识");
 }
 string validateName(string text){
  string name=(text??"").Trim();
  if(name.Length<1||name.Length>36||name.Any(char.IsControl)||factory.Contains(name))throw new InvalidDataException("请输入 1–36 字的非内置场景名");
  return name;
 }
 void notifySceneError(Exception ex){error=ex.Message;render();}
 bool localMedia(string file){return !string.IsNullOrEmpty(file)&&localFolder(Path.GetDirectoryName(file))&&File.Exists(file);}
 string relink(string path,string name,string type){
  if(string.IsNullOrEmpty(name)||localMedia(path))return path;
  var dlg=new Microsoft.Win32.OpenFileDialog{Title="重新选择"+type+" · "+Path.GetFileName(name),Filter=type=="索引"?"ContentVec|*.f32":"本地音频|*.wav;*.mp3;*.flac"};
  if(dlg.ShowDialog(this)!=true||!localMedia(dlg.FileName))throw new InvalidDataException("未重新匹配"+type+"，保留原场景");
  return dlg.FileName;
 }
 void applyScene(string name){
  if(running||clipBusy||externalRvcActive){error="请先停止变声并关闭独立原窗";render();return;}
  try{
   int index=Array.IndexOf(factory,name);
   Scene s=index>=0?fromFactory(index):snapshot(conf.scenes[name]);
   validateScene(s);
   var p=s.settings;var m=p.mix;
   leavePreview();lockSend("");
   if(p.engine=="RVC"){
    if(p.modelId!="@VCTK-40k"&&(!localFolder(s.modelFolder)||missing(s.modelFolder,rvcModels)!="")){
     using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="重新匹配本机 RVC 模型 "+p.modelId}){
      if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK||!localFolder(picker.SelectedPath)||missing(picker.SelectedPath,rvcModels)!="")throw new InvalidDataException("缺少对应 RVC 模型，未加载");
      s.modelFolder=picker.SelectedPath;
     }
    }
    m.dir=p.modelId=="@VCTK-40k"?"":s.modelFolder;
    m.index=relink(s.indexFile,p.indexId,"索引");
    if(!string.IsNullOrEmpty(m.index)&&!localMedia(m.index))throw new InvalidDataException("本地索引失效");
   }else if(p.engine=="MeanVC2"){
    var source=conf.refs.Values.Concat(new[]{conf.reference}).FirstOrDefault(x=>validId(x)&&fingerprint(x.id)==p.featureKey);
    if(source==null)throw new InvalidDataException("请在工作台匹配该场景的授权音色后再加载");
    m.id=(float[])source.id.Clone();
    if(!string.IsNullOrEmpty(s.referenceFolder)&&(!localFolder(s.referenceFolder)||missing(s.referenceFolder,refModels)!=""))throw new InvalidDataException("参考模型目录失效，请重新匹配");
   }
   var b=s.board;
   b.music=relink(b.music,s.trackName,"伴奏");b.effect=relink(b.effect,s.effectName,"音效");
   if(p.engine=="DSP"){
    conf.current.values=p.values;conf.current.mix=m;conf.selected="场景 · "+name;
   }else if(p.engine=="RVC"){
    conf.ai=m;conf.aiName="场景 · "+name;conf.modelDir=m.dir;
   }else{
    conf.reference=m;conf.refName="场景 · "+name;conf.referenceDir=s.referenceFolder??"";
   }
   matchMode=false;aiMode=p.engine!="DSP";refMode=p.engine=="MeanVC2";conf.board=b;conf.scene=name;
   conf.current.mic=s.mic??"";conf.current.output=s.dest??"";conf.current.head=s.head??"";conf.publishId=s.publish;
   mic=byId(inputs,s.mic);dest=byId(outputs,s.dest);head=byId(heads,s.head);publication=byId(publications,s.publish);
   raw=solo=listening=false;
   string problem=mic==null?"请重新选择麦克风":dest==null?"请重新选择主输出":viaMixer&&publication==null?"请指定最终发布端":head==null&&!string.IsNullOrEmpty(s.head)?"请重选 A1 设备":missingEngine();
   if(problem=="")problem=validatePlan();
   if(index==3&&problem=="")problem="AI 男声为内置 All F 降调起点，可替换授权男声模型";
   if(index==4&&problem==""&&string.IsNullOrEmpty(b.b2))problem="请另选 B2 直播输出和发布端";
   if(index==6&&problem==""&&string.IsNullOrEmpty(b.music))problem="请在伴奏通道选择本地文件";
   error=(problem!=""?problem+" · ":"")+(s.wantsMonitor?"请戴耳机后手动开启监听 · ":"")+"外发已关闭";
   syncMix();save();render();
  }catch(Exception e){notifySceneError(e);}
 }
 F scenePicker(){
  var names=factory.Concat(conf.scenes.Keys).Distinct().ToArray();
  var selected=names.Contains(conf.scene)?conf.scene:factory.Last();
  var c=combo(names,selected,applyScene);c.IsEnabled=!running&&!externalRvcActive;
  c.ToolTip="场景 · 停止后可切换。载入时不恢复开麦或外发。";
  var load=miniButton("载入",()=>applyScene(selected));load.IsEnabled=c.IsEnabled;
  return row("49 * 6 65",T("场景",15),c,null,load);
 }
 F scenePane(){
  var name=editBox(factory.Contains(conf.scene)?"我的场景":conf.scene,36);
  bool custom=conf.scenes.ContainsKey(conf.scene);
  Action<int> action=mode=>{
   try{
    var key=mode==3?conf.scene:validateName(name.Text);
    string old=conf.scene;
    if(mode==3){
     if(!custom||MessageBox.Show("删除本地场景「"+old+"」？源文件和音色预设会保留。","删除场景",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     conf.scenes.Remove(old);conf.scene=factory.Last();
    }else{
     if(conf.scenes.ContainsKey(key)){
      if(mode!=0)throw new InvalidDataException("该名称已存在");
      if(MessageBox.Show("覆盖场景「"+key+"」？","保存场景",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     }
     Scene value=mode==0?takeScene():custom?snapshot(conf.scenes[old]):fromFactory(Array.IndexOf(factory,old));
     validateScene(value);
     if(mode==0&&refMode&&!conf.refs.Values.Any(x=>validId(x)&&fingerprint(x.id)==value.settings.featureKey)){
      string local="场景音色 · "+key;int counter=0;
      while(conf.refs.ContainsKey(local))local="场景音色 · "+key+" "+(++counter);
      conf.refs[local]=cloneMix(mix);
     }
     if(mode==2)conf.scenes.Remove(old);
     conf.scenes[key]=value;conf.scene=key;
    }
    save();render();
   }catch(Exception ex){notifySceneError(ex);}
  };
  var rename=btn("重命名",()=>action(2));var remove=btn("删除",()=>action(3));
  rename.IsEnabled=remove.IsEnabled=custom;
  var import=btn("导入场景",()=>sceneFile(false,name.Text));import.IsEnabled=!running&&!externalRvcActive;
  var hint=T("顶部选择场景后载入。保存写入当前设置，复制基于上次保存的版本。场景保留设备标识、效果、引擎、监听模式与路由。导出剔除本地文件路径和音色特征，换机需重新匹配。切换场景后外发与耳返均关闭。",15,"sub");hint.TextWrapping=TextWrapping.Wrap;
  var aiHint=T("「AI 男声」使用现有 All F 模型的降调和共振峰预设。可在工作台选择自备的兼容男声模型后另存。",15,"sub");aiHint.TextWrapping=TextWrapping.Wrap;
  return box(stack(title("场景管理"),line(),T("已选   "+conf.scene,16,"primary",true),gap(),row("105 *",T("场景名称"),name),gap(),
   row("* 8 * 8 * 8 *",btn("保存当前",()=>action(0),"accent"),null,btn("复制场景",()=>action(1)),null,rename,null,remove),
   gap(),row("* 8 *",import,null,btn("导出当前场景",()=>sceneFile(true,name.Text))),line(),hint,gap(),aiHint));
 }
 void sceneFile(bool exporting,string label){
  try{
   if(exporting){
    var s=takeScene();var b=s.board;
    s.trackName=Path.GetFileName(b.music);s.effectName=Path.GetFileName(b.effect);
    b.music=b.effect=s.referenceFolder=s.modelFolder=s.indexFile="";
    var d=new Microsoft.Win32.SaveFileDialog{Filter="VoxMorph 场景|*.json",FileName="VoxMorph-Scene.json"};
    if(d.ShowDialog(this)!=true)return;
    File.WriteAllText(d.FileName,json.Serialize(s));error="已导出当前场景，包含设备标识，不含音色特征";
   }else{
    string key=validateName(label);
    if(conf.scenes.ContainsKey(key))throw new InvalidDataException("请先输入新的场景名");
    var d=new Microsoft.Win32.OpenFileDialog{Filter="可信本地场景|*.json"};
    if(d.ShowDialog(this)!=true)return;
    if(!localMedia(d.FileName)||new FileInfo(d.FileName).Length>131072)throw new InvalidDataException("请选择 128 KB 以内的本机场景");
    var s=json.Deserialize<Scene>(File.ReadAllText(d.FileName));validateScene(s);
    s.modelFolder=s.indexFile=s.referenceFolder=s.board.music=s.board.effect=s.settings.mix.dir=s.settings.mix.index="";
    conf.scenes[key]=s;lockSend("已导入，请在顶部选择「"+key+"」并核对设备");save();
   }
   render();
  }catch(Exception ex){notifySceneError(ex);}
 }
}
