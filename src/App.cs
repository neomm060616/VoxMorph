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
 public string mic,output,head,engine="DSP",modelId=null;
 public int schemaVersion=1;
}
class Config {
 public bool dark;
 public Mix reference=Mix.NewRef();
 public string refName="未创建";
 public Dictionary<string,Mix> refs=new Dictionary<string,Mix>();
 public Mix ai=new Mix();
 public string aiName="默认音色";
 public Dictionary<string,Mix> voices=new Dictionary<string,Mix>();
 public string modelDir="";
 public string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"VoiceChanger","Recordings");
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
 string modelDir{get{return string.IsNullOrEmpty(conf.modelDir)?AppDomain.CurrentDomain.BaseDirectory:conf.modelDir;}}
 void selectEngine(bool useAI,bool reference=false){
  if(useAI==aiMode&&refMode==reference)return;
  if(rec){error="请先停止录音再切换引擎";return;}
  bool resume=running&&!muted;
  if(running)stop();
  refMode=reference;aiMode=useAI;error="";phase=0;workerMs=0;blocks=0;
  if(resume)toggle();else render();
 }
 [DllImport(dll)] static extern int start(int mic,int phone,int cable,float[] args);
 [DllImport(dll)] static extern void halt();
 [DllImport(dll)] static extern void change(float[] args,int mute,int monitor,int raw);
 [DllImport(dll)] static extern void stats([Out]double[] metrics);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int record(string name);
 [DllImport(dll)] static extern void finish();
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VoiceChanger");
 string cfg,session,log;
 Config conf=new Config();
 JavaScriptSerializer json=new JavaScriptSerializer();
 Dictionary<string,float[]> defaults=new Dictionary<string,float[]>{
 {"自然男声",new float[]{-3,-2,90,1,1,0,1}},{"清晰通话",new float[]{2,1,75,1,1,2,1}},{"低沉旁白",new float[]{-5,-3,95,0,1,1,1}}};
 string[] titles={"变声台","设备与路由","设置与诊断","调音工作台"};
 string[] icons={"\uE9D9","\uE7F4","\uE713","\uE9E9"};
 class Device {
 public int index;public string name,id;public bool cable;
 public override string ToString(){return name;}
 }
 List<Device> inputs,outputs,heads;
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
 bool remembered(){try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(session),null,DataProtectionScope.CurrentUser))==account;}catch{return false;}}
 void remember(){File.WriteAllBytes(session,ProtectedData.Protect(Encoding.UTF8.GetBytes(account),null,DataProtectionScope.CurrentUser));}
 void save(){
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
  string[] colors=(d?"#261D45 #FAF7FF #C3B6E4 #50416F #BAA1FF #241648 #443269 #2C1E4B #302450 #492F48 #FFBE90 #77E6D6":"#FFFFFF #14243D #536987 #D6E2F2 #2563EB #FFFFFF #E6F0FF #F8FBFF #FBFDFF #FFFAEF #B95107 #008577").Split(' ');
  for(int i=0;i<keys.Length;i++)Resources[keys[i]]=brush(colors[i]);
  Foreground=color("ink");
  if(d){var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
   g.GradientStops.Add(new GradientStop(Color.FromRgb(92,57,118),0));g.GradientStops.Add(new GradientStop(Color.FromRgb(78,47,106),.30));g.GradientStops.Add(new GradientStop(Color.FromRgb(42,30,86),.68));g.GradientStops.Add(new GradientStop(Color.FromRgb(29,22,77),1));Background=g;}
  else Background=brush("#F4F7FB");
 }
 TextBlock T(string text,double fs=16,string col="ink",bool bold=false){
  return new TextBlock{Text=text,FontSize=fs,Foreground=color(col),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 F icon(string s,string col="ink"){if(s=="\uE9D9"){var waveform=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=V.Center};foreach(int height in new[]{6,15,25,14,7})waveform.Children.Add(new Border{Width=3,Height=height,CornerRadius=new CornerRadius(2),Margin=new Thickness(1,0,1,0),Background=color(col)});return waveform;}var t=T(s,21,col);t.FontFamily=new FontFamily("Segoe MDL2 Assets");return t;}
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
  return new Border{Background=color(bg),BorderBrush=color("line"),BorderThickness=new Thickness(border?1:0),CornerRadius=new CornerRadius(radius),Padding=new Thickness(inset),Child=content};}
 Button btn(object text,Action action,string style=""){
  var b=new Button{Content=text,Foreground=color(style=="main"?"on":style=="accent"||style=="selected"?"primary":"ink"),Background=color(style=="main"?"primary":style=="selected"?"tint":style=="plain"?"side":"card"),BorderBrush=color(style=="main"?"primary":style=="accent"?"primary":style=="plain"?"side":style=="selected"?"tint":"line"),FontSize=16,FontWeight=FontWeights.Medium};
  if(action==null)b.IsEnabled=false;else b.Click+=delegate{action();};return b;}
 TextBlock title(string name){return T(name,20,"ink",true);}
 F line(){return new Border{Height=1,Background=color("line"),Margin=new Thickness(0,9,0,9)};}
 F label(string glyph,string text,string col="ink"){return row("38 *",icon(glyph,col),T(text,16,col));}
 F combo<TItem>(IEnumerable<TItem> items,TItem current,Action<TItem> handler){
  var b=new ComboBox{ItemsSource=items,SelectedItem=current,FontSize=16};
  b.SelectionChanged+=delegate{if(b.SelectedItem!=null)handler((TItem)b.SelectedItem);};return b;}
 void login(){
  var name=new TextBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34};
  var pw=new PasswordBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34};
  var show=new TextBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34,Visibility=Visibility.Collapsed};
  var eye=btn(icon("\uE7B3","sub"),delegate{if(show.Visibility==Visibility.Visible){pw.Password=show.Text;show.Clear();pw.Visibility=Visibility.Visible;show.Visibility=Visibility.Collapsed;pw.Focus();}else{show.Text=pw.Password;pw.Visibility=Visibility.Collapsed;show.Visibility=Visibility.Visible;show.Focus();}});
  eye.Padding=new Thickness(0);eye.BorderThickness=new Thickness(0);eye.Background=Brushes.Transparent;
  var text=T("",15,"bad");text.Height=53;
  var go=btn("登 录",delegate{},"main");go.Height=56;go.IsDefault=true;
  go.Click+=async delegate{
   string u=name.Text,password=show.IsVisible?show.Text:pw.Password;
   go.IsEnabled=false;text.Text="正在本机校验…";
   bool ok=await Task.Run(()=>verify(u,password));
   password=null;pw.Clear();show.Clear();go.IsEnabled=true;
   if(!ok){text.Text="账号或密码错误，请重试";pw.Focus();return;}
   remember();logged=true;refresh();render();
  };
  var h=T("实时变声器",39,"ink",true);h.HorizontalAlignment=H.Center;
  var sub=T("本地离线模式",17,"sub");sub.HorizontalAlignment=H.Center;
  var card=box(stack(h,gap(9),sub,gap(32),title("账号"),gap(9),box(row("38 *",icon("\uE77B","sub"),name),"field",11),gap(28),title("密码"),gap(9),box(row("38 * 38",icon("\uE72E","sub"),new Grid{Children={pw,show}},eye),"field",11),text,go),"card",36);
  card.Width=544;card.VerticalAlignment=V.Center;card.HorizontalAlignment=H.Center;Content=card;
 }
 void logout(){stop();aiMode=refMode=false;stopPreview();File.Delete(session);logged=false;page=0;render();}
 List<Device> devices(int input){
  var result=new List<Device>();var sb=new StringBuilder(512);
  for(int i=0;endpoint(input,i,sb,0)!=0;i++){
   string n=sb.ToString();endpoint(input,i,sb,1);
   bool isCable=n.IndexOf(input==1?"CABLE Output":"CABLE Input",StringComparison.OrdinalIgnoreCase)>=0;
   if(input==0 && n.IndexOf("VB-Audio Virtual Cable",StringComparison.OrdinalIgnoreCase)>=0){if(n.IndexOf("16 Ch",StringComparison.OrdinalIgnoreCase)>=0)continue;isCable=true;}
   result.Add(new Device{index=i,name=n,id=sb.ToString(),cable=isCable});
  }return result;
 }
 Device pick(List<Device> list,string id){return list.FirstOrDefault(x=>x.id==id)??list.FirstOrDefault();}
 void refresh(){
  stopPreview();error="";needScan=false;
  if(scan()!=0)error="无法枚举音频设备，请检查 Windows 音频服务";
  var i=devices(1);outputs=devices(0);inputs=i.Where(x=>!x.cable).ToList();heads=outputs.Where(x=>!x.cable).ToList();
  hasCable=i.Any(x=>x.cable)&&outputs.Any(x=>x.cable);
  if(!hasCable)outputs=heads;
  mic=pick(inputs,conf.current.mic??inputs.Where(x=>x.name.Contains("Realtek")).Select(x=>x.id).FirstOrDefault());dest=pick(outputs,conf.current.output);bool blocked=outputs.Any(x=>x.cable&&x.id==conf.current.head);
  head=blocked?null:pick(heads,conf.current.head);
  if(blocked)error="耳返已暂停 · 请改选耳机，不能监听 CABLE Input";
  if(dest!=null&&!dest.cable)head=dest;
  sync();
 }
 void sync(){conf.current.mic=mic==null?null:mic.id;conf.current.output=dest==null?null:dest.id;conf.current.head=head==null?null:head.id;}
 bool routed{get{return dest!=null&&dest.cable;}}
 void apply(){syncMix();if(running)change(args,muted?1:0,listening?1:0,raw?1:0);}
 void stop(){
  if(running){note("stop "+report());halt();}phase=0;running=rec=listening=muted=raw=false;
  Array.Clear(metrics,0,metrics.Length);save();
 }
 void toggle(){
  error="";
  if(running)stop();
  else if(needScan){refresh();}
  else if(refMode&&!validId(mix)){error="参考音色未就绪，请先创建或导入预设 · 未发送";tab=2;}
  else if(mic==null)error="未找到麦克风，请连接设备后重新检测";
  else{
   syncMix();
   int result=aiMode?startEngine(mic.index,head==null?-1:head.index,routed?dest.index:-1,args,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"),refMode?rootDir:modelDir):start(mic.index,head==null?-1:head.index,routed?dest.index:-1,args);
   if(result!=0){error=new[]{"","麦克风不可用，请检查系统权限","监听设备不可用","虚拟输出不可用","音频流启动失败","AI 线程创建失败"}[result];needScan=true;}
   else{running=true;note("start "+(refMode?"MeanVC2":aiMode?"RVC":"DSP")+" "+mic+" / "+head+" / "+dest+" "+json.Serialize(args));}
  }render();
 }
 void recordToggle(){
  if(rec){finish();rec=false;stats(metrics);if(metrics[8]>0)error="录音写入失败，请检查磁盘";note("WAV frames="+metrics[7]);}
  else try{Directory.CreateDirectory(conf.path);rec=record(Path.Combine(conf.path,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".wav"))!=0;if(!rec)error="无法创建 WAV，请检查录音目录";}
  catch(Exception e){error=e.Message;}render();
 }
 void folder(){try{Directory.CreateDirectory(conf.path);Process.Start("explorer.exe","\""+conf.path+"\"");}catch(Exception e){MessageBox.Show(e.Message);}}
 TimeSpan priorCpu=TimeSpan.Zero;DateTime priorSample=DateTime.UtcNow;string report(){using(var process=Process.GetCurrentProcess()){var now=DateTime.UtcNow;var cpu=process.TotalProcessorTime;var load=priorCpu==TimeSpan.Zero?0:(cpu-priorCpu).TotalSeconds/Math.Max(.001,(now-priorSample).TotalSeconds)/Environment.ProcessorCount*100;priorCpu=cpu;priorSample=now;return "engine="+(refMode?"MeanVC2":aiMode?"RVC":"DSP")+" blocks="+blocks+" worker_ms="+workerMs+" PTS="+metrics[3]+" callback_ms="+metrics[2].ToString("F3")+" callback_p50_p95_ms="+metrics[22]+","+metrics[23]+" fault="+metrics[4]+" wavDrops="+metrics[5]+" gapPTS="+metrics[6]+" overload="+metrics[9]+" monitor,cable[under,depth,max,ppm,min,pts]="+string.Join(",",metrics.Skip(10))+" rss="+process.WorkingSet64+" cpu_pct="+load.ToString("F2");}}
 void update(){
  if(!logged)return;
  if(running){
   stats(metrics);
   if(aiMode)phase=aiStatus(out workerMs,out blocks);
   if(metrics[4]>0){error="已静音 · "+new[]{"","设备中断，请重新检测","DSP 数值异常","输出队列溢出","处理超时","参数队列溢出","AI 模型加载失败，请检查模型和运行库","AI 推理异常，请检查模型","AI 跟不上实时播放，请降低负载并重试"}[(int)metrics[4]];needScan=metrics[4]<6;stop();render();return;}
   if(rec&&metrics[8]>0){finish();rec=false;error="录音已停止，磁盘写入错误";render();}
   if(++ticks%10==0)note(report());
  }
  state.Text=running?(muted?"●  已静音":aiMode&&phase<3?"●  预备中":"●  运行中"):error.StartsWith("已静音")?"●  已静音":"●  未启动";
  if(page==0&&aiMode)engine.Text=(refMode?"参考 · ":"AI · ")+(!running?"未启动":muted?"已静音":phase==1?"加载中 · 静音":phase==2?"缓冲中 · 静音":gpuActive()!=0?"GPU 推理":"CPU 推理");
  warning.Text=error;warning.ToolTip=error;
  if(page==0){
   for(int i=0;i<2;i++){int n=Math.Min(100,(int)(metrics[i]*100));levels[i].Width=Math.Max(0,((Border)levels[i].Parent).ActualWidth*n/100);perc[i].Text=n+"%";}
   clock.Text=rec?TimeSpan.FromSeconds(metrics[7]/48000).ToString(@"hh\:mm\:ss"):"00:00";
   latency.Text=running&&(!aiMode||blocks>0)?(aiMode?workerMs:metrics[2]).ToString("F2")+" ms":"未测量";
  }
  if(page==3)updateBench();
  if(page==2)diag.Text="欠载次数     "+(metrics[10]+metrics[16])+"\n录音丢块     "+metrics[5]+"\n队列深度     "+metrics[11]+" / "+metrics[17]+"\n时钟修正     "+metrics[13]+" / "+metrics[19]+" ppm\n内部 P50 / P95   "+metrics[22].ToString("F2")+" / "+metrics[23].ToString("F2")+" ms\n本机虚拟麦克风 P95    未测量";
 }

}



