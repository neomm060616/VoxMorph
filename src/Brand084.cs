using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class Brand084 {
 public static ImageSource Mark(){
  try{
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("brandicon")){
    if(s==null)return null;
    var d=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
    BitmapFrame best=null;
    foreach(var f in d.Frames)if(best==null||f.PixelWidth>best.PixelWidth)best=f;
    return best;
   }
 }catch{return null;}
 }
 public static FrameworkElement FallbackMark(double size){
  double scale=size/40.0;
  var root=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(7.8125*scale),Background=new SolidColorBrush(Color.FromRgb(16,37,67))};
  var canvas=new Canvas{Width=size,Height=size};
  double[][] bars={
   new double[]{4.53125,13.828125,3.28125,12.1875,0},
   new double[]{8.984375,10.3125,3.4375,19.21875,0},
   new double[]{13.671875,6.796875,3.28125,26.25,0},
   new double[]{18.203125,10.546875,3.4375,18.75,0},
   new double[]{22.890625,14.296875,3.28125,11.25,1},
   new double[]{27.421875,10.390625,3.4375,19.0625,1},
   new double[]{32.109375,6.484375,3.28125,26.875,1}
  };
  foreach(var b in bars){
   double w=b[2]*scale,h=b[3]*scale;
   var bar=new Border{Width=w,Height=h,CornerRadius=new CornerRadius(w/2),Background=new SolidColorBrush(b[4]<0.5?Color.FromRgb(84,232,205):Color.FromRgb(130,166,255))};
   Canvas.SetLeft(bar,b[0]*scale);Canvas.SetTop(bar,b[1]*scale);canvas.Children.Add(bar);
  }
  root.Child=canvas;return root;
 }
}

class StartupBrand:Window {
 public Action Skip;
 void RequestSkip(){
  if(Skip==null)return;
  Dispatcher.BeginInvoke(new Action(delegate{if(Skip!=null)Skip();}));
 }
 public StartupBrand(){
  Title="VoxMorph";FontFamily=new FontFamily("Microsoft YaHei UI");
  WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
  Width=440;Height=330;WindowStartupLocation=WindowStartupLocation.CenterScreen;ShowInTaskbar=false;Topmost=true;ShowActivated=true;
  var card=new Border{
   CornerRadius=new CornerRadius(26),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.FromArgb(52,255,255,255)),
   Background=new LinearGradientBrush(Color.FromRgb(10,23,53),Color.FromRgb(32,27,70),new Point(0,0),new Point(1,1))
  };
  var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
  var mark=Brand084.Mark();
  if(mark!=null){
   var image=new Image{Source=mark,Width=132,Height=132,Stretch=Stretch.Uniform};
   RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
   stack.Children.Add(image);
  }
  else stack.Children.Add(Brand084.FallbackMark(132));
  stack.Children.Add(new TextBlock{Text="VoxMorph",Foreground=Brushes.White,FontSize=31,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,0)});
  stack.Children.Add(new TextBlock{Text="VOICE  /  STUDIO",Foreground=new SolidColorBrush(Color.FromArgb(190,212,224,255)),FontSize=11,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(2,8,0,0)});
  stack.Children.Add(new TextBlock{Text="正在准备界面",Foreground=new SolidColorBrush(Color.FromArgb(170,210,222,255)),FontSize=13,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,26,0,0)});
  card.Child=stack;
  // Keep the layered startup window hit-testable while the card fades in.
  var root=new Grid{Background=new SolidColorBrush(Color.FromArgb(1,0,0,0))};
  root.Children.Add(card);
  var skip=new TextBlock{Text="跳过  Esc",Foreground=new SolidColorBrush(Color.FromArgb(180,230,238,255)),FontSize=12,
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,28,22),Cursor=Cursors.Hand};
  skip.MouseLeftButtonUp+=delegate{RequestSkip();};
  root.Children.Add(skip);
  Content=root;
  Loaded+=delegate{
   card.Opacity=0;
   if(SystemParameters.ClientAreaAnimation){
    var a=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(300)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
    card.BeginAnimation(OpacityProperty,a);
   }else card.Opacity=1;
   Focus();
  };
  MouseLeftButtonDown+=delegate{RequestSkip();};
  PreviewKeyDown+=delegate(object s,KeyEventArgs e){
   if(e.Key==Key.Escape||e.Key==Key.Enter||e.Key==Key.Space){e.Handled=true;RequestSkip();}
  };
 }
}
