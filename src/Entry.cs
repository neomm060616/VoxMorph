using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
[assembly:AssemblyTitle("VoxMorph 实时变声器")]
[assembly:AssemblyVersion("0.7.0.0")]
[assembly:AssemblyFileVersion("0.7.0.0")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
partial class MainWindow {
 MainWindow(){
  Title="实时变声器 0.7.0 · 未测试";FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=16;
  Width=Math.Min(1456,SystemParameters.WorkArea.Width*.94);Height=Math.Min(939,SystemParameters.WorkArea.Height*.94);
  MinWidth=Math.Min(1000,Width);MinHeight=Math.Min(650,Height);WindowStartupLocation=WindowStartupLocation.CenterScreen;
  var asm=Assembly.GetExecutingAssembly();
  Resources=(ResourceDictionary)XamlReader.Load(asm.GetManifestResourceStream("skin"));
  user=new StreamReader(asm.GetManifestResourceStream("username")).ReadToEnd();
  account=new StreamReader(asm.GetManifestResourceStream("account")).ReadToEnd().Trim();
  Directory.CreateDirectory(home);cfg=Path.Combine(home,"preferences-v070.json");session=Path.Combine(home,"session.bin");log=Path.Combine(home,"events-070.log");
  loadPreferences();loadWindowHint();
  logged=remembered();if(logged)refresh();render();
  timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=delegate{if(logged){remoteTick();if(++externalTicks%10==0)pollExternal();}update();};timer.Start();
  Closing+=(sender,e)=>{if(clipBusy){error="文件仍在处理中，请稍后关闭";e.Cancel=true;return;}timer.Stop();stop();closeExternal();leavePreview();};
 }
 [STAThread] static void Main(){
  bool first;using(var singleton=new Mutex(true,"Local\\VoiceChangerDesktop01",out first)){
   if(!first){MessageBox.Show("已有实时变声器正在运行。请先退出旧窗口，再打开 0.7.0。");return;}
   var app=new Application();
   app.DispatcherUnhandledException+=delegate(object s,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){halt();MessageBox.Show(e.Exception.Message,"操作失败，音频已停止");};
   app.Run(new MainWindow());
  }
 }
}
