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
  public List<string> internalFiles=new List<string>();
  public int presetCount,sceneCount,voiceCount,cueCount,assetCount;
 }
 public class ProfileMigrationJournal084 {
  public int schemaVersion=1;
  public string id,sourceDir,stageDir,assetDir;
  public bool hadPreferences,rewroteProject,hadProject;
  public string preferencesBackup,projectBackup,preferencesHash,projectHash;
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
  if(d.lines.Any(x=>x==null||x.pause<0||x.pause>5000||Math.Abs(x.gain)>18))throw new InvalidDataException("0.8.3 工程句子无效");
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
  string projectPath=Path.Combine(sourceDir,"Dubbing-083.json");
  if(File.Exists(projectPath)){
   if((File.GetAttributes(projectPath)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("配音工程不能是重解析文件");
   var d=json.Deserialize<Dub>(migrationReadText084(projectPath,16L*1024*1024));
   validateMigrationProject084(d);
   plan.project=d;plan.hasProject=true;plan.oldDubDir=Path.Combine(sourceDir,"Dubbing-083");
   do{plan.assetDir=Path.Combine(dubDir,"import-"+Guid.NewGuid().ToString("N").Substring(0,12));}
   while(Directory.Exists(plan.assetDir)||File.Exists(plan.assetDir));
   migrationRemapProject084(d,plan.oldDubDir,plan.assetDir);
   plan.cueCount=d.lines.Count;plan.assetCount=d.assets.Count;
   if(Directory.Exists(plan.oldDubDir)){
    if((File.GetAttributes(plan.oldDubDir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("配音素材目录不能是重解析目录");
    plan.internalFiles.AddRange(Directory.EnumerateFiles(plan.oldDubDir,"*",SearchOption.AllDirectories));
   }
  }
  return plan;
 }
 string migrationSummary084(ProfileMigrationPlan084 plan){
  string text="配置： "+plan.config.presets.Count+" 个预设， "+plan.config.scenes.Count+" 个场景， "+plan.config.voices.Count+" 个音色， "+plan.config.refs.Count+" 个参考\n";
  if(plan.hasProject)text+="配音工程： "+plan.project.lines.Count+" 句， "+plan.project.assets.Count+" 个素材， "+plan.internalFiles.Count+" 个内部文件将复制\n";
  else text+="未发现 Dubbing-083.json，当前配音工程保持不变\n";
  return text;
 }
 void applyProfile084(ProfileMigrationPlan084 plan,int interruptAt){
  if(plan==null||plan.config==null)throw new InvalidDataException("迁移计划为空");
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
  migrationWriteText084(migrationMarker084,json.Serialize(journal));
  if(plan.hasProject){
   string oldRoot=Path.GetFullPath(plan.oldDubDir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   if(plan.internalFiles.Count>0)Directory.CreateDirectory(plan.assetDir);
   foreach(var source in plan.internalFiles){
    string full=Path.GetFullPath(source);
    string rel=full.Substring(oldRoot.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
    string dest=Path.Combine(plan.assetDir,rel);
    migrationCopy084(source,dest);
    if(migrationHashFile084(source)!=migrationHashFile084(dest))throw new IOException("迁移素材校验失败");
   }
  }
  migrationWriteText084(cfg,json.Serialize(plan.config));
  if(interruptAt==1)throw new IOException("模拟中断：配置已写入，配音工程未写入");
  if(plan.hasProject){
   migrationWriteText084(projectFile,json.Serialize(plan.project));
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
   string message="整库迁移将替换当前 0.8.4 的偏好和配音工程，并先把当前文件备份到 Migration084。\n"+
    migrationSummary084(plan)+
    "不导入账号、会话、日志、缓存、凭据、外部模型或外部录音文件。\n源："+plan.sourceDir+"\n继续？";
   if(MessageBox.Show(this,message,"确认整库迁移",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   applyProfile084(plan,0);
   committed=true;
   canSave=true;projectOk=true;
   openProfile();
   error="整库迁移完成；原档案已备份到 Migration084";
   render();
  }catch(Exception){
   if(committed){error="整库迁移已写入，但界面重载失败，请重新打开程序";render();return;}
   bool ok=recoverMigration084();
   error=ok?"整库迁移失败，已恢复原档案":"整库迁移失败，回退未完成，已停止档案写入";
   if(ok){openProfile();error="整库迁移失败，已恢复原档案";render();}
  }
 }
 bool recoverMigration084(){
  if(!File.Exists(migrationMarker084))return true;
  try{
   string text;
   using(var stream=File.OpenRead(migrationMarker084))text=new UTF8Encoding(false,true).GetString(ReadAllLimited084(stream,65536));
   var journal=json.Deserialize<ProfileMigrationJournal084>(text);
   if(journal==null||journal.schemaVersion!=1||string.IsNullOrEmpty(journal.id))throw new InvalidDataException("迁移事务文件无效");
   string root=Path.GetFullPath(migrationRoot084).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   if(journal.hadPreferences){
    if(!migrationUnder084(journal.preferencesBackup,root)||!File.Exists(journal.preferencesBackup)||migrationHashFile084(journal.preferencesBackup)!=journal.preferencesHash)throw new IOException("偏好备份校验失败");
    migrationWrite084(cfg,File.ReadAllBytes(journal.preferencesBackup));
   }else if(File.Exists(cfg))File.Delete(cfg);
   if(journal.rewroteProject){
    if(journal.hadProject){
     if(!migrationUnder084(journal.projectBackup,root)||!File.Exists(journal.projectBackup)||migrationHashFile084(journal.projectBackup)!=journal.projectHash)throw new IOException("工程备份校验失败");
     migrationWrite084(projectFile,File.ReadAllBytes(journal.projectBackup));
    }else if(File.Exists(projectFile))File.Delete(projectFile);
   }
   if(!string.IsNullOrEmpty(journal.assetDir)){
    string assetRoot=Path.GetFullPath(dubDir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
    string assetDir=Path.GetFullPath(journal.assetDir).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
    if(!migrationUnder084(assetDir,dubDir)||assetDir.Equals(assetRoot,StringComparison.OrdinalIgnoreCase))throw new IOException("迁移素材目录无效");
    if(Directory.Exists(assetDir))Directory.Delete(assetDir,true);
   }
   File.Delete(migrationMarker084);
   return true;
  }catch(Exception){
   canSave=false;projectOk=false;
   error="档案迁移回退失败，已停止档案写入";
   return false;
  }
 }
}
