using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using F=System.Windows.FrameworkElement;

partial class Config {
 public string fallback084="";
 public bool retry084,watchFullscreen=true;
 public System.Collections.Generic.Dictionary<string,bool> recipient084=new System.Collections.Generic.Dictionary<string,bool>();
}
partial class MainWindow {
 readonly string[] speedNames={"极速","均衡","高音质","录音棚","自定义"};
 readonly int[] water084={2,3,4,6},chunk084={90,90,110,140},reserve084={0,0,20,40};
 bool retried084,retrying084;
 int currentSpeed(){
  for(int i=0;i<4;i++)
   if((matchMode?conf.matchWater:mix.k[23])==water084[i]&&(!aiMode||mix.k[25]==reserve084[i])&&(!isRvc||mix.chunk==chunk084[i]))return i;
  return 4;
 }
 void speed084(int i){
  if(i<0||i>4||running||clipBusy||previewOnly||externalRvcActive)return;
  if(i==4){navigateSection084(3,0);return;}
  observeDesk();if(matchMode)conf.matchWater=water084[i];else mix.k[23]=water084[i];
  if(aiMode)mix.k[25]=reserve084[i];
  if(isRvc)mix.chunk=chunk084[i];
  observeDesk();rememberDesk();if(visual!=null)refreshPanels();
  save();render();
 }
 string recipientKey(out string text){
  text="需要直连 B1，B2 关闭";
  if(readback==null||!routed||viaMixer||openBus(4))return null;
  int id=readerPid(readback.id);
  if(id<=0){text=id==-2?"多个应用共用此输出，无法分别控制":id==0?"无接收应用":"接收应用身份未知";return null;}
  try{
   using(var process=Process.GetProcessById(id)){
    var file=process.MainModule.FileName;
    if(!localFolder(Path.GetDirectoryName(file)))return null;
    text=Path.GetFileName(file);
    string name=refMode?conf.refName:isRvc?conf.aiName:conf.selected;
    string identity="B1|"+dest.id+"|"+readback.id+"|"+file.ToUpperInvariant()+"|"+File.GetLastWriteTimeUtc(file).Ticks+"|"+currentToken()+"|"+name;
    using(var hash=System.Security.Cryptography.SHA256.Create())
     return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(identity))).Replace("-","");
   }
  }catch{text="无法识别接收进程";return null;}
 }
 bool retryConsent084(){
  if(!conf.retry084)return false;
  string title;var key=recipientKey(out title);bool choice;
  return key!=null&&conf.recipient084!=null&&conf.recipient084.TryGetValue(key,out choice)&&choice;
 }
 void setConsent084(){
  string label;var key=recipientKey(out label);
  if(key==null){error=label;return;}
  if(conf.recipient084==null)conf.recipient084=new System.Collections.Generic.Dictionary<string,bool>();
  bool current;conf.recipient084.TryGetValue(key,out current);
  string msg=label+" · B1 · "+kind+"\n"+(current?"撤销此组合的重试许可？":"允许此应用和当前设备、模型组合故障后重试一次？不会自动打开发送。");
  if(MessageBox.Show(this,msg,"本机重试许可",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  string check;if(recipientKey(out check)!=key){error="接收应用已变化，未保存";return;}
  if(current)conf.recipient084.Remove(key);else conf.recipient084[key]=true;
  save();render();
 }
 F consentPanel084(){
  string text;var key=recipientKey(out text);bool grant;
  bool ok=key!=null&&conf.recipient084!=null&&conf.recipient084.TryGetValue(key,out grant)&&grant;
  var edit=btn(ok?"撤销此组合":"允许此组合",setConsent084);
  edit.IsEnabled=key!=null&&conf.retry084;
  return stack(row("* 6 116 6 78",T(text,13,"sub"),null,edit,null,btn("刷新",render)),
    T("未知或共享接收端禁止自动重试 · 需同时启用上方开关",12,"sub"));
 }
 bool mayRetry(int code){
  bool hostFault=code==1;
  return conf.retry084&&aiMode&&!emergency&&!retried084&&!muted&&!rec&&!clipBusy&&
   !externalRvcActive&&(hostFault||!needScan)&&(code==7||code==8||hostFault);
 }
 void handleFailure084(int code){
  string label;var before=mayRetry(code)?recipientKey(out label):null;
  bool recover=before!=null&&retryConsent084();
  var why=error;
  stop();
  if(recover&&retryConsent084()&&before==recipientKey(out label)){
   retrying084=retried084=true;
   try{if(code==1)refresh();toggle();}finally{retrying084=false;}
   error=why+" · "+(running?"已重试一次，发送保持关闭":"重试失败，发送已锁定");
  }
  render();
 }
 void useBackup084(){
  string name=conf.fallback084;
  if(!defaults.ContainsKey(name)||emergency||running||rec||clipBusy||externalRvcActive||!aiMode){
   error="需先停止 AI 并指定备用 DSP，急停时不能切换";return;
  }
  var setting=(float[])defaults[name].Clone();
  if(Math.Abs(setting[0])<.05&&Math.Abs(setting[1])<.05){error="备用音色无有效变声";return;}
  lockSend("");selectEngine(false);setting[2]=100;
  conf.current.values=setting;conf.selected=name;
  apply();save();error="备用 DSP 已选定，需手动启动并确认发送";render();
 }
 TextBlock resources084;
 F performancePanel(){
  var choices=new[]{"禁用备用"}.Concat(defaults.Keys).ToArray();
  var speeds=combo(speedNames,speedNames[currentSpeed()],s=>speed084(Array.IndexOf(speedNames,s)));
  speeds.IsEnabled=!running&&!clipBusy&&!previewOnly&&!externalRvcActive;
  resources084=T("",14,"sub");resources084.TextWrapping=TextWrapping.Wrap;
  var backup=btn("选用备用",useBackup084);
  backup.IsEnabled=aiMode&&!running&&!emergency&&defaults.ContainsKey(conf.fallback084);
  return box(stack(title("性能与故障恢复"),gap(),effectPanel084(),gap(),
   row("122 *",T("性能档位"),speeds),gap(),
   T(matchMode?"匹配独立档位 · 欠载自动增加缓冲 · 自定义进入专业参数":"停机设置 · 下次启动生效 · 自定义进入专业参数",13,"sub"),
   T(kind+"  /  预填 "+(matchMode?conf.matchWater:mix.k[23])+" 块"+(aiMode?"  /  额外 "+mix.k[25]+" ms":"")+
    (isRvc?"  /  GPU "+(mix.chunk==0?"自动":mix.chunk+" ms"):""),14),
   gap(),resources084,gap(),
   btn("手动游戏保护 · 本次会话  "+(game084?"开":"关"),delegate{
    game084=!game084;if(game084)adjust084(-1,false,true);render();
   },game084?"selected":""),gap(),
   btn("全屏降低绘图负载  "+(conf.watchFullscreen?"开":"关"),delegate{conf.watchFullscreen=!conf.watchFullscreen;save();render();}),
   gap(),btn("AI 故障重试一次 · 不恢复发送  "+(conf.retry084?"开":"关"),delegate{conf.retry084=!conf.retry084;save();render();}),
   gap(),consentPanel084(),gap(),row("* 6 112",combo(choices,defaults.ContainsKey(conf.fallback084)?conf.fallback084:choices[0],s=>{conf.fallback084=s==choices[0]?"":s;save();render();}),null,backup)));
 }
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [StructLayout(LayoutKind.Sequential)]struct Bounds084{public int left,top,right,bottom;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Bounds084 rect);
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 long oldIdle084,oldTotal084;
 double load084=-1;
 int pressure084,calm084,stage084;
 long prevUnder084;
 readonly Stopwatch sample084=Stopwatch.StartNew();
 bool full084,game084;
 [DllImport(dll)] static extern int gpuBudgets084([Out]ulong[] rows,int capacity);
 static double budgetPressure084(ulong[] rows,int count,out string report){
  double pressure=-1;report="";
  Func<ulong,string> mb=value=>(value/1048576d).ToString("0");
  for(int i=0;i<count;i++){
   int b=i*6;
   var usage=rows[b+2];var limit=rows[b+3];
   report+="\n主进程 GPU #"+rows[b]+" · 本地 "+mb(usage)+" / "+(limit>0?mb(limit):"—")+" MiB"+
    " · 非本地 "+mb(rows[b+4])+" / "+(rows[b+5]>0?mb(rows[b+5]):"—")+" MiB";
   if(limit>0)pressure=Math.Max(pressure,100d*usage/limit);
  }
  if(count<1)report="\n主进程 GPU 预算不可用";
  return pressure;
 }
 double gpuLoad084=-1;
 int observedSignals084,validSignals084;
 long gpuStream084=-1,probeStarted084;
 int missingWindows084;
 static double mergeLoad084(double cpu,double gpu,bool missing){
  double hottest=Math.Max(cpu,gpu);
  return hottest>=85?hottest:missing||cpu<0?-1:hottest;
 }
 volatile string gpu084="GPU —";
 bool probing084;
 [DllImport(dll)] static extern uint inferencePid084();
 [DllImport(dll)] static extern uint audioHostPid084();
 [DllImport(dll)] static extern uint audioHostThreadId084();
 [DllImport(dll)] static extern int audioHostReplay084();
 [DllImport(dll)] static extern uint audioHostApplied084();
 [DllImport(dll)] static extern int inferenceHop084();
 void pollGpu084(){
  if(probing084)return;
  probing084=true;
  int pid;using(var proc=Process.GetCurrentProcess())pid=proc.Id;
  uint worker=inferencePid084();long stream=stream084;
  probeStarted084=Stopwatch.GetTimestamp();double pressure=-1;string report="",detail="";int signals=0;
  Task.Run(delegate{
   try{
    var rows=new ulong[96];int count=gpuBudgets084(rows,16);
    pressure=budgetPressure084(rows,count,out report);
    if(pressure>=0)signals|=1;
    string prefix="pid_"+pid+"_";
    var category=new PerformanceCounterCategory("GPU Process Memory");
    float used=0;bool valid=false;
    foreach(string instance in category.GetInstanceNames().Where(x=>x.StartsWith(prefix)||(worker>0&&x.StartsWith("pid_"+worker+"_")))){
     using(var pc=new PerformanceCounter("GPU Process Memory","Dedicated Usage",instance,true)){
      used+=pc.NextValue();valid=true;
     }
    }
    string memory=valid?"主进程及推理进程专用显存 "+(used/1048576).ToString("F0")+" MiB":"专用显存 —";
    detail=memory;
    var counters=new System.Collections.Generic.List<PerformanceCounter>();
    try{
     foreach(string instance in new PerformanceCounterCategory("GPU Engine").GetInstanceNames()
      .Where(x=>x.StartsWith(prefix)||(worker>0&&x.StartsWith("pid_"+worker+"_"))).Take(128)){
      var pc=new PerformanceCounter("GPU Engine","Utilization Percentage",instance,true);
      counters.Add(pc);pc.NextValue();
     }
     if(counters.Count>0){
      System.Threading.Thread.Sleep(300);
      double busy=counters.Max(pc=>pc.NextValue());
      if(!double.IsNaN(busy)&&!double.IsInfinity(busy)&&busy>=0){pressure=Math.Max(pressure,busy);signals|=2;}
      detail=memory+" · 进程 GPU 最忙引擎 "+busy.ToString("0")+"%";
     }
    }catch{detail=memory+" · GPU —";}
    finally{foreach(var pc in counters)pc.Dispose();}
   }catch{detail="进程 GPU 计数不可用";}
  }).ContinueWith(t=>Dispatcher.BeginInvoke(new Action(delegate{
   probing084=false;
   if(stream!=stream084||worker!=inferencePid084())return;
   gpu084=detail+report;
   gpuStream084=stream;
   gpuLoad084=pressure;validSignals084=signals;
  })));
 }
 void adjust084(double load,bool gapNow,bool full){
  if(gapNow){stage084=Math.Max(stage084,1);pressure084=calm084=0;}
  else if(load>=85){calm084=0;if(++pressure084>=2){stage084=Math.Min(2,stage084+1);pressure084=0;}}
  else if(load>=0&&load<=70){pressure084=0;if(++calm084>=10){stage084=Math.Max(0,stage084-1);calm084=0;}}
  else pressure084=calm084=0;
  if(full||game084)stage084=Math.Max(stage084,1);
  deskTimer.Interval=TimeSpan.FromMilliseconds(stage084==0?50:stage084==1?100:200);
 }
 long monitoredStream084=-1;
 void monitor084(){
  if(sample084.ElapsedMilliseconds>=1000){
   if(page==2&&effectTools084!=null)effectTools084.IsEnabled=running&&fxCount084(null)>=0;
   if(page==2&&effectLabel084!=null)effectLabel084.Text=effectStatus084();
   sample084.Restart();
   long idle,k,u;
   if(GetSystemTimes(out idle,out k,out u)){
    long total=k+u;load084=oldTotal084>0&&total>oldTotal084?100d*(1-(idle-oldIdle084)/(double)(total-oldTotal084)):-1;
    oldTotal084=total;oldIdle084=idle;
   }else load084=-1;
   var handle=GetForegroundWindow();Bounds084 rect;
   full084=false;
   if(conf.watchFullscreen&&!IsActive&&handle!=IntPtr.Zero&&handle!=GetShellWindow()&&GetWindowRect(handle,out rect)){
    var screen=Forms.Screen.FromHandle(handle).Bounds;
    full084=rect.left<=screen.Left&&rect.top<=screen.Top&&rect.right>=screen.Right&&rect.bottom>=screen.Bottom;
   }
   if(monitoredStream084!=stream084){
    pressure084=calm084=missingWindows084=0;prevUnder084=0;
    observedSignals084=0;monitoredStream084=stream084;gpu084="GPU —";
   }
   bool requested=page==2||visual!=null||running;
   bool fresh=gpuStream084==stream084&&gpuLoad084>=0&&Stopwatch.GetTimestamp()-probeStarted084<2*Stopwatch.Frequency;
   int validNow=fresh?validSignals084:0;
   observedSignals084|=validNow;
   bool missing=requested&&(observedSignals084&~validNow)!=0;
   missingWindows084=missing?Math.Min(3,missingWindows084+1):0;
   double combined=mergeLoad084(load084,fresh?gpuLoad084:-1,missing);
   gpuLoad084=-1;
   long under=(long)(metrics[10]+metrics[16]);adjust084(combined,running&&under>prevUnder084,full084);prevUnder084=under;
   if(requested)pollGpu084();
  }
  if(page==2&&resources084!=null)resources084.Text=engineInfo()+(running&&aiMode&&inferenceHop084()>0?" · 实际步长 "+(inferenceHop084()/48)+" ms":"")+" · 系统 CPU "+(load084<0?"—":load084.ToString("0")+"%")+" · "+gpu084+
   "\n绘图上限 "+(1000/deskTimer.Interval.TotalMilliseconds).ToString("0")+" Hz · "+(game084?"手动游戏保护":full084?"全屏限制":stage084>0?"负载保护":"常规")+(missingWindows084>=3?" · GPU 监测中断":"")+
   " · WPF Tier "+(System.Windows.Media.RenderCapability.Tier>>16);
  }
  Forms.NotifyIcon tray084;
  bool trayPref084;
  static bool systemUsesLightTheme(){
   try{
    using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){
     var value=key==null?null:key.GetValue("SystemUsesLightTheme");
     return value is int&&(int)value!=0;
    }
   }catch{return false;}
  }
  System.Drawing.Icon trayIcon084(){
   string resource=Forms.SystemInformation.HighContrast?"traycontrast":systemUsesLightTheme()?"traylight":"traydark";
   try{
    using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
     if(stream!=null)return new System.Drawing.Icon(stream);
    }
   }catch{}
   return System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
  }
  void trayPreferenceChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs e){
   if(e.Category!=Microsoft.Win32.UserPreferenceCategory.General&&e.Category!=Microsoft.Win32.UserPreferenceCategory.Color&&e.Category!=Microsoft.Win32.UserPreferenceCategory.Accessibility)return;
   try{Dispatcher.BeginInvoke(new Action(refreshTrayIcon));}catch{}
  }
  void refreshTrayIcon(){
   if(tray084==null)return;
   try{
    var next=trayIcon084();var old=tray084.Icon;
    tray084.Icon=next;
    if(old!=null&&!ReferenceEquals(old,next))old.Dispose();
   }catch{}
  }
  [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint mods,uint vk);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd,int id);
  const int hotkeyId084=0x0841;
  IntPtr hotkey084;System.Windows.Interop.HwndSource hotkeySource084;
  IntPtr hotkeyHook084(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
   if(msg==0x0312&&wParam.ToInt32()==hotkeyId084){cancelNetworkTask();handled=true;}
   return IntPtr.Zero;
  }
  void refreshTrayText084(){
   if(tray084==null)return;
   var items=tray084.ContextMenuStrip.Items;
   items[0].Text=local084("打开 VoxMorph");
   items[1].Text=local084("取消当前联网任务")+"  Ctrl+Alt+F10";
   items[2].Text=local084("一键离线");
   items[3].Text=local084("内置外发急停");
   items[4].Text=local084("退出");
  }
  void installTray(){
   if(tray084!=null||readOnlyMigration)return;
   try{
    var menu=new Forms.ContextMenuStrip();
    Action show=delegate{Show();WindowState=WindowState.Normal;Activate();};
    menu.Items.Add("打开 VoxMorph",null,(o,e)=>show());
    menu.Items.Add("取消当前联网任务  Ctrl+Alt+F10",null,(o,e)=>cancelNetworkTask());
    menu.Items.Add("一键离线",null,(o,e)=>setNetwork(-1,false));
    menu.Items.Add("内置外发急停",null,(o,e)=>{if(logged&&!emergency)emergencyAction(false);});
    menu.Items.Add("退出",null,(o,e)=>Close());
    tray084=new Forms.NotifyIcon{Icon=trayIcon084(),Text="VoxMorph 0.9.0",ContextMenuStrip=menu,Visible=true};
    refreshTrayText084();
    tray084.DoubleClick+=delegate{show();};
    try{Microsoft.Win32.SystemEvents.UserPreferenceChanged+=trayPreferenceChanged;trayPref084=true;}catch{trayPref084=false;}
    var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
    var source=handle==IntPtr.Zero?null:System.Windows.Interop.HwndSource.FromHwnd(handle);
    if(source!=null&&RegisterHotKey(handle,hotkeyId084,0x4003,0x79)){source.AddHook(hotkeyHook084);hotkeySource084=source;hotkey084=handle;}
   }catch{disposeTray();error="托盘不可用，主窗口仍可操作";}
  }
  void disposeTray(){
   if(trayPref084){try{Microsoft.Win32.SystemEvents.UserPreferenceChanged-=trayPreferenceChanged;}catch{}trayPref084=false;}
   if(hotkey084!=IntPtr.Zero){
    UnregisterHotKey(hotkey084,hotkeyId084);
    if(hotkeySource084!=null)try{hotkeySource084.RemoveHook(hotkeyHook084);}catch{}
    hotkey084=IntPtr.Zero;hotkeySource084=null;
   }
   if(tray084==null)return;
  tray084.Visible=false;tray084.ContextMenuStrip.Dispose();if(tray084.Icon!=null)tray084.Icon.Dispose();tray084.Dispose();tray084=null;
 }
}
