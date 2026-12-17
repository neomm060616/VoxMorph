using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using F=System.Windows.FrameworkElement;
using FilePath=System.IO.Path;

partial class MainWindow {
 public class Placement {
  public double x,y,w,h;
  public bool floating,hidden;
  public double left,top,fw,fh;
  public string screen="";
 }
 public class DeskPlan {
  public Placement main=new Placement{fw=1220,fh=810,left=40,top=40};
  public Placement compact=new Placement{fw=1220,fh=640,left=40,top=40};
  public Placement[] parts;
  public bool simple;
 }
 readonly string[] paneNames={"双路示波","后级均衡 · dB","动态处理","历史与快照","通道电平","引擎与路由"};
 readonly Window[] floats=new Window[6];
 readonly ContentControl[] bodies=new ContentControl[6];
 readonly float[] levels084=new float[8];
 readonly TextBlock[] meterText=new TextBlock[4];
 readonly ProgressBar[] meterLine=new ProgressBar[4];
 readonly DispatcherTimer deskTimer=new DispatcherTimer();
 Window visual;
 DeskPlan deskPlan;
 Canvas surface;
 TextBlock deskStatus,route084,scopeCaption;
 Polyline input084,output084;
 bool rebuilding,frozen,layoutDirty,frequencyView;
 // Short-block Hann spectrum. Bins 1..Nyquist are uniformly spaced in Hz.
 static PointCollection trace084(float[] samples,int offset,int n,bool frequency,int channelIndex){
  var pts=new PointCollection(n);
  if(frequency&&n>=8){
   var data=new double[n];double total=0;
   for(int j=0;j<n;j++){
    double w=.5-.5*Math.Cos(2*Math.PI*j/(n-1));
    total+=w;data[j]=samples[offset+j]*w;
   }
   for(int k=1;k<=n/2;k++){
    double angle=2*Math.PI*k/n,c=Math.Cos(angle),s=Math.Sin(angle);
    double a=1,b=0,re=0,im=0;
    for(int i=0;i<n;i++){
     re+=a*data[i];im+=b*data[i];
     double next=a*c-b*s;b=a*s+b*c;a=next;
    }
    double mag=Math.Sqrt(re*re+im*im)*(k*2==n?1:2)/total;
    double db=20*Math.Log10(Math.Max(.0001,mag));
    pts.Add(new Point(960.0*k/n,fit084(-db,0,80)*2.6));
   }
  }else for(int i=0;i<n;i++)pts.Add(new Point(480.0*i/n,52+105*channelIndex-49*samples[offset+i]));
  return pts;
 }
 int z084;
 string layoutPath{get{return FilePath.Combine(home,"desk-layout.json");}}
 static DeskPlan newPlan(){
  var p=new DeskPlan{parts=new Placement[6]};
  for(int i=0;i<6;i++)p.parts[i]=new Placement{x=12+i%3*386,y=12+i/3*330,w=374,h=318,fw=440,fh=390};
  return p;
 }
 static double fit084(double v,double low,double high){
  return double.IsNaN(v)||double.IsInfinity(v)?low:Math.Max(low,Math.Min(v,high));
 }
 void loadPlan(){
  deskPlan=newPlan();
  if(!File.Exists(layoutPath))return;
  try{
   var saved=json.Deserialize<DeskPlan>(File.ReadAllText(layoutPath));
   if(saved.main==null||saved.compact==null||saved.parts.Length!=6||saved.parts.Any(p=>p==null))throw new InvalidDataException();
   deskPlan=saved;
   foreach(var p in deskPlan.parts){p.x=fit084(p.x,0,4096);p.y=fit084(p.y,0,4096);p.w=fit084(p.w,320,2200);p.h=fit084(p.h,145,1600);}
  }catch{backupDesk(layoutPath);}
 }
 static Rect clamp084(Rect work,double x,double y,double w,double h){
  w=fit084(w,Math.Min(340,work.Width),work.Width);h=fit084(h,Math.Min(190,work.Height),work.Height);
  return new Rect(fit084(x,work.Left,work.Right-w),fit084(y,work.Top,work.Bottom-h),w,h);
 }
 Placement currentDesk084{get{return deskPlan.simple?deskPlan.compact:deskPlan.main;}}
 [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(System.Drawing.Point point,uint flags);
 [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int mode,out uint x,out uint y);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int w,int h,uint flags);
 double screenScale084(Forms.Screen monitor){
  uint x,y;
  try{
   if(GetDpiForMonitor(MonitorFromPoint(monitor.Bounds.Location,2),0,out x,out y)==0&&x>=48)return x/96.0;
  }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
  var src=PresentationSource.FromVisual(this);
  return src==null?1:src.CompositionTarget.TransformToDevice.M11;
 }
 static Rect resolveDesk084(Placement p,Rect pixels,double scale,bool main){
  var area=new Rect(0,0,pixels.Width/scale,pixels.Height/scale);
  var r=clamp084(area,p.left,p.top,Math.Max(main?660:340,p.fw),Math.Max(main?420:190,p.fh));
  return new Rect(pixels.X+Math.Round(r.X*scale),pixels.Y+Math.Round(r.Y*scale),Math.Floor(r.Width*scale),Math.Floor(r.Height*scale));
 }
 // Keep the monitor origin in physical pixels. Only offsets and dimensions are DIPs.
 void place084(Window win,Placement p){
  var target=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==p.screen)??Forms.Screen.PrimaryScreen;
  if(target==null)return;
  var a=target.WorkingArea;
  double scale=screenScale084(target);
  bool main=p==currentDesk084;
  Rect r=resolveDesk084(p,new Rect(a.X,a.Y,a.Width,a.Height),scale,main);
  win.MinWidth=Math.Min(main?660:320,r.Width/scale);win.MinHeight=Math.Min(main?420:160,r.Height/scale);
  var handle=new System.Windows.Interop.WindowInteropHelper(win).Handle;
  if(handle!=IntPtr.Zero&&win.WindowState==WindowState.Normal&&
     SetWindowPos(handle,IntPtr.Zero,(int)r.X,(int)r.Y,(int)r.Width,(int)r.Height,0x14))return;
  win.WindowStartupLocation=WindowStartupLocation.Manual;
  win.Left=r.X/scale;win.Top=r.Y/scale;win.Width=r.Width/scale;win.Height=r.Height/scale;
 }
 void capture084(Window win,Placement p,bool explicitSave=false){
  if(win==null||!win.IsLoaded||win.WindowState!=WindowState.Normal)return;
  Bounds084 r;
  if(!GetWindowRect(new System.Windows.Interop.WindowInteropHelper(win).Handle,out r))return;
  var screens=Forms.Screen.AllScreens;
  var original=screens.FirstOrDefault(s=>s.DeviceName==p.screen);
  if(!explicitSave&&!String.IsNullOrEmpty(p.screen)){
   if(original==null)return;
   var work=original.WorkingArea;double k=screenScale084(original);
   if(p.left<0||p.top<0||(p.left+p.fw)*k>work.Width+.5||(p.top+p.fh)*k>work.Height+.5)return;
  }
  var box=System.Drawing.Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
  var display=Forms.Screen.FromRectangle(box);
  if(display==null||!display.WorkingArea.IntersectsWith(box))return;
  var a=display.WorkingArea;double scale=screenScale084(display);
  var bounded=clamp084(new Rect(0,0,a.Width/scale,a.Height/scale),(r.left-a.X)/scale,(r.top-a.Y)/scale,box.Width/scale,box.Height/scale);
  p.screen=display.DeviceName;p.left=bounded.X;p.top=bounded.Y;p.fw=bounded.Width;p.fh=bounded.Height;
 }
 void savePlan(){storeLayout084(false);}
 void storeLayout084(bool explicitSave){
  capture084(visual,currentDesk084,explicitSave);
  for(int i=0;i<6;i++)capture084(floats[i],deskPlan.parts[i],explicitSave);
  deskWrite(layoutPath,deskPlan);layoutDirty=false;
 }
 void display084(object sender,EventArgs e){
  Dispatcher.BeginInvoke(new Action(delegate{
   if(visual==null)return;
   place084(visual,currentDesk084);
   for(int i=0;i<6;i++)if(floats[i]!=null)place084(floats[i],deskPlan.parts[i]);
  }));
 }
 Window window084(string caption,Window parent,Placement pos){
  var win=new Window{Owner=parent,Title=caption,Resources=Resources,Background=Background,Foreground=color("ink"),MinWidth=320,MinHeight=160,FontFamily=FontFamily};
  place084(win,pos);
  win.SourceInitialized+=delegate{place084(win,pos);};
  win.LocationChanged+=delegate{layoutDirty=true;};win.SizeChanged+=delegate{layoutDirty=true;};
  win.PreviewKeyDown+=(o,e)=>{
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.F12){workspaceKeys(o,e);return;}
   if(Keyboard.FocusedElement is TextBox)return;
   if(e.Key==Key.Z||e.Key==Key.Y){stepDesk(e.Key==Key.Y);e.Handled=true;}
  };
  return win;
 }
 void openVisual(){
  if(visual!=null){visual.WindowState=WindowState.Normal;visual.Activate();return;}
  loadPlan();observeDesk();if(memory==null)openMemory();if(lastEdit==-2)rememberDesk();
  visual=window084("VoxMorph   /   "+local084("可视化工作区"),this,currentDesk084);

  visual.Closing+=(sender,e)=>{
   if(previewOnly&&!draft.SequenceEqual(liveBaseline)&&MessageBox.Show(visual,"关闭会放弃未应用的耳返草稿，已保存快照不受影响。继续？","结束试听",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
   if(takeButton!=null){finishTake(false);error="工作区关闭，已取消试录";}
   deskTimer.Stop();deskTimer.Tick-=tickDesk;
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=display084;
   savePlan();observeDesk();restoreStacks();rememberDesk();stopAnalysis();shownPlot=null;frozen=false;
   if((page==3||page==0||page==5)&&takeButton==null&&!clipBusy)render();
   clearFloats();visual=null;
  };
  visual.Show();rebuildDesk();tickDesk(null,EventArgs.Empty);
  Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=display084;
  deskTimer.Interval=TimeSpan.FromMilliseconds(stage084==0?50:stage084==1?100:200);deskTimer.Tick+=tickDesk;deskTimer.Start();
 }
 void clearFloats(){
  detachPlot();
  rebuilding=true;
  for(int i=0;i<6;i++){if(floats[i]!=null)floats[i].Close();floats[i]=null;bodies[i]=null;}
  rebuilding=false;
 }
 void refreshPanels(){
  for(int i=0;i<6;i++)if(bodies[i]!=null)bodies[i].Content=deskPanel(i);
 }
 void arrangeDesk(Action changeLayout){
  savePlan();var previous=currentDesk084;changeLayout();if(previous!=currentDesk084)place084(visual,currentDesk084);rebuildDesk();savePlan();
 }
 void rebuildDesk(){
  clearFloats();
  surface=new Canvas{Width=1180,Height=676,Background=color("side")};
  deskStatus=T("",14,"primary",true);
  var top=new WrapPanel();
  Action<Button> add=b=>{b.Margin=new Thickness(3);top.Children.Add(b);};
  add(btn(deskPlan.simple?"专业布局":"简洁布局",()=>arrangeDesk(()=>deskPlan.simple=!deskPlan.simple),"selected"));
  if(!deskPlan.simple)add(btn("重排",()=>arrangeDesk(()=>{deskPlan.parts=newPlan().parts;})));
  add(btn("保存布局",()=>storeLayout084(true)));
  add(btn("仅耳返",()=>{if(!previewOnly)setDryDesk(false);},"accent"));
  add(btn("应用到实时",()=>{if(previewOnly)setDryDesk(true);},"main"));
  add(btn("放弃试听",()=>{if(previewOnly)setDryDesk(false);}));
  add(btn("外发急停",()=>emergencyAction(false)));
  var root=new DockPanel();
  var head=box(stack(top,gap(5),deskStatus),"card",10);
  DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
  root.Children.Add(new ScrollViewer{Content=surface,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  visual.Content=root;
  for(int i=0;i<6;i++){
   int id=i;var p=deskPlan.parts[i];
   if(deskPlan.simple&&i!=0&&i!=1&&i!=4)continue;
   if(!deskPlan.simple&&p.hidden){add(btn("+ "+paneNames[i],()=>arrangeDesk(()=>p.hidden=false)));continue;}
   bodies[i]=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=deskPanel(i)};
   var body=new ScrollViewer{Content=bodies[i],VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   if(!deskPlan.simple&&p.floating){
    var win=window084(local084(paneNames[i])+"   /   "+local084("关闭返回工作区"),visual,p);
    floats[i]=win;win.Content=box(body);
    win.Closing+=delegate{if(!rebuilding)capture084(win,p);};
    win.Closed+=delegate{
     if(rebuilding||visual==null)return;
     floats[id]=null;p.floating=false;
     Dispatcher.BeginInvoke(new Action(delegate{if(visual!=null)arrangeDesk(delegate{});}));
    };
    if(visual.IsVisible)win.Show();
    continue;
   }
   var drag=new Thumb{Cursor=Cursors.SizeAll,Opacity=0};
   var label=new Grid();label.Children.Add(T("⠿   "+local084(paneNames[i]),16,"ink",true));label.Children.Add(drag);
   F header=deskPlan.simple?(F)T(paneNames[i],16,"primary",true):row("* 65 5 43",label,btn("浮出",()=>arrangeDesk(delegate{
    p.floating=true;if(p.screen==""){p.screen=deskPlan.main.screen;p.left=deskPlan.main.left+45;p.top=deskPlan.main.top+60;}
   })),null,btn("−",()=>arrangeDesk(()=>p.hidden=true)));
   var area=new DockPanel();DockPanel.SetDock(header,Dock.Top);area.Children.Add(header);area.Children.Add(body);
   var resize=new Thumb{Cursor=Cursors.SizeNWSE,Width=15,Height=15,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Background=color("primary")};
   var pane=new Grid();pane.Children.Add(box(area,"card",12));if(!deskPlan.simple)pane.Children.Add(resize);
   surface.Children.Add(pane);
   Action move=delegate{
    pane.Width=deskPlan.simple?374:p.w;pane.Height=deskPlan.simple?338:p.h;
    double x=deskPlan.simple?12+(id==4?2:id)*386:p.x,y=deskPlan.simple?12:p.y;
    Canvas.SetLeft(pane,x);Canvas.SetTop(pane,y);
    surface.Width=Math.Max(surface.Width,x+pane.Width+12);surface.Height=Math.Max(surface.Height,y+pane.Height+12);
   };
   move();pane.PreviewMouseDown+=delegate{Panel.SetZIndex(pane,++z084);};
   drag.DragDelta+=(o,e)=>{p.x=fit084(p.x+e.HorizontalChange,0,4096);p.y=fit084(p.y+e.VerticalChange,0,4096);move();};
   resize.DragDelta+=(o,e)=>{p.w=fit084(p.w+e.HorizontalChange,320,2200);p.h=fit084(p.h+e.VerticalChange,145,1600);move();};
   drag.DragCompleted+=delegate{
    foreach(var q in deskPlan.parts.Where(q=>q!=p&&!q.hidden&&!q.floating)){
     if(Math.Abs(p.x-q.x)<10)p.x=q.x;
     if(Math.Abs(p.y-q.y)<10)p.y=q.y;
     if(Math.Abs(p.x-q.x-q.w-12)<10)p.x=q.x+q.w+12;
     if(Math.Abs(p.y-q.y-q.h-12)<10)p.y=q.y+q.h+12;
    }
    move();savePlan();
   };
   resize.DragCompleted+=delegate{savePlan();};
  }
 }
 F deskPanel(int id){
  if(id==0){
   input084=new Polyline{Stroke=color("primary"),StrokeThickness=1.5};
   output084=new Polyline{Stroke=color("ok"),StrokeThickness=1.5};
   var graph=new Canvas{Width=480,Height=210,Background=color("field"),ClipToBounds=true};
   for(int j=1;j<8;j++)graph.Children.Add(new Line{X1=0,X2=480,Y1=j*26,Y2=j*26,Stroke=color("line")});
   graph.Children.Add(input084);graph.Children.Add(output084);
   detachPlot();
   var overlay=new Image{Width=480,Height=210,Stretch=Stretch.Fill,Visibility=Visibility.Hidden,IsHitTestVisible=false};
   graph.Children.Add(overlay);
   plot=new PlotSurface(overlay,input084,output084,new[]{plotColor("field"),plotColor("line"),plotColor("primary"),plotColor("ok")});
   var freeze=btn(frozen?"继续":"冻结",null);freeze.IsEnabled=true;
   freeze.Click+=delegate{frozen=!frozen;freeze.Content=local084(frozen?"继续":"冻结");};
   var mode=btn(frequencyView?"波形":"频谱",delegate{frequencyView=!frequencyView;frozen=false;bodies[0].Content=deskPanel(0);});
   scopeCaption=T("",12,"sub");
   var backend=btn(softwarePlot?"启用 GPU":"软件绘图",null);backend.IsEnabled=true;
   backend.Click+=delegate{
    softwarePlot=!softwarePlot;plot.disabled=false;plot.status="WPF";
    backend.Content=local084(softwarePlot?"启用 GPU":"软件绘图");
    tickDesk(null,EventArgs.Empty);
   };
   return stack(gap(),row("* * 68 4 68",T("输入",14,"primary"),T("变声后",14,"ok"),mode,null,freeze),gap(),new Viewbox{Stretch=Stretch.Fill,Height=155,Child=graph},row("* 96",scopeCaption,backend));
  }
  if(id==1)return stack(gap(),postControl(0,"增益"),gap(),postControl(1,"均衡器"),gap(),postControl(2,"低频"),gap(),postControl(3,"中频"),gap(),postControl(4,"高频"));
  if(id==2)return stack(gap(),row("* 4 * 4 *",postControl(5,"门"),null,postControl(7,"压缩"),null,postControl(10,"限幅")),gap(),postControl(6,"门限 dB"),gap(),postControl(8,"阈值 dB"),gap(),postControl(9,"压缩比"),gap(),postControl(11,"上限 dB"));
  if(id==3)return historyPanel();
  if(id==4){
   var list=stack();
   for(int j=0;j<4;j++){
    meterText[j]=T("",13);meterLine[j]=new ProgressBar{Maximum=1,Height=7,Foreground=color("ok"),Background=color("line")};
    list.Children.Add(gap(14));list.Children.Add(meterText[j]);list.Children.Add(gap(6));list.Children.Add(meterLine[j]);
   }
   return list;
  }
  route084=T("",14,"sub");route084.TextWrapping=TextWrapping.Wrap;
  return stack(gap(),route084,gap(),engineHistoryPanel(),line(),btn("变声参数",()=>{navigateSection084(3,0);Activate();}),gap(),btn("混音与送麦",()=>{navigateSection084(3,1);Activate();}),gap(),btn("参考音色",()=>{navigateSection084(3,2);Activate();}),gap(),btn("配音工程",()=>{go(7);Activate();}));
 }
 void observeDesk(){
  if(memory==null||clipBusy||!logged)return;
  if(!sameContext()){
   restoreStacks();rememberDesk();openMemory();if(visual!=null)refreshPanels();notice084("引擎或模型变化，已切换历史");
  }else if(!postFrame().SequenceEqual(liveBaseline)){
   bool conflict=previewOnly;
   restoreStacks();
   if(lastEdit!=-2)appendFrame(memory.undo,liveBaseline);
   memory.redo.Clear();draft=postFrame();liveBaseline=postFrame();
   lastEdit=-2;changedAt=DateTime.UtcNow;
   if(conflict)notice084("外部修改了基线，已放弃试听草稿");
  }
  if(lastEdit==-2&&Mouse.LeftButton!=MouseButtonState.Pressed&&(DateTime.UtcNow-changedAt).TotalMilliseconds>350){
   rememberDesk();if(visual!=null)refreshPanels();
  }
 }
 void tickDesk(object sender,EventArgs e){
  if(visual==null)return;
  if(layoutDirty&&Mouse.LeftButton!=MouseButtonState.Pressed)savePlan();
  if(visual.Background!=Background){
   visual.Background=Background;
   savePlan();rebuildDesk();
  }
  observeDesk();
  if(lastEdit>=0&&Mouse.LeftButton!=MouseButtonState.Pressed&&(DateTime.UtcNow-changedAt).TotalMilliseconds>450){
   rememberDesk();if(bodies[3]!=null)bodies[3].Content=historyPanel();
  }
  deskStatus.Text=kind+"    /    "+sessionText()+"    ·    "+(previewOnly?local084("仅耳返草稿")+(!running||!listening?local084("（请先开启变声和耳返）"):""):local084("实时参数"))+"    ·    "+local084(emergency?"外发急停":sendMuted?"发送关闭":"发送已启用")+"    /    Ctrl+Z、Ctrl+Y";
  if(DateTime.UtcNow<noticeUntil)deskStatus.Text=historyNotice;
  if(route084!=null)route084.Text=routeText()+" · 流 "+stream084;
  deskStatus.ToolTip="本机会话 "+session084.ToString("N")+" / "+stream084;
  var host=floats[0]??visual;
  updateAnalysis(bodies[0]!=null&&bodies[0].IsVisible&&host.WindowState!=WindowState.Minimized);
  if(running)scopeLevels(levels084);
  if(meterLine[0]==null)return;
  for(int i=0;i<4;i++){
   bool on=running&&(i!=2||!sendMuted&&routed)&&(i!=3||listening);
   float rms=on?levels084[2*i]:0,peak=on?levels084[2*i+1]:0;
   meterLine[i].Value=Math.Max(0,1+Math.Log10(Math.Max(.001,rms))/3);
   meterText[i].Text=local084(new[]{"麦克风","变声后","发送 B1","监听 A1"}[i])+"   "+(on?decibel(rms)+" dBFS   "+local084("峰")+" "+decibel(peak)+(peak>=1?" "+local084("削波"):""):"—");
   meterText[i].Foreground=color(peak>=1?"bad":"ink");
  }
 }
}

