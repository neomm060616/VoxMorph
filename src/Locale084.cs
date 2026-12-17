using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using F=System.Windows.FrameworkElement;
partial class Config {public int locale084;}
partial class MainWindow {
 static readonly string[][] translations={
  new[]{"app.name","VoxMorph","VoxMorph","VoxMorph"},
  new[]{"app.tagline","声音，由你塑形","聲音，由你塑形","Shape your sound"},
  new[]{"nav.workspace","可视化工作区","視覺化工作區","Visual Workspace"},
  new[]{"nav.voice","变声工作台","變聲工作台","Voice Workbench"},
  new[]{"nav.assets","音色与素材库","音色與素材庫","Voices & Assets"},
  new[]{"nav.models","模型中心","模型中心","Model Center"},
  new[]{"nav.settings","设置与隐私","設定與隱私","Settings & Privacy"},
  new[]{"common.save","保存","儲存","Save"},
  new[]{"common.cancel","取消","取消","Cancel"},
  new[]{"common.apply","应用","套用","Apply"},
  new[]{"common.stop","停止","停止","Stop"},
  new[]{"common.undo","撤销","復原","Undo"},
  new[]{"common.redo","重做","重做","Redo"},
  new[]{"common.reset","复位","重設","Reset"},
  new[]{"common.retry","重试","重試","Retry"},
  new[]{"status.offline","已离线","已離線","Offline"},
  new[]{"status.recording","正在录音","正在錄音","Recording"},
  new[]{"status.internal_send_off","内置发送已关闭","內建傳送已關閉","Internal send off"},
  new[]{"bus.monitor.local","本地监听 A1–A3","本機監聽 A1–A3","Local monitor A1–A3"},
  new[]{"bus.send.internal","内置发送 B1–B2","內建傳送 B1–B2","Internal send B1–B2"},
  new[]{"param.gain","增益","增益","Gain"},
  new[]{"param.pitch","音高","音高","Pitch"},
  new[]{"unit.db","dB","dB","dB"},
  new[]{"unit.ms","ms","ms","ms"},
  new[]{"settings.language","界面语言","介面語言","Interface language"},
  new[]{"theme.current","当前主题","目前主題","Current theme"},
  new[]{"dialog.save_preset.title","保存预设","儲存預設","Save preset"},
  new[]{"error.file_unavailable","文件不可用，请重新选择","檔案無法使用，請重新選擇","File unavailable. Choose it again."},
  new[]{"notice.discard_draft","关闭将丢失未应用的试听，继续？","關閉將遺失未套用的試聽，要繼續嗎？","Closing will discard the unapplied preview. Continue?"},
  new[]{"count.items","{0} 项","{0} 項","{0} items"},
  new[]{"nav.home","首页","首頁","Home"},
  new[]{"nav.mix","专业调音台","專業調音台","Mixer"},
  new[]{"nav.dub","配音工作台","配音工作台","Dubbing"},
  new[]{"nav.set","设置中心","設定中心","Settings"},
  new[]{"nav.library","音色与素材库","音色與素材庫","Library"},
  new[]{"nav.live","实时变声","即時變聲","Live voice"},
  new[]{"nav.compare","调音对比","調音對比","Compare"},
  new[]{"nav.params","专业参数","專業參數","Parameters"},
  new[]{"nav.rvc","RVC 参数","RVC 參數","RVC controls"},
  new[]{"nav.device","设备与路由","裝置與路由","Devices"},
  new[]{"nav.pref","偏好与诊断","偏好與診斷","Preferences"},
  new[]{"nav.voicepick","音色选择","音色選擇","Voices"},
  new[]{"nav.ref","参考音色","參考音色","Reference"},
  new[]{"nav.media","素材库","素材庫","Media"},
  new[]{"nav.models2","模型仓库","模型倉庫","Model hub"},
  new[]{"nav.voicecard","音色卡片","音色卡片","Voice cards"},
  new[]{"nav.mini","极简","極簡","Minimal"},
  new[]{"nav.classic","经典工作台","經典工作台","Classic"},
  new[]{"nav.tuning","变声参数","變聲參數","Voice settings"},
  new[]{"nav.route","混音与送麦","混音與送麥","Mix and send"},
  new[]{"desk.simple","简洁布局","簡潔布局","Compact"},
  new[]{"desk.pro","专业布局","專業布局","Studio"},
  new[]{"desk.reset","重排","重排","Arrange"},
  new[]{"desk.save","保存布局","儲存布局","Save layout"},
  new[]{"desk.ear","仅耳返","僅耳返","Monitor"},
  new[]{"desk.live","应用到实时","套用到即時","Apply live"},
  new[]{"desk.drop","放弃试听","放棄試聽","Discard"},
  new[]{"desk.float","浮出","浮出","Pop"},
  new[]{"desk.history","历史与快照","歷史與快照","History"},
  new[]{"desk.wave","双路示波","雙路示波","Waveforms"},
  new[]{"desk.meters","通道电平","通道電平","Meters"},
  new[]{"desk.eq","后级均衡 · dB","後級均衡 · dB","Post EQ · dB"},
  new[]{"desk.dyn","动态处理","動態處理","Dynamics"},
  new[]{"desk.engine","引擎与路由","引擎與路由","Engine / routing"},
  new[]{"desk.freeze","冻结","凍結","Hold"},
  new[]{"desk.spectrum","频谱","頻譜","FFT"},
  new[]{"desk.input","输入","輸入","Input"},
  new[]{"desk.out","变声后","變聲後","Wet"},
  new[]{"desk.shot","存快照","存快照","Save"},
  new[]{"param.formant","共振峰","共振峰","Formant"},
  new[]{"param.low","低频","低頻","Bass"},
  new[]{"param.mid","中频","中頻","Mid"},
  new[]{"param.high","高频","高頻","Treble"},
  new[]{"param.pitch2","音高","音高","Pitch"},
  new[]{"param.shift","移调","移調","Shift"},
  new[]{"home.start","开始变声","開始變聲","Start"},
  new[]{"home.stop","停止变声","停止變聲","Stop"},
  new[]{"pref.room","工作环境","工作環境","Workspace"},
  new[]{"pref.home","默认首页","預設首頁","Home"},
  new[]{"pref.ctrl","调参控件","調參控制項","Controls"},
  new[]{"pref.edit","编辑主题","編輯主題","Edit theme"},
  new[]{"pref.load","导入主题","匯入主題","Import"},
  new[]{"pref.save","导出主题","匯出主題","Export"},
  new[]{"pref.style","外观","外觀","Appearance"},
  new[]{"pref.diag","诊断","診斷","Diagnostics"},
  new[]{"pref.account","账号","帳號","Account"},
  new[]{"pref.lang","语言","語言","Language"},
  new[]{"pref.pack","导入语言包","匯入語言包","Load language"},
  new[]{"pref.speed","性能档位","效能檔位","Performance"},
  new[]{"pref.rec","录音文件","錄音檔案","Recordings"},
  new[]{"pref.route","录音目录","錄音目錄","Folder"},
  new[]{"pref.open","打开文件夹","開啟資料夾","Open folder"},
  new[]{"desk.return","关闭返回工作区","關閉返回工作區","Close to dock"},
  new[]{"desk.resume","继续","繼續","Resume"},
  new[]{"desk.waveMode","波形","波形","Wave"},
  new[]{"desk.gpu","启用 GPU","啟用 GPU","Use GPU"},
  new[]{"desk.software","软件绘图","軟體繪圖","Use WPF"},
  new[]{"tray.open","打开 VoxMorph","開啟 VoxMorph","Open VoxMorph"},
  new[]{"tray.cancel","取消当前联网任务","取消目前連線工作","Cancel network task"},
  new[]{"tray.off","一键离线","一鍵離線","Go offline"},
  new[]{"tray.stop","内置外发急停","內建外送急停","Stop internal sends"},
  new[]{"tray.exit","退出","退出","Exit"},
  new[]{"pref.dir","更改目录","更改目錄","Browse"},
 };
 static readonly Dictionary<string,string[]> localized=translations.GroupBy(x=>x[1]).ToDictionary(x=>x.Key,x=>x.First());
 Dictionary<string,string> pack084;
 int parent084;
 string local084(string text){
  if(text==null||conf==null||conf.locale084==0)return text;
  string[] row;
  if(!localized.TryGetValue(text,out row))return text;
  string value;
  if(conf.locale084==3&&pack084!=null&&pack084.TryGetValue(row[0],out value))return value;
  return row[conf.locale084==3?parent084+1:conf.locale084==2?3:conf.locale084==1?2:1];
 }
 class TextData {
  int i;string s;
  public int parent,unknown;
  public string culture,name,author,license,baseCulture;
  public TextData(string text){s=text;}
  void ws(){while(i<s.Length&&" \r\n\t".IndexOf(s[i])>=0)i++;}
  bool take(char c){ws();if(i<s.Length&&s[i]==c){i++;return true;}return false;}
  string str(){
   ws();int from=i;
   if(!take('"'))throw new InvalidDataException();
   while(i<s.Length){
    char c=s[i++];
    if(c=='"'){
     string text=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<string>(s.Substring(from,i-from));
     if(text.Length>2000||Regex.IsMatch(text,@"[\p{Cf}\p{Cs}<>\\]|[^\S \n]|://|[A-Za-z]:/")||text.Any(ch=>char.IsControl(ch)&&ch!='\n'))throw new InvalidDataException();
     if(Regex.IsMatch(text,@"(?i)(?:^|\s)(?:\.\.?/|/|www\.|file:|data:|javascript:)|\S+/\S+\.[a-z0-9]{1,8}\b|!\[|\]\("))throw new InvalidDataException();
     return text;
    }
    if(c<32)throw new InvalidDataException();
    if(c=='\\'&&(i==s.Length||"\"\\/bfnrtu".IndexOf(s[i++])<0))throw new InvalidDataException();
   }
   throw new InvalidDataException();
  }
  public Dictionary<string,string> parse(){
   var keys=new HashSet<string>();var items=new Dictionary<string,string>();
   if(!take('{'))throw new InvalidDataException();
   do{
    string key=str();if(!keys.Add(key)||!take(':'))throw new InvalidDataException();ws();
    if(key=="schemaVersion"){if(!take('1'))throw new InvalidDataException();}
    else if(key=="strings"){
     if(!take('{'))throw new InvalidDataException();
     do{
      string id=str();if(!Regex.IsMatch(id,@"\A[a-zA-Z0-9._-]{1,128}\z")||!take(':')||items.Count>=20000)throw new InvalidDataException();
      string value=str();
      var src=translations.FirstOrDefault(x=>x[0]==id);
      if(src!=null){
       Func<string,string> args=x=>string.Join(",",Regex.Matches(x,@"\{[A-Za-z_]\w*\}").Cast<Match>().Select(m=>m.Value).OrderBy(t=>t));
       if(string.IsNullOrWhiteSpace(value)||args(value)!=args(src[1])||Regex.IsMatch(Regex.Replace(value,@"\{[A-Za-z_]\w*\}",""),"[{}]"))throw new InvalidDataException();
      }
      if(items.ContainsKey(id))throw new InvalidDataException();
      items.Add(id,value);
      if(src==null)unknown++;
     }while(take(','));
     if(!take('}'))throw new InvalidDataException();
    }else if(new[]{"culture","name","author","license","baseCulture"}.Contains(key)){
     string v=str();if(v.Length>(key=="name"?60:80))throw new InvalidDataException();
     if(key=="culture"){
      if(!Regex.IsMatch(v,@"\A[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*\z"))throw new InvalidDataException();
      try{culture=System.Globalization.CultureInfo.GetCultureInfo(v).Name;}
      catch(ArgumentException){throw new InvalidDataException();}
     }
     if(key=="baseCulture"){
      switch(v.ToLowerInvariant()){
       case "zh-hant":case "zh-tw":case "zh-hk":parent=1;baseCulture="zh-Hant";break;
       case "en":case "en-us":case "en-gb":parent=2;baseCulture="en";break;
       case "zh-hans":case "zh-cn":baseCulture="zh-Hans";break;
      }
     }
     if(key=="author")author=v;if(key=="name")name=v;if(key=="license")license=v;
    }else throw new InvalidDataException();
   }while(take(','));
   if(!take('}'))throw new InvalidDataException();ws();
   if(i!=s.Length||!keys.Contains("schemaVersion")||!keys.Contains("culture")||!items.Keys.Any(k=>translations.Any(x=>x[0]==k)))throw new InvalidDataException();
   foreach(string k in items.Keys.Where(k=>!translations.Any(x=>x[0]==k)).ToArray())items.Remove(k);
   return items;
  }
 }
 string langPath{get{return Path.Combine(home,"community.json");}}
 void loadLocale(){
  pack084=null;parent084=0;
  if(conf.locale084<0||conf.locale084>3)conf.locale084=0;
  if(!File.Exists(langPath)){if(conf.locale084==3)conf.locale084=0;return;}
  try{
   plainMigrationPath084(langPath);
   using(var f=File.OpenRead(langPath)){
    var reader=new TextData(readLimited(f,1048576));
    pack084=reader.parse();parent084=reader.parent;
   }
  }
  catch{if(conf.locale084==3)conf.locale084=0;error="语言包损坏，保留原文件";}
 }
 void changeLocale084(int index,string data){
  if(!canSave||readOnlyMigration||index<0||index>3)throw new InvalidDataException();
  var oldPack=pack084;int oldIndex=conf.locale084,oldParent=parent084;
  byte[] previous=null;
  bool written=false;
  try{
   if(data!=null){
    if(index!=3||System.Text.Encoding.UTF8.GetByteCount(data)>1048576)throw new InvalidDataException();
    var reader=new TextData(data);
    var next=reader.parse();
    if(File.Exists(langPath)){
     plainMigrationPath084(langPath);
     using(var f=File.OpenRead(langPath))previous=ReadAllLimited084(f,1048576);
     migrationWrite084(langPath+".bak",previous);
    }
    migrationWriteText084(langPath,data);written=true;
    pack084=next;parent084=reader.parent;
   }
   if(index==3&&pack084==null)throw new InvalidDataException();
   conf.locale084=index;
   migrationWriteText084(cfg,json.Serialize(conf));
  }catch{
   conf.locale084=oldIndex;pack084=oldPack;parent084=oldParent;
   if(written){if(previous==null)File.Delete(langPath);else migrationWrite084(langPath,previous);}
   throw;
  }
  render();
  if(visual!=null){
   visual.Title="VoxMorph   /   "+local084("可视化工作区");
   savePlan();visual.Background=Background;rebuildDesk();tickDesk(null,EventArgs.Empty);
  }
  refreshTrayText084();
 }
 void importLanguage(){
  var file=new Microsoft.Win32.OpenFileDialog{Filter="UTF-8 JSON|*.json"};
  if(file.ShowDialog()!=true)return;
  try{
   plainMigrationPath084(file.FileName);
   if(!Path.GetExtension(file.FileName).Equals(".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
   string data;using(var stream=File.OpenRead(file.FileName))data=readLimited(stream,1048576);
   var reader=new TextData(data);var dict=reader.parse();
   if(MessageBox.Show(this,(reader.name??"未命名")+" · "+reader.culture+"\n作者 "+(reader.author??"未声明")+" · 许可 "+(reader.license??"未声明")+
    "\n可用 "+dict.Count+"，忽略 "+reader.unknown+"，缺失 "+(translations.Length-dict.Count)+"，回退 "+(reader.baseCulture??"zh-Hans（未指定或不支持）")+"\n"+
    string.Join("\n",dict.Take(4).Select(kv=>kv.Key+"  "+kv.Value.Substring(0,Math.Min(50,kv.Value.Length))))+
    "\n保存并应用？","语言预览",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   changeLocale084(3,data);
  }catch{error="语言包无效或无法保存，保留原设置";}
 }
 F languagePanel(){
  string[] lang=pack084==null?new[]{"简体中文","繁體中文","English"}:new[]{"简体中文","繁體中文","English","Community"};
  return row("92 * 6 150",T("语言"),combo(lang,lang[conf.locale084],v=>{try{changeLocale084(Array.IndexOf(lang,v),null);}catch{error="无法保存语言选择";render();}}),null,btn("导入语言包",importLanguage));
 }
}
