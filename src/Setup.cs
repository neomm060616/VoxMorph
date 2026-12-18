using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
[assembly:AssemblyTitle("VoxMorph 安装程序")]
[assembly:AssemblyProduct("VoxMorph")]
[assembly:AssemblyVersion("0.9.2.0")]
[assembly:AssemblyFileVersion("0.9.2.0")]
class Installer {
 static string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\VoxMorphOffline092";
 static string standard=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","VoxMorph-0.9.2");
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"VoxMorph 0.9.2.lnk");
 static string desk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"VoxMorph 0.9.2.lnk");
 static string self=Assembly.GetExecutingAssembly().Location;
 static string[] names={"VoxMorph.exe","VoiceCore.dll","LICENSE.txt","Setup.exe","onnxruntime.dll","content.onnx","voice.onnx","DirectML.dll","speaker.onnx","content_80ms.onnx","dit_40ms.onnx","vocoder.onnx","import_voice.py","synth_modules.py","read_voice.py","vocal_extract.py"};
 static ImageSource brandIcon(){
  try{
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("brandicon")){
    if(s==null)return null;
    var d=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
    BitmapFrame best=null;foreach(var f in d.Frames)if(best==null||f.PixelWidth>best.PixelWidth)best=f;
    return best;
   }
  }catch{return null;}
 }
 static Window win;
 static bool working,done;
 static string target;
 static T get<T>(string n){return (T)win.FindName(n);}
 static TextBlock label(string n){return get<TextBlock>(n);}
 static Button btn(string n){return get<Button>(n);}
 static TextBox path{get{return get<TextBox>("path");}}
 static bool same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string previous(){
  using(var r=Registry.CurrentUser.OpenSubKey(key)){
   string p=r==null?null:r.GetValue("InstallLocation") as string;
   return !string.IsNullOrEmpty(p)&&File.Exists(Path.Combine(p,names[0]))&&File.Exists(Path.Combine(p,names[3]))?p:null;
  }
 }
 static string validate(string text){
  string raw=Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
  if(raw.Length<3||raw[1]!=':'||(raw[2]!='\\'&&raw[2]!='/'))throw new Exception("请输入完整的本地路径，例如 D:\\应用\\VoxMorph");
  string p=Path.GetFullPath(raw).TrimEnd('\\');
  if(p.Length<4||p.Length>205||p.Substring(3).Split('\\').Any(x=>x.IndexOfAny(Path.GetInvalidFileNameChars())>=0||x.EndsWith(".")||x.EndsWith(" ")))throw new Exception("请选择有效的子文件夹，路径长度不超过 205 个字符。");
  var drive=new DriveInfo(p.Substring(0,3));
  if(same(p,Environment.GetFolderPath(Environment.SpecialFolder.Windows))||same(p,Environment.GetFolderPath(Environment.SpecialFolder.System)))throw new Exception("请选择应用程序目录。");
  if(!drive.IsReady||drive.DriveType==DriveType.Network)throw new Exception("请选择可用的本机磁盘。");
  if(drive.AvailableFreeSpace<2L*new FileInfo(self).Length+100000000L)throw new Exception("磁盘剩余空间不足，请预留 约 1.9 GB。");
  if(File.Exists(p))throw new Exception("该路径指向文件，请选择文件夹。");
  if(!same(previous(),p)&&names.Any(n=>File.Exists(Path.Combine(p,n))||Directory.Exists(Path.Combine(p,n))))throw new Exception("已有同名文件，请换一个文件夹以免覆盖。");
  if(same(self,Path.Combine(p,"Setup.exe")))throw new Exception("请从下载的安装包运行升级。");
  return p;
 }
 static bool owned(string file,string app){
  if(!File.Exists(file))return false;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  return same((string)shell.CreateShortcut(file).TargetPath,app);
 }
 static void shortcut(string file,string app,string old){
  if(File.Exists(file)&&!owned(file,app)&&!owned(file,old))throw new Exception("已有其他同名快捷方式，请先重命名。");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic sc=shell.CreateShortcut(file);sc.TargetPath=app;sc.WorkingDirectory=Path.GetDirectoryName(app);sc.Save();
 }
 static void removeFiles(string p){
  foreach(var n in names)File.Delete(Path.Combine(p,n));
  if(Directory.Exists(p)&&!Directory.EnumerateFileSystemEntries(p).Any())Directory.Delete(p);
 }
 static void uninstall(string p){
  if(p==null||!same(p,previous()))throw new Exception("未找到对应的安装记录。");
  string app=Path.Combine(p,names[0]);
  foreach(var f in new[]{link,desk})if(owned(f,app))File.Delete(f);
  removeFiles(p);Registry.CurrentUser.DeleteSubKeyTree(key,false);
 }
 static void deleteSelfLater(){
  try{
   string cmd="/c ping 127.0.0.1 -n 2 >nul & del /f /q \""+self+"\"";
   Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec")??"cmd.exe",cmd){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
  }catch{}
 }
 static void extract(string p,Action<int,string> step){
  Directory.CreateDirectory(p);
  string stage=Path.Combine(p,".vc-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  int moved=0;
  try{
   for(int i=0;i<names.Length;i++){
    var n=names[i];string tmp=Path.Combine(stage,n);
    if(i==3)File.Copy(self,tmp);
    else using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
     using(var dest=File.Create(tmp))source.CopyTo(dest);
    step(8+i*66/names.Length,"正在解压 "+n);
   }
   try{
    foreach(string n in names){
     string dst=Path.Combine(p,n),src=Path.Combine(stage,n);
     if(File.Exists(dst))File.Replace(src,dst,src+".bak");else File.Move(src,dst);
     moved++;
    }
   }catch{
    foreach(var n in names.Take(moved)){
     string dst=Path.Combine(p,n),bak=Path.Combine(stage,n+".bak");
     if(File.Exists(bak))File.Replace(bak,dst,null);else File.Delete(dst);
    }throw;
   }
  }finally{
   foreach(var n in names){File.Delete(Path.Combine(stage,n));File.Delete(Path.Combine(stage,n+".bak"));}
   Directory.Delete(stage);
  }
 }
 static void install(string p,bool desktop,Action<int,string> step){
  string old=previous(),app=Path.Combine(p,names[0]),oldApp=old==null?"":Path.Combine(old,names[0]);
  if(old!=null&&Process.GetProcessesByName("VoxMorph").Length>0)throw new Exception("请先关闭正在运行的 VoxMorph。");
  foreach(var f in desktop?new[]{link,desk}:new[]{link})if(File.Exists(f)&&!owned(f,app)&&!owned(f,oldApp))throw new Exception("已有其他同名快捷方式，请先重命名。");
  extract(p,step);step(78,"正在创建快捷方式");
  shortcut(link,app,oldApp);
  if(desktop)shortcut(desk,app,oldApp);else if(old!=null&&owned(desk,oldApp))File.Delete(desk);
  using(var r=Registry.CurrentUser.CreateSubKey(key)){
   r.SetValue("DisplayName","VoxMorph 0.9.2");r.SetValue("DisplayVersion","0.9.2");r.SetValue("DisplayIcon",app);
   string localHint=Path.Combine(Path.GetDirectoryName(self),"RvcWindow.local.txt");
   if(File.Exists(localHint)&&new FileInfo(localHint).Length<=1024){
    var dir=File.ReadAllText(localHint).Trim();
    if(dir.Length>3&&dir[1]==':'&&dir[2]=='\\'&&new DriveInfo(dir.Substring(0,3)).DriveType==DriveType.Fixed&&File.Exists(Path.Combine(dir,"realtime_gui.py")))r.SetValue("RvcWindow",dir);
   }
   r.SetValue("UninstallString","\""+Path.Combine(p,"Setup.exe")+"\" /remove");r.SetValue("InstallLocation",p);
  }
  if(old!=null&&!same(p,old))removeFiles(old);
  step(100,"安装完成");
 }
 static void check(){
  path.ToolTip=path.Text;var hint=label("hint");
  try{
   string p=validate(path.Text),old=previous();
   hint.Text=old==null?"可直接输入路径，也可以浏览选择文件夹。":same(p,old)?"已识别现有版本，更新将保留配置和录音。":"将迁移安装并移除原目录的程序文件，保留配置和录音。";
   hint.Foreground=Brushes.SlateGray;btn("install").IsEnabled=true;
   btn("install").Content=old==null?"立即安装":same(p,old)?"更新安装":"迁移并安装";
  }catch(Exception ex){hint.Text=ex.Message;hint.Foreground=Brushes.Firebrick;btn("install").IsEnabled=false;}
 }
 static void launch(){
  if(done){win.Close();return;}
  try{
   target=validate(path.Text);working=true;btn("close").IsEnabled=btn("install").IsEnabled=false;
   Canvas waves=get<Canvas>("waves");
   if(SystemParameters.ClientAreaAnimation)
    waves.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(1,.55,TimeSpan.FromMilliseconds(650))
     {AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever});
   get<StackPanel>("options").Visibility=Visibility.Collapsed;get<StackPanel>("progressPanel").Visibility=Visibility.Visible;
   label("heading").Text="正在安装";label("detail").Text=target;btn("install").Content="安装中…";
   bool desktop=get<CheckBox>("desktop").IsChecked==true;
   install(target,desktop,(v,s)=>{get<ProgressBar>("bar").Value=v;label("status").Text=s;win.Dispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));});
   done=true;label("heading").Text="安装完成";label("intro").Text="从开始菜单也可以打开 VoxMorph。";label("status").Text="已安装到以下位置";btn("install").Content="完成";label("foot").Text="点击右上角关闭，可稍后启动。";
  }catch(Exception e){
   get<StackPanel>("options").Visibility=Visibility.Visible;get<StackPanel>("progressPanel").Visibility=Visibility.Collapsed;
   label("heading").Text="重新选择安装位置";check();MessageBox.Show(win,e.Message,"未能完成安装");
  }finally{
   var waves=get<Canvas>("waves");if(waves!=null){waves.BeginAnimation(UIElement.OpacityProperty,null);waves.Opacity=1;}
   working=false;btn("close").IsEnabled=btn("install").IsEnabled=true;
  }
 }
 static void ui(){
  win=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("wizard"));
  win.Icon=brandIcon();
  var waves=get<Canvas>("waves");
  for(int j=0;j<48;j++){
   var line=new System.Windows.Shapes.Polyline{Stroke=new SolidColorBrush(j<23?Color.FromRgb(107,238,255):Color.FromRgb(232,169,255)),StrokeThickness=1.15,Opacity=.36};
   for(int x=0;x<=308;x+=2){double t=x/308.0,u=j/47.0;
    double a=24+65*Math.Pow(Math.Sin(Math.PI*t),2);
    line.Points.Add(new Point(x,135+a*Math.Sin(8.8*t+2.8*u-1)*(1-.48*u)+36*(u-.5)*Math.Cos(t*11)));
   }waves.Children.Add(line);
  }
  win.MouseLeftButtonDown+=delegate{if(!working&&System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed)win.DragMove();};
  win.Closing+=(s,e)=>e.Cancel=working;
  btn("close").Click+=delegate{win.Close();};btn("reset").Click+=delegate{path.Text=standard;};
  btn("browse").Click+=delegate{
   using(var d=new Forms.FolderBrowserDialog{Description="选择安装文件夹（可新建）",SelectedPath=path.Text}){
    if(d.ShowDialog()==Forms.DialogResult.OK){
     var p=d.SelectedPath;path.Text=same(p,Path.GetPathRoot(p))?Path.Combine(p,"VoxMorph"):p;
    }
   }
  };
  btn("install").Click+=delegate{launch();};path.TextChanged+=delegate{check();};
  var old=previous();get<CheckBox>("desktop").IsChecked=old!=null&&owned(desk,Path.Combine(old,names[0]));
  path.Text=old??standard;
 }
 [STAThread]static int Main(string[] args){
  try{
   if(args.Length==2&&args[0]=="/currentUser"){
    install(validate(args[1]),true,(v,s)=>{});return 0;
   }
   if(args.Length==1&&args[0]=="/remove"){
    if(!same(self,Path.Combine(previous()??"",names[3])))throw new Exception("请通过 Windows 已安装的应用卸载。");
    if(MessageBox.Show("卸载 VoxMorph？预设和录音将保留。","卸载",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return 0;
    string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".exe");
    File.Copy(self,temp);Process.Start(temp,"/cleanup "+Process.GetCurrentProcess().Id);return 0;
   }
   if(args.Length==2&&args[0]=="/cleanup"&&same(Path.GetDirectoryName(self),Path.GetTempPath().TrimEnd('\\'))){
    try{Process.GetProcessById(int.Parse(args[1])).WaitForExit(5000);}catch(ArgumentException){}
    uninstall(previous());MessageBox.Show("已卸载。配置保留在 %LOCALAPPDATA%\\VoxMorph\\0.9.0，录音仍在原目录。");deleteSelfLater();return 0;
   }
   ui();win.ShowDialog();return 0;
  }catch(Exception e){
   MessageBox.Show(e.Message,"VoxMorph");
   return 1;
  }
 }
}
