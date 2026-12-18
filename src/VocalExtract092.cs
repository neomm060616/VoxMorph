using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 class VocalExtractResult092 {
  public bool cancelled=true,direct=false,extracted=false;
  public string path="";
  public float[] samples;
  public int hz,end;
  public Analysis data;
 }
 string vocalTempPath="",vocalWorkPath="";
 void cleanupVocalExtract092(){
  try{
   string dir=Path.Combine(home,"VocalExtract");
   if(!Directory.Exists(dir))return;
   var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(project!=null&&project.assets!=null)foreach(var asset in project.assets)
    if(asset!=null&&!string.IsNullOrEmpty(asset.path))try{keep.Add(Path.GetFullPath(asset.path));}catch{}
   if(!string.IsNullOrEmpty(refPath))try{keep.Add(Path.GetFullPath(refPath));}catch{}
   if(!string.IsNullOrEmpty(dryPath))try{keep.Add(Path.GetFullPath(dryPath));}catch{}
   string activeInput=vocalTempPath,activeOutput=vocalWorkPath;
   foreach(string file in Directory.GetFiles(dir,"*.wav")){
    string full=Path.GetFullPath(file);
    if(full.Equals(activeInput,StringComparison.OrdinalIgnoreCase)||full.Equals(activeOutput,StringComparison.OrdinalIgnoreCase))continue;
    if(keep.Contains(full))continue;
    try{File.Delete(full);}catch{}
   }
  }catch{}
 }
 VocalExtractResult092 ShowVocalExtractDialog(bool reference,string originalPath,float[] originalSamples,int originalHz,int originalEnd,Analysis originalData){
  var dialog=new VocalExtractDialog092(this,reference,originalPath,originalSamples,originalHz,originalEnd,originalData);
  return dialog.Run();
 }
 class VocalExtractDialog092 {
  readonly MainWindow owner;
  readonly bool reference;
  readonly string originalPath;
  readonly float[] originalSamples;
  readonly int originalHz,originalEnd;
  readonly Analysis originalData;
  readonly VocalExtractResult092 result=new VocalExtractResult092();
  Window win;
  ContentControl body;
  ProgressBar progressBar;
  TextBlock progressText,progressPercent;
  Button cancelButton;
  volatile bool cancelRequested=false;
  bool processing=false,finished=false,allowClose=false;
  string tempInput="",resultPath="";
  public VocalExtractDialog092(MainWindow owner,bool reference,string originalPath,float[] originalSamples,int originalHz,int originalEnd,Analysis originalData){
   this.owner=owner;this.reference=reference;this.originalPath=originalPath;this.originalSamples=originalSamples;
   this.originalHz=originalHz;this.originalEnd=originalEnd;this.originalData=originalData;
  }
  TextBlock para(string text,double size,string col,bool bold=false){
   var block=owner.T(text,size,col,bold);
   block.TextWrapping=TextWrapping.Wrap;block.TextTrimming=TextTrimming.None;return block;
  }
  public VocalExtractResult092 Run(){
   win=new Window{
    Owner=owner,Title="AI 人声提取",Width=470,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
    ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Background=owner.Background,Foreground=owner.Foreground,FontFamily=owner.FontFamily,Resources=owner.Resources
   };
   body=new ContentControl();
   win.Content=new Border{Background=owner.color("card"),BorderBrush=owner.color("line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(22),Margin=new Thickness(12),Child=body};
   win.Closing+=(s,e)=>{
    if(processing&&!allowClose){e.Cancel=true;RequestCancel();return;}
    if(!finished&&!result.direct&&!result.extracted)result.cancelled=true;
   };
   win.PreviewKeyDown+=(s,e)=>{
    if(e.Key!=Key.Escape)return;
    e.Handled=true;
    if(processing)RequestCancel();else{result.cancelled=true;CloseDialog();}
   };
   ShowAsk();
   win.ShowDialog();
   return result;
  }
  void ShowAsk(){
   var direct=owner.btn("直接导入",delegate{result.cancelled=false;result.direct=true;finished=true;CloseDialog();},"plain");
   var extract=owner.btn("AI 人声提取",delegate{BeginExtract();},"accent");
   direct.MinWidth=120;extract.MinWidth=140;
   body.Content=owner.stack(
    para("AI 人声提取",17,"ink",true),owner.gap(12),
    para("是否对导入的录音进行 AI 人声提取？",16,"ink"),owner.gap(6),
    para("自动分离背景音乐、减弱环境噪音，尽量保留人声。录音仅在本机处理。",14,"sub"),
    owner.gap(18),owner.row("* 12 *",direct,null,extract));
  }
  void ShowProgress(){
   progressText=para("正在提取人声，请稍候……",16,"ink");
   progressBar=new ProgressBar{Height=7,Minimum=0,Maximum=100,Value=0,IsIndeterminate=true,Foreground=owner.color("primary"),Background=owner.color("line"),BorderThickness=new Thickness(0),Margin=new Thickness(0,4,0,4)};
   progressPercent=para("",13,"sub");
   cancelButton=owner.btn("取消",delegate{RequestCancel();},"plain");
   cancelButton.MinWidth=120;cancelButton.HorizontalAlignment=HorizontalAlignment.Left;
   body.Content=owner.stack(progressText,owner.gap(12),progressBar,owner.gap(6),progressPercent,owner.gap(16),cancelButton);
  }
  void ShowFailure(string reason){
   processing=false;
   var direct=owner.btn("直接导入原录音",delegate{result.cancelled=false;result.direct=true;result.extracted=false;finished=true;CloseDialog();},"accent");
   var cancel=owner.btn("取消",delegate{result.cancelled=true;finished=true;CloseDialog();},"plain");
   body.Content=owner.stack(
    para("AI 人声提取未成功",17,"ink",true),owner.gap(10),
    para(reason,15,"ink"),owner.gap(6),
    para("原文件保持不变，可改用直接导入原录音。",13,"sub"),
    owner.gap(18),owner.row("* 10 *",direct,null,cancel));
  }
  void UpdateProgress(int value){
   if(!processing)return;
   if(value<0)value=0;if(value>100)value=100;
   if(progressBar!=null){progressBar.IsIndeterminate=false;progressBar.Value=value;}
   if(progressPercent!=null)progressPercent.Text=value>=100?"100%":value+"%";
  }
  void RequestCancel(){
   if(!processing||cancelRequested)return;
   cancelRequested=true;
   if(progressText!=null)progressText.Text="正在取消…";
   if(progressPercent!=null)progressPercent.Text="等待本机任务退出";
   if(cancelButton!=null)cancelButton.IsEnabled=false;
  }
  void CloseDialog(){allowClose=true;win.Close();}
  void CleanupWork(){
   try{if(!string.IsNullOrEmpty(tempInput)&&File.Exists(tempInput))File.Delete(tempInput);}catch{}
   try{if(!string.IsNullOrEmpty(resultPath)&&File.Exists(resultPath))File.Delete(resultPath);}catch{}
   if(owner.vocalTempPath==tempInput)owner.vocalTempPath="";
   if(owner.vocalWorkPath==resultPath)owner.vocalWorkPath="";
   tempInput="";resultPath="";
  }
  static void KillTree(Process process){
   try{
    if(process==null||process.HasExited)return;
    var psi=new ProcessStartInfo("taskkill","/PID "+process.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
    using(var killer=Process.Start(psi)){if(killer!=null)killer.WaitForExit(5000);}
   }catch{}
   try{if(process!=null&&!process.HasExited)process.Kill();}catch{}
   try{if(process!=null)process.WaitForExit(5000);}catch{}
  }
  async void BeginExtract(){
   if(processing)return;
   processing=true;cancelRequested=false;
   ShowProgress();
   try{
    string python=Path.Combine(owner.validationFolder("QwenTTS"),"env","Scripts","python.exe");
    string script=Path.Combine(owner.rootDir,"vocal_extract.py");
    string model=Path.Combine(owner.rootDir,"VocalExtract","hdemucs_high_trained.pt");
    if(!File.Exists(python)||!File.Exists(script)||!File.Exists(model)){
     CleanupWork();
     ShowFailure("未找到本地人声提取模型或运行环境。");
     return;
    }
    string dir=Path.Combine(home,"VocalExtract");
    Directory.CreateDirectory(dir);
    tempInput=Path.Combine(dir,"tmp-"+Guid.NewGuid().ToString("N")+".wav");
    resultPath=Path.Combine(dir,Guid.NewGuid().ToString("N")+".wav");
    owner.vocalTempPath=tempInput;owner.vocalWorkPath=resultPath;
    bool cancelled=false,timedOut=false;int exitCode=-1;string stderr="";
    int timeoutMs=originalSamples.Length>15*clipRate?300000:180000;
    await Task.Run(delegate{
     writeClip(tempInput,originalSamples);
     string args="\""+script+"\" \""+tempInput+"\" \""+resultPath+"\" \""+model+"\" auto";
     var psi=new ProcessStartInfo{FileName=python,Arguments=args,UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=owner.rootDir,RedirectStandardOutput=true,RedirectStandardError=true};
     var messages=new StringBuilder();
     using(var process=Process.Start(psi)){
      process.OutputDataReceived+=(s,e)=>{
       if(e.Data==null)return;
       if(e.Data.StartsWith("PROGRESS ",StringComparison.Ordinal)){
        int value=0;
        if(int.TryParse(e.Data.Substring(9),out value))owner.Dispatcher.BeginInvoke(new Action(delegate{UpdateProgress(value);}));
       }else if(e.Data.StartsWith("ERROR ",StringComparison.Ordinal)){
        lock(messages)messages.AppendLine(e.Data.Substring(6));
       }
      };
      process.ErrorDataReceived+=(s,e)=>{if(e.Data!=null){lock(messages)messages.AppendLine(e.Data);}};
      process.BeginOutputReadLine();process.BeginErrorReadLine();
      var watch=Stopwatch.StartNew();
      while(true){
       if(cancelRequested){cancelled=true;KillTree(process);break;}
       if(watch.ElapsedMilliseconds>timeoutMs){timedOut=true;KillTree(process);break;}
       if(process.WaitForExit(100))break;
      }
      try{process.WaitForExit();}catch{}
      try{if(process.HasExited)exitCode=process.ExitCode;}catch{}
     }
     lock(messages)stderr=messages.ToString();
    });
    if(cancelled||cancelRequested){
     CleanupWork();result.cancelled=true;result.direct=false;result.extracted=false;finished=true;CloseDialog();return;
    }
    if(timedOut){CleanupWork();ShowFailure("处理超时，未完成人声提取。");return;}
    if(exitCode!=0){
     CleanupWork();
     ShowFailure(exitCode==4?"未检测到有效人声。":exitCode==3?"未找到本地人声提取模型或运行环境。":"AI 人声提取失败，请检查本机运行环境。");
     return;
    }
    float[] separated=null;int separatedHz=0,separatedEnd=0;Analysis separatedData=null;string why="";
    await Task.Run(delegate{
     try{
      separated=owner.decode(resultPath,out separatedHz);
      if(separated.Length<clipRate*(reference?2:1)){why="处理结果过短，未检测到有效人声。";return;}
      if(!reference&&separated.Length>clipRate*15){why="处理结果超出试音时长限制。";return;}
      separatedEnd=Math.Min(separated.Length,clipRate*15);
      separatedData=Analysis.measure(separated,0,separatedEnd);
      if(!separatedData.clear)why="未检测到有效人声。";
     }catch(Exception){why="处理结果无法读取。";}
    });
    if(separated==null||separatedData==null||why!=""){CleanupWork();ShowFailure(why==""?"处理结果无效。":why);return;}
    try{if(File.Exists(tempInput))File.Delete(tempInput);}catch{}
    tempInput="";owner.vocalTempPath="";owner.vocalWorkPath="";
    result.cancelled=false;result.direct=false;result.extracted=true;result.path=resultPath;
    result.samples=separated;result.hz=separatedHz;result.end=separatedEnd;result.data=separatedData;
    resultPath="";finished=true;CloseDialog();
   }catch(Exception){
    CleanupWork();
    ShowFailure("AI 人声提取失败，请检查本机运行环境。");
   }
  }
 }
}
