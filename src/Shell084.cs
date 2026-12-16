using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;

partial class Config {
 public int startPage,controlStyle;
}
partial class MainWindow {
 readonly string[] homeNames={"经典工作台","极简","音色卡片"};
 readonly string[] styles084={"扁平滑杆","机械旋钮","精密步进"};
 void home084(int value){
  conf.startPage=value;save();go(value==0?0:8);
 }
 F landing084(){
  var panel=stack(row("* 12 * 12 *",btn(homeNames[0],()=>home084(0)),null,
   btn(homeNames[1],()=>home084(1),conf.startPage==1?"selected":""),null,
   btn(homeNames[2],()=>home084(2),conf.startPage==2?"selected":"")),gap(24),
   box(stack(T(kind,25,"primary",true),gap(8),T(refMode?conf.refName:aiMode?conf.aiName:conf.selected,28,"ink",true),
    gap(12),T(routeText(),15,"sub"),line(),
    row("* 10 * 10 *",btn(running?"停止变声":needScan?"重新检测":"开始变声",toggle,"main"),null,
     btn("设备与路由",()=>go(1)),null,btn("可视化工作区",openVisual,"accent"))),"card",27));
  if(conf.startPage==2){
   var cards=new WrapPanel();
   Action<string,string,Action> card=(name,type,select)=>{
    var b=btn(stack(T(type,13,"primary",true),gap(9),T(name,17,"ink",true)),select);
    b.Width=210;b.Height=96;b.Margin=new Thickness(0,0,10,10);
    b.IsEnabled=!clipBusy&&!rec&&!externalRvcActive;cards.Children.Add(b);
   };
   foreach(string item in defaults.Keys.Concat(conf.presets.Keys).Distinct()){
    string name=item;card(name,"DSP",delegate{selectEngine(false);if(!aiMode)choose(name);});
   }
   foreach(string item in conf.voices.Keys.Concat(new[]{"默认音色"}).Distinct()){
    string name=item;card(name,"RVC",delegate{selectEngine(true);if(isRvc)voice(name);});
   }
   foreach(string item in conf.refs.Keys){
    string name=item;card(name,"MeanVC2",delegate{selectEngine(true,true);if(refMode)selectReference(name);});
   }
   panel.Children.Add(gap(18));panel.Children.Add(T("切换引擎将停止当前音频，发送需重新确认",14,"sub"));
   panel.Children.Add(gap());panel.Children.Add(cards);
  }
  return panel;
 }
 F preferences084(){
  int a=conf.startPage,b=conf.controlStyle;
  if(a<0||a>=homeNames.Length)a=conf.startPage=0;
  if(b<0||b>=styles084.Length)b=conf.controlStyle=0;
  return box(stack(title("工作环境"),gap(),languagePanel(),gap(),
   row("* 5 * 5 *",btn("编辑主题",editSkin),null,btn("导入主题",loadSkin),null,btn("导出主题",exportSkin)),gap(),
   row("122 *",T("默认首页"),combo(homeNames,homeNames[a],s=>{conf.startPage=Array.IndexOf(homeNames,s);save();})),
   gap(),row("122 *",T("调参控件"),combo(styles084,styles084[b],s=>{conf.controlStyle=Array.IndexOf(styles084,s);save();render();}))));
 }
 void change084(Slider s,double delta){
  double n=Math.Round((s.Value+delta)/s.SmallChange)*s.SmallChange;
  s.Value=Math.Max(s.Minimum,Math.Min(s.Maximum,Math.Round(n,4)));
 }
 F step084(Slider s){
  return row("* 4 *",btn("−",()=>change084(s,-s.SmallChange)),null,btn("+",()=>change084(s,s.SmallChange)));
 }
 F rotary084(Slider s){
  var knob=new Grid{Width=40,Height=40,Focusable=true,Cursor=Cursors.SizeNS,ToolTip="上下拖动 · Shift 精调 · 方向键步进"};
  var turn=new RotateTransform();
  knob.Children.Add(new System.Windows.Shapes.Ellipse{Fill=color("tint"),Stroke=color("line"),StrokeThickness=2});
  knob.Children.Add(new System.Windows.Shapes.Line{X1=20,X2=20,Y1=4,Y2=15,Stroke=color("primary"),StrokeThickness=3,RenderTransform=turn});
  turn.CenterX=turn.CenterY=20;
  Action draw=()=>turn.Angle=-135+270*(s.Value-s.Minimum)/(s.Maximum-s.Minimum);
  s.ValueChanged+=delegate{draw();};draw();double y=0,start=0;
  knob.MouseLeftButtonDown+=(o,e)=>{knob.Focus();y=e.GetPosition(knob).Y;start=s.Value;knob.CaptureMouse();};
  knob.MouseMove+=(o,e)=>{
   if(!knob.IsMouseCaptured)return;
   double distance=(y-e.GetPosition(knob).Y)*(s.Maximum-s.Minimum)/(Keyboard.Modifiers==ModifierKeys.Shift?1400:140);
   change084(s,start+distance-s.Value);
  };
  knob.MouseLeftButtonUp+=delegate{knob.ReleaseMouseCapture();};
  knob.KeyDown+=(o,e)=>{
   if(e.Key==Key.Up||e.Key==Key.Down||e.Key==Key.Left||e.Key==Key.Right){
    change084(s,(e.Key==Key.Up||e.Key==Key.Right)?s.SmallChange:-s.SmallChange);e.Handled=true;}
  };
  return knob;
 }
}
