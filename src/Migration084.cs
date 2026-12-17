using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Forms=System.Windows.Forms;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 public class ProfileMigrationPlan084 {
  public Config config;
  public Dub project;
  public bool hasProject;
  public string sourceDir,oldDubDir,assetDir;
  public Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public string targetConfig,targetProject;
  public int externalRefs;
  public List<string> internalFiles=new List<string>();
  public int presetCount,sceneCount,voiceCount,cueCount,assetCount;
 }
 public class ProfileMigrationJournal084 {
  public int schemaVersion=1;
  public string manifestHash;
  public string id,sourceDir,stageDir,assetDir;
  public bool hadPreferences,rewroteProject,hadProject;
  public string preferencesBackup,candidateConfig,candidateProject,projectBackup,preferencesHash,projectHash;
 }
 string migrationMarker084{get{return Path.Combine(home,"profile-migration-084.json");}}
 string migrationRoot084{get{return Path.Combine(home,"Migration084");}}

 static bool migrationUnder084(string path,string root){
  try{
   string p=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   string r=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   return p.Equals(r,StringComparison.OrdinalIgnoreCase)||p.StartsWith(r+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 static string migrationHash084(byte[] data){
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
 }
 static void plainMigrationPath084(string path){
  if(string.IsNullOrWhiteSpace(path)||path.Length<3||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0||
     new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Network)throw new InvalidDataException("仅允许本机普通路径");
  string full=Path.GetFullPath(path);
  for(string p=Path.GetPathRoot(full);p!=full;){
   int end=full.IndexOf('\\',p.Length);
   p=end<0?full:full.Substring(0,end+1);
   if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("路径含重解析点");
  }
 }
 static string optionalHash084(string file){
  if(!File.Exists(file))return null;
  plainMigrationPath084(file);return migrationHashFile084(file);
 }
 static string migrationHashFile084(string file){
  using(var stream=File.OpenRead(file))return migrationHash084(ReadAllLimited084(stream,64L*1024*1024));
 }
 static byte[] ReadAllLimited084(Stream source,long limit){
  using(var dest=new MemoryStream()){
   byte[] b=new byte[65536];int n;
   while((n=source.Read(b,0,b.Length))>0){
    if(dest.Length+n>limit)throw new InvalidDataException("迁移数据超限");
    dest.Write(b,0,n);
   }
   return dest.ToArray();
  }
 }
 static void migrationWrite084(string file,byte[] data){
  string dir=Path.GetDirectoryName(file);
  if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.WriteThrough)){
    f.Write(data,0,data.Length);f.Flush(true);
   }
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }catch{try{File.Delete(tmp);}catch{};throw;}
 }
 static void migrationWriteText084(string file,string text){
  migrationWrite084(file,new UTF8Encoding(false).GetBytes(text));
 }
 static void migrationCopy084(string source,string dest){
  if(File.Exists(dest))throw new IOException("迁移目标已存在");
  string dir=Path.GetDirectoryName(dest);
  if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
  using(var input=File.OpenRead(source))
  using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.WriteThrough)){
   input.CopyTo(output);output.Flush(true);
  }
  File.SetLastWriteTimeUtc(dest,File.GetLastWriteTimeUtc(source));
 }
 string migrationReadText084(string file,long limit){
  using(var stream=File.OpenRead(file))return new UTF8Encoding(false,true).GetString(ReadAllLimited084(stream,limit)).TrimStart('\uFEFF');
 }
 void validateMigrationConfig084(Config data){
  if(data==null||data.current==null||data.presets==null||data.refs==null||data.voices==null||data.scenes==null||data.ai==null||data.reference==null)
   throw new InvalidDataException("0.8.3 配置缺项");
  validatePreset(data.current);
  foreach(var x in data.presets.Values)validatePreset(x);
  foreach(var x in data.refs.Values.Concat(data.voices.Values).Concat(new[]{data.ai,data.reference}))validateMix(x);
  if(data.current.engine!="DSP"||data.presets.Values.Any(x=>x.engine!="DSP"))throw new InvalidDataException("0.8.3 配置含不支持的引擎预设");
  validateBoard(data.board);
  foreach(var pair in data.scenes){validateName(pair.Key);validateScene(pair.Value);}
  if(!factory.Contains(data.scene)&&!data.scenes.ContainsKey(data.scene??""))data.scene="自定义";
 }
 void validateMigrationProject084(Dub d){
  if(d==null||d.lines==null||d.assets==null)throw new InvalidDataException("0.8.3 配音工程缺项");
  if(d.assets.Any(x=>x==null||x.id==null||x.id.Length!=32||x.start<0||x.end<=x.start||x.end>60*clipRate))throw new InvalidDataException("0.8.3 工程素材无效");
  var ids=new HashSet<string>(d.assets.Select(a=>a.id),StringComparer.Ordinal);
  if(ids.Count!=d.assets.Count||(!string.IsNullOrEmpty(d.active)&&!ids.Contains(d.active)))throw new InvalidDataException("素材 ID 重复或活动卡失联");
  if(d.lines.Any(x=>x==null||x.id<1||x.id>=d.next||x.text==null||(!string.IsNullOrEmpty(x.card)&&!ids.Contains(x.card)))||
     d.next<1||d.lines.Select(x=>x.id).Distinct().Count()!=d.lines.Count)throw new InvalidDataException("句子编号、序号或音色卡引用无效");
  if(d.lines.Any(x=>x==null||float.IsNaN(x.gain)||x.pause<0||x.pause>5000||Math.Abs(x.gain)>18))throw new InvalidDataException("0.8.3 工程句子无效");
 }
 static string migrationRemapPath084(string path,string oldRoot,string newRoot){
  if(string.IsNullOrEmpty(path))return path;
  try{
   string full=Path.GetFullPath(path);
   string root=Path.GetFullPath(oldRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   if(full.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
    return Path.Combine(newRoot,full.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
  }catch{}
  return path;
 }
 void migrationRemapProject084(Dub d,string oldRoot,string newRoot){
  foreach(var a in d.assets)a.path=migrationRemapPath084(a.path,oldRoot,newRoot);
  foreach(var c in d.lines){
   c.audio=migrationRemapPath084(c.audio,oldRoot,newRoot);
   c.old=migrationRemapPath084(c.old,oldRoot,newRoot);
  }
 }
 ProfileMigrationPlan084 planProfile084(string sourceDir){
  if(string.IsNullOrWhiteSpace(sourceDir))throw new InvalidDataException("请选择 0.8.3 档案目录");
  sourceDir=Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
  if(!localFolder(sourceDir)||(File.GetAttributes(sourceDir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("请选择本地普通文件夹");
  string profiles=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoxMorph","0.8.4");
  if(migrationUnder084(sourceDir,profiles))throw new InvalidDataException("不能从当前 0.8.4 档案读取整库迁移");
  string pref=Path.Combine(sourceDir,"preferences-v083.json");
  if(!File.Exists(pref)||(File.GetAttributes(pref)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("所选目录缺少 preferences-v083.json");
  plainMigrationPath084(pref);
  string prefHash=migrationHashFile084(pref);
  var data=json.Deserialize<Config>(migrationReadText084(pref,2L*1024*1024));
  validateMigrationConfig084(data);
  data.catalogs=new Dictionary<string,string>();
  data.imports=data.imports??new Dictionary<string,string>();
  data.resource082="";
  data.rvcGuiRoot="";data.vmPanel="";
  data.publishId="";
  data.path=conf.path;
  data.customSkin=null;
  data.recipient084=new Dictionary<string,bool>();
  data.retry084=false;data.fallback084="";
  var plan=new ProfileMigrationPlan084{config=data,sourceDir=sourceDir,presetCount=data.presets.Count,sceneCount=data.scenes.Count,voiceCount=data.voices.Count+data.refs.Count};
  plan.hashes.Add(pref,prefHash);
  plan.targetConfig=optionalHash084(cfg);plan.targetProject=optionalHash084(projectFile);
  string projectPath=Path.Combine(sourceDir,"Dubbing-083.json");
  if(File.Exists(projectPath)){
   if((File.GetAttributes(projectPath)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("配音工程不能是重解析文件");
   plainMigrationPath084(projectPath);
   plan.hashes.Add(projectPath,migrationHashFile084(projectPath));
   var d=json.Deserialize<Dub>(migrationReadText084(projectPath,16L*1024*1024));
   validateMigrationProject084(d);
   plan.project=d;plan.hasProject=true;plan.oldDubDir=Path.Combine(sourceDir,"Dubbing-083");
   do{plan.assetDir=Path.Combine(dubDir,"import-"+Guid.NewGuid().ToString("N").Substring(0,12));}
   while(Directory.Exists(plan.assetDir)||File.Exists(plan.assetDir));
   var lengths=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
   Action<string,Asset> inspectFile=(path,assetItem)=>{
    if(string.IsNullOrWhiteSpace(path))throw new InvalidDataException("素材缺少路径");
    if(!migrationUnder084(path,plan.oldDubDir)){plan.externalRefs++;return;}
    string full=Path.GetFullPath(path);plainMigrationPath084(full);
    int length;
    if(!lengths.TryGetValue(full,out length)){
     plan.hashes.Add(full,migrationHashFile084(full));
     length=decode(full).Length;lengths.Add(full,length);plan.internalFiles.Add(full);
    }
    if(assetItem!=null&&(assetItem.end>length||File.GetLastWriteTimeUtc(full).Ticks!=assetItem.stamp))
     throw new InvalidDataException("素材时间已变化或选区超出音频");
   };
   foreach(var a in d.assets)inspectFile(a.path,a);
   foreach(var c in d.lines){
    if(!string.IsNullOrEmpty(c.audio))inspectFile(c.audio,null);
    if(!string.IsNullOrEmpty(c.old))inspectFile(c.old,null);
   }
   migrationRemapProject084(d,plan.oldDubDir,plan.assetDir);
   plan.cueCount=d.lines.Count;plan.assetCount=d.assets.Count;
  }
  return plan;
 }
 void applyProfile084(ProfileMigrationPlan084 plan,int interruptAt){
  if(plan==null||plan.config==null)throw new InvalidDataException("迁移计划为空");
  if(File.Exists(migrationMarker084)||optionalHash084(cfg)!=plan.targetConfig||optionalHash084(projectFile)!=plan.targetProject||
     plan.hashes.Any(pair=>optionalHash084(pair.Key)!=pair.Value))throw new IOException("预览后档案已改变，请重新检查");
  if(plan.hasProject&&plan.externalRefs>0)throw new InvalidDataException("存在未核对的外部引用，请保留当前工程");
  if(plan.hasProject&&(Directory.Exists(plan.assetDir)||File.Exists(plan.assetDir)))throw new IOException("候选目录已存在");
  plainMigrationPath084(home);
  if(Directory.Exists(dubDir))plainMigrationPath084(dubDir);
  if(Directory.Exists(migrationRoot084))plainMigrationPath084(migrationRoot084);
  string id=Guid.NewGuid().ToString("N");
  string stage=Path.Combine(migrationRoot084,id);
  Directory.CreateDirectory(stage);
  bool hadCfg=File.Exists(cfg);
  bool rewriteProject=plan.hasProject;
  bool hadProject=rewriteProject&&File.Exists(projectFile);
  var journal=new ProfileMigrationJournal084{id=id,sourceDir=plan.sourceDir,stageDir=stage,assetDir=plan.hasProject?plan.assetDir:null,hadPreferences=hadCfg,rewroteProject=rewriteProject,hadProject=hadProject};
  if(hadCfg){
   journal.preferencesBackup=Path.Combine(stage,"preferences.bak");
   migrationCopy084(cfg,journal.preferencesBackup);
   journal.preferencesHash=migrationHashFile084(journal.preferencesBackup);
  }
  if(rewriteProject&&hadProject){
   journal.projectBackup=Path.Combine(stage,"dubbing.bak");
   migrationCopy084(projectFile,journal.projectBackup);
   journal.projectHash=migrationHashFile084(journal.projectBackup);
  }
  string configText=json.Serialize(plan.config),projectText=plan.hasProject?json.Serialize(plan.project):null;
  journal.candidateConfig=migrationHash084(Encoding.UTF8.GetBytes(configText));
  if(plan.hasProject)journal.candidateProject=migrationHash084(Encoding.UTF8.GetBytes(projectText));
  if(plan.hasProject){
   string manifest=Path.Combine(stage,"assets.json");
   migrationWriteText084(manifest,json.Serialize(plan.internalFiles.ToDictionary(
    path=>path.Substring(plan.oldDubDir.Length+1),path=>plan.hashes[path])));
   journal.manifestHash=migrationHashFile084(manifest);
  }
  migrationWriteText084(migrationMarker084,json.Serialize(journal));
  if(plan.hasProject){
   string oldRoot=Path.GetFullPath(plan.oldDubDir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   if(plan.internalFiles.Count>0)Directory.CreateDirectory(plan.assetDir);
   foreach(var source in plan.internalFiles){
    string full=Path.GetFullPath(source);
    string rel=full.Substring(oldRoot.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
    string dest=Path.Combine(plan.assetDir,rel);
    plainMigrationPath084(source);migrationCopy084(source,dest);
    if(plan.hashes[source]!=migrationHashFile084(dest))throw new IOException("迁移素材校验失败");
   }
  }
  if(optionalHash084(cfg)!=plan.targetConfig||optionalHash084(projectFile)!=plan.targetProject)throw new IOException("备份期间档案已变化");
  migrationWriteText084(cfg,configText);
  if(interruptAt==1)throw new IOException("模拟中断：配置已写入，配音工程未写入");
  if(plan.hasProject){
   migrationWriteText084(projectFile,projectText);
   if(interruptAt==2)throw new IOException("模拟中断：数据已写入，事务尚未确认");
  }
  var checkConfig=json.Deserialize<Config>(File.ReadAllText(cfg));
  validateMigrationConfig084(checkConfig);
  if(plan.hasProject){
   var checkProject=json.Deserialize<Dub>(File.ReadAllText(projectFile));
   validateMigrationProject084(checkProject);
  }
  File.Delete(migrationMarker084);
 }
 void migrateProfile084(){
  if(!idle084()||!canSave||!projectOk){error="请先停止音频、关闭可视化工作区并确认当前档案可保存";render();return;}
  string oldDefault=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoiceChanger");
  var picker=new Forms.FolderBrowserDialog{Description="选择含 preferences-v083.json 的 0.8.3 档案目录",ShowNewFolderButton=false};
  if(Directory.Exists(oldDefault))picker.SelectedPath=oldDefault;
  if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
  bool committed=false;
  try{
   var plan=planProfile084(picker.SelectedPath);
   if(!previewMigration084(plan))return;
   if(!idle084()||!projectOk){error="当前档案或工作状态已改变，请重新预览";render();return;}
   applyProfile084(plan,0);
   committed=true;
   canSave=true;projectOk=true;
   openProfile();
   error="整库迁移完成；原档案已备份到 Migration084";
   render();
  }catch(Exception){
   if(committed){error="整库迁移已写入，但界面重载失败，请重新打开程序";render();return;}
   if(!File.Exists(migrationMarker084)){error="未提交迁移，请检查来源、素材引用、预览是否已变化及磁盘空间";render();return;}
   bool ok=recoverMigration084();
   error=ok?"整库迁移失败，已恢复原档案":"整库迁移失败，回退未完成，已停止档案写入";
   if(ok){openProfile();error="整库迁移失败，已恢复原档案";}
   render();
  }
 }
 bool readOnlyMigration;
 string describeRecovery084(){
  var lines=new List<string>();
  Func<string,string,string> describe=(file,hash)=>{
   try{
    string actual=optionalHash084(file);
    if(actual==null)return "未找到";
    return (hash==null?"可读取":hash==actual?"摘要一致":"摘要不符")+" · SHA-256 "+actual.Substring(0,12);
   }catch{return "不可读取或路径不安全";}
  };
  lines.Add("当前偏好    "+describe(cfg,null));
  lines.Add("当前工程    "+describe(projectFile,null));
  try{
   plainMigrationPath084(migrationMarker084);
   var journal=json.Deserialize<ProfileMigrationJournal084>(migrationReadText084(migrationMarker084,65536));
   Guid token;
   if(journal==null||journal.schemaVersion!=1||!Guid.TryParseExact(journal.id,"N",out token))
    throw new InvalidDataException();
   string stage=Path.Combine(migrationRoot084,journal.id);
   if(stage!=journal.stageDir)throw new InvalidDataException();
   plainMigrationPath084(stage);
   lines.Add("本档案迁移事务    "+token.ToString("N").Substring(0,8));
   if(journal.hadPreferences)lines.Add("偏好备份    "+describe(Path.Combine(stage,"preferences.bak"),journal.preferencesHash));
   else lines.Add("迁移前没有偏好文件");
   if(journal.hadProject)lines.Add("工程备份    "+describe(Path.Combine(stage,"dubbing.bak"),journal.projectHash));
   else lines.Add(journal.rewroteProject?"迁移前没有活动工程":"本次未替换工程");
   if(journal.manifestHash!=null)lines.Add("素材清单    "+describe(Path.Combine(stage,"assets.json"),journal.manifestHash));
  }catch{lines.Add("事务记录或备份目录无法验证，未根据时间猜测备份。");}
  return string.Join("\n",lines);
 }
 void showRecovery084(){
  var details=T(describeRecovery084(),15,"ink");
  var panel=box(stack(title("档案恢复 · 只读"),gap(),
   T("自动回退未完成。已暂停档案写入、联网和音频启动。请保留现有文件与备份。",15,"bad"),
   line(),details,line(),T("摘要仅用于核对文件，不能证明工程内的每条素材都可用。重新检查不会恢复或改写档案。",14,"sub"),
   gap(),row("* 12 120",btn("重新检查备份",()=>details.Text=describeRecovery084()),null,btn("退出",Close))),"card",28);
  panel.MaxWidth=720;panel.VerticalAlignment=VerticalAlignment.Center;
  Content=new System.Windows.Controls.ScrollViewer{Content=panel,VerticalContentAlignment=VerticalAlignment.Center};
 }
 bool recoverMigration084(){
  if(!File.Exists(migrationMarker084))return true;
  try{
   string text;
   plainMigrationPath084(migrationMarker084);
   using(var stream=File.OpenRead(migrationMarker084))text=new UTF8Encoding(false,true).GetString(ReadAllLimited084(stream,65536));
   var journal=json.Deserialize<ProfileMigrationJournal084>(text);
   if(journal==null||journal.schemaVersion!=1||string.IsNullOrEmpty(journal.id))throw new InvalidDataException("迁移事务文件无效");
   Guid token;
   if(!Guid.TryParseExact(journal.id,"N",out token)||journal.stageDir!=Path.Combine(migrationRoot084,journal.id))
    throw new IOException("事务目录无效");
   plainMigrationPath084(journal.stageDir);
   Action<string,string,string> verify=(file,name,hash)=>{
    if(file!=Path.Combine(journal.stageDir,name)||string.IsNullOrEmpty(hash)||optionalHash084(file)!=hash)
     throw new IOException("备份校验失败");
   };
   if(!journal.hadPreferences&&journal.preferencesHash!=null||!journal.hadProject&&journal.projectHash!=null)throw new IOException("原件记录不一致");
   if(journal.hadPreferences)verify(journal.preferencesBackup,"preferences.bak",journal.preferencesHash);
   if(journal.rewroteProject&&journal.hadProject)verify(journal.projectBackup,"dubbing.bak",journal.projectHash);
   Action<string,string,string> unchanged=(file,original,candidate)=>{
    string actual=optionalHash084(file);
    if(actual!=original&&(candidate==null||actual!=candidate))throw new IOException("当前文件已变化或旧事务缺少摘要，保留待核");
   };
   unchanged(cfg,journal.preferencesHash,journal.candidateConfig);
   if(journal.rewroteProject)unchanged(projectFile,journal.projectHash,journal.candidateProject);
   var cleanup=new List<string>();
   string dir=journal.assetDir;
   if(!string.IsNullOrEmpty(dir)){
    if(!journal.rewroteProject||Path.GetDirectoryName(dir)!=dubDir||
       !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir),@"\Aimport-[a-f0-9]{12}\z"))throw new IOException("候选目录无效");
    string manifest=Path.Combine(journal.stageDir,"assets.json");
    verify(manifest,"assets.json",journal.manifestHash);
    var items=json.Deserialize<Dictionary<string,string>>(migrationReadText084(manifest,16L*1024*1024));
    foreach(var pair in items){
     string file=Path.GetFullPath(Path.Combine(dir,pair.Key));
     if(!migrationUnder084(file,dir)||Path.IsPathRooted(pair.Key))throw new IOException("候选路径无效");
     if(File.Exists(file)&&optionalHash084(file)==pair.Value)cleanup.Add(file);
    }
   }
   if(journal.hadPreferences)migrationWrite084(cfg,File.ReadAllBytes(journal.preferencesBackup));
   else if(File.Exists(cfg))File.Delete(cfg);
   if(journal.rewroteProject){
    if(journal.hadProject)migrationWrite084(projectFile,File.ReadAllBytes(journal.projectBackup));
    else if(File.Exists(projectFile))File.Delete(projectFile);
   }
   foreach(string file in cleanup)File.Delete(file);
   if(!string.IsNullOrEmpty(dir)&&Directory.Exists(dir)){
    plainMigrationPath084(dir);
    if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
   }
   File.Delete(migrationMarker084);
   return true;
  }catch(Exception){
   canSave=false;projectOk=false;logged=false;readOnlyMigration=true;setNetwork(-1,false);
   error="档案迁移回退失败，已停止档案写入";
   return false;
  }
 }
}
