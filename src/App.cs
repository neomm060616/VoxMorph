using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using F=System.Windows.FrameworkElement;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using Forms=System.Windows.Forms;
class Preset {
 public float[] values;
 public Mix mix=new Mix();
 public string mic,output,head,engine="DSP",modelId=null,featureKey=null,indexId=null;
 public int schemaVersion=1;
}
partial class Config {
 public bool dark=true;
 public int palette;
 public string resource082="";
 public bool studioLive,studioAnalysis;
 public Mix reference=Mix.NewRef();
 public string refName="未创建";
 public Dictionary<string,Mix> refs=new Dictionary<string,Mix>();
 public Mix ai=new Mix();
 public string aiName="默认音色";
 public Dictionary<string,Mix> voices=new Dictionary<string,Mix>();
 public string modelDir="",referenceDir="",publishId="";
 public string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"VoxMorph","0.9.0",Array.IndexOf(Environment.GetCommandLineArgs(),"--account")>=0?"Account":"Guest","Recordings");
 public Dictionary<string,Preset> presets=new Dictionary<string,Preset>();
 public string selected="自然男声";
 public Preset current=new Preset{values=new float[]{-3,-2,90,1,1,0,1}};
}
partial class MainWindow:Window {
 const string dll="VoiceCore.dll"; string user;
 [DllImport(dll)] static extern int scan();
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int endpoint(int input,int i,StringBuilder text,int id);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int startEngine(int mic,int phone,int cable,float[] args,string runtime,string dir);
 [DllImport(dll)] static extern int gpuActive();
 [DllImport(dll)] static extern int aiStatus(out float ms,out int blocks);
 string modelDir{get{return string.IsNullOrEmpty(conf.modelDir)?rootDir:conf.modelDir;}}
 void selectEngine(bool useAI,bool reference=false){
  if(takeButton!=null){error="试录中不能切换引擎";return;}
  if(!matchMode&&useAI==aiMode&&refMode==reference)return;
  if(rec){error="请先停止录音再切换引擎";return;}
  if(clipBusy||externalRvcActive){error="请先结束文件处理或关闭 RVC 原窗，再使用内置引擎";return;}
  leavePreview();
  bool wasRunning=running;
  if(running)stop();
  matchMode=false;refMode=reference;aiMode=useAI;phase=0;workerMs=0;blocks=0;
  error=wasRunning?"已释放原设备，确认路由后请点开始变声":"";
  if(refMode&&!validId(mix)&&page==3)tab=2;
  render();
 }
 [DllImport(dll)] static extern int start(int mic,int phone,int cable,float[] args);
 [DllImport(dll)] static extern void halt();
 [DllImport(dll)] static extern void change(float[] args,int mute,int monitor,int raw);
 [DllImport(dll)] static extern int changeChecked(float[] args,int mute,int monitor,int raw);
 [DllImport(dll)] static extern void stats([Out]double[] metrics);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int record(string name);
 [DllImport(dll)] static extern void finish();
 static readonly bool guest=Array.IndexOf(Environment.GetCommandLineArgs(),"--account")<0;
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoxMorph","0.9.0",guest?"Guest":"Account");
 string cfg,session,log;
 Config conf=new Config();
 JavaScriptSerializer json=new JavaScriptSerializer();
 Dictionary<string,float[]> defaults=new Dictionary<string,float[]>{
 {"自然男声",new float[]{-3,-2,90,1,1,0,1}},{"清晰通话",new float[]{2,1,75,1,1,2,1}},{"低沉旁白",new float[]{-5,-3,95,0,1,1,1}}};
 string[] titles={"变声工作台","设置中心","设置中心","变声工作台","专业调音台","变声工作台","音色与素材库","配音工作台","首页"};
 string[] icons={"nav.workspace","nav.settings","settings.gear","nav.workbench","nav.mixer","nav.voice","nav.library","nav.dubbing"};
 static readonly bool iconFontReady=Fonts.SystemFontFamilies.Any(f=>string.Equals(f.Source,Icon084.FontName,StringComparison.OrdinalIgnoreCase));
 class Device {
 public int index;public string name,id;public bool cable,vm;
 public override string ToString(){return name;}
 }
 List<Device> inputs,outputs,heads,publications;
 Device publication,readback;
 Device mic,dest,head;
 bool aiMode;int phase,blocks;float workerMs;
 bool logged,running,muted,listening,rec,advanced,raw,hasCable,needScan;
 int page,ticks;
 string error="";
 double[] metrics=new double[24];
 TextBlock state,clock,diag,latency,warning,engine;
 Border[] levels=new Border[2];TextBlock[] perc=new TextBlock[2];
 DispatcherTimer timer=new DispatcherTimer();
 float[] val {get{return conf.current.values;}}
 float[] args {get{float[] a=(float[])val.Clone();a[2]/=100;return a;}}
 static byte[] hex(string h){return Enumerable.Range(0,h.Length/2).Select(i=>Convert.ToByte(h.Substring(i*2,2),16)).ToArray();}
 string account;
 bool verify(string username,string pw){
  byte[] bytes=new Rfc2898DeriveBytes(pw,hex(account.Substring(0,32)),600000,HashAlgorithmName.SHA256).GetBytes(32);
  int diff=0;byte[] wanted=hex(account.Substring(32));
  for(int i=0;i<32;i++)diff|=bytes[i]^wanted[i];
  return username==user&&diff==0;
 }
 string revoked084{get{return session+".revoked";}}
 bool remembered(){
  if(guest||!accountAvailable||File.Exists(revoked084))return false;
  try{
   plainMigrationPath084(session);
   return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(session),null,DataProtectionScope.CurrentUser))==account;
  }catch{return false;}
 }
 bool revokeSession084(){
  if(guest)return true;
  try{
   if(!File.Exists(revoked084))migrationWriteText084(revoked084,"revoked");
   File.Delete(session);
   return !File.Exists(session);
  }catch{return false;}
 }
 void remember(){
  if(guest||!accountAvailable)return;
  migrationWrite084(session,ProtectedData.Protect(Encoding.UTF8.GetBytes(account),null,DataProtectionScope.CurrentUser));
  if(File.Exists(revoked084))File.Delete(revoked084);
 }
 void save(){
  if(!canSave)return;
  try{File.WriteAllText(cfg+".tmp",json.Serialize(conf));if(File.Exists(cfg))File.Replace(cfg+".tmp",cfg,null);else File.Move(cfg+".tmp",cfg);}
  catch(Exception ex){error="配置写入失败 "+ex.Message;}
 }
 void note(string s){try{if(File.Exists(log)&&new FileInfo(log).Length>4000000){File.Copy(log,log+".old",true);File.Delete(log);}
 File.AppendAllText(log,DateTime.Now.ToString("o")+" "+s+Environment.NewLine);}catch{}}
 static Brush brush(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 Brush color(string s){return (Brush)Resources[s];}
 void theme(){
  bool d=conf.dark;
  string[] keys={"card","ink","sub","line","primary","on","tint","side","field","warn","bad","ok"};
  string[] colors=(d?"#27233E #FAF9FF #C3BEDA #423D5A #BCA5FF #21163D #433765 #1F1B33 #201D34 #492F48 #FFBE90 #77E6D6":"#FFFFFF #14243D #536987 #D6E2F2 #2563EB #FFFFFF #E6F0FF #F8FBFF #FBFDFF #FFFAEF #B95107 #008577").Split(' ');
  if(conf.palette==2)colors="#23262D #F4F4F5 #BBC1CC #424852 #E9A23B #191B20 #473824 #1C1F25 #16181D #483427 #FFAA85 #55C98B".Split(' ');
  if(conf.palette==3)colors="#111E32 #E7F6FF #ADC2DE #324869 #00E5FF #080E1D #193954 #0C1527 #080E1D #372140 #FF92AC #49E6B4".Split(' ');
  for(int i=0;i<keys.Length;i++)Resources[keys[i]]=brush(colors[i]);
  Resources["radius"]=new CornerRadius(8);
  FontFamily=new FontFamily("Microsoft YaHei UI");
  if(conf.customSkin!=null){
   try{applySkin(conf.customSkin);return;}catch{conf.customSkin=null;error="主题验证失败，恢复内置主题";}
  }
  Foreground=color("ink");
  if(conf.palette==2||conf.palette==3){Background=brush(conf.palette==2?"#191B20":"#080E1D");return;}
  if(d){var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
   g.GradientStops.Add(new GradientStop(Color.FromRgb(61,49,85),0));g.GradientStops.Add(new GradientStop(Color.FromRgb(48,39,74),.30));g.GradientStops.Add(new GradientStop(Color.FromRgb(34,29,58),.68));g.GradientStops.Add(new GradientStop(Color.FromRgb(26,24,45),1));Background=g;}
  else Background=brush("#F4F7FB");
 }
 TextBlock T(string text,double fs=16,string col="ink",bool bold=false){
  return new TextBlock{Text=local084(text),FontSize=fs,Foreground=color(col),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 F icon(string id,string col="ink"){
  if(Icon084.IsWaveform(id)){var waveform=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=V.Center};foreach(int height in new[]{6,15,25,14,7})waveform.Children.Add(new Border{Width=3,Height=height,CornerRadius=new CornerRadius(2),Margin=new Thickness(1,0,1,0),Background=color(col)});return waveform;}
  string glyph=Icon084.Glyph(id);
  if(glyph==null||!iconFontReady)return new Border{Width=8,Height=8,CornerRadius=new CornerRadius(2),Background=color(col),Opacity=.7,VerticalAlignment=V.Center,HorizontalAlignment=HorizontalAlignment.Center};
  var t=T(glyph,21,col);t.FontFamily=new FontFamily(Icon084.FontName);return t;
 }
 StackPanel stack(params F[] items){var s=new StackPanel();foreach(var a in items)if(a!=null)s.Children.Add(a);return s;}
 Grid row(string widths,params F[] items){
  var g=new Grid();int i=0;
  foreach(var w in widths.Split(' ')){
   g.ColumnDefinitions.Add(new ColumnDefinition{Width=(GridLength)new GridLengthConverter().ConvertFromString(w)});
   if(i<items.Length&&items[i]!=null){Grid.SetColumn(items[i],i);g.Children.Add(items[i]);}i++;
  }return g;
 }
 F pad(F f,double l=0,double t=0,double r=0,double b=0){f.Margin=new Thickness(l,t,r,b);return f;}
 F gap(double n=12){return new Border{Height=n};}
 Border box(F content,string bg="card",double inset=18,double radius=9,bool border=true){
  return new Border{Background=color(bg),BorderBrush=color("line"),BorderThickness=new Thickness(border?1:0),CornerRadius=new CornerRadius(radius==9&&conf.customSkin!=null?conf.customSkin.radius:radius),Padding=new Thickness(inset),Child=content};}
 Button btn(object text,Action action,string style=""){
  if(text is string)text=local084((string)text);
  var b=new Button{Content=text,Foreground=color(style=="main"?"on":style=="accent"||style=="selected"?"primary":"ink"),Background=color(style=="main"?"primary":style=="selected"?"tint":style=="plain"?"side":"card"),BorderBrush=color(style=="main"?"primary":style=="accent"?"primary":style=="plain"?"side":style=="selected"?"tint":"line"),FontSize=15,FontWeight=FontWeights.Medium};
  if(action==null)b.IsEnabled=false;else b.Click+=delegate{action();};return b;}
 TextBlock title(string name){return T(name,18,"ink",true);}
 F line(){return new Border{Height=1,Background=color("line"),Margin=new Thickness(0,9,0,9)};}
 F label(string id,string text,string col="ink"){return row("38 *",icon(id,col),T(text,16,col));}
 F combo<TItem>(IEnumerable<TItem> items,TItem current,Action<TItem> handler){
  var b=new ComboBox{ItemsSource=items,SelectedItem=current,FontSize=16};
  b.SelectionChanged+=delegate{if(b.SelectedItem!=null)handler((TItem)b.SelectedItem);};return b;}
 void login(){
  var name=new TextBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34};
  var pw=new PasswordBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34};
  var show=new TextBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34,Visibility=Visibility.Collapsed};
   var eye=btn(icon("account.reveal","sub"),delegate{if(show.Visibility==Visibility.Visible){pw.Password=show.Text;show.Clear();pw.Visibility=Visibility.Visible;show.Visibility=Visibility.Collapsed;pw.Focus();}else{show.Text=pw.Password;pw.Visibility=Visibility.Collapsed;show.Visibility=Visibility.Visible;show.Focus();}});
  eye.Padding=new Thickness(0);eye.BorderThickness=new Thickness(0);eye.Background=Brushes.Transparent;
  var text=T("",15,"bad");text.Height=53;
  var go=btn("登 录",delegate{},"main");go.Height=56;go.IsDefault=true;
  go.Click+=async delegate{
   string u=name.Text,password=show.IsVisible?show.Text:pw.Password;
   go.IsEnabled=false;text.Text="正在本机校验…";
   bool ok=false;
   try{ok=await Task.Run(()=>verify(u,password));}catch(ArgumentException){}catch(FormatException){}
   if(!IsVisible||!go.IsLoaded)return;
   password=null;pw.Clear();show.Clear();go.IsEnabled=true;
   if(!ok){text.Text="账号或密码错误，请重试";pw.Focus();return;}
   try{remember();}catch{text.Text="未能保存登录状态";return;}
   openProfile();render();
  };
  var h=T("VoxMorph",39,"ink",true);h.HorizontalAlignment=H.Center;
  var sub=T("本地离线模式",17,"sub");sub.HorizontalAlignment=H.Center;
  var card=box(stack(h,gap(9),sub,gap(32),title("账号"),gap(9),box(row("38 *",icon("account.user","sub"),name),"field",11),gap(28),title("密码"),gap(9),box(row("38 * 38",icon("account.lock","sub"),new Grid{Children={pw,show}},eye),"field",11),text,go),"card",36);
  card.Width=544;card.VerticalAlignment=V.Center;card.HorizontalAlignment=H.Center;Content=card;
 }
 string accountAction{get{return guest?(accountAvailable?"本地账号":"游客说明"):"退出登录";}}
 bool switching084,sessionLocked084;
 bool readyToSwitch084(){
  return accountAvailable&&logged&&canSave&&projectOk&&!running&&!rec&&!clipBusy&&!externalRvcActive&&
   !dubbing&&takeButton==null&&remote==null&&!switching084&&!readOnlyMigration;
 }
 bool sealProfile084(){
  if(!readyToSwitch084()||visual!=null)return false;
  sendMuted=true;publish(0);setNetwork(-1,false);leavePreview();
  try{
   observeDesk();
   if(memory!=null){
    memory.binding=modelToken;memory.keys=ext.Select(x=>x.id).ToArray();
    migrationWriteText084(historyPath,json.Serialize(memory));
   }
   if(!saveProject())return false;
   migrationWriteText084(cfg,json.Serialize(conf));
  }catch{error="档案保存失败，已保留当前身份。请检查空间和写入权限";return false;}
  if(!revokeSession084()){
   logged=false;sessionLocked084=true;forgetClips();render();return false;
  }
  forgetClips();return true;
 }
 void showSessionLock084(){
  var message=(TextBlock)wrapNote("登录状态未能清除，账号已锁定。请重试，未确认前不会切换身份。","bad");
  var panel=box(stack(title("本地账号已锁定"),gap(),message,gap(),btn("重试退出",delegate{
   if(!revokeSession084()){message.Text="登录状态仍未清除，请检查档案写入权限。";return;}
   closeForSwitch084();
  })));
  panel.Width=480;panel.VerticalAlignment=V.Center;Content=panel;
 }
 void closeForSwitch084(){
  switching084=true;
  bool closed=false;
  EventHandler confirmed=delegate{closed=true;};
  Closed+=confirmed;
  try{Close();}finally{Closed-=confirmed;switching084=false;}
  if(!closed){if(logged)timer.Start();return;}
  try{
   string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
   Process.Start(exe,guest?"--account --switch":"--switch");
  }catch{MessageBox.Show("原档案已关闭，新窗口未启动。请重新打开 VoxMorph。");}
 }
 void logout(){
  if(!accountAvailable){MessageBox.Show("此构建仅提供本机游客。档案会保存在本机，后续使用同一游客档案的人可以看到已保存的内容。");return;}
  if(!readyToSwitch084()){
   error="请先结束音频、录音、试录、外窗、远程控制和文件任务，确认档案可保存后再切换";return;
  }
  if(MessageBox.Show(this,"将关闭工作区并保存当前档案，撤销联网许可，清空临时试听并重新打开窗口。继续？","切换身份",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  if(visual!=null){visual.Close();if(visual!=null)return;}
  if(sealProfile084())closeForSwitch084();
 }
 List<Device> devices(int input){
  var result=new List<Device>();var sb=new StringBuilder(512);
  for(int i=0;endpoint(input,i,sb,0)!=0;i++){
   string n=sb.ToString();endpoint(input,i,sb,1);
   bool vm=n.IndexOf("Voicemeeter",StringComparison.OrdinalIgnoreCase)>=0;
   bool cable=!vm&&(n.IndexOf(input==1?"CABLE Output":"CABLE Input",StringComparison.OrdinalIgnoreCase)>=0
               || n.IndexOf("VB-Audio Virtual Cable",StringComparison.OrdinalIgnoreCase)>=0);
   if(cable&&(n.IndexOf("16 Ch",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("16ch",StringComparison.OrdinalIgnoreCase)>=0))continue;
   result.Add(new Device{index=i,name=n,id=sb.ToString(),cable=cable,vm=vm});
  }return result;
 }
 Device pick(List<Device> list,string id){return string.IsNullOrEmpty(id)?list.FirstOrDefault():list.FirstOrDefault(x=>x.id==id);}
 void refresh(){
  if(running||clipBusy)return;
  leavePreview();error="";needScan=false;
  bool scanned=scan()==0;
  var i=scanned?devices(1):new List<Device>();outputs=scanned?devices(0):new List<Device>();
  inputs=i.Where(x=>!x.cable&&!x.vm).ToList();heads=outputs.Where(x=>!x.cable&&!x.vm).ToList();
  publications=i.Where(x=>x.vm||x.cable).ToList();
  readback=i.FirstOrDefault(x=>x.cable);
  hasCable=readback!=null&&outputs.Any(x=>x.cable);
  if(!hasCable)outputs.RemoveAll(x=>x.cable);
  mic=conf.current.mic==""?null:pick(inputs,conf.current.mic??inputs.Where(x=>x.name.Contains("Realtek")).Select(x=>x.id).FirstOrDefault());
  dest=conf.current.output==""?null:pick(outputs,conf.current.output??outputs.Where(x=>x.cable||!x.vm).Select(x=>x.id).FirstOrDefault());
  if(string.IsNullOrEmpty(conf.current.output)&&dest!=null&&dest.vm)dest=null;
  head=routed?(conf.current.head==""?null:pick(heads,conf.current.head)):dest;
  publication=publications.FirstOrDefault(x=>x.id==conf.publishId);
  if(scanned&&mic!=null&&dest!=null)sync();
  if(!scanned){needScan=true;error="无法枚举音频设备，请检查 Windows 音频服务";}
  else if(mic==null)error="未找到原麦克风，请检查连接或重新选择输入";
  else if(dest==null&&outputs.Count>0)error="原输出不可用，请重新选择设备";
  else if(routed&&head==null&&!string.IsNullOrEmpty(conf.current.head)&&heads.Count>0)error="耳返暂停，请另选物理耳机";
 }
 void sync(){
  if(mic!=null)conf.current.mic=mic.id;
  if(dest!=null)conf.current.output=dest.id;
  if(head!=null)conf.current.head=head.id;
 }
 bool viaMixer{get{return dest!=null&&dest.vm;}}
 bool routed{get{return dest!=null&&(dest.cable||dest.vm);}}
 bool apply(){
  if(!syncMix())return false;
  if(running&&changeChecked(args,muted?1:0,listening?1:0,raw?1:0)==0){error="参数队列已满，本次参数提交未生效";return false;}
  return true;
 }
 void stop(){
  if(running){
   if(state!=null)state.Text="●  退出中";publish(0);
   fxApplying084=false;laneActive084=false;if(effectWindow084!=null)effectWindow084.Close();
   note("stop "+report());halt();stream084++;
   if(previewOnly){restoreStacks();draft=postFrame();if(visual!=null)refreshPanels();notice084("音频已停止，试听草稿失效");}
  }
  sendMuted=true;Array.Clear(boardMeters,0,boardMeters.Length);routeMask=0;Array.Clear(endpoints,0,endpoints.Length);phase=blocks=0;workerMs=0;running=rec=listening=muted=raw=solo=false;
  Array.Clear(metrics,0,metrics.Length);if(logged)save();
 }
 void toggle(){
  if(!retrying084)retried084=false;
  if(clipBusy)return;
  error="";
  if(running)stop();
  else if(needScan)refresh();
  else if(externalRvcActive)error="RVC 原窗管理设备，请先在原窗停止并关闭";
  else if(refMode&&!validId(mix)){error="请导入本人或已获授权的录音并提取音色";if(page!=6){tab=2;page=3;}}
  else if(mic==null)error="请连接并选择物理麦克风";
  else if(dest==null&&outputs.Count>0&&(!string.IsNullOrEmpty(conf.current.output)||string.IsNullOrEmpty(board.b2)))error="请选择主输出或重新选择设备";
  else if(viaMixer&&publication==null){error="请在设备页指定混音面板的最终发布麦克风";page=1;}
  else if((error=missingEngine()).Length==0&&(error=validatePlan()).Length==0){
   leavePreview();sendMuted=true;sync();syncMix();plan();state.Text="●  启动中";
   int h=head==null?-1:head.index,v=routed?dest.index:-1;
   if(!prepareEffect084()){render();return;}
   int result;
   try{result=matchMode?start90(mic.index,h,v,live90.p):aiMode?startEngine(mic.index,h,v,args,Path.Combine(rootDir,"onnxruntime.dll"),refMode?refDir:modelDir):start(mic.index,h,v,args);}
   catch(EntryPointNotFoundException){error="缺少 DSP Match 0.9.0 原生接口";render();return;}
   if(result!=0){error=result==90?"DSP Match 初始化失败，已阻断发送":result==21?"VST3 启动失败，请检查插件或移除后再启动":openError(result);needScan=result==1||result==4||(result>=10&&result!=21);note("start error="+result);}
   else{running=true;stream084++;
    if(previewOnly){restoreStacks();draft=postFrame();if(visual!=null)refreshPanels();notice084("流已重建，请重新试听");}
    note("start "+kind+" 48000 mono-stereo "+mic+" / "+head+" / "+dest+" / "+targetMic+" "+json.Serialize(args));}
  }
  render();
 }
 void recordToggle(){
  if(!running)return;
  if(rec){finish();rec=false;stats(metrics);if(metrics[8]>0)error="录音写入失败，请检查磁盘";note("WAV frames="+metrics[7]);}
  else try{Directory.CreateDirectory(conf.path);rec=record(Path.Combine(conf.path,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".wav"))!=0;if(!rec)error="无法创建 WAV，请检查录音目录";}
  catch(Exception e){error=e.Message;}render();
 }
 void folder(){try{Directory.CreateDirectory(conf.path);Process.Start("explorer.exe","\""+conf.path+"\"");}catch(Exception e){MessageBox.Show(e.Message);}}
 TimeSpan priorCpu=TimeSpan.Zero;DateTime priorSample=DateTime.UtcNow;string report(){using(var process=Process.GetCurrentProcess()){var now=DateTime.UtcNow;var cpu=process.TotalProcessorTime;var load=priorCpu==TimeSpan.Zero?0:(cpu-priorCpu).TotalSeconds/Math.Max(.001,(now-priorSample).TotalSeconds)/Environment.ProcessorCount*100;priorCpu=cpu;priorSample=now;return "engine="+(refMode?"MeanVC2":aiMode?"RVC":"DSP")+" via="+outputMode()+" sendFrames="+endpoints[1]+" earFrames="+endpoints[2]+" blocks="+blocks+" worker_ms="+workerMs+" PTS="+metrics[3]+" callback_ms="+metrics[2].ToString("F3")+" callback_p50_p95_ms="+metrics[22]+","+metrics[23]+" fault="+metrics[4]+" wavDrops="+metrics[5]+" gapPTS="+metrics[6]+" overload="+metrics[9]+" monitor,cable[under,depth,max,ppm,min,pts]="+string.Join(",",metrics.Skip(10))+" rss="+process.WorkingSet64+" cpu_pct="+load.ToString("F2");}}
 void update(){
  if(!logged)return;
  monitor084();
  if(running){
   stats(metrics);routeMask=routeState(endpoints);
   if(aiMode)phase=aiStatus(out workerMs,out blocks);
   if(metrics[4]>0){matrixRead(boardMeters);int code=(int)metrics[4];error="已静音 · "+faultText(code);needScan=code<6||(code>=9&&code<=11);handleFailure084(code);return;}
   if(rec&&metrics[8]>0){finish();rec=false;error="录音已停止，磁盘写入错误";render();}
   if(++ticks%10==0)note(report());
  }
  state.Text=rec?"●  "+local084("录音")+" "+TimeSpan.FromSeconds(metrics[7]/48000).ToString(@"hh\:mm\:ss"):"●  "+sessionText();
  if(routeLabel!=null)routeLabel.Text=routeText();
  tickPlayer();
  if(page==0&&showLive&&running)engine.Text=engineInfo();
  warning.Text=canSave?error:"配置文件无效，已保留原件并暂停自动保存";warning.ToolTip=warning.Text;
  if(page==0&&showLive){
   for(int i=0;i<2;i++){int n=Math.Min(100,(int)(metrics[i]*100));levels[i].Width=Math.Max(0,((Border)levels[i].Parent).ActualWidth*n/100);perc[i].Text=n+"%";}
   clock.Text=rec?TimeSpan.FromSeconds(metrics[7]/48000).ToString(@"hh\:mm\:ss"):"00:00";
   latency.Text=running&&(!aiMode||blocks>0)?(aiMode?workerMs:metrics[2]).ToString("F2")+" ms":"未测量";
  }
  if(page==3)updateBench();
  if(page==5||page==6)updateModule();
  tickMatrix();
  if(page==2)diag.Text="设备占用     "+(externalRvcActive?"RVC 原窗":running?kind:"无内置会话")+"\n"+(running&&routed?"虚拟输出     "+outputMode()+"\n":"")+"欠载次数     "+(metrics[10]+metrics[16])+"\n录音丢块     "+metrics[5]+"\n队列深度     "+metrics[11]+" / "+metrics[17]+"\n时钟修正     "+metrics[13]+" / "+metrics[19]+" ppm\n内部 P50 / P95   "+metrics[22].ToString("F2")+" / "+metrics[23].ToString("F2")+" ms\n本机虚拟麦克风 P95    未测量";
 }

}
