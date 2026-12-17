using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using F=System.Windows.FrameworkElement;

partial class Config {
 public string rvcGuiRoot="",vmPanel="";
}

partial class MainWindow {
 // Use the actual RVC Tk title. Only our retained Process can receive a close request.
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string windowClass,string title);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int processId);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int command);
 Process ownedRvc,observedRvc,ownedWindow;
 void loadWindowHint(){
  if(!string.IsNullOrEmpty(conf.rvcGuiRoot))return;
  string adjacent=Path.Combine(rootDir,"RVC-2.3.260718");
  try{
   string link=Path.Combine(rootDir,"RvcWindow.local.txt");
   if(File.Exists(link)&&new FileInfo(link).Length<=1024)adjacent=File.ReadAllText(link,Encoding.UTF8).Trim();
   if(!localFolder(adjacent)){
    using(var r=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\VoiceChangerOffline060"))
     if(r!=null)adjacent=r.GetValue("RvcWindow") as string;
   }
   if(localFolder(adjacent)&&checkGui(adjacent)=="")conf.rvcGuiRoot=adjacent;
  }catch{}
 }
 // Windows venv's python.exe starts a child that owns the actual Tk window.
 Process ownedGui(){
  if(!alive(ownedRvc))return null;
  if(alive(ownedWindow))return ownedWindow;
  int pid;IntPtr hw=rvcWindow();
  if(hw==IntPtr.Zero)return null;
  GetWindowThreadProcessId(hw,out pid);
  if(pid==ownedRvc.Id)return ownedRvc;
  if(pid<=0)return null;
  try{
   using(var child=new System.Management.ManagementObject("Win32_Process.Handle='"+pid+"'")){
    if(Convert.ToInt32(child["ParentProcessId"])!=ownedRvc.Id)return null;
    var p=Process.GetProcessById(pid);
    if(p.StartTime>=ownedRvc.StartTime&&p.MainWindowHandle==hw&&p.ProcessName=="python")return ownedWindow=p;
    p.Dispose();
   }
  }catch{}
  return null;
 }
 bool closingRvc,hadRvc;
 string lastRvc="",lastSummary="";
 volatile string rvcFailure="";
 static bool alive(Process p){
  try{return p!=null&&!p.HasExited;}catch{return false;}
 }
 static void bring(IntPtr h){
  if(h==IntPtr.Zero)return;
  if(IsIconic(h))ShowWindowAsync(h,9);
  SetForegroundWindow(h);
 }
 static IntPtr rvcWindow(){return FindWindow(null,"RVC - GUI");}
 bool externalRvcActive{get{return alive(ownedRvc)||alive(observedRvc)||rvcWindow()!=IntPtr.Zero;}}
 string externalRvcStatus{get{
  if(alive(ownedRvc))return closingRvc?"正在请求关闭":rvcWindow()==IntPtr.Zero?"进程已启动，等待原窗":"原窗已打开 · 发送状态由原窗显示";
  if(externalRvcActive)return "外部启动 · 请在原窗操作";
  if(lastRvc!="")return lastRvc;
  return string.IsNullOrEmpty(conf.rvcGuiRoot)?"未配置 · 可选":"已指定目录 · 未启动";
 }}
 static string guiVersion(string path){
  if(!File.Exists(path)||new FileInfo(path).Length>131072)return "";
  using(var hash=SHA256.Create()){
   var body=Encoding.UTF8.GetBytes(File.ReadAllText(path,Encoding.UTF8).Replace("\r\n","\n"));
   switch(BitConverter.ToString(hash.ComputeHash(body)).Replace("-","").ToLowerInvariant()){
    case "1201a865f2059dae1baf4dd95e0a06d2a2f4498664453e69b71e4edd70faaace":return "2.3.260718-local";
    case "2bda0fee85a68e892ab078a3b7729aaedb8f9511bd2a79f5f53718f21fe29e65":return "2.3.260718";
    case "0b61435b71a3f2168dc50361d6151a0c68fb32b0725a5d7218b628c5cacbee47":return "81eed5e";
   }
  }
  return "";
 }
 static string rvcPython(string dir){
  string portable=Path.Combine(dir,@"runtime\python.exe");
  return File.Exists(portable)?portable:Path.Combine(dir,@".venv\Scripts\python.exe");
 }
 static string checkGui(string dir){
  if(string.IsNullOrEmpty(dir))return "请选择官方包内的 realtime_gui.py";
  if(!localFolder(dir))return "原窗目录不可用，请重选本地安装目录";
  try{
   if(guiVersion(Path.Combine(dir,"realtime_gui.py"))=="")return "原窗入口缺失或版本未核对，请用官方 2.3.260718";
   if(!File.Exists(rvcPython(dir)))return "缺少 runtime 或 .venv 中的 Python x64";
   var required=new[]{@"configs\config.py",@"infer\rtrvc.py",@"infer\hubert.py",@"tools\file_io.py",@"tools\cuda_graph.py",@"tools\torchgate\torchgate.py",@"infer\module\models.py",@"i18n\i18n.py",
    @"assets\hubert_base\config.json",@"assets\hubert_base\preprocessor_config.json",@"assets\hubert_base\pytorch_model.bin"};
   var absent=required.Where(f=>!File.Exists(Path.Combine(dir,f))).ToArray();
   return absent.Length==0?"":"原窗缺少 "+string.Join("、",absent);
  }catch{return "无法检查原窗目录，请检查文件权限";}
 }
 // A saved file is neither current audio activity nor a source for WPF parameters.
 string rvcSaved(){
  if(!localFolder(conf.rvcGuiRoot))return "在官方原窗选择音色、设备和发送目标。";
  try{
   string file=Path.Combine(conf.rvcGuiRoot,@"configs\config.json");
   if(!File.Exists(file)||new FileInfo(file).Length>65536)return "暂无原窗配置快照";
   var data=json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(File.ReadAllText(file));
   Func<string,string> val=key=>data.ContainsKey(key)?Convert.ToString(data[key]).Replace("\n"," ").Replace("\r"," "):"";
   return "上次保存 · "+(val("pth_path")==""?"未选模型":Path.GetFileName(val("pth_path")))+"   "+val("sg_input_device")+" → "+val("sg_output_device");
  }catch{return "配置暂不可读，请在原窗核对实际设置";}
 }
 bool chooseRvc(){
  var d=new OpenFileDialog{Title="选择可信的官方 RVC 目录内的原版入口",Filter="RVC 2.3.260718|realtime_gui.py",CheckFileExists=true};
  if(d.ShowDialog()!=true)return false;
  var dir=Path.GetDirectoryName(d.FileName);
  if(!localFolder(dir)||!Path.GetFileName(d.FileName).Equals("realtime_gui.py",StringComparison.OrdinalIgnoreCase)){
   error="请选择本地官方包的 realtime_gui.py";return false;
  }
  conf.rvcGuiRoot=dir;lastRvc="";error=checkGui(dir);save();render();return error=="";
 }
 void launchRvc(){
  if(externalRvcActive){if(rvcWindow()==IntPtr.Zero)error="原窗进程仍在运行，请稍候";else bring(rvcWindow());return;}
  if(string.IsNullOrWhiteSpace(conf.rvcGuiRoot)&&!chooseRvc())return;
  string dir=conf.rvcGuiRoot;
  error=checkGui(dir);if(error!=""){render();return;}
  if(!prepareExternal()||externalRvcActive)return;
  try{
   string py=rvcPython(dir);
   bool isolated=py.Equals(Path.Combine(dir,@"runtime\python.exe"),StringComparison.OrdinalIgnoreCase);
   var info=new ProcessStartInfo(py,isolated?"-I realtime_gui.py":"-E -s realtime_gui.py"){
    WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
   };
   info.EnvironmentVariables["PATH"]=Path.GetDirectoryName(py)+";"+Environment.GetEnvironmentVariable("PATH");
   info.EnvironmentVariables["HF_HUB_OFFLINE"]="1";info.EnvironmentVariables["TRANSFORMERS_OFFLINE"]="1";
   info.EnvironmentVariables["HF_HUB_DISABLE_TELEMETRY"]="1";
   info.EnvironmentVariables["HF_HOME"]=Path.Combine(dir,".hf-local");
   rvcFailure="";lastRvc="";closingRvc=false;
   if(ownedRvc!=null){ownedRvc.Dispose();ownedRvc=null;}
   var process=new Process{StartInfo=info};
   process.ErrorDataReceived+=(o,e)=>{
    if(e.Data==null||ownedRvc!=process)return;
    if(e.Data.Contains("ModuleNotFoundError")||e.Data.Contains("ImportError"))rvcFailure="缺少原版 Python 依赖，请检查完整包";
    else if(e.Data.Contains("PortAudioError"))rvcFailure="声卡不可用，请检查设备、权限与独占设置";
    else if(e.Data.Contains("FileNotFoundError"))rvcFailure="原窗缺少模型或运行文件";
    else if(e.Data.Contains("CUDA out of memory"))rvcFailure="显存不足，请释放显存后重试";
   };
   if(!process.Start()){process.Dispose();throw new InvalidOperationException();}
   ownedRvc=process;hadRvc=true;
   try{process.BeginErrorReadLine();}catch(InvalidOperationException){}
   note("RVC GUI launch pid="+process.Id);
  }catch{error=lastRvc="启动失败，请检查原版运行环境和文件权限";}
  externalChanged();
 }
 void requestRvcClose(){
  if(!alive(ownedRvc))return;
  try{
   var window=ownedGui();
   if(window==null||window.MainWindowHandle==IntPtr.Zero||window.MainWindowTitle!="RVC - GUI"){
    error="请完成原窗启动或关闭其弹窗后再退出";
    return;
   }
   closingRvc=window.CloseMainWindow();
   if(!closingRvc)error="原窗尚未响应，请等待启动完成后在原窗退出";
  }catch{error="请在 RVC 原窗正常退出";}
 }
 F rvcLaunchButton(){
  var b=btn(externalRvcActive?"查看 RVC 原窗":"打开 RVC 原窗",launchRvc,"accent");
  b.ToolTip=externalRvcStatus+"\n模型与设备由原窗管理，打开时将释放内置引擎的设备。";
  b.IsEnabled=!clipBusy&&!closingRvc;
  return b;
 }

 // Optional Voicemeeter. Only load the vendor's installed 64-bit Remote API on user request.
 const string vmKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\VB:Voicemeeter {17359A74-1236-5467}";
 static readonly string[] vmNames={"voicemeeter","voicemeeterx64","voicemeeterpro","voicemeeterprox64","voicemeeter8","voicemeeter8x64"};
 static string vmFolder(){
  foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
   try{
    using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
    using(var key=hive.OpenSubKey(vmKey)){
     if(key==null)continue;
     string path=(key.GetValue("UninstallString") as string??"").Trim().TrimStart('"');
     int end=path.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
     if(end<0)continue;
     string dir=Path.GetDirectoryName(path.Substring(0,end+4));
     if(localFolder(dir))return dir;
    }
   }catch{}
  }
  foreach(var baseDir in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
   string dir=Path.Combine(Environment.GetFolderPath(baseDir),@"VB\Voicemeeter");
   if(localFolder(dir))return dir;
  }
  return "";
 }
 static bool vmExecutable(string path){
  try{return !string.IsNullOrEmpty(path)&&localFolder(Path.GetDirectoryName(path))&&
   vmNames.Any(n=>string.Equals(n+".exe",Path.GetFileName(path),StringComparison.OrdinalIgnoreCase))&&File.Exists(path);}
  catch{return false;}
 }
 string panelPath(){
  if(!string.IsNullOrEmpty(conf.vmPanel))return vmExecutable(conf.vmPanel)?conf.vmPanel:"";
  var dir=vmFolder();if(dir=="")return "";
  return vmNames.Select(n=>Path.Combine(dir,n+".exe")).FirstOrDefault(File.Exists)??"";
 }
 string vmRunning="",vmInfo="";
 DateTime vmRequest;
 static string vmInstance(bool focus){
  foreach(string name in vmNames){
   Process[] candidates;
   try{candidates=Process.GetProcessesByName(name);}catch{continue;}
   try{
    foreach(var p in candidates){
     if(!alive(p))continue;
     if(focus)bring(p.MainWindowHandle);
     return name;
    }
   }catch{}finally{foreach(var p in candidates)p.Dispose();}
  }
  return "";
 }
 void pickVm(){
  var d=new OpenFileDialog{Title="选择已安装的 Voicemeeter、Banana 或 Potato 面板",Filter="Voicemeeter|voicemeeter*.exe"};
  if(d.ShowDialog()!=true)return;
  if(!vmExecutable(d.FileName)){error="请选择本地原版 Voicemeeter 主程序";return;}
  disconnectVm();conf.vmPanel=d.FileName;vmInfo="";error="";save();render();
 }
 void showVm(){
  vmRunning=vmInstance(true);
  if(vmRunning!=""){error="已请求显示正在运行的面板，若隐藏请查看系统托盘";return;}
  var path=panelPath();
  if(!vmExecutable(path)){pickVm();return;}
  try{
   using(var p=Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)})){
    if(p==null)throw new InvalidOperationException();
    error="";vmRequest=DateTime.UtcNow;vmInfo="已请求打开官方面板";
   }
  }catch{error="无法打开官方面板，请检查安装目录与权限";}
  render();
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
 [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int VmCall();
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int VmRead(out uint number);
 IntPtr vmDll;
 bool vmLogin;
 TFunc vmFunction<TFunc>(string name) where TFunc:class{
  var address=GetProcAddress(vmDll,name);
  if(address==IntPtr.Zero)throw new EntryPointNotFoundException();
  return (TFunc)(object)Marshal.GetDelegateForFunctionPointer(address,typeof(TFunc));
 }
 void disconnectVm(){
  if(vmDll==IntPtr.Zero)return;
  try{if(vmLogin)vmFunction<VmCall>("VBVMR_Logout")();}catch{}
  vmLogin=false;FreeLibrary(vmDll);vmDll=IntPtr.Zero;
 }
 string vmReadVersion(){
  uint model,ver;
  if(vmFunction<VmRead>("VBVMR_GetVoicemeeterType")(out model)!=0||
     vmFunction<VmRead>("VBVMR_GetVoicemeeterVersion")(out ver)!=0||model<1||model>3)throw new InvalidDataException();
  return "只读连接 · "+new[]{"","Standard","Banana","Potato"}[model]+" "+new Version((int)(ver>>24),(int)(ver>>16&255),(int)(ver>>8&255),(int)(ver&255));
 }
 void connectVm(){
  if(vmLogin){disconnectVm();vmInfo="";render();return;}
  try{
   var dir=vmFolder();
   if(dir=="")throw new FileNotFoundException();
   var file=Path.Combine(dir,"VoicemeeterRemote64.dll");
   if(!File.Exists(file))throw new FileNotFoundException();
   vmDll=LoadLibraryEx(file,IntPtr.Zero,0x900); // Only DLL directory and System32.
   if(vmDll==IntPtr.Zero)throw new DllNotFoundException();
   vmFunction<VmCall>("VBVMR_Logout");
   int result=vmFunction<VmCall>("VBVMR_Login")();
   vmLogin=result==0||result==1;
   if(result!=0)throw new InvalidOperationException();
   vmInfo=vmReadVersion();note("Voicemeeter "+vmInfo);
  }catch(FileNotFoundException){disconnectVm();vmInfo="缺少官方 Remote64，仍可使用原窗";}
  catch{disconnectVm();vmInfo="连接失败 · 请先打开官方面板再重试";}
  render();
 }
 void pollExternal(){
  if(ownedRvc!=null&&!alive(ownedRvc)){
   int code=-1;try{code=ownedRvc.ExitCode;}catch{}
   note("RVC GUI exit="+code);
   if(ownedWindow!=null){ownedWindow.Dispose();ownedWindow=null;}
   ownedRvc.Dispose();ownedRvc=null;closingRvc=false;
   lastRvc=code==0?"原窗已退出，未恢复发送":"原窗退出 "+code+" · "+(rvcFailure!=""?rvcFailure:"检查原版依赖与模型");
   if(code!=0)error=lastRvc;
  }
  if(observedRvc!=null&&!alive(observedRvc)){observedRvc.Dispose();observedRvc=null;}
  IntPtr h=rvcWindow();
  if(h!=IntPtr.Zero&&observedRvc==null){
   try{
    int pid;GetWindowThreadProcessId(h,out pid);
    if(pid>0&&ownedGui()==null)observedRvc=Process.GetProcessById(pid);
   }catch{}
  }
  bool activeNow=externalRvcActive;
  if(hadRvc&&!activeNow&&lastRvc=="")lastRvc="外部原窗已退出";
  if(activeNow&&!hadRvc)lastRvc="";
  if(page==1||vmLogin)vmRunning=vmInstance(false);
  if(vmInfo=="已请求打开官方面板"){
   if(vmRunning!="")vmInfo="";
   else if((DateTime.UtcNow-vmRequest).TotalSeconds>10)vmInfo="未检测到面板，请检查安装";
  }
  if(vmLogin)try{vmInfo=vmReadVersion();}catch{disconnectVm();vmInfo="已断开 · 请重试连接";}
  string summary=externalRvcStatus+"|"+vmRunning+"|"+vmInfo;
  bool changed=activeNow!=hadRvc||lastSummary!=""&&lastSummary!=summary||page==1&&lastSummary==""&&vmRunning!="";
  hadRvc=activeNow;lastSummary=summary;
  if(changed||activeNow&&running)externalChanged();
 }
 void closeExternal(){
  disconnectVm();vmInfo="";
  requestRvcClose();
 }
 F externalPane(){
  var choose=btn("选择原窗",()=>chooseRvc());choose.IsEnabled=!externalRvcActive&&!clipBusy;
  var end=btn("请求关闭",()=>{requestRvcClose();render();});end.IsEnabled=alive(ownedRvc)&&!closingRvc;
  var status=T(externalRvcStatus,15,"sub");status.ToolTip=conf.rvcGuiRoot;
  var msg=checkGui(conf.rvcGuiRoot);
  bool local=msg==""&&guiVersion(Path.Combine(conf.rvcGuiRoot,"realtime_gui.py"))=="2.3.260718-local";
  if(!local&&msg==""&&!File.Exists(Path.Combine(conf.rvcGuiRoot,@"assets\rmvpe\rmvpe.pt")))msg="缺少 rmvpe.pt，请使用 PM";
  var saved=T(msg==""?rvcSaved():msg,14,msg!=""&&!string.IsNullOrEmpty(conf.rvcGuiRoot)?"bad":"sub");saved.ToolTip=saved.Text;
  vmRunning=vmInstance(false);var panel=panelPath();var installed=panel!=""||vmRunning!="";
  var vmState=T(vmInfo!=""?vmInfo:installed?(vmRunning!=""?"外部运行 · 未连接":"已找到面板 · 未连接"):
   !string.IsNullOrEmpty(conf.vmPanel)?"原路径已失效，请重新选择":hasCable?"可选，未安装 · 可直连 VB-CABLE":"可选，未检测到安装",15,"sub");
  vmState.ToolTip=panel;
  var show=btn("打开官方面板",showVm,"accent");show.IsEnabled=installed;
  var connect=btn(vmLogin?"断开连接":"只读连接",connectVm);connect.IsEnabled=installed||vmLogin;
  return box(stack(row("166 * 115 8 160 8 114",title("RVC 原窗"),status,choose,null,rvcLaunchButton(),null,end),
   gap(7),saved,gap(5),T(local?"RVC 2.3.260718 本机适配版 · PM 可直接使用，索引可选。设备和发送由原窗管理。":"原窗管理输入与输出。选可信的 .pth 和 .index，路径仅用英文、数字。直连请选择 CABLE Input。",14,"sub"),
   line(),row("166 * 115 8 160 8 114",title("Voicemeeter"),vmState,btn("选择面板",pickVm),null,show,null,connect),
   gap(7),T("混音路线请在官方面板将指定虚拟输入送到目标总线，通话应用选择该总线的录音端。只读连接仅查询版本。",14,"sub")));
 }
}

