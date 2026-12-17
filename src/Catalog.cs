using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 // Populated by JavaScriptSerializer from models.json.
#pragma warning disable 0649
 public class AssetInfo {
  public string name,url,sha256;
  public long size;
  public string[] parts;
 }
 public class VoiceInfo {
  public string name,gender,author,license,id,desc;
  public AssetInfo[] files;
  public System.Collections.Generic.Dictionary<string,AssetInfo> preview;
 }
 public class Catalog {public VoiceInfo[] models;}
#pragma warning restore 0649
 VoiceInfo[] entries=new VoiceInfo[0];
 string catalogKey="",searchTerm="",filter="全部";
 static string manifestUrl(string address){
  string t=address.Trim().TrimEnd('/');
  var m=Regex.Match(t,@"^https://github\.com/([\w.-]+/[\w.-]+)(?:/tree/([\w.-]+))?$",RegexOptions.IgnoreCase);
  if(m.Success)t="https://raw.githubusercontent.com/"+m.Groups[1].Value+"/"+(m.Groups[2].Success?m.Groups[2].Value:"main")+"/models.json";
  Uri u;
  if(!Uri.TryCreate(t,UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!="")throw new InvalidDataException("请填写 HTTPS 仓库或 models.json 链接");
  return u.AbsolutePath.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?u.AbsoluteUri:t+"/models.json";
 }
 // Session-only permissions. The catalog runs one clipAction at a time.
 readonly object netSync=new object();
 readonly string[] netNames={"仓库清单","在线试听","模型文件"};
 readonly bool[] netAllowed=new bool[3];
 readonly System.Collections.Generic.Queue<string> netEvents=new System.Collections.Generic.Queue<string>();
 HttpWebRequest inFlight;
 int inFlightPurpose=-1;
 volatile bool netCanceled;
 int netPurpose=-1;
 long netRevision;
 // The catalog is serialized by clipBusy. Keep the task alive between HTTP
 // requests and until the UI accepts its result, including hashing/decoding.
 void setNetwork(int purpose,bool allow){
  HttpWebRequest abort=null;
  lock(netSync){
   for(int i=0;i<netAllowed.Length;i++)if(i==purpose||purpose<0)netAllowed[i]=allow;
   if(!allow){
    if(purpose<0||purpose==2)netRevision++;
    if(purpose<0||netPurpose==purpose||inFlightPurpose==purpose)
     abort=markNetworkCanceled();
   }
  }
  stopRequest(abort);
 }
 HttpWebRequest markNetworkCanceled(){
  if(netCanceled||(netPurpose<0&&inFlight==null))return null;
  netCanceled=true;
  if(netEvents.Count>=32)netEvents.Dequeue();
  netEvents.Enqueue(DateTime.Now.ToString("HH:mm:ss")+" · 取消 · 联网任务");
  return inFlight;
 }
 void cancelNetworkTask(){
  HttpWebRequest abort;
  lock(netSync)abort=markNetworkCanceled();
  stopRequest(abort);
 }
 void stopRequest(HttpWebRequest abort){
  // Abort may close a blocked stream. Never wait for that on the dispatcher.
  if(abort!=null)System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   try{abort.Abort();}catch(WebException){}catch(ObjectDisposedException){}
  });
  if(netPurpose>=0&&netCanceled&&Dispatcher.CheckAccess())showNetworkTask();
 }
 void showNetworkTask(){
  int purpose=netPurpose;
  var stop=btn("取消此任务",cancelNetworkTask,"accent");
  var revoke=btn("撤销本用途",()=>setNetwork(purpose,false));
  var offline=btn("一键离线",()=>setNetwork(-1,false),"main");
  stop.Name="CancelCatalog";revoke.Name="RevokeCatalog";offline.Name="OfflineCatalog";
  stop.IsEnabled=!netCanceled;revoke.IsEnabled=netAllowed[purpose];
  offline.IsEnabled=netAllowed.Any(x=>x);
  var buttons=row("* 10 * 10 *",stop,null,revoke,null,offline);
  var status=netCanceled?"取消中，正在清理本次任务…":error;
  var panel=box(stack(title(local084("模型仓库")+"  /  "+local084(netNames[purpose])),gap(),wrapNote(status),gap(),
   wrapNote(offline.IsEnabled?"取消任务保留授权。撤销仅关闭本用途。一键离线关闭三项仓库授权。":"仓库联网已禁用，不控制其他应用。"),
   gap(18),buttons,gap(),btn(emergency?"内置外发已急停":"外发急停  Ctrl+F12",emergency?null:(Action)(()=>emergencyAction(false)),"selected")));
  panel.MaxWidth=630;panel.VerticalAlignment=VerticalAlignment.Center;
  Content=pad(panel,18,18,18,18);
  if(stop.IsEnabled)stop.Focus();else if(revoke.IsEnabled)revoke.Focus();else if(offline.IsEnabled)offline.Focus();
 }
 void networkHistory(){
  string text;
  lock(netSync)text=string.Join("\n",netEvents.Reverse().Take(15));
  MessageBox.Show(this,text==""?"暂无请求":text,"本次会话 · 最近请求");
 }
 F networkPanel(){
  var panel=stack(title("隐私 · 模型仓库"),gap(),T("仅本次启动有效，不管理第三方应用",14,"sub"));
  for(int i=0;i<3;i++){
   int id=i;
   panel.Children.Add(gap());
   panel.Children.Add(row("* 110",T(netNames[id]),btn(netAllowed[id]?"已允许":"已禁用",delegate{
    setNetwork(id,!netAllowed[id]);render();
   },netAllowed[id]?"selected":"")));
  }
  panel.Children.Add(gap());
  panel.Children.Add(row("* 8 *",btn("一键离线",delegate{setNetwork(-1,false);render();}),null,btn("请求记录",networkHistory)));
  return box(panel);
 }
 void fetchAsset(int purpose,Uri u,Stream output,long cap){
  for(int redirect=0;redirect<=4;redirect++){
  if(netCanceled)throw new InvalidDataException("已取消联网任务");
  if(u.Scheme!="https"||u.UserInfo!="")throw new InvalidDataException("仅接受 HTTPS 下载");
  HttpWebRequest req;
  lock(netSync){
   if(netCanceled)throw new InvalidDataException("已取消联网任务");
   bool ok=netAllowed[purpose];
   if(netEvents.Count>=32)netEvents.Dequeue();
   netEvents.Enqueue(DateTime.Now.ToString("HH:mm:ss")+" · "+netNames[purpose]+(ok?" · 请求 ":" · 拦截 ")+u.IdnHost);
   if(!ok)throw new InvalidDataException(netNames[purpose]+"已禁用，请在设置 → 隐私中允许");
   req=(HttpWebRequest)WebRequest.Create(u);
   req.AllowAutoRedirect=false;
   inFlight=req;inFlightPurpose=purpose;
  }
  try{
  req.Timeout=req.ReadWriteTimeout=20000;
  req.UserAgent="VoxMorph/0.8";req.MaximumAutomaticRedirections=4;
  using(var resp=(HttpWebResponse)req.GetResponse()){
   if((int)resp.StatusCode>=300&&(int)resp.StatusCode<400){
    string location=resp.Headers["Location"];
    if(string.IsNullOrEmpty(location))throw new InvalidDataException("无效的重定向");
    u=new Uri(u,location);continue;
   }
   if(resp.ResponseUri.Scheme!="https"||resp.ContentLength>cap)throw new InvalidDataException("下载地址或大小不符合要求");
   using(var stream=resp.GetResponseStream()){
    var buf=new byte[65536];int n;
    while((n=stream.Read(buf,0,buf.Length))>0){
     if(netCanceled)throw new InvalidDataException("已取消联网任务");
     if(output.Position+n>cap)throw new InvalidDataException("超过文件大小上限");
     output.Write(buf,0,n);
    }
   }
   return;
  }
  }catch(WebException){if(netCanceled)throw new InvalidDataException("已取消联网任务");throw;}
   catch(IOException){if(netCanceled)throw new InvalidDataException("已取消联网任务");throw;}
  finally{lock(netSync){inFlight=null;inFlightPurpose=-1;}}
  }
  throw new InvalidDataException("重定向过多");
 }
 static VoiceInfo[] parseCatalog(string text){
  Catalog c;
  try{c=new JavaScriptSerializer{MaxJsonLength=2097152}.Deserialize<Catalog>(text.TrimStart('\uFEFF'));}
  catch{throw new InvalidDataException("清单格式错误，请使用原始 models.json");}
  if(c==null||c.models==null||c.models.Length==0||c.models.Length>3000)throw new InvalidDataException("清单为空或超过 3000 个音色");
  foreach(var v in c.models){
   if(v==null||string.IsNullOrWhiteSpace(v.id)||v.files==null||!v.files.Any()||v.files.Any(f=>f==null||string.IsNullOrEmpty(f.url)||string.IsNullOrEmpty(f.name)))throw new InvalidDataException("清单缺少音色 ID 或文件信息");
   v.name=v.name??v.id;
   v.gender=v.gender=="male"?"男声":v.gender=="female"?"女声":v.gender=="anime"?"动漫":"其他";
  }
  return c.models;
 }
 void loadCatalog(string name,string address){
  string url;
  try{url=manifestUrl(address);}catch(Exception e){error=e.Message;return;}
  name=name.Trim();if(name=="")name=new Uri(url).Host;
  if(conf.catalogs.ContainsKey(name)&&conf.catalogs[name]!=url){error="备注名已存在，请换一个";return;}
  VoiceInfo[] list=null;
  clipAction("正在获取 models.json…",delegate{
   try{using(var s=new MemoryStream()){fetchAsset(0,new Uri(url),s,2097152);list=parseCatalog(Encoding.UTF8.GetString(s.ToArray()));}}
   catch(WebException){throw new InvalidDataException("清单下载失败，请检查 HTTPS 地址和网络");}
  },delegate{
   catalogKey=name;conf.catalogs[name]=url;entries=list;searchTerm="";filter="全部";save();error="已获取 "+list.Length+" 个音色";
  },0);
 }
 void sampleAsset(AssetInfo clip){
  if(head==null||head.cable||!heads.Contains(head)){error="请先选择监听耳机";return;}
  Uri url;
  if(clip==null||string.IsNullOrWhiteSpace(clip.url)||!Uri.TryCreate(new Uri(conf.catalogs[catalogKey]),clip.url,out url)||
     !Regex.IsMatch(clip.sha256??"","^[0-9a-fA-F]{64}$")){error="试听缺少有效的地址或 SHA-256";return;}
  float[] output=null;
  clipAction("正在校验并解码试听…",delegate{
   var path=Path.Combine(home,Guid.NewGuid().ToString("N")+".preview");
   try{
    using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
     fetchAsset(1,url,stream,16*1024*1024);stream.Position=0;
     using(var sha=SHA256.Create())if(!BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").Equals(clip.sha256,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("试听校验失败");
    }
    output=decode(path);
   }finally{if(File.Exists(path))File.Delete(path);}
  },()=>audition(output,"仓库试听"),1);
 }
 void downloadAsset(VoiceInfo voice,AssetInfo file){
  var manifest=new Uri(conf.catalogs[catalogKey]);
  Uri uri;
  if(!Uri.TryCreate(manifest,file.url,out uri)||uri.Scheme!="https"){error="无效的 HTTPS 文件链接";return;}
  string ext=Path.GetExtension(file.name).ToLowerInvariant();
  if(!new[]{".pth",".index",".onnx",".zip",".f32"}.Contains(ext)){error="不支持该格式";return;}
  if(!Regex.IsMatch(file.sha256??"","^[a-fA-F0-9]{64}$")){error="清单缺少 SHA-256，请从可信来源手动获取";return;}
  if(MessageBox.Show(this,voice.name+"\n"+uri.Host+"  ·  "+file.name+"\n许可  "+(voice.license??"未标明")+
   "\n请确认你有权使用。仅保存到本机，校验成功后再选择是否导入。","下载音色",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  fetchModel(voice,file,manifest,ext);
 }
 void fetchModel(VoiceInfo voice,AssetInfo file,Uri manifest,string ext){
  var dir=Path.Combine(home,"Downloads",Guid.NewGuid().ToString("N"));
  string result=Path.Combine(dir,"model"+ext);
  string stage=dir+".part";
  string data=Path.Combine(stage,"model"+ext),source=Path.Combine(stage,"source.txt");
  clipAction("正在下载并校验音色…",delegate{
   Directory.CreateDirectory(stage);
   using(var stream=new FileStream(data,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
    foreach(string path in file.parts!=null&&file.parts.Length>0?file.parts:new[]{file.url})
     fetchAsset(2,new Uri(manifest,path),stream,1024L*1024*1024);
    if(file.size>0&&stream.Length!=file.size)throw new InvalidDataException("文件长度不符");
    stream.Position=0;using(var sha=SHA256.Create()){
     if(!BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").Equals(file.sha256,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("SHA-256 不匹配，已拒绝导入");
    }
   }
   if(netCanceled)return;
   File.WriteAllText(source,voice.name+"\n"+voice.license+"\n"+manifest.GetLeftPart(UriPartial.Path)+"\n"+file.name+"\n"+file.sha256);
  },delegate{
   // Publish both validated files together, only after the last cancellation check.
   Directory.Move(stage,dir);
   error="下载已校验 · 保存在 "+dir;
   long accepted=netRevision;
   if(ext==".pth"||ext==".index")Dispatcher.BeginInvoke(new Action(delegate{
    if(accepted==netRevision&&netAllowed[2]&&!clipBusy&&logged&&!running&&!externalRvcActive)
     convertOriginal(ext==".index",result,voice.name);
   }));
   else System.Diagnostics.Process.Start("explorer.exe","\""+dir+"\"");
  },2,delegate{
   if(!Directory.Exists(stage))return;
   File.Delete(data);File.Delete(source);Directory.Delete(stage);
  });
 }
 F catalogPage(){
  var tag=editBox("",36);var address=editBox("",1500);var find=editBox(searchTerm,90);
  var top=stack(title("设置  /  模型仓库"),line(),wrapNote("只在点击保存、刷新或下载时联网。请使用可信仓库。手机流式 ONNX、ZIP 仅下载，内置引擎支持本地双图与兼容的 RVC v2 权重。"),gap(),
   row("68 150 12 102 * 8 110",T("备注名"),tag,null,T("仓库地址"),address,null,btn("添加仓库",()=>loadCatalog(tag.Text,address.Text),"accent")));
  foreach(var kv in conf.catalogs){
   var p=kv;
   top.Children.Add(gap());top.Children.Add(row("160 * 100 8 84",T(kv.Key),T(kv.Value,13,"sub"),btn(kv.Key==catalogKey?"刷新":"去查看",()=>loadCatalog(p.Key,p.Value)),null,
    btn("移除",()=>{conf.catalogs.Remove(p.Key);if(catalogKey==p.Key){entries=new VoiceInfo[0];catalogKey="";}save();render();})));
  }
  var panel=stack(box(top),gap(),row("170 * 8 98 12 118",title("搜索模型"),find,null,btn("搜索",()=>{searchTerm=find.Text;render();}),null,
    combo(new[]{"全部","男声","女声","动漫","其他"},filter,x=>{filter=x;render();})));
  var all=entries.Where(x=>(filter=="全部"||x.gender==filter)&&(x.name+" "+x.author+" "+x.id).IndexOf(searchTerm,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
  panel.Children.Add(wrapNote(catalogKey+"  ·  "+all.Length+" 个结果"+(all.Length>60?"，显示前 60 个，请缩小搜索范围":"")));
  foreach(var v in all.Take(60)){
   var voice=v;
   var strip=stack(T(voice.name+"  ·  "+voice.gender+"   /   "+voice.author,16,"ink",true),wrapNote((voice.license??"未标明许可")+"   "+voice.desc));
   if(v.preview!=null){
    var samples=new WrapPanel();
    foreach(var k in new[]{"male","female"})if(v.preview.ContainsKey(k)){
     var clip=v.preview[k];
     samples.Children.Add(btn(k=="male"?"试听男声素材":"试听女声素材",()=>sampleAsset(clip)));
    }
    if(samples.Children.Count>0){samples.Children.Add(btn("停止试听",stopPreview));strip.Children.Add(samples);}
   }
   foreach(var item in v.files.Take(8)){
    var f=item;strip.Children.Add(row("* 112",T(f.name+"    "+(f.size/1048576.0).ToString("0.#")+" MB",14,"sub"),btn("下载",()=>downloadAsset(voice,f))));
   }
   panel.Children.Add(gap());panel.Children.Add(box(strip,"card",12));
  }
  panel.IsEnabled=!running&&!externalRvcActive;
  return stack(running?wrapNote("停止变声后管理仓库。"):null,panel);
 }
}
