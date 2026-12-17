using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using F=System.Windows.FrameworkElement;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using Forms=System.Windows.Forms;
partial class MainWindow {
 F deviceBox(bool full){
  var input=combo(inputs,mic,x=>{mic=x;sync();});input.IsEnabled=!running;
  var output=combo(outputs,dest,x=>{dest=x;if(!x.cable)head=x;sync();render();});output.IsEnabled=!running;
  var hp=combo(heads,head,x=>{head=x;sync();});hp.IsEnabled=!running;
  var detect=btn("↻   重新检测",delegate{refresh();render();});detect.IsEnabled=!running;
  var route=box(T("  物理麦克风   →   变声台   →   "+(routed?"CABLE Input":dest==null?"仅录音":"本机输出（仅监听）"),15,"sub"),"tint",8,6,false);
  var lead=full?(F)row("* 144",title("设备"),detect):(F)title("设备");
  return box(stack(lead,gap(12),full?(F)row("* 22 *",stack(T("麦克风"),gap(8),input),null,stack(T("输出设备"),gap(8),output)):stack(row("120 *",T("麦克风"),input),gap(10),row("120 *",T("输出设备"),output)),gap(),route,
  full&&routed?pad(row("133 *",T("监听耳机"),hp),0,12):null,
  hasCable?null:pad(box(row("* 104",T(full?"未检测到完整 VB-CABLE，请单独安装驱动后重新检测。本机试听和录音仍可用。":"  ●  未检测到 VB-CABLE，本机试听和录音仍可用。",14,"bad"),full?null:btn("查看设置",()=>go(1),"accent")),"warn",6,6,false),0,10)));
 }
 F meter(int i){
  levels[i]=new Border{Height=13,Width=0,HorizontalAlignment=H.Left,CornerRadius=new CornerRadius(7),Background=color("primary")};
  perc[i]=T("0%",15);perc[i].HorizontalAlignment=H.Right;
  return row("95 * 60",T(i==0?"输入":"输出"),new Border{Child=levels[i],Height=13,Background=color("line"),CornerRadius=new CornerRadius(7)},perc[i]);
 }
 F slider(int i,string name,int lo,int hi){
  if(page==3)return dial(name,val[i],lo,hi,defaults.First().Value[i],i==2?"%":i==5?"dB":"半音",x=>{val[i]=x;apply();});
  var s=new Slider{Minimum=lo,Maximum=hi,Value=val[i],TickFrequency=i==2?1:.1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,SmallChange=i==2?1:.1};
  var n=T("",15);n.HorizontalAlignment=H.Right;
  Action display=delegate{n.Text=i==2?val[i].ToString("0")+"%":val[i].ToString("+0.0;-0.0;0.0")+(i==0?"  半音":i==5?" dB":"");};
  display();s.ValueChanged+=delegate{val[i]=(float)s.Value;display();apply();};
  return row("108 * 110",T(name),s,n);
 }
 F sw(int i,string label){return btn(label+(val[i]>0?"  ✓":"  关"),delegate{val[i]=1-val[i];apply();render();},val[i]>0?"selected":"");}
 F effects(){
  if(refMode)return box(stack(title("参考音色"),gap(),T(conf.refName),gap(),T(validId(mix)?"MeanVC2 · 本地声纹已就绪":"请先在工作台创建音色",15,"sub"),gap(),btn("调音工作台",()=>{tab=2;go(3);},"accent")));
  if(aiMode){
   var path=T(modelDir,14,"sub");path.ToolTip=modelDir;
   var browse=btn("选择模型目录",delegate{
    using(var d=new Forms.FolderBrowserDialog{SelectedPath=modelDir,Description="请选择含 content.onnx 和 voice.onnx 的可信本地文件夹"}){
     if(d.ShowDialog()!=Forms.DialogResult.OK)return;
     if(!File.Exists(Path.Combine(d.SelectedPath,"content.onnx"))||!File.Exists(Path.Combine(d.SelectedPath,"voice.onnx"))){error="目录缺少 content.onnx 或 voice.onnx";return;}
     conf.modelDir=d.SelectedPath;save();error="";render();
    }
   },"accent");
   var reset=btn("恢复内置模型",delegate{conf.modelDir="";save();error="";render();});
   reset.IsEnabled=browse.IsEnabled=!running;
   return box(stack(title("自然音色 AI"),gap(14),T(string.IsNullOrEmpty(conf.modelDir)?"VCTK · All F     /     RVC v2 · 40 kHz":new DirectoryInfo(modelDir).Name+"     /     RVC v2 · 40 kHz"),gap(),box(path,"field",10),gap(),row("* 12 *",browse,null,reset),gap(),T("停止后可更换模型。加载或推理异常时保持静音。",14,"sub")));
  }
  return box(stack(row("* 114",title("DSP 参数"),btn("重置参数",delegate{conf.current.values=(float[])defaults.First().Value.Clone();apply();render();})),gap(4),slider(0,"音高",-12,12),gap(2),slider(1,"共振峰",-8,8),gap(2),slider(2,"效果强度",0,100),gap(6),
  
  row("145 *",btn(advanced?"⌃  收起参数":"⌄  高级参数",delegate{advanced=!advanced;render();}),pad(T("高通 · 降噪 · 增益 · 限幅",14,"sub"),16)),
  advanced?stack(gap(),slider(5,"增益",-18,18),gap(),row("* 10 * 10 *",sw(3,"高通"),null,sw(4,"降噪"),null,sw(6,"软限幅"))):null));
 }
 void choose(string s){
  if(defaults.ContainsKey(s))conf.current.values=(float[])defaults[s].Clone();
  else{
   var p=conf.presets[s];
   if(running&&(p.mic!=conf.current.mic||p.head!=conf.current.head||p.output!=conf.current.output)){error="预设包含其他设备，请先停止变声";render();return;}
   conf.current=json.Deserialize<Preset>(json.Serialize(p));if(!running)refresh();
  }conf.selected=s;apply();save();render();
 }
 void storePreset(){
  var w=new Window{Owner=this,Title="保存预设",Width=425,Height=220,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=color("card"),Foreground=color("ink"),ResizeMode=ResizeMode.NoResize,Resources=Resources};
  var name=new TextBox{Text=refMode?(conf.refName=="未创建"?"我的参考":conf.refName):aiMode?(conf.aiName=="默认音色"?"我的音色":conf.aiName):defaults.ContainsKey(conf.selected)?"我的预设":conf.selected,FontSize=18,Height=42,Padding=new Thickness(8),MaxLength=36};
  var saveBtn=btn("保存",delegate{
   string key=name.Text.Trim();if(key==""||(refMode?key=="未创建":aiMode?key=="默认音色":defaults.ContainsKey(key))){MessageBox.Show("请输入新的预设名称");return;}
   if((refMode?conf.refs.ContainsKey(key):aiMode?conf.voices.ContainsKey(key):conf.presets.ContainsKey(key))&&MessageBox.Show("覆盖同名预设？","保存",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   if(refMode){if(!validId(mix)){MessageBox.Show("请先创建参考音色");return;}conf.refs[key]=cloneMix(mix);conf.refName=key;}
   else if(aiMode){conf.ai.dir=conf.modelDir;conf.voices[key]=cloneMix(conf.ai);conf.aiName=key;}
   else{conf.presets[key]=json.Deserialize<Preset>(json.Serialize(conf.current));conf.selected=key;}save();w.Close();render();},"main");
  saveBtn.IsDefault=true;w.Content=pad(stack(T("预设名称"),gap(),name,gap(),saveBtn),23,18,23);w.ShowDialog();
 }
 F listenButton(){
  var b=btn(listening?"●  已开启":"○  已关闭",delegate{listening=!listening;raw=false;apply();render();},listening?"selected":"");b.IsEnabled=running&&head!=null&&!head.cable;return b;
 }
 F desk(){
  var run=btn(running?"停止变声":needScan?"重新检测":"开始变声",toggle,"main");run.Height=47;
  var mute=btn(muted?"解除静音":"静音",delegate{muted=!muted;apply();render();},muted?"selected":"");mute.IsEnabled=running;
  engine=T("●    DSP · "+(running?"运行中":mic!=null&&!needScan?"已就绪":"待检测"),15,running?"ok":"sub");engine.HorizontalAlignment=H.Right;
  latency=T("未测量",15);latency.HorizontalAlignment=H.Right;
  var left=stack(deviceBox(false),gap(10),box(row("182 18 124 *",run,null,mute,engine)),gap(14),
    box(stack(title("输入与输出电平"),gap(11),meter(0),gap(9),meter(1),line(),row("* 136",label("\uE823",aiMode?"单块推理耗时":"内部处理耗时"),latency))),gap(10),effects());
  var fast=defaults.Keys.Select(x=>btn(x,()=>choose(x),conf.selected==x?"selected":"")).ToArray();
  var store=btn("保存预设",storePreset,"accent");store.Height=42;
  var presets=box(stack(title("预设"),gap(18),combo(defaults.Keys.Concat(conf.presets.Keys).ToList(),conf.selected,choose),gap(15),store,gap(16),row("* 8 * 8 *",fast[0],null,fast[1],null,fast[2])));
  presets.IsEnabled=!aiMode;presets.Opacity=aiMode?.55:1;
  var dsp=btn(stack(label("\uE9D9","低延迟 DSP"),gap(9),T(!aiMode?"当前模式":"切换",14,"sub")),()=>selectEngine(false),!aiMode?"accent":"");dsp.Height=100;
  var ai=btn(stack(label("\uE950","自然音色 AI"),gap(9),T(aiMode&&!refMode?"当前模式":"切换",14,"sub")),()=>selectEngine(true),aiMode&&!refMode?"accent":"");
  var mode=box(stack(title("变声模式"),gap(16),row("* 14 *",dsp,null,ai)));
  var rb=btn(rec?"停止录音":"开始录音",recordToggle,rec?"selected":"");rb.IsEnabled=running;
  clock=T("",16,"sub");clock.HorizontalAlignment=H.Right;
  var compare=btn(raw?"结束原声对比":"按住对比原声",delegate{});compare.IsEnabled=listening;
  compare.PreviewMouseLeftButtonDown+=delegate{raw=true;apply();};
  compare.PreviewMouseLeftButtonUp+=delegate{raw=false;apply();};compare.LostMouseCapture+=delegate{raw=false;apply();};
  var tools=box(stack(title("快捷工具"),gap(16),row("* 130",label("\uE7F6","耳机监听"),listenButton()),gap(18),
   row("44 148 *",icon("\uE720"),rb,clock),gap(16),row("* 14 *",btn("打开文件夹",folder),null,compare),gap(10),line(),
   row("* 113",stack(T("虚拟输出 · "+routeText(),15,!hasCable?"bad":routed?"ok":"sub"),gap(14),T("对端验证 · 未验证",15,"sub")),btn("查看设置",()=>go(1),"accent")),gap(16),
   T(running?"切换设备前请先停止变声":"启动后可监听，建议佩戴耳机",14,"sub")));
  return row("1.39* 19 *",left,null,stack(presets,gap(16),mode,gap(16),tools));
 }
 string routeText(){return !hasCable?"未检测到":!routed?"未选择":running?(muted||sendMuted||mix.send<=-60?"已静音":aiMode&&phase<3?"预备中":"输出中"):"已识别";}
 F routing(){
  Func<string,string,F> node=(glyph,name)=>box(label(glyph,name),"tint",22);
  return stack(deviceBox(true),gap(16),
   box(stack(title("路由链路"),gap(22),pad(row("* 90 * 90 *",node("\uE720","物理麦克风"),center("→"),node("\uE9D9","实时变声器"),center("→"),node("\uE7F4",routed?"CABLE Input":"本机试听 / 录音")),40,0,40),
    gap(16),T("第三方接收需将输出设为 CABLE Input，并在目标应用选择 CABLE Output 作为麦克风。",15,"sub"))),
   gap(16),box(stack(title("状态"),gap(20),row("* * *",stack(label("\uE7F6","耳机监听"),gap(),row("135 *",listenButton(),null)),stack(label("\uE71B","虚拟输出"),gap(),T(routeText(),16,hasCable?"ok":"bad")),stack(label("\uEA18","对端验证"),gap(),T("未验证 · 需实际通话确认",16,"sub"))))),
   gap(16),box(stack(title("第三方语音验收清单"),gap(20),row("* * * *",new[]{"《三角洲行动》","PUBG","电脑版微信","QQ"}.Select(x=>(F)T(x+"     · 未验证",16,"sub")).ToArray()),gap(14),T("仅显示验收记录，不推定兼容性。",14,"sub"))));
 }
 TextBlock center(string s){var t=T(s,32,"primary");t.HorizontalAlignment=H.Center;return t;}
 F preview(bool dark){
  var mini=new Grid{Width=210,Height=112,Background=brush(dark?"#241B49":"#FFFFFF")};
  mini.Children.Add(new Border{Width=53,HorizontalAlignment=H.Left,Background=brush(dark?"#413472":"#E5F0FF")});
  mini.Children.Add(pad(stack(new Border{Height=10,Background=brush(dark?"#7663A7":"#DDE8FC")},gap(),new Border{Height=13,Background=brush(dark?"#413667":"#EDF2FA")},gap(),new Border{Height=20,CornerRadius=new CornerRadius(4),Background=brush(dark?"#B39AFF":"#2563EB")}),63,22,12));
  var b=btn(mini,()=>setTheme(dark),dark==conf.dark?"accent":"");b.Height=174;b.Background=dark?new LinearGradientBrush(Color.FromRgb(95,52,127),Color.FromRgb(26,23,77),40):brush("#F1F6FF");
  return stack(b,gap(),T((dark?"紫色":"蓝白")+(dark==conf.dark?"     ✓ 当前":""),17,"ink",true));
 }
 void export(){
  var d=new Microsoft.Win32.SaveFileDialog{FileName="VoiceChanger-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Filter="诊断日志|*.txt"};
  if(d.ShowDialog()==true){note(report());File.WriteAllText(d.FileName,"VoiceChanger 0.5.0 WASAPI 48000 mono\n"+mic+" / "+dest+" / "+head+"\n"+File.ReadAllText(log));MessageBox.Show("已导出至 "+d.FileName);}
 }
 F settings(){
  var path=T(conf.path,14,"sub");path.ToolTip=conf.path;
  var chooseDir=btn("更改目录",delegate{using(var d=new Forms.FolderBrowserDialog{SelectedPath=conf.path})if(d.ShowDialog()==Forms.DialogResult.OK){conf.path=d.SelectedPath;save();render();}});chooseDir.IsEnabled=!rec;
  var left=stack(box(stack(title("外观"),gap(18),row("* 18 *",preview(false),null,preview(true)),gap(14),T("即时切换并记住选择",15,"sub"))),gap(16),
   box(stack(title("录音文件"),gap(18),T("录音目录"),gap(),row("* 9 122",box(path,"field",10),null,chooseDir),gap(),row("* 140",T("WAV · 48 kHz / 16-bit PCM",15,"sub"),btn("打开文件夹",folder)))),gap(16),
   box(stack(title("账号"),gap(18),row("* 140",label("\uE77B",user),btn("退出登录",logout)))));
  diag=T("",16);diag.LineHeight=36;
  return row("1.54* 18 *",left,null,box(stack(title("诊断"),gap(32),T("音频设备     "+inputs.Count+" 输入  /  "+outputs.Count+" 输出"),line(),T("版本             0.5.0 测试版"),line(),T("配置             "+(aiMode?"AI":"DSP")+" · 48 kHz · 单声道"),line(),diag,gap(26),btn("↓   导出诊断",export,"accent"),gap(16),T("日志不包含音频内容或登录凭据",14,"sub"))));
 }
 void go(int n){stopPreview();if(raw){raw=false;apply();}page=n;render();}
 void setTheme(bool d){conf.dark=d;save();render();}
 void render(){
  theme();if(!logged){login();return;}
  var nav=stack(T("实时变声器",24,"ink",true),gap(5),T("本地离线模式",14,"sub"),gap(31));
  for(int i=0;i<titles.Length;i++){
   int n=i;var b=btn(label(icons[i],titles[i],i==page?"primary":"ink"),()=>go(n),i==page?"selected":"plain");b.Height=56;b.HorizontalContentAlignment=H.Stretch;nav.Children.Add(b);nav.Children.Add(gap(5));
  }
  var side=new DockPanel();var bottom=stack(pad(label("\uE77B",user),14),gap(20),btn("退出登录",logout,"selected"),gap(9));DockPanel.SetDock(bottom,Dock.Bottom);side.Children.Add(bottom);side.Children.Add(nav);
  state=T("",16,"sub");warning=T(error,15,"bad");
  var header=row("Auto 24 123 * 126 12 56",T(titles[page],30,"ink",true),null,state,warning,btn(conf.dark?"☼   蓝白":"☼   主题",()=>setTheme(!conf.dark)),null,btn(icon("\uE713"),()=>go(2)));
  var body=page==0?desk():page==1?routing():page==3?workbench():settings();
  var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  var panel=new DockPanel();DockPanel.SetDock(header,Dock.Top);panel.Children.Add(pad(header,0,17,0,18));panel.Children.Add(scroll);
  var root=row("250 *",box(side,"side",17,0,false),pad(panel,22,0,22,14));root.Width=1440;root.Height=900;
  Content=new Viewbox{Child=root,Stretch=Stretch.Uniform};update();
 }
}


