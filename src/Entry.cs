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
[assembly:AssemblyVersion("0.9.2.0")]
[assembly:AssemblyFileVersion("0.9.2.0")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
partial class MainWindow {

 bool accountAvailable;
 void openProfile(){
  if(!recoverMigration084())return;
  logged=true;loadPreferences();restore90();loadLocale();loadProject();cleanupVocalExtract092();loadWindowHint();refresh();openMemory();shownHome=conf.startPage>=0&&conf.startPage<=2?conf.startPage:0;page=shownHome==0?0:8;
 }
 MainWindow(){
 Title="VoxMorph 0.9.2 · DSP Match";Icon=Brand084.Mark();FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=16;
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
  Closing+=(sender,e)=>{if(clipBusy){error="文件仍在处理中，请稍后关闭";e.Cancel=true;return;}if(visual!=null){visual.Close();if(visual!=null){e.Cancel=true;return;}}timer.Stop();if(switching084||!logged)return;observeDesk();if(memory!=null)rememberDesk();saveProject();finishTake(false);stop();closeExternal();leavePreview();};
 }
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int inferenceChild084(IntPtr map,IntPtr request,IntPtr response,IntPtr owner,string runtime);
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int audioHost084(string pipe,IntPtr ring,string primary,int exclusive,string aux,int loopKind,string loopId,
  IntPtr outRing);
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int previewPlay084(string output,IntPtr clip);
 [STAThread] static void Main(){
  var cmd=Environment.GetCommandLineArgs();
  if(cmd.Length>1&&cmd[1]=="--factory-worker-084"){Environment.ExitCode=scanWorker084();return;}
  if(cmd.Length>1&&cmd[1]=="--scan-vst3"){Environment.ExitCode=cmd.Length==3?scanPlugin084(cmd[2]):24;return;}
  if(cmd.Length>1&&(cmd[1]=="--stream-084"||cmd[1]=="--effect-084")){
   Environment.ExitCode=6;
   if(cmd.Length!=6)return;
   var handles=new IntPtr[4];
   for(int j=0;j<4;j++){long n;if(!long.TryParse(cmd[j+2],out n)||n<=0)return;handles[j]=new IntPtr(n);}
   if(cmd[1]=="--effect-084"){Environment.ExitCode=effectChild084(handles[0],handles[1],handles[2],handles[3]);return;}
   Environment.ExitCode=inferenceChild084(handles[0],handles[1],handles[2],handles[3],
    Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"));return;
  }
  if(cmd.Length>1&&cmd[1]=="--audio-host"){
   Environment.ExitCode=6;
   if(cmd.Length!=10)return;
   long h;if(!long.TryParse(cmd[3],out h)||h<=0)return;
   int ex;if(!int.TryParse(cmd[5],out ex))return;
   int kind;if(!int.TryParse(cmd[7],out kind))return;
   long oh;if(!long.TryParse(cmd[9],out oh))return;
   Environment.ExitCode=audioHost084(cmd[2],new IntPtr(h),cmd[4],ex,cmd[6],kind,cmd[8],new IntPtr(oh));return;
  }
  if(cmd.Length>1&&cmd[1]=="--preview-play"){
   Environment.ExitCode=6;
   if(cmd.Length!=4)return;
   long h;if(!long.TryParse(cmd[3],out h)||h<=0)return;
   Environment.ExitCode=previewPlay084(cmd[2],new IntPtr(h));return;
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
 if(!first){MessageBox.Show("VoxMorph 或旧版程序正在运行。请先退出旧窗口，再打开 0.9.2。");return;}
   var app=new Application();
   app.DispatcherUnhandledException+=delegate(object s,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){halt();MessageBox.Show(e.Exception.Message,"操作失败，音频已停止");};
   try{
    var argv=Environment.GetCommandLineArgs();
    bool startup=SystemParameters.ClientAreaAnimation&&Array.IndexOf(argv,"--no-startup-animation")<0&&argv.Length==1;
    if(!startup){
     var w=new MainWindow();
     w.Loaded+=delegate{w.installTray();};
     w.Closed+=delegate{w.disposeTray();};
     app.Run(w);
    }else{
     StartupBrand brand=null;
     bool opened=false;
     Action open=null;
     open=delegate{
      if(opened)return;
      opened=true;
      try{
       var w=new MainWindow();
       w.Loaded+=delegate{w.installTray();};
       w.Closed+=delegate{w.disposeTray();};
       app.MainWindow=w;
       w.Show();
      }finally{if(brand!=null){brand.Hide();brand.Close();}}
     };
     brand=new StartupBrand{Skip=open};
     brand.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){
      if(!opened){e.Cancel=true;app.Dispatcher.BeginInvoke(new Action(open));}
     };
     int hold=400,testHold;
     if(int.TryParse(Environment.GetEnvironmentVariable("VOX_TEST_STARTUP_HOLD_MS"),out testHold)&&testHold>=100&&testHold<=15000)hold=testHold;
     var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(hold)};
     timer.Tick+=delegate{timer.Stop();open();};
     brand.Loaded+=delegate{
      brand.Activate();brand.Focus();
      string mark=Environment.GetEnvironmentVariable("VOX_TEST_STARTUP_MARK");
      if(!string.IsNullOrEmpty(mark))try{File.WriteAllText(mark,"loaded");}catch{}
      timer.Start();
     };
     brand.Closed+=delegate{timer.Stop();};
     app.Run(brand);
    }
   }finally{singleton.ReleaseMutex();}
  }
 }
}
