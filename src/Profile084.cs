using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Web.Script.Serialization;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 string vault084{get{return Path.Combine(home,"DspBackups");}}
 bool idle084(){return logged&&canSave&&!clipBusy&&!running&&!rec&&!externalRvcActive&&takeButton==null&&visual==null&&sendMuted;}
 Preset safePreset084(Preset source){
  validatePreset(source);
  if(source.engine!="DSP")throw new InvalidDataException("仅接受 DSP");
  var p=new Preset{values=(float[])source.values.Clone(),schemaVersion=2};
  // No source devices, identity, network, model bindings, monitoring or unmute.
  Array.Copy(source.mix.k,2,p.mix.k,2,12);
  p.mix.k[16]=source.mix.k[16];p.mix.k[17]=source.mix.k[17];
  p.mic=conf.current.mic;p.output=conf.current.output;p.head=conf.current.head;
  return p;
 }
 Dictionary<string,Preset> planImport084(string text){
  var src=json.Deserialize<Dictionary<string,object>>(text);
  if(!src.ContainsKey("current")||!src.ContainsKey("presets")||src.ContainsKey("schemaVersion"))throw new InvalidDataException("不是受支持的 0.8.3 配置");
  var incoming=json.ConvertToType<Dictionary<string,Preset>>(src["presets"]);
  if(incoming==null||incoming.Count>500)throw new InvalidDataException("预设列表无效");
  var result=new Dictionary<string,Preset>(conf.presets);
  Action<string,Preset> add=(name,source)=>{
   if(string.IsNullOrWhiteSpace(name)||name.Length>64||name.Any(char.IsControl))throw new InvalidDataException("名称无效");
   var safe=safePreset084(source);string key=name;
   for(int i=1;;i++){
    if(!defaults.ContainsKey(key)&&!result.ContainsKey(key)){result[key]=safe;break;}
    if(result.ContainsKey(key)&&json.Serialize(safePreset084(result[key]))==json.Serialize(safe))break;
    key=name+" · 083-"+i;
   }
  };
  foreach(var item in incoming)add(item.Key,item.Value);
  add("0.8.3 当前音色",json.ConvertToType<Preset>(src["current"]));
  return result;
 }
 string backupDsp084(){
  if(!idle084())throw new InvalidOperationException("请关闭工作区、停止音频和文件任务");
  Directory.CreateDirectory(vault084);
  var file=Path.Combine(vault084,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")+".json");
  var text=json.Serialize(conf.presets);
  using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   var bytes=Encoding.UTF8.GetBytes(text);f.Write(bytes,0,bytes.Length);f.Flush(true);
  }
  if(File.ReadAllText(file)!=text)throw new IOException("快照校验失败");
  return file;
 }
 void commitDsp084(Dictionary<string,Preset> data){
  if(data==null)throw new InvalidDataException();
  foreach(var p in data.Values){validatePreset(p);if(p.engine!="DSP")throw new InvalidDataException();}
  var candidate=json.Deserialize<Config>(json.Serialize(conf));
  candidate.presets=data;
  string contents=json.Serialize(candidate);
  if(json.Deserialize<Config>(contents).presets.Count!=data.Count)throw new InvalidDataException();
  backupDsp084();
  string tmp=cfg+"."+Guid.NewGuid().ToString("N")+".tmp";
  using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   var b=Encoding.UTF8.GetBytes(contents);f.Write(b,0,b.Length);f.Flush(true);
  }
  if(File.ReadAllText(tmp)!=contents)throw new IOException("配置校验失败");
  if(File.Exists(cfg))File.Replace(tmp,cfg,cfg+".before-import");else File.Move(tmp,cfg);
  conf.presets=data;
 }
 void migrate084(bool restore){
  if(!idle084()){error="请先停止音频、关闭可视化工作区";return;}
  try{
   var picker=new Microsoft.Win32.OpenFileDialog{Title=restore?"选择当前档案的 DSP 备份":"只读选择 0.8.3 配置文件",Filter="JSON|*.json"};
   if(restore){if(!Directory.Exists(vault084)){error="暂无备份";return;}picker.InitialDirectory=vault084;}
   if(picker.ShowDialog(this)!=true)return;
   string path=Path.GetFullPath(picker.FileName);string dir=Path.GetDirectoryName(path);
   if(!localFolder(dir)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("需要本地普通文件");
   if(restore?!string.Equals(dir,vault084,StringComparison.OrdinalIgnoreCase):
    !string.Equals(Path.GetFileName(path),"preferences-v083.json",StringComparison.OrdinalIgnoreCase)||
    dir.StartsWith(Path.GetDirectoryName(home),StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("请选旧版 preferences-v083.json 或当前档案下的本地备份");
   string text;
   using(var file=File.OpenRead(path))text=readLimited(file,2097152).TrimStart('\uFEFF');
   var next=restore?json.Deserialize<Dictionary<string,Preset>>(text):planImport084(text);
   if(!restore&&next.Count==conf.presets.Count){error="没有新增预设";return;}
   string detail=restore?"用所选备份替换本档案预设列表，先保存当前列表。":"只追加 DSP 音色，同名冲突另存。不导入设备、账号、声纹或素材。";
   if(MessageBox.Show(this,detail+"\n当前 "+conf.presets.Count+" 项 → "+next.Count+" 项\n不更换当前音色。继续？","确认变更",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   commitDsp084(next);error="预设列表已更新，发送保持关闭";render();
  }catch{error="未能迁移，请检查源配置、版本和存储空间";}
 }
 F profilePanel084(){
  return box(stack(title("当前档案 · DSP 预设"),gap(),
   row("* 5 * 5 * 5 *",btn("导入 DSP 预设",()=>migrate084(false)),null,
   btn("整库迁移",migrateProfile084),null,
   btn("备份",delegate{try{backupDsp084();error="已备份当前 DSP 预设";}catch{error="备份失败，请检查工作区、音频状态与目录";}}),null,
   btn("恢复 DSP 备份",()=>migrate084(true))),gap(),
   T("DSP 导入只处理预设；整库迁移会先备份当前配置与配音工程，再从所选 0.8.3 目录迁移，不带账号、日志或外部素材。",13,"sub")));
 }
}
