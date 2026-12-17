using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;

partial class MainWindow {
 [DllImport(dll)] static extern long scopeSubscribe(int enabled);
 [DllImport(dll)] static extern int scopeNext(long generation,[Out]float[] wave,[Out]long[] meta);
 [DllImport(dll)] static extern void scopeLevels([Out]float[] levels);

 // Fixed 48 kHz analysis, independent of the inference and audio threads.
 internal sealed class Spectrum084 {
  const int N=2048;
  readonly double[] hann=new double[N],cos=new double[N/2],sin=new double[N/2],re=new double[N],im=new double[N];
  readonly int[] order=new int[N];
  readonly float[][] data={new float[N+480],new float[N+480]};
  int used;
  long sequence,end;
  internal long breaks,center;
  internal Spectrum084(){
   for(int i=0;i<N;i++){
    double angle=2*Math.PI*i/N;
    hann[i]=.5-.5*Math.Cos(angle);
    if(i<N/2){cos[i]=Math.Cos(angle);sin[i]=-Math.Sin(angle);}
    order[i]=(order[i>>1]>>1)|((i&1)<<10);
   }
  }
  internal bool Append(float[] wave,int n,long seq,long start){
   bool gap=sequence!=0&&(seq!=sequence+1||start!=end);
   if(gap){used=0;breaks++;}
   sequence=seq;end=start+n;
   for(int c=0;c<2;c++)Array.Copy(wave,480*c,data[c],used,n);
   used+=n;
   return gap;
  }
  internal bool Ready{get{return used>=N;}}
  internal void Slide(){
   used-=N/2;
   for(int c=0;c<2;c++)Array.Copy(data[c],N/2,data[c],0,used);
  }
  internal PointCollection Plot(int c){
   center=end-used+N/2;
   for(int i=0;i<N;i++){int j=order[i];re[j]=hann[i]*data[c][i];im[j]=0;}
   for(int half=1;half<N;half*=2){
    int step=N/(2*half);
    for(int k=0;k<half;k++){
     double a=cos[k*step],b=sin[k*step];
     for(int i=k;i<N;i+=2*half){
      int j=i+half;
      double u=a*re[j]-b*im[j],v=b*re[j]+a*im[j];
      re[j]=re[i]-u;im[j]=im[i]-v;re[i]+=u;im[i]+=v;
     }
    }
   }
   var pts=new PointCollection(N/2+1);
   for(int k=0;k<=N/2;k++){
    double mag=Math.Sqrt(re[k]*re[k]+im[k]*im[k])*(k==0||k==N/2?2:4)/N;
    pts.Add(new Point(960.0*k/N,fit084(-20*Math.Log10(Math.Max(.0001,mag)),0,80)*2.6));
   }
   pts.Freeze();return pts;
  }
 }
 sealed class ScopePlot {
  internal PointCollection left,right;
  internal long sequence,center,qpc,drops,breaks;
 }
 sealed class ScopeWorker {
  internal readonly long stream;
  internal readonly bool spectrum;
  readonly long token;
  readonly Thread worker;
  internal volatile ScopePlot latest;
  internal volatile bool failed;
  volatile bool quit;
  internal ScopeWorker(long id,bool frequency){
   stream=id;spectrum=frequency;
   worker=new Thread(Analyze){IsBackground=true,Name="VoxMorph.Scope",Priority=ThreadPriority.BelowNormal};
   token=scopeSubscribe(1);worker.Start();
  }
  internal void Stop(){
   quit=true;scopeSubscribe(0);worker.Join();latest=null;
  }
  void Analyze(){
   try{
    var wave=new float[960];var meta=new long[8];var fft=new Spectrum084();
    while(!quit){
     int n=scopeNext(token,wave,meta);
     if(n<0)return;
     if(n==0){Thread.Sleep(3);continue;}
     if(n>480||meta[4]!=token||meta[5]!=48000||meta[6]!=1)throw new InvalidOperationException();
     if(spectrum){
      if(fft.Append(wave,n,meta[0],meta[1]))latest=null;
      if(!fft.Ready)continue;
     }
     var p=new ScopePlot{sequence=meta[0],qpc=meta[2],drops=meta[3],breaks=fft.breaks};
     if(spectrum){
      p.left=fft.Plot(0);p.right=fft.Plot(1);p.center=fft.center;fft.Slide();
     }else{
      p.left=trace084(wave,0,n,false,0);p.right=trace084(wave,480,n,false,1);
      p.left.Freeze();p.right.Freeze();
     }
     latest=p;
    }
   }catch(Exception){failed=true;latest=null;}
  }
 }
 ScopeWorker analyzer;
 ScopePlot shownPlot;
 long shownStream=-1;
 bool shownFrequency;
 void stopAnalysis(){
  if(analyzer!=null){analyzer.Stop();analyzer=null;}
 }
 void updateAnalysis(bool visible){
  if(!running||shownStream!=stream084||shownFrequency!=frequencyView){
   shownPlot=null;shownStream=stream084;shownFrequency=frequencyView;
   stopAnalysis();
  }
  if(!running||!visible||frozen)stopAnalysis();
  else{
   if(analyzer==null)analyzer=new ScopeWorker(stream084,frequencyView);
   shownPlot=analyzer.latest;
  }
  if(plot==null)return;
  if(!visible){if(plot.status!="WPF")plot.Dispose();return;}
  plot.Show(shownPlot==null?null:shownPlot.left,shownPlot==null?null:shownPlot.right,softwarePlot);
  scopeCaption.Text=(frequencyView?"Hann 2048":local084("双轨"))+" · "+local084("未对齐")+" · "+
   (analyzer!=null&&analyzer.failed?local084("分析不可用"):running&&shownPlot==null?local084("采集中"):plot.status);
  scopeCaption.ToolTip=(frequencyView?"0 — 24 kHz / 0 至 −80 dBFS · ":"")+plot.status+
   " · 资源代 "+plot.generation+" · 硬件提交 "+plot.submissions+
   (shownPlot==null?"":" · 块 "+shownPlot.sequence+" · 累计丢弃 "+shownPlot.drops+" · 断点 "+shownPlot.breaks);
 }
}
