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
  var input=combo(inputs,mic,x=>{mic=x;sync();error="";});input.IsEnabled=!running;
  var output=combo(outputs,dest,x=>{leavePreview();dest=x;if(!routed)head=x;else if(head==null&&conf.current.head!="")head=pick(heads,conf.current.head);sync();error="";render();});output.IsEnabled=!running;
  var hp=combo(heads,head,x=>{leavePreview();head=x;sync();error="";});hp.IsEnabled=!running;
  var detect=btn("↻   重新检测",delegate{refresh();render();});detect.IsEnabled=!running;
  input.IsEnabled=output.IsEnabled=hp.IsEnabled=!running&&!externalRvcActive;
  var route=box(T("  麦克风   →   "+kind+"   →   "+(!string.IsNullOrEmpty(board.b2)?"见混音台 B1 / B2":viaMixer?"Voicemeeter":routed?"CABLE Input":dest==null?"仅录音":"本机输出（仅监听）"),15,"sub"),"tint",8,6,false);
  var pub=combo(publications,publication,x=>{publication=x;conf.publishId=x.id;error="";render();});pub.IsEnabled=!running;
  hp.ToolTip=head==null?"请选耳机":head.name;
  output.ToolTip=dest==null?"请选择发送端或本地耳机":dest.name;
  var lead=full?(F)row("* 144",title("设备"),detect):(F)title("设备");
  return box(stack(lead,gap(12),full?(F)row("* 22 *",stack(T("麦克风"),gap(8),input),null,stack(T("输出设备"),gap(8),output)):stack(row("120 *",T("麦克风"),input),gap(10),row("120 *",T("输出设备"),output)),gap(),route,
  full&&routed?pad(row("133 *",T("监听耳机"),hp),0,12):null,
  full&&viaMixer?pad(row("133 *",T("最终发布端"),pub),0,12):null,
  hasCable?null:pad(box(row("* 104",T(full?"未检测到完整 VB-CABLE，请单独安装驱动后重新检测。本机试听和录音仍可用。":"  ●  未检测到 VB-CABLE，本机试听和录音仍可用。",14,"bad"),full?null:btn("查看设置",()=>go(1),"accent")),"warn",6,6,false),0,10)));
 }
 F meter(int i){
  levels[i]=new Border{Height=13,Width=0,HorizontalAlignment=H.Left,CornerRadius=new CornerRadius(7),Background=color("primary")};
  perc[i]=T("0%",15);perc[i].HorizontalAlignment=H.Right;
  return row("95 * 60",T(i==0?"输入":"输出"),new Border{Child=levels[i],Height=13,Background=color("line"),CornerRadius=new CornerRadius(7)},perc[i]);
 }
 F slider(int i,string name,int lo,int hi){
  return dial(name,val[i],lo,hi,defaults.First().Value[i],i==2?"%":i==5?"dB":"半音",x=>{val[i]=x;apply();},false,i==2&&page!=3);
 }
 F sw(int i,string label){return btn(label+(val[i]>0?"  ✓":"  关"),delegate{val[i]=1-val[i];apply();render();},val[i]>0?"selected":"");}
 F effects(){
  if(refMode)return box(stack(title("参考音色"),gap(),T(conf.refName),gap(),T(validId(mix)?"MeanVC2 · 本地声纹已就绪":"请先在工作台创建音色",15,"sub"),gap(),btn("调音工作台",()=>{navigateSection084(3,2);},"accent")));
  if(aiMode){
   var path=T(modelDir,14,"sub");path.ToolTip=modelDir;
   var browse=btn("选择模型目录",delegate{
    using(var d=new Forms.FolderBrowserDialog{SelectedPath=modelDir,Description="请选择含 content.onnx 和 voice.onnx 的可信本地文件夹"}){
     if(d.ShowDialog()!=Forms.DialogResult.OK)return;
     if(!localFolder(d.SelectedPath)||!File.Exists(Path.Combine(d.SelectedPath,"content.onnx"))||!File.Exists(Path.Combine(d.SelectedPath,"voice.onnx"))){error="目录缺少 content.onnx 或 voice.onnx";return;}
     conf.modelDir=conf.ai.dir=d.SelectedPath;save();error="";render();
    }
   },"accent");
   var reset=btn("恢复内置模型",delegate{conf.modelDir=conf.ai.dir="";save();error="";render();});
   reset.IsEnabled=browse.IsEnabled=!running;
   return box(stack(title("自然音色 AI"),gap(14),T(string.IsNullOrEmpty(conf.modelDir)?"VCTK · All F     /     RVC v2 · 40 kHz":new DirectoryInfo(modelDir).Name+"     /     RVC v2 · 40 kHz"),gap(),box(path,"field",10),gap(),row("* 12 *",browse,null,reset),gap(),T("停止后可更换模型。加载或推理异常时保持静音。",14,"sub")));
  }
  return box(stack(row("* 114",title("DSP 参数"),btn("重置参数",delegate{conf.current.values=(float[])defaults.First().Value.Clone();apply();render();})),gap(4),slider(0,"音高",-12,12),gap(2),slider(1,"共振峰",-8,8),gap(2),slider(2,"效果强度",0,100),gap(6),

  row("145 *",btn(advanced?"⌃  收起参数":"⌄  高级参数",delegate{advanced=!advanced;render();}),pad(T("高通 · 降噪 · 增益 · 限幅",14,"sub"),16)),
  advanced?stack(gap(),slider(5,"增益",-18,18),gap(),row("* 10 * 10 *",sw(3,"高通"),null,sw(4,"降噪"),null,sw(6,"软限幅"))):null));
 }
 void choose(string s){
  if(matchMode){if(running){error="请停止匹配后切换 DSP";return;}matchMode=false;}
  if(defaults.ContainsKey(s))conf.current.values=(float[])defaults[s].Clone();
  else{
   var p=conf.presets[s];
   if(running&&(restart(p.mix)||p.mic!=conf.current.mic||p.head!=conf.current.head||p.output!=conf.current.output)){error="预设包含其他设备，请先停止变声";render();return;}
   conf.current=json.Deserialize<Preset>(json.Serialize(p));if(!running)refresh();
  }conf.selected=s;apply();save();render();
 }
 void storePreset(){
  if(matchMode){open90();return;}
  var w=new Window{Owner=this,Title="保存预设",Width=425,Height=220,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=color("card"),Foreground=color("ink"),ResizeMode=ResizeMode.NoResize,Resources=Resources};
  var name=new TextBox{Text=refMode?(conf.refName=="未创建"?"我的参考":conf.refName):aiMode?(conf.aiName=="默认音色"?"我的音色":conf.aiName):defaults.ContainsKey(conf.selected)?"我的预设":conf.selected,FontSize=18,Height=42,Padding=new Thickness(8),MaxLength=36,Background=color("field"),Foreground=color("ink"),CaretBrush=color("ink")};
  var saveBtn=btn("保存",delegate{
   string key=name.Text.Trim();if(key==""||(refMode?key=="未创建":aiMode?key=="默认音色":defaults.ContainsKey(key))){MessageBox.Show("请输入新的预设名称");return;}
   if((refMode?conf.refs.ContainsKey(key):aiMode?conf.voices.ContainsKey(key):conf.presets.ContainsKey(key))&&MessageBox.Show("覆盖同名预设？","保存",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   if(refMode){if(!validId(mix)){MessageBox.Show("请先创建参考音色");return;}conf.refs[key]=cloneMix(mix);conf.refName=key;}
   else if(aiMode){conf.ai.dir=conf.modelDir;conf.voices[key]=cloneMix(conf.ai);conf.aiName=key;}
   else{conf.presets[key]=json.Deserialize<Preset>(json.Serialize(conf.current));conf.selected=key;}save();w.Close();render();},"main");
  saveBtn.IsDefault=true;w.Content=pad(stack(T("预设名称"),gap(),name,gap(),saveBtn),23,18,23);w.ShowDialog();
 }
 F listenButton(){
  var b=btn(listening?"●  已开启":"○  已关闭",delegate{listening=!listening;raw=solo=false;apply();render();},listening?"selected":"");b.IsEnabled=running&&hasMonitor();return b;
 }
 F desk(){
  var run=btn(externalRvcActive?"管理 RVC 原窗":running?"停止变声":needScan?"重新检测":"开始变声",()=>{if(externalRvcActive)go(1);else toggle();},"main");run.Height=48;
  var mute=btn(muted?"解除静音":"全局静音",delegate{muted=!muted;if(muted)lockSend("");apply();render();},muted?"selected":"");mute.IsEnabled=running;
  engine=T(externalRvcActive?"原窗管理":kind+" · "+(missingEngine()!=""?"模型缺失":refMode&&!validId(mix)?"需提取音色":mic!=null&&!needScan?"已就绪":"待检测"),15,"sub");engine.HorizontalAlignment=H.Right;
  latency=T("未测量",15);latency.HorizontalAlignment=H.Right;
  var modes=box(stack(row("* 160",title("变声模式"),btn("RVC 调参",()=>go(5),"accent")),gap(14),
   row("* 6 * 6 * 6 *",btn("DSP Match",open90,matchMode?"selected":""),null,btn("低延迟 DSP",()=>selectEngine(false),!aiMode&&!matchMode&&!externalRvcActive?"selected":""),null,
     btn("内置 RVC",()=>selectEngine(true),aiMode&&!refMode&&!externalRvcActive?"selected":""),null,
     btn(stack(T("AI 音色复刻",15,refMode?"primary":"ink",true),T("MeanVC2",12,"sub")),()=>selectEngine(true,true),refMode&&!externalRvcActive?"selected":"")),
   gap(12),T(externalRvcActive?"请在原窗设置设备和启停，关闭后再启动内置引擎。":
    matchMode?"Signalsmith Stretch   /   "+live90.name:refMode?"MeanVC2   /   从授权录音提取音色，实时转换新语句":
    aiMode?"RVC v2   /   本地 ONNX 模型，兼容 .pth 可在 RVC 页转换":"原生 DSP   /   适合低延迟通话，支持音高和共振峰调节",14,"sub")));
  var left=stack(modes,gap(),deviceBox(false),gap(),box(row("1.2* 10 114 *",run,null,mute,engine)),gap(),
   box(stack(row("* 140",title("实时电平"),btn("混音与送麦",()=>{navigateSection084(3,1);},"accent")),gap(14),meter(0),gap(12),meter(1),line(),
   row("* 130",label("metrics.latency",aiMode?"单块推理耗时":"内部处理耗时"),latency))));
  F list;
  if(refMode)list=conf.refs.Count==0?box(T(conf.refName,15,"sub"),"field",10):combo(conf.refs.Keys.Concat(new[]{conf.refName}).Distinct(),conf.refName,x=>{if(conf.refs.ContainsKey(x))selectReference(x);});
  else if(aiMode)list=combo(new[]{"默认音色"}.Concat(conf.voices.Keys).Concat(new[]{conf.aiName}).Distinct(),conf.aiName,x=>{if(x=="默认音色"||conf.voices.ContainsKey(x))voice(x);});
  else list=combo(defaults.Keys.Concat(conf.presets.Keys).Concat(new[]{conf.selected}).Distinct(),conf.selected,x=>{if(defaults.ContainsKey(x)||conf.presets.ContainsKey(x))choose(x);});
  var quick=btn(refMode?"打开 AI 音色复刻":"调音工作台",()=>{if(refMode)libraryTab(3);else navigateSection084(3,0);},"main");
  var presets=box(stack(row("* 108",title(refMode?"本地音色":"当前预设"),btn("另存预设",storePreset)),gap(13),list,gap(),
    T(refMode?(validId(mix)?"音色特征已就绪":"请先导入本人或获授权的录音"):aiMode?(string.IsNullOrEmpty(conf.modelDir)?"VCTK · All F   /   40 kHz":"自选模型   /   "+new DirectoryInfo(modelDir).Name):
    "音高 "+val[0].ToString("+0.#;-0.#;0")+" 半音     共振峰 "+val[1].ToString("+0.#;-0.#;0")+"     强度 "+val[2].ToString("0")+"%",15,"sub"),gap(),quick));
  if(matchMode)presets=box(stack(title("DSP Match   ·   "+live90.name),gap(),presets90(true),gap(),strength90(),gap(),matchBuffer90(),gap(),btn("返回智能音色匹配",open90,"accent")));
  var rb=btn(rec?"停止录音":"开始录音",recordToggle,rec?"selected":"");rb.IsEnabled=running;
  clock=T("",16,"sub");clock.HorizontalAlignment=H.Right;
  var compare=btn(raw?"结束原声对比":"按住对比原声",delegate{});compare.IsEnabled=listening;
  compare.PreviewMouseLeftButtonDown+=delegate{raw=true;apply();};
  compare.PreviewMouseLeftButtonUp+=delegate{raw=false;apply();};compare.LostMouseCapture+=delegate{raw=false;apply();};
  var tools=box(stack(title("耳返与录音"),gap(15),row("* 125",label("audio.monitor","耳机监听"),listenButton()),gap(14),
   row("38 136 *",icon("media.record"),rb,clock),gap(14),row("* 12 *",btn("打开文件夹",folder),null,compare),gap(14),T("录音源 · "+(board.tap<5?channels[board.tap]:buses[board.tap-5])+"    请戴耳机监听",14,"sub")));
  routeLabel=T("",15,"primary",true);
  var send=btn(sendMuted?"开启外发":"关闭外发",sendSwitch,sendMuted?"selected":"");
  send.IsEnabled=running&&hasSend()&&!externalRvcActive;
  var route=box(stack(row("* 118",title("虚拟麦克风"),send),gap(13),routeLabel,gap(9),
   T(externalRvcActive?"以原窗所选输出为准":hasSend()&&!string.IsNullOrEmpty(board.b2)?"多总线状态请查看混音台":routed?"应用麦克风   "+targetMic:"请选择虚拟输出以接入语音应用",14,"sub"),
   line(),row("* 119",T("对端未验证",14,"sub"),btn("设备设置",()=>go(1),"accent"))));
  return row("1.31* 16 *",left,null,stack(presets,gap(),tools,gap(),route));
 }
 F routing(){
  routeLabel=T("",15,"primary",true);
  var route=T(viaMixer?"在官方面板把当前输入送往指定总线，再在通话软件选择最终发布端。":
    routed?"在聊天或游戏的麦克风设置中选择下方录音端。":"仅在本机试听和录制。要送入其他应用，请选 CABLE Input。",15,"sub");
  route.TextWrapping=TextWrapping.Wrap;
  return stack(deviceBox(true),gap(),box(stack(row("* 164",title("送麦路径"),btn("本地读回检查",()=>{navigateSection084(3,1);},"accent")),
   gap(),route,gap(),row("* 18 *",stack(T("播放端  ·  本程序写入",14,"sub"),gap(8),routeLabel),null,
   stack(T("录音端  ·  目标应用接收",14,"sub"),gap(8),T(targetMic,15,"ink",true))),line(),
   row("* 132 *",label("audio.monitor","耳机监听"),listenButton(),pad(T("对端未验证，需在实际通话中确认",14,"sub"),24)))),
   gap(),externalPane(),gap(),refResources(),gap(),
   box(stack(title("第三方通话"),gap(15),row("* * * *",new[]{"三角洲行动","PUBG","电脑版微信","QQ"}.Select(x=>(F)T(x+"  ·  未验证",15,"sub")).ToArray()))));
 }
 TextBlock center(string s){var t=T(s,32,"primary");t.HorizontalAlignment=H.Center;return t;}
 F preview(bool dark){
  var mini=new Grid{Width=210,Height=112,Background=brush(dark?"#241B49":"#FFFFFF")};
  mini.Children.Add(new Border{Width=53,HorizontalAlignment=H.Left,Background=brush(dark?"#413472":"#E5F0FF")});
  mini.Children.Add(pad(stack(new Border{Height=10,Background=brush(dark?"#7663A7":"#DDE8FC")},gap(),new Border{Height=13,Background=brush(dark?"#413667":"#EDF2FA")},gap(),new Border{Height=20,CornerRadius=new CornerRadius(4),Background=brush(dark?"#B39AFF":"#2563EB")}),63,22,12));
  var b=btn(mini,()=>setTheme(dark),conf.palette<2&&dark==conf.dark?"accent":"");b.Height=174;b.Background=dark?new LinearGradientBrush(Color.FromRgb(95,52,127),Color.FromRgb(26,23,77),40):brush("#F1F6FF");
  System.Windows.Automation.AutomationProperties.SetName(b,local084(dark?"星云紫":"极昼白"));
  return stack(b,gap(),T((dark?"紫色":"蓝白")+(conf.palette<2&&dark==conf.dark?"     ✓ 当前":""),17,"ink",true));
 }
 void export(){
  var d=new Microsoft.Win32.SaveFileDialog{FileName="VoxMorph-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Filter="诊断日志|*.txt"};
  if(d.ShowDialog()==true){note(report());File.WriteAllText(d.FileName,"VoxMorph 0.9.0 WASAPI 48000 stereo\n"+mic+" / "+dest+" / "+head+"\n"+File.ReadAllText(log));MessageBox.Show("已导出至 "+d.FileName);}
 }
 F settings(){
  var path=T(conf.path,14,"sub");path.ToolTip=conf.path;
  var chooseDir=btn("更改目录",delegate{using(var d=new Forms.FolderBrowserDialog{SelectedPath=conf.path})if(d.ShowDialog()==Forms.DialogResult.OK){conf.path=d.SelectedPath;save();render();}});chooseDir.IsEnabled=!rec;
  var left=stack(preferences084(),gap(16),profilePanel084(),gap(16),performancePanel(),gap(16),box(stack(title("外观"),gap(18),row("* 18 *",preview(false),null,preview(true)),gap(14),row("* 18 *",btn("录音棚黑",()=>setPalette(2),paletteId==2?"accent":""),null,btn("赛博霓虹",()=>setPalette(3),paletteId==3?"accent":"")),gap(),T("点击顶栏主题名可循环切换",15,"sub"))),gap(16),
   box(stack(title("录音文件"),gap(18),T("录音目录"),gap(),row("* 9 122",box(path,"field",10),null,chooseDir),gap(),row("* 140",T("WAV · 48 kHz / 立体声 PCM16",15,"sub"),btn("打开文件夹",folder)))),gap(16),
   networkPanel(),gap(16),box(stack(title("账号"),gap(18),row("* 140",label("account.user",user),btn(accountAction,logout)))));
  diag=T("",16);diag.LineHeight=36;
  return row("1.54* 18 *",left,null,box(stack(title("诊断"),gap(32),T("音频设备     "+inputs.Count+" 输入  /  "+outputs.Count+" 输出"),line(),T("版本             0.9.0"),line(),T("配置             "+kind+" · 48 kHz · 立体声混音"),line(),diag,gap(16),btn("模型仓库",()=>{libraryTab(6);}),gap(),btn("↓   导出诊断",export,"accent"),gap(16),T("日志不包含音频内容或登录凭据",14,"sub"))));
 }
 void go(int n){navigateSection084(n,-1);}
 void navigateSection084(int target,int section){
  if(!allowNavigation())return;
  leavePreview();
  matchPage=target==0&&section==2;
  if(section>=0){
   if(target==0)showLive=section==1;
   if(target==3)tab=section;
   if(target==6)maskTab=section;
  }
  confirmedMonitor=null;page=target;render();
 }
 void setTheme(bool d){setPalette(d?1:0);}
 int paletteId{get{return conf.palette==2||conf.palette==3?conf.palette:conf.dark?1:0;}}
 void setPalette(int id){
  if(id<0||id>3||clipBusy||takeButton!=null){error="试录或文件任务结束后再切换主题";return;}
  conf.customSkin=null;conf.palette=id;conf.dark=id!=0;save();render();
  if(visual!=null)tickDesk(null,EventArgs.Empty);
 }
 ScrollViewer currentScroll;
 int lastSurface=-1;
 void render(){
  if(sessionLocked084){theme();showSessionLock084();return;}
  if(readOnlyMigration){theme();showRecovery084();return;}
  if(netPurpose>=0){showNetworkTask();return;}
  var previous=System.Windows.Input.FocusManager.GetFocusedElement(this) as Button;
  var focused=previous==null?"":System.Windows.Automation.AutomationProperties.GetAutomationId(previous);
  bool hadKeyboard=previous!=null&&previous.IsKeyboardFocused;
  Button restore=null;
  Action<Button,string> identify=(button,key)=>{
   System.Windows.Automation.AutomationProperties.SetAutomationId(button,key);
   if(focused==key)restore=button;
  };
  Action focusAfterRender=delegate{
   if(restore==null||!restore.IsEnabled)return;
   System.Windows.Input.FocusManager.SetFocusedElement(this,restore);
   if(hadKeyboard&&IsActive)restore.Focus();
  };
  finishTake(false);readers=null;activePrompt=null;reportPanel=null;trackHost=null;playMeter=null;playingLabel=null;int surface=10*page+(page==0&&matchPage?2:page==0&&showLive?1:page==3?tab:page==6?maskTab:0);
  double oldY=lastSurface==surface&&currentScroll!=null?currentScroll.VerticalOffset:0;
  double oldX=lastSurface==surface&&currentScroll!=null?currentScroll.HorizontalOffset:0;
  lastSurface=surface;
  theme();routeLabel=null;if(!logged){login();return;}
  bool cloning=page==6&&maskTab==3;
  var nav=stack(T("VoxMorph",25,"ink",true),gap(5),T("本地离线模式   ·   0.9.0",14,"sub"),gap(31));
  foreach(int i in new[]{0,7,6,4,1}){
   int n=i;bool on=i==navPage()&&!cloning&&!(page==0&&matchPage);string caption=i==0?"实时变声":titles[i];var b=btn(label(icons[i],caption,on?"primary":"ink"),()=>{if(n==6)libraryTab(8);else if(n==0)navigateSection084(0,1);else go(n);},on?"selected":"plain");b.Height=50;b.HorizontalContentAlignment=H.Stretch;
   System.Windows.Automation.AutomationProperties.SetName(b,local084(caption));
   identify(b,"nav-"+i);
   nav.Children.Add(b);nav.Children.Add(gap(5));
   if(i==0){
    var matchNav=btn("智能音色匹配",open90,page==0&&matchPage?"selected":"plain");identify(matchNav,"nav-match");nav.Children.Add(matchNav);nav.Children.Add(gap(5));
    var clone=btn(row("28 * Auto",icon("media.record","primary"),T("AI 音色复刻",15,cloning?"primary":"ink",true),T("NEW",10,"primary",true)),()=>libraryTab(3),cloning?"selected":"plain");
    clone.Height=50;clone.Padding=new Thickness(5,4,5,4);clone.HorizontalContentAlignment=H.Stretch;
    System.Windows.Automation.AutomationProperties.SetName(clone,"AI 音色复刻");
    identify(clone,"nav-clone");nav.Children.Add(clone);nav.Children.Add(gap(5));
   }
  }
  var homeButton=btn("首页",()=>home084(conf.startPage),"plain");
  var workspaceButton=btn("可视化工作区",()=>navigate084("workspace.visual-desk"),"accent");
  identify(homeButton,"home");identify(workspaceButton,"workspace");
  nav.Children.Add(homeButton);nav.Children.Add(workspaceButton);
  var stopButton=btn(emergency?"解除外发急停":"外发急停  Ctrl+F12",()=>emergencyAction(emergency),"selected");
  identify(stopButton,"emergency");
  var accountButton=btn(accountAction,logout,"selected");identify(accountButton,"account");
  var side=new DockPanel();var bottom=stack(stopButton,gap(8),pad(label("account.user",user),14),gap(20),accountButton,gap(9));DockPanel.SetDock(bottom,Dock.Bottom);side.Children.Add(bottom);side.Children.Add(new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  state=T("",16,"sub");warning=T(error,15,"bad");
  warning.TextWrapping=TextWrapping.Wrap;warning.MaxHeight=65;
  var settingsButton=btn(icon("settings.gear"),()=>go(2));
  System.Windows.Automation.AutomationProperties.SetName(settingsButton,local084("偏好与诊断"));
  identify(settingsButton,"settings");
  var themeButton=btn(new[]{"极昼白","星云紫","录音棚黑","赛博霓虹"}[paletteId],()=>setPalette((paletteId+1)%4));
  identify(themeButton,"theme");
  var header=row(cloning?"Auto 12 120 * 98 8 48":"Auto 12 156 * 111 10 52",T(page==0&&matchPage?"智能音色匹配   DSP Match":cloning?"AI 音色复刻    MeanVC2":titles[page],27,"ink",true),null,state,warning,themeButton,null,settingsButton);
  refreshBoard=null;showOfficial=null;remoteTab=false;
  F body=page==8?landing084():page==0?tuningPage():page==7?dubPage():page==1?routing():page==3?workbench():page==4?consolePage():page==5?rvcPage():page==6?maskPage():settings();
  if(page!=4&&page!=8)body=stack(sectionTabs(),gap(14),body);
  var panel=new DockPanel();DockPanel.SetDock(header,Dock.Top);panel.Children.Add(pad(header,0,17,0,18));
  if(page==4){
   panel.Children.Add(pad(body,19,0,19,14));
   var consoleRoot=row("Auto *",box(side,"side",14,0,false),panel);side.Width=175;
   consoleRoot.Background=Background;Content=consoleRoot;update();focusAfterRender();return;
  }
  body.MinWidth=cloning?620:(page==3||page==5||page==6)?1050:page==0?960:940;
  var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
  // Star columns must receive a finite width even with horizontal scrolling enabled.
  body.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ViewportWidth"){Source=scroll});
  currentScroll=scroll;
  if(oldY>0)scroll.ScrollToVerticalOffset(oldY);
  if(oldX>0)scroll.ScrollToHorizontalOffset(oldX);
  panel.Children.Add(scroll);
  var root=row("Auto *",box(side,"side",14,0,false),pad(panel,19,0,19,14));side.Width=184;root.Background=Background;
  Content=root;update();focusAfterRender();
 }
}
