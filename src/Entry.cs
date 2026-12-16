using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
[assembly:AssemblyTitle("VoxMorph")]
[assembly:AssemblyProduct("VoxMorph")]
[assembly:AssemblyVersion("0.8.4.0")]
[assembly:AssemblyFileVersion("0.8.4.0")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
partial class MainWindow {

 bool accountAvailable;
 void openProfile(){
  if(!recoverMigration084())return;
  logged=true;loadPreferences();loadLocale();loadProject();loadWindowHint();refresh();openMemory();shownHome=conf.startPage>=0&&conf.startPage<=2?conf.startPage:0;page=shownHome==0?0:8;
 }
 MainWindow(){
  Title="VoxMorph 0.8.4 · Alpha 1";FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=16;
  Width=Math.Min(1456,SystemParameters.WorkArea.Width*.94);Height=Math.Min(939,SystemParameters.WorkArea.Height*.94);
  MinWidth=Math.Min(1000,Width);MinHeight=Math.Min(650,Height);WindowStartupLocation=WindowStartupLocation.CenterScreen;
  var asm=Assembly.GetExecutingAssembly();
  Resources=(ResourceDictionary)XamlReader.Load(asm.GetManifestResourceStream("skin"));
  var names=asm.GetManifestResourceNames();
  accountAvailable=Array.IndexOf(names,"username")>=0 && Array.IndexOf(names,"account")>=0;
  user="本机游客";
  if(!guest && accountAvailable){
   using(var r=new StreamReader(asm.GetManifestResourceStream("username")))user=r.ReadToEnd().Trim();
   using(var r=new StreamReader(asm.GetManifestResourceStream("account")))account=r.ReadToEnd().Trim();
  }
  Directory.CreateDirectory(home);cfg=Path.Combine(home,"preferences-v084.json");session=Path.Combine(home,"session.bin");log=Path.Combine(home,"events-084.log");
  PreviewKeyDown+=workspaceKeys;
  if(guest || (accountAvailable && remembered()))openProfile();
  render();
  timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=delegate{if(logged){if(visual==null)observeDesk();remoteTick();if(++externalTicks%10==0)pollExternal();}update();};timer.Start();
  Closing+=(sender,e)=>{if(clipBusy){error="文件仍在处理中，请稍后关闭";e.Cancel=true;return;}if(visual!=null){visual.Close();if(visual!=null){e.Cancel=true;return;}}timer.Stop();if(!logged)return;observeDesk();if(memory!=null)rememberDesk();saveProject();finishTake(false);stop();closeExternal();leavePreview();};
 }
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int inferenceChild084(IntPtr map,IntPtr request,IntPtr response,IntPtr owner,string runtime);
 [STAThread] static void Main(){
  var cmd=Environment.GetCommandLineArgs();
  if(cmd.Length>1&&cmd[1]=="--stream-084"){
   Environment.ExitCode=6;
   if(cmd.Length!=6)return;
   var handles=new IntPtr[4];
   for(int j=0;j<4;j++){long n;if(!long.TryParse(cmd[j+2],out n)||n<=0)return;handles[j]=new IntPtr(n);}
   Environment.ExitCode=inferenceChild084(handles[0],handles[1],handles[2],handles[3],
    Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"));return;
  }
  if(Environment.GetCommandLineArgs().Length==2&&Environment.GetCommandLineArgs()[1]=="--offline-084"){
   Environment.ExitCode=worker084();return;
  }
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"--account")>=0 &&
     Array.IndexOf(Assembly.GetExecutingAssembly().GetManifestResourceNames(),"account")<0){
   MessageBox.Show("本构建仅支持游客，请直接启动。");return;
  }
  bool first;using(var singleton=new Mutex(true,"Local\\VoiceChangerDesktop01",out first)){
   if(!first && Array.IndexOf(Environment.GetCommandLineArgs(),"--switch")>=0){
    try{first=singleton.WaitOne(5000);}catch(AbandonedMutexException){first=true;}
   }
   if(!first){MessageBox.Show("VoxMorph 或旧版程序正在运行。请先退出旧窗口，再打开 0.8.4。");return;}
   var app=new Application();
   app.DispatcherUnhandledException+=delegate(object s,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){halt();MessageBox.Show(e.Exception.Message,"操作失败，音频已停止");};
   try{
    var w=new MainWindow();
    w.Loaded+=delegate{w.installTray();};
    w.Closed+=delegate{w.disposeTray();};
    app.Run(w);
   }finally{singleton.ReleaseMutex();}
  }
 }
}
