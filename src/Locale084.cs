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
  new[]{"count.items","{count} 项","{count} 項","{count} items"},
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
  new[]{"safety.cut","外发急停","外送急停","Stop sends"},
  new[]{"safety.shortcut","外发急停  Ctrl+F12","外送急停  Ctrl+F12","Stop · Ctrl+F12"},
  new[]{"safety.reset","解除外发急停","解除外送急停","Reset send lock"},
  new[]{"safety.stopped","内置外发已急停","內建外送已急停","Internal sends stopped"},
  new[]{"safety.off","发送关闭","傳送關閉","Send off"},
  new[]{"safety.on","发送已启用","傳送已啟用","Send enabled"},
  new[]{"safety.unverified","对端未验证","對端未驗證","Receiver unverified"},
  new[]{"safety.call","对端未验证，需在实际通话中确认","對端未驗證，需於實際通話中確認","Remote audio is unverified. Check it in a call."},
  new[]{"safety.read","本地读回检查","本機讀回檢查","Local loopback"},
  new[]{"safety.route","送麦路径","送麥路徑","Mic routing"},
  new[]{"safety.mute","全局静音","全域靜音","Mute all"},
  new[]{"safety.unmute","解除静音","解除靜音","Unmute"},
  new[]{"safety.local","本地离线模式   ·   0.8.4","本機離線模式   ·   0.8.4","Local mode · 0.8.4"},
  new[]{"desk.draft","仅耳返草稿","僅耳返草稿","Monitor draft"},
  new[]{"desk.real","实时参数","即時參數","Live settings"},
  new[]{"desk.listen","（请先开启变声和耳返）","（請先開啟變聲和耳返）"," (enable voice and monitor)"},
  new[]{"desk.track","双轨","雙軌","Dual"},
  new[]{"desk.unaligned","未对齐","未對齊","Unaligned"},
  new[]{"desk.wait","采集中","擷取中","Collecting"},
  new[]{"desk.fail","分析不可用","分析無法使用","Analysis unavailable"},
  new[]{"desk.mic","麦克风","麥克風","Microphone"},
  new[]{"desk.peak","峰","峰值","Peak"},
  new[]{"desk.clip","削波","削波","Clipping"},
  new[]{"desk.monitor","监听 A1","監聽 A1","Monitor A1"},
  new[]{"desk.send","发送 B1","傳送 B1","Send B1"},
  new[]{"net.cancel","取消此任务","取消此工作","Cancel task"},
  new[]{"net.revoke","撤销本用途","撤銷此用途","Revoke access"},
  new[]{"net.purpose","仓库清单","儲存庫清單","Catalog list"},
  new[]{"net.preview","在线试听","線上試聽","Online preview"},
  new[]{"net.model","模型文件","模型檔案","Model files"},
  new[]{"net.privacy","隐私 · 模型仓库","隱私 · 模型儲存庫","Privacy · Model hub"},
  new[]{"net.ephemeral","仅本次启动有效，不管理第三方应用","僅本次啟動有效，不管理第三方應用程式","This session only. Other apps are unaffected."},
  new[]{"net.history","请求记录","請求紀錄","Requests"},
  new[]{"net.allowed","已允许","已允許","Allowed"},
  new[]{"net.blocked","已禁用","已停用","Blocked"},
  new[]{"net.cancelling","取消中，正在清理本次任务…","取消中，正在清理本次工作…","Cancelling and cleaning up…"},
  new[]{"net.policy","取消任务保留授权。撤销仅关闭本用途。一键离线关闭三项仓库授权。","取消工作保留授權。撤銷僅關閉此用途。一鍵離線關閉三項儲存庫授權。","Cancel keeps permission. Revoke blocks this purpose. Go offline blocks all three model hub permissions."},
  new[]{"net.disabled","仓库联网已禁用，不控制其他应用。","儲存庫連線已停用，不控制其他應用程式。","Model hub access is off. Other apps are unaffected."},
  new[]{"net.search","搜索模型","搜尋模型","Find models"},
  new[]{"net.download","下载","下載","Download"},
  new[]{"net.searchGo","搜索","搜尋","Search"},
  new[]{"net.remove","移除","移除","Remove"},
  new[]{"net.add","添加仓库","新增儲存庫","Add catalog"},
  new[]{"net.address","仓库地址","儲存庫位址","Catalog URL"},
  new[]{"net.alias","备注名","備註名稱","Label"},
  new[]{"voice.ref","本人参考音  ·  2–15 秒","本人參考音  ·  2–15 秒","My reference · 2–15 s"},
  new[]{"voice.import","导入本人录音","匯入本人錄音","Load my clip"},
  new[]{"voice.playRef","试听参考音","試聽參考音","Play reference"},
  new[]{"voice.clear","清空录音","清空錄音","Clear clips"},
  new[]{"voice.routeIn","输入原声 → 本人音色","輸入原聲 → 本人音色","Input → my voice"},
  new[]{"voice.load","导入输入原声","匯入輸入原聲","Load input"},
  new[]{"voice.hear","试听输入原声","試聽輸入原聲","Play input"},
  new[]{"voice.toMe","转换为我的音色","轉換為我的音色","Use my voice"},
  new[]{"voice.hint","选择男声或女声干声，每次 1–15 秒。","選擇男聲或女聲乾聲，每次 1–15 秒。","Choose a dry male or female clip, 1–15 seconds."},
  new[]{"voice.tts","本人音色说新话   ·   前往情感配音","本人音色說新話   ·   前往情感配音","New speech in my voice · Open dubbing"},
  new[]{"voice.toModel","本人选区 → 模型音色","本人選區 → 模型音色","My selection → model"},
  new[]{"voice.male","男声 p226 · 同声别","男聲 p226 · 同聲別","p226 · Male"},
  new[]{"voice.female","女声 p231 · 跨声别","女聲 p231 · 跨聲別","p231 · Female"},
  new[]{"voice.latest","最近成功结果","最近成功結果","Last successful result"},
  new[]{"voice.play","试听结果","試聽結果","Play result"},
  new[]{"voice.stop","停止试听","停止試聽","Stop preview"},
  new[]{"voice.export","导出 WAV","匯出 WAV","Export WAV"},
  new[]{"skin.pick","选择背景图","選擇背景圖","Choose image"},
  new[]{"skin.solid","纯色","純色","Solid"},
  new[]{"skin.gradient","两色渐变","雙色漸層","Gradient"},
  new[]{"skin.preview","预览","預覽","Preview"},
  new[]{"skin.save","保存并应用","儲存並套用","Save and apply"},
  new[]{"profile.title","当前档案 · DSP 预设","目前檔案 · DSP 預設","Current profile · DSP presets"},
  new[]{"profile.import","导入 DSP 预设","匯入 DSP 預設","Import DSP"},
  new[]{"profile.migrate","整库迁移","整庫移轉","Migrate profile"},
  new[]{"profile.backup","备份","備份","Back up"},
  new[]{"profile.restore","恢复 DSP 备份","還原 DSP 備份","Restore DSP"},
  new[]{"profile.choose","逐项选择要迁移的内容","逐項選擇要移轉的內容","Choose what to migrate"},
  new[]{"profile.accept","确认选择","確認選擇","Confirm"},
  new[]{"profile.keep","保留当前","保留目前版本","Keep current"},
  new[]{"profile.skip","跳过","略過","Skip"},
  new[]{"profile.rename","另存为","另存新檔","Save as"},
  new[]{"profile.replace","替换同名","取代同名項目","Replace"},
  new[]{"profile.add","导入","匯入","Import"},
  new[]{"profile.readonly","档案恢复 · 只读","檔案復原 · 唯讀","Profile recovery · Read only"},
  new[]{"profile.inspect","重新检查备份","重新檢查備份","Check backups"},
  new[]{"status.recordShort","录音","錄音","Rec"},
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
       Func<string,string> args=x=>string.Join(",",Regex.Matches(x,@"\{[A-Za-z_][A-Za-z0-9_]*\}").Cast<Match>().Select(m=>m.Value).OrderBy(t=>t));
       if(string.IsNullOrWhiteSpace(value)||args(value)!=args(src[1])||Regex.IsMatch(Regex.Replace(value,@"\{[A-Za-z_][A-Za-z0-9_]*\}",""),"[{}]"))throw new InvalidDataException();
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
