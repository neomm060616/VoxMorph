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
  System.IO.Directory.SetCurrentDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(args[0])));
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
  left=plot(0);right=plot(1);
  Measure("WPF-1025-layout",delegate{l.Points=left.Clone();r.Points=right.Clone();c.Measure(new Size(480,210));c.Arrange(new Rect(0,0,480,210));c.UpdateLayout();});
  Measure("WPF-1025-offscreen",delegate{bmp.Clear();bmp.Render(c);});
  var overlay=new Image{Width=480,Height=210,Stretch=Stretch.Fill};c.Children.Add(overlay);
  var win=new Window{Width=540,Height=290,ShowInTaskbar=false,ShowActivated=false,Left=-30000,Top=-30000,Content=c};
  win.Show();win.UpdateLayout();
  var pt=t.GetNestedType("PlotSurface",flags);
  uint[] colors={0xff000000,0xff606060,0xffff0000,0xff00ff00};
  object target=Activator.CreateInstance(pt,flags,null,new object[]{overlay,l,r,colors},null);
  var show=(Action<PointCollection,PointCollection,bool>)Delegate.CreateDelegate(typeof(Action<PointCollection,PointCollection,bool>),target,pt.GetMethod("Show",flags));
  var count=(Func<uint,int>)Delegate.CreateDelegate(typeof(Func<uint,int>),target,pt.GetMethod("Count",flags));
  Func<string,object> get=k=>pt.GetField(k,flags).GetValue(target);
  var x=new PointCollection{new Point(0,40),new Point(480,40)};
  var y=new PointCollection{new Point(0,160),new Point(480,160)};
  try{
   show(x,y,false);
   Console.WriteLine("BENCH surface {0} vendor={1:X4} device={2:X4}",get("status"),((uint[])get("info"))[1],((uint[])get("info"))[2]);
   if(overlay.Source==null){
    if(args.Length>1)throw new Exception("hardware required");
    if(l.Points!=x||r.Points!=y)throw new Exception("software");
    Console.WriteLine("SKIP hardware, verified WPF fallback");return;
   }
   var budgetRows=new ulong[96];
   int adapters=(int)t.GetMethod("gpuBudgets084",flags).Invoke(null,new object[]{budgetRows,16});
   for(int i=0;i<adapters;i++)Console.WriteLine("BENCH DXGI process GPU #{0} vendor={1:X4} local bytes={2}/{3} nonlocal={4}/{5}",
    budgetRows[i*6],budgetRows[i*6+1],budgetRows[i*6+2],budgetRows[i*6+3],budgetRows[i*6+4],budgetRows[i*6+5]);
   if(args.Length>1&&(adapters<1||budgetRows[3]==0))throw new Exception("budget unavailable");
   int red=count(colors[2]),green=count(colors[3]);
   Console.WriteLine("BENCH readback red={0} green={1}",red,green);
   if(red<150||green<150)throw new Exception("pixels");
   show(x,y,false);if((long)get("submissions")!=1)throw new Exception("duplicate");
   show(x,y,true);
   if(overlay.Source!=null||l.Points!=x||r.Points!=y||(IntPtr)get("device")!=IntPtr.Zero)throw new Exception("release");
   show(x,y,false);
   if((long)get("generation")!=2||count(colors[2])<150)throw new Exception("reopen");
   var frames=new PointCollection[212];
   for(int i=0;i<frames.Length;i++){frames[i]=left.Clone();frames[i].Freeze();}
   int index=0;
   Measure("HAL-1025-submit-only",delegate{show(frames[index++],right,false);});
   Console.WriteLine("BENCH HAL submitted {0}/212", (long)get("submissions")-2);
   if((long)get("submissions")<202||overlay.Source==null)throw new Exception("lost device");
   show(new PointCollection{new Point(double.NaN,0),new Point(20,30)},y,false);
   if(!(bool)get("disabled")||overlay.Source!=null||l.Visibility!=Visibility.Visible)throw new Exception("failure");
   show(x,y,false);if(l.Points!=x||r.Points!=y||(long)get("generation")!=2)throw new Exception("retry loop");
   Console.WriteLine("PASS D3DImage hardware pixels, duplicate suppression, software release, recreation, invalid draw fallback");
  }finally{((IDisposable)target).Dispose();win.Close();}
 }
}
