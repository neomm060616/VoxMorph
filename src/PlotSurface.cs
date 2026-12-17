using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

partial class MainWindow {
 [DllImport(dll)] static extern IntPtr plotOpen(IntPtr hwnd,int width,int height,[Out]uint[] info,out IntPtr surface);
 [DllImport(dll)] static extern int plotDraw(IntPtr device,float[] xy,int count,uint[] colors);
 [DllImport(dll)] static extern int plotPixels(IntPtr device,uint rgb);
 [DllImport(dll)] static extern void plotClose(IntPtr device);
 sealed class PlotSurface : IDisposable {
  readonly Image view;
  readonly Polyline left,right;
  readonly float[] xy=new float[4100];
  readonly uint[] palette;
  readonly uint[] info=new uint[4];
  D3DImage image;
  IntPtr device;
  int width,height,misses;
  PointCollection last;
  string screen;
  internal bool disabled;
  internal string status="WPF";
  internal long submissions,generation;
  internal PlotSurface(Image overlay,Polyline a,Polyline b,uint[] colors){
   view=overlay;left=a;right=b;palette=colors;
  }
  internal int Count(uint color){return plotPixels(device,color);}
  public void Dispose(){
   view.Source=null;view.Visibility=Visibility.Hidden;
   left.Visibility=right.Visibility=Visibility.Visible;
   if(image!=null){
    try{
     image.Lock();
     try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}
     finally{image.Unlock();}
    }catch(InvalidOperationException){}
    image=null;
   }
   if(device!=IntPtr.Zero){plotClose(device);device=IntPtr.Zero;}
   last=null;status="WPF";
  }
  void Fail(string reason){Dispose();disabled=true;status="WPF · "+reason;}
  internal void Show(PointCollection a,PointCollection b,bool software){
   if(a==null||b==null){
    if(device!=IntPtr.Zero)Dispose();
    if(left.Points.Count!=0){left.Points=new PointCollection();right.Points=new PointCollection();}
    return;
   }
   if(software||a.Count<2){if(device!=IntPtr.Zero)Dispose();}
   else if(!disabled){
    try{
     var window=Window.GetWindow(view);
     if(window==null||window.WindowState==WindowState.Minimized)return;
     var handle=new WindowInteropHelper(window).Handle;
     var monitor=System.Windows.Forms.Screen.FromHandle(handle).DeviceName;
     var tl=view.PointToScreen(new Point(0,0));var br=view.PointToScreen(new Point(480,210));
     int w=(int)Math.Round(Math.Abs(br.X-tl.X)),h=(int)Math.Round(Math.Abs(br.Y-tl.Y));
     if(w<2||h<2)return;
     if(w!=width||h!=height||screen!=monitor)Dispose();
     if(device==IntPtr.Zero){
      IntPtr surface;
      device=plotOpen(handle,w,h,info,out surface);
      if(device==IntPtr.Zero)throw new InvalidOperationException("HAL");
      generation++;width=w;height=h;screen=monitor;
      image=new D3DImage();
      image.Lock();
      try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,surface);}
      finally{image.Unlock();}
     }
     if(!image.IsFrontBufferAvailable)throw new InvalidOperationException("front");
     if(last==a)return;
     int n=a.Count;
     if(n!=b.Count||n>1025)throw new InvalidOperationException("size");
     for(int i=0;i<n;i++){
      xy[i*2]=(float)a[i].X;xy[i*2+1]=(float)a[i].Y;
      xy[(i+n)*2]=(float)b[i].X;xy[(i+n)*2+1]=(float)b[i].Y;
     }
     if(!image.TryLock(new Duration(TimeSpan.Zero))){
      if(++misses>=3)throw new InvalidOperationException("busy");
      return;
     }
     misses=0;
     try{
      if(plotDraw(device,xy,n,palette)==0)throw new InvalidOperationException("draw");
      image.AddDirtyRect(new Int32Rect(0,0,width,height));
     }finally{image.Unlock();}
     last=a;submissions++;
     view.Source=image;view.Visibility=Visibility.Visible;
     left.Visibility=right.Visibility=Visibility.Hidden;
     status="D3D9Ex HAL #"+info[0]+" · "+width+"×"+height+" / "+info[3]+" Hz";
     return;
    }catch(Exception ex){Fail(ex is InvalidOperationException&&ex.Message.Length<12?ex.Message:ex.GetType().Name);}
   }
   if(left.Points!=a||right.Points!=b){left.Points=a;right.Points=b;}
  }
 }
 PlotSurface plot;
 bool softwarePlot;
 uint plotColor(string key){
  var c=((SolidColorBrush)color(key)).Color;
  return 0xff000000u|((uint)c.R<<16)|((uint)c.G<<8)|c.B;
 }
 void detachPlot(){if(plot!=null){plot.Dispose();plot=null;}}
}
