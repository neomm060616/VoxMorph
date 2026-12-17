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
 int shownHome;
 readonly Guid session084=Guid.NewGuid();
 long stream084;
 static readonly System.Collections.Generic.Dictionary<string,string> viewPhases=new System.Collections.Generic.Dictionary<string,string>{
  {"workspace.visual-desk","A1"},{"view.eq","A2"},{"view.shape","A2"},{"view.nodes","A3"},{"view.match","A4"},{"view.multitrack","B1"}
 };
 bool navigate084(string id){
  string phase;
  if(!viewPhases.TryGetValue(id,out phase)){error="未知工作区视图";return false;}
  if(id=="workspace.visual-desk"){openVisual();return true;}
  error=id+" 尚未接入 · "+phase;return false;
 }
 bool allowNavigation(){
  if(clipBusy||takeButton!=null){error="请先结束当前试录或文件任务";return false;}
  if(page==7&&!saveProject())return false;
  return true;
 }
 void home084(int value){
  if(value<0||value>2||!allowNavigation())return;
  shownHome=value;leavePreview();page=value==0?0:8;render();
 }
 F landing084(){
  var panel=stack(row("* 12 * 12 *",btn(homeNames[0],()=>home084(0)),null,
   btn(homeNames[1],()=>home084(1),shownHome==1?"selected":""),null,
   btn(homeNames[2],()=>home084(2),shownHome==2?"selected":"")),gap(24),
   box(stack(T(kind,25,"primary",true),gap(8),T(refMode?conf.refName:aiMode?conf.aiName:conf.selected,28,"ink",true),
    gap(12),T(routeText(),15,"sub"),line(),
    row("* 10 * 10 *",btn(running?"停止变声":needScan?"重新检测":"开始变声",toggle,"main"),null,
     btn("设备与路由",()=>go(1)),null,btn("可视化工作区",openVisual,"accent"))),"card",27));
  if(shownHome==2){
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
  panel.Children.Add(gap(16));
  panel.Children.Add(btn(shownHome==conf.startPage?"当前为默认首页":"将此布局设为默认",delegate{conf.startPage=shownHome;save();render();}));
  return panel;
 }
 F preferences084(){
  int a=conf.startPage,b=conf.controlStyle;
  if(a<0||a>=homeNames.Length)a=conf.startPage=0;
  if(b<0||b>=styles084.Length)b=conf.controlStyle=0;
  return box(stack(title("工作环境"),gap(),languagePanel(),gap(),
   row("* 5 * 5 *",btn("编辑主题",editSkin),null,btn("导入主题",loadSkin),null,btn("导出主题",exportSkin)),gap(),
   row("122 *",T("默认首页"),combo(homeNames,homeNames[a],s=>{conf.startPage=Array.IndexOf(homeNames,s);save();})),
   gap(),row("122 *",T("调参控件"),combo(styles084,styles084[b],s=>{conf.controlStyle=Array.IndexOf(styles084,s);save();render();if(visual!=null)refreshPanels();}))));
 }
 static double quantize084(Slider s,double value){
  if(double.IsNaN(value)||double.IsInfinity(value)||s.SmallChange<=0)return s.Value;
  decimal step=(decimal)s.SmallChange;
  double result=(double)(Math.Round((decimal)value/step,MidpointRounding.AwayFromZero)*step);
  return Math.Max(s.Minimum,Math.Min(s.Maximum,result));
 }
 void change084(Slider s,double delta){s.Value=quantize084(s,s.Value+delta);}
 static bool number084(string text,Slider s){
  const System.Globalization.NumberStyles style=System.Globalization.NumberStyles.AllowDecimalPoint|System.Globalization.NumberStyles.AllowLeadingSign;
  double x;text=(text??"").Trim();
  if(!double.TryParse(text,style,System.Globalization.CultureInfo.CurrentCulture,out x)&&
     !double.TryParse(text,style,System.Globalization.CultureInfo.InvariantCulture,out x))return false;
  if(double.IsNaN(x)||double.IsInfinity(x)||x<s.Minimum||x>s.Maximum)return false;
  s.Value=quantize084(s,x);return true;
 }
 void bindNumber084(TextBox t,Slider s,string format,string label){
  System.Windows.Automation.AutomationProperties.SetName(t,local084(label));
  Action sync=()=>t.Text=s.Value.ToString(format);
  Action commit=()=>{number084(t.Text,s);sync();};
  t.LostKeyboardFocus+=delegate{commit();};
  t.TextChanged+=delegate{t.Foreground=color(t.Text==s.Value.ToString(format)?"ink":"bad");};
  t.PreviewKeyDown+=(o,e)=>{
   if(e.Key==Key.Escape)sync();
   else if(e.Key==Key.Enter)commit();
   else if(e.Key==Key.Up||e.Key==Key.Down){commit();change084(s,e.Key==Key.Up?s.SmallChange:-s.SmallChange);}
   else return;
   e.Handled=true;
  };
  s.ValueChanged+=delegate{sync();};sync();
 }
 F styleInput084(Slider s,string caption,double reset){
  F input=conf.controlStyle==1?rotary084(s):conf.controlStyle==2?step084(s):s;
  System.Windows.Automation.AutomationProperties.SetName(input,local084(caption));
  input.PreviewMouseLeftButtonDown+=(o,e)=>{if(e.ClickCount==2&&input!=s&&conf.controlStyle==1){s.Value=reset;e.Handled=true;}};
  input.PreviewKeyDown+=(o,e)=>{
   if(e.Key==Key.Home)s.Value=s.Minimum;
   else if(e.Key==Key.End)s.Value=s.Maximum;
   else if(e.Key==Key.PageUp||e.Key==Key.PageDown)change084(s,e.Key==Key.PageUp?s.LargeChange:-s.LargeChange);
   else if(e.Key==Key.Up||e.Key==Key.Right||e.Key==Key.Down||e.Key==Key.Left)
    change084(s,e.Key==Key.Up||e.Key==Key.Right?s.SmallChange:-s.SmallChange);
   else return;
   e.Handled=true;
  };
  input.PreviewMouseWheel+=(o,e)=>{
   if(!input.IsKeyboardFocusWithin||e.Delta==0)return;
   change084(s,e.Delta>0?s.SmallChange:-s.SmallChange);e.Handled=true;
  };
  return input;
 }
 F step084(Slider s){
  var less=btn("−",()=>change084(s,-s.SmallChange));
  var more=btn("+",()=>change084(s,s.SmallChange));
  foreach(var button in new[]{less,more}){button.Padding=new Thickness(0);button.MinHeight=28;}
  return row("* 4 *",less,null,more);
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

  return knob;
 }
}
