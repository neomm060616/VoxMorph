using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Controls;
class ScopeCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
 static void Measure(string label,Action run){
  var watch=new Stopwatch();double[] times=new double[200];
  for(int i=-12;i<times.Length;i++){
   watch.Restart();run();watch.Stop();
   if(i>=0)times[i]=watch.Elapsed.TotalMilliseconds;
  }
  Array.Sort(times);
  Console.WriteLine("BENCH {0} n=200 p50={1:F4}ms p95={2:F4}ms",label,times[99],times[189]);
 }
 [STAThread] static void Main(string[] args){
  var t=Assembly.LoadFrom(args[0]).GetType("MainWindow",true);
  var ft=t.GetNestedType("Spectrum084",flags);
  var fft=Activator.CreateInstance(ft,true);
  var plot=(Func<int,PointCollection>)Delegate.CreateDelegate(typeof(Func<int,PointCollection>),fft,ft.GetMethod("Plot",flags));
  Func<bool> ready=()=>(bool)ft.GetProperty("Ready",flags).GetValue(fft,null);
  Func<string,long> field=k=>(long)ft.GetField(k,flags).GetValue(fft);
  var samples=new float[960];long seq=0,pos=0;
  Action<int> feed=n=>{
   for(int i=0;i<n;i++)samples[i]=(float)(.5*Math.Sin(2*Math.PI*64*(i+pos)/2048));
   ft.GetMethod("Append",flags).Invoke(fft,new object[]{samples,n,++seq,pos});pos+=n;
  };
  for(int i=0;i<4;i++)feed(480);
  seq++;feed(480);
  if(ready()||field("breaks")!=1)throw new Exception("gap");
  for(int i=0;i<4;i++)feed(480);
  var p=plot(0);
  if(!ready()||!p.IsFrozen||field("center")!=2944||Math.Abs(p[64].Y/2.6-6.0206)>.001||p[64].X!=30||plot(1)[64].Y!=208)throw new Exception("spectrum");
  Measure("FFT-2048x2",delegate{plot(0);plot(1);});
  ft.GetMethod("Slide",flags).Invoke(fft,null);feed(480);feed(192);
  if(!ready())throw new Exception("overlap");
  plot(0);if(field("center")!=3968)throw new Exception("center");
  ft.GetMethod("Slide",flags).Invoke(fft,null);pos++;feed(240);
  if(field("breaks")!=2||ready())throw new Exception("pts gap");
  Console.WriteLine("PASS FFT bin 64 -6.0206 dBFS, silence, overlap, sequence gap and clock gap");
  var trace=(Func<float[],int,int,bool,int,PointCollection>)Delegate.CreateDelegate(typeof(Func<float[],int,int,bool,int,PointCollection>),t.GetMethod("trace084",flags));
  var a=new float[960];for(int i=0;i<960;i++)a[i]=(float)Math.Sin(Math.PI*i/24);
  var l=new Polyline{Stroke=Brushes.Blue,StrokeThickness=1.5};
  var r=new Polyline{Stroke=Brushes.Green,StrokeThickness=1.5};
  var c=new Canvas{Width=480,Height=210};c.Children.Add(l);c.Children.Add(r);
  PointCollection left=null,right=null;
  Measure("legacy-Hann-480x2",delegate{left=trace(a,0,480,true,0);right=trace(a,480,480,true,1);});
  Measure("WPF-copy-layout",delegate{l.Points=left.Clone();r.Points=right.Clone();c.Measure(new Size(480,210));c.Arrange(new Rect(0,0,480,210));c.UpdateLayout();});
  var bmp=new RenderTargetBitmap(480,210,96,96,PixelFormats.Pbgra32);
  Measure("software-offscreen",delegate{bmp.Clear();bmp.Render(c);});
 }
}
