using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using F=System.Windows.FrameworkElement;
using V=System.Windows.VerticalAlignment;

partial class MainWindow {
 Action refreshBoard;
 int boardView,fxChannel;
 double stripOffset,channelY,masterY;
 DateTime cpuTime=DateTime.UtcNow;
 TimeSpan cpuUsed=TimeSpan.Zero;
 double cpuPercent=-1;
 readonly string[] monitorModes={"按路由监听","只听原声","只听变声"};
 Button miniButton(string caption,Action click,bool active=false){
  var b=btn(caption,click,active?"selected":"");
  b.FontSize=14;b.MinHeight=30;b.Padding=new Thickness(6,4,6,4);
  return b;
 }
 F meterBar(int id,List<Action> refresh){
  bool mono=id==0||id>=5&&board.mono[id];
  if(!stereoAvailable||mono)return stack(level086(id,refresh,-1,stereoAvailable?"单声道":"合并"),id<5?gap(18):null);
  return stack(level086(id,refresh,0,"L"),gap(2),level086(id,refresh,1,"R"));
 }
 F level086(int id,List<Action> refresh,int side,string tag){
  var g=new Grid{Height=7,Background=color("line"),ClipToBounds=true};
  var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
  foreach(var entry in new[]{new{p=0d,c="#19B888"},new{p=.76,c="#19B888"},new{p=.761,c="#F0AE3D"},new{p=.937,c="#F0AE3D"},new{p=.938,c="#E2525D"},new{p=1d,c="#E2525D"}})
   gradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(entry.c),entry.p));
  g.Children.Add(new Border{Background=gradient});
  var cover=new Border{Background=color("line"),HorizontalAlignment=HorizontalAlignment.Right};
  var hold=new Border{Width=2,HorizontalAlignment=HorizontalAlignment.Left,Background=color("ink")};
  g.Children.Add(cover);g.Children.Add(hold);
  var text=T("",12,"sub");float peak=0;DateTime until=DateTime.MinValue,clipped=until;
  refresh.Add(()=>{
   var now=DateTime.UtcNow;
   var data=side<0?boardMeters:stereo086;int off=side<0?2*id:4*id+2*side;
   float rms=running?(float)data[off]:0,v=running?(float)data[off+1]:0;
   if(!running){peak=0;until=clipped=DateTime.MinValue;}
   if(v>=peak||now>until){peak=v;until=now.AddMilliseconds(950);}
   if(v>=.99999f)clipped=now.AddSeconds(2);
   Func<float,double> width=x=>g.ActualWidth*Math.Min(1,Math.Max(0,1+Math.Log10(Math.Max(.001f,x))/3));
   cover.Width=Math.Max(0,g.ActualWidth-width(rms));hold.Margin=new Thickness(Math.Max(0,width(peak)-2),0,0,0);
   hold.Visibility=peak>0?Visibility.Visible:Visibility.Hidden;
   text.Text=now<clipped?"削波":decibel(peak)+" dBFS";
   text.ToolTip=tag+"   RMS "+decibel(rms)+" dBFS    峰值 "+decibel(peak)+" dBFS";
   text.Foreground=color(now<clipped?"bad":"sub");
  });
  return row(side<0?"42 * 5 76":"15 * 5 76",T(tag,12,"sub"),g,null,text);
 }
 // Stock vertical Slider template retains keyboard input and a real dB scale.
 F stripFader(float valDb,Action<float> assign,bool bus=false){
  var s=new Slider{Minimum=-60,Maximum=12,Value=valDb,SmallChange=.1,LargeChange=1,IsMoveToPointEnabled=true,TickFrequency=.1,IsSnapToTickEnabled=true,Style=null};
  var n=editBox(valDb.ToString("0.0"),7);n.FontSize=18;n.FontWeight=FontWeights.SemiBold;n.Height=32;n.Padding=new Thickness(2,0,2,0);n.HorizontalContentAlignment=HorizontalAlignment.Center;
  bindNumber084(n,s,"0.0","增益 dB");
  s.ValueChanged+=delegate{assign((float)s.Value);};
  var input=styleInput084(s,"增益",0);
  s.MouseDoubleClick+=delegate{s.Value=0;};
  s.ToolTip="−60 到 +12 dB，双击归零";
  if(bus)return row("* 6 66 4 22",input,null,n,null,T("dB",12,"sub"));
  s.Orientation=Orientation.Vertical;s.Height=116;s.Width=35;
  var scale=new Canvas{Height=116,Width=40};
  foreach(int tick in new[]{12,0,-12,-24,-36,-48,-60}){
   var mark=T(tick>0?"+"+tick:tick.ToString(),12,tick==0?"primary":"sub");
   Canvas.SetTop(mark,(12-tick)*100/72.0);Canvas.SetLeft(mark,1);scale.Children.Add(mark);
  }
  var zero=miniButton("0 dB",()=>s.Value=0);zero.ToolTip="恢复 0 dB";
  return stack(input==s?row("* 38 42 *",null,s,scale,null):(F)new ContentControl{Height=116,Content=input,VerticalContentAlignment=V.Center,HorizontalContentAlignment=HorizontalAlignment.Stretch},gap(5),row("* 4 22 6 54",n,null,T("dB",12,"sub"),null,zero));
 }
 F devicePicker(IEnumerable<Device> list,string current,Action<string> select,bool empty=true){
  var items=list.ToList();
  if(empty)items.Insert(0,new Device{name="不使用",id="",index=-1});
  var picked=items.FirstOrDefault(d=>d.id==(current??""));
  if(picked==null){picked=new Device{name="设备缺失 · 请重选",index=-1,id=current};items.Add(picked);}
  var c=combo(items,picked,x=>{leavePreview();select(x.id);sync();error="";editRoute();});
  c.IsEnabled=!running&&!externalRvcActive;c.Height=33;c.ToolTip=running?"停止后可更换":picked.name;
  return c;
 }
 void pickTrack(int index){
  var choose=new Microsoft.Win32.OpenFileDialog{Title="选择本地音频",Filter="WAV / MP3 / FLAC|*.wav;*.mp3;*.flac"};
  var dir=bankDir(index==0?"伴奏":"音效");
  if(Directory.Exists(dir))choose.InitialDirectory=dir;
  if(choose.ShowDialog(this)!=true)return;
  if(!localFolder(Path.GetDirectoryName(choose.FileName))){error="请选择本机文件";return;}
  if(index==0)board.music=choose.FileName;else board.effect=choose.FileName;
  editRoute();
 }
 F sourceBox(int i,List<Action> actions){
  if(i==0)return devicePicker(inputs,mic==null?conf.current.mic:mic.id,id=>mic=byId(inputs,id),false);
  if(i==1){
   var engines=new[]{"低延迟 DSP","内置 RVC","参考音色","DSP Match"};
   var picker=combo(engines,engines[matchMode?3:refMode?2:aiMode?1:0],x=>{if(x==engines[3])open90();else selectEngine(x!=engines[0],x==engines[2]);});
   picker.Height=33;picker.IsEnabled=!running&&!externalRvcActive;return picker;
  }
  if(i==2){
   var sources=heads.Concat(publications);
   return devicePicker(sources,string.IsNullOrEmpty(board.virtualIn)?board.loop:board.virtualIn,id=>{
    bool virt=byId(publications,id)!=null;
    board.virtualIn=virt?id:"";board.loop=virt?"":id;if(board.names[2]=="系统声音"||board.names[2]=="虚拟输入")board.names[2]=channels[2];
   });
  }
  if(i==3&&!string.IsNullOrEmpty(board.aux))return devicePicker(inputs.Where(x=>x!=mic),board.aux,id=>{board.aux=id;if(id=="")board.names[3]="伴奏";});
  int index=i-3;string file=index==0?board.music:board.effect;
  var load=miniButton(string.IsNullOrEmpty(file)?"选文件":Path.GetFileName(file),()=>pickTrack(index));
  load.ToolTip=string.IsNullOrEmpty(file)?"播放本地 WAV、MP3 或 FLAC":file;
  load.Content=T((string)load.Content,14);
  var clear=miniButton("×",()=>{if(index==0)board.music="";else board.effect="";editRoute();});
  clear.ToolTip="移除文件";clear.IsEnabled=!string.IsNullOrEmpty(file);
  var source=row("* 4 30",load,null,clear);source.IsEnabled=!running&&!externalRvcActive;source.Height=33;
  return source;
 }
 F trackKeys(int i,List<Action> refresh){
  if(i==3&&!string.IsNullOrEmpty(board.aux))return T("硬件 2 · 仅监听",13,"sub");
  if(i<3)return T(i==0?"仅可直听 · 禁止直发":i==1?"单声道源 · "+kind:!string.IsNullOrEmpty(board.virtualIn)?"虚拟输入":string.IsNullOrEmpty(board.loop)?"未配置 · 选环回或虚拟端":"独立播放端环回",13,"sub");
  int id=i-3;
  var startKey=miniButton("播放",()=>transport(id,boardMeters[35+id]>=2?2:1,board.repeat&&id==0?1:0));
  var pause=miniButton("暂停",()=>transport(id,0,0));
  var extra=id==0?miniButton("循环",()=>{board.repeat=!board.repeat;if(running)transport(0,3,board.repeat?1:0);render();},board.repeat):miniButton("重播",()=>transport(id,2,0));
  refresh.Add(()=>{
   int v=(int)boardMeters[35+id];
   startKey.Content=v==4?"重试":v==2||v==5?(id==1?"播放中":"重播"):v==3?"再播":"播放";
   startKey.IsEnabled=running&&v>0&&!(id==1&&(v==2||v==5));pause.IsEnabled=running&&(v==2||v==5);
   if(id==1)extra.IsEnabled=running&&v>0;
  });
  return row("* 3 * 3 *",startKey,null,pause,null,extra);
 }
 readonly bool[] delayPad=new bool[5];
 F quickTone(){
  var pane=stack();
  for(int k=0;k<3;k++){
   int band=k;
   var slider=new Slider{Minimum=-12,Maximum=12,Value=board.tone[k],IsMoveToPointEnabled=true,Height=26,SmallChange=.1};
   var readout=T(slider.Value.ToString("+0.0;-0.0;0.0"),13,"primary",true);
   slider.ValueChanged+=delegate{board.tone[band]=(float)slider.Value;readout.Text=slider.Value.ToString("+0.0;-0.0;0.0");syncConsole();};
   slider.MouseDoubleClick+=delegate{slider.Value=0;};
   pane.Children.Add(row("32 * 4 42",T(new[]{"低","中","高"}[k],13),slider,null,readout));
  }
  return stack(T("三段均衡   /   dB",13,"sub"),pane);
 }
 F linkedVoice(int i,Button fx){
  var s=new Slider{Minimum=0,Maximum=10,SmallChange=.1,Value=board.enhance[i]};
  var knob=rotary084(s);System.Windows.Automation.AutomationProperties.SetName(knob,"人声增强");var value=T("",15,"primary",true);
  Action draw=()=>{value.Text=s.Value==0?"关":s.Value.ToString("0.0");
   fx.Content=s.Value>0?"联动":board.channels[i][5]>0?"效果开":"旁路";fx.IsEnabled=s.Value==0;};
  s.ValueChanged+=delegate{board.enhance[i]=(float)s.Value;draw();syncConsole();};
  knob.PreviewMouseLeftButtonDown+=(o,e)=>{if(e.ClickCount==2){s.Value=0;e.Handled=true;}};
  knob.KeyDown+=(o,e)=>{if(e.Key==Key.Up||e.Key==Key.Down){change084(s,e.Key==Key.Up?.1:-.1);e.Handled=true;}};
  knob.ToolTip="上下拖动 0–10，联动噪声门与压缩比，启用本通道效果。双击关闭并恢复手动值。";
  draw();return row("44 * 36",knob,T("人声增强",14),value);
 }
 F colorPad(float[] v,Button fx,int i){
  int y=delayPad[i]?15:13;
  float maxY=y==15?90:100;
  string effect=y==15?"延迟":"混响";
  var pad=new Canvas{Height=72,Width=158,Background=color("field"),Cursor=Cursors.Cross,ClipToBounds=true};
  var marker=new Border{Width=11,Height=11,CornerRadius=new CornerRadius(6),Background=color("primary"),BorderBrush=color("card"),BorderThickness=new Thickness(1)};
  var info=T("",12,"sub");info.TextWrapping=TextWrapping.Wrap;
  pad.Children.Add(new Border{Width=158,Height=1,Background=color("line"),Margin=new Thickness(0,36,0,0)});
  pad.Children.Add(new Border{Width=1,Height=72,Background=color("line"),Margin=new Thickness(79,0,0,0)});
  pad.Children.Add(marker);
  Action paint=()=>{
   Canvas.SetLeft(marker,Math.Max(0,Math.Min(147,73.5+v[10]*4.9)));
   Canvas.SetTop(marker,61*(1-v[y]/maxY));
   info.Text="↔ EQ "+v[10].ToString("+0.#;-0.#;0")+" dB   ↑ "+effect+" "+v[y].ToString("0")+"%";
  };
  Action drag=()=>{
   var p=Mouse.GetPosition(pad);
   v[10]=(float)Math.Round(Math.Min(15,Math.Max(-15,(p.X-79)/4.9)),1);
   v[y]=(float)Math.Round(Math.Min(maxY,Math.Max(0,(66.5-p.Y)*maxY/61)));
   if(fx.IsEnabled){v[5]=1;fx.Content="效果开";}paint();syncConsole();
  };
  pad.MouseLeftButtonDown+=(s,e)=>{
   if(e.ClickCount>1){v[10]=v[y]=0;paint();syncConsole();save();}
   else{pad.CaptureMouse();drag();}
  };
  pad.MouseMove+=delegate{if(pad.IsMouseCaptured)drag();};
  pad.MouseLeftButtonUp+=delegate{pad.ReleaseMouseCapture();save();};
  pad.MouseRightButtonUp+=(o,e)=>{delayPad[i]=!delayPad[i];e.Handled=true;render();};
  pad.ToolTip="横向调均衡增益，向上增加"+effect+"。右键切换混响或延迟，双击两轴归零。";
  paint();return stack(pad,gap(2),info,gap(5));
 }
 F stripCard(int i,List<Action> actions){
  float[] v=board.channels[i];
  var labelBox=editBox(board.names[i],24);labelBox.ToolTip="编辑通道名称，回车保存";
  Action rename=()=>{string name=labelBox.Text.Trim();if(name!="")board.names[i]=name;labelBox.Text=board.names[i];save();};
  labelBox.LostKeyboardFocus+=delegate{rename();};
  labelBox.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)rename();};
  Action<int> flip=k=>{v[k]=v[k]==0?1:0;if(k==2&&!sendMuted)lockSend("通道静音已变更，请重新确认发送");syncConsole();render();};
  var fx=miniButton(v[5]>0?"效果开":"旁路",()=>flip(5),v[5]>0);
  var open=miniButton("调节",()=>{fxChannel=i;boardView=1;render();});
  var pan=new Slider{Minimum=-100,Maximum=100,Value=v[1],SmallChange=1,LargeChange=10,IsSnapToTickEnabled=true,TickFrequency=1,IsMoveToPointEnabled=true,Height=26};
  var panText=T("",13,"sub");
  Action changePan=()=>{v[1]=(float)pan.Value;panText.Text=v[1]==0?"居中":(v[1]<0?"左 ":"右 ")+Math.Abs(v[1]);};
  changePan();pan.ValueChanged+=delegate{changePan();syncConsole();};pan.MouseDoubleClick+=delegate{pan.Value=0;};
  var routes=new StackPanel{Orientation=Orientation.Horizontal};
  for(int j=0;j<5;j++){
   int b=j,bit=1<<j;
   var key=miniButton(buses[j],()=>{v[4]=(int)v[4]^bit;if(b<3){syncConsole();save();render();}else editRoute();},((int)v[4]&bit)!=0);
   key.Width=30;key.Padding=new Thickness(1);key.Margin=new Thickness(0,0,b==2?9:1,0);
   if((i==0||i==3&&!string.IsNullOrEmpty(board.aux))&&b>=3){key.IsEnabled=false;key.ToolTip="原声禁止直发";ToolTipService.SetShowOnDisabled(key,true);}
   else key.ToolTip="分配到 "+buses[j]+"，需对应总线已选设备";
   if(key.IsEnabled&&((int)v[4]&bit)!=0)key.Foreground=color(b<3?"ok":"primary");
   routes.Children.Add(key);
  }
  var playback=trackKeys(i,actions);playback.Height=30;
  var mono=miniButton(board.mono[i]?"MONO ✓":"MONO",()=>{board.mono[i]=!board.mono[i];syncConsole();save();render();},board.mono[i]);
  mono.IsEnabled=i>=2;mono.ToolTip=i<2?"输入为单声道，声像作用于输出":"将左右声道混合为单声道";
  var body=stack(row("30 *",T("0"+(i+1),14,"primary",true),labelBox),gap(6),sourceBox(i,actions),gap(4),playback,gap(6),
   routes,gap(5),row("* 5 *",miniButton("静音",()=>flip(2),v[2]>0),null,miniButton("独听",()=>flip(3),v[3]>0)),gap(5),
   meterBar(i,actions),gap(4),
   stripFader(v[0],x=>{v[0]=x;syncConsole();}),gap(9),row("35 * 43",T("声像",13,"sub"),styleInput084(pan,"声像",0),panText),gap(5),
   row("* 3 45 3 62",fx,null,open,null,mono),gap(5),
   i<2?linkedVoice(i,fx):i==2?quickTone():null,gap(4),i==1&&matchMode?stack(presets90(true),strength90(),miniButton("返回匹配编辑",open90)):colorPad(v,fx,i));
  var card=box(body,"card",11);card.BorderThickness=new Thickness(0,3,0,0);card.BorderBrush=color(i<2?"primary":"ok");card.Width=189;card.Margin=new Thickness(0,0,9,0);
  return card;
 }
 F masterCard(int i,List<Action> actions){
  string id=i==0?head==null?conf.current.head??"":head.id:i==1?board.a2:i==2?board.a3:i==3?routed?dest.id:dest==null?conf.current.output??"":"":board.b2;
  var picker=devicePicker(i<3?heads:sends,id,x=>{
   if(i==0){head=byId(heads,x);if(!routed)dest=head;conf.current.head=x;if(!routed)conf.current.output=x;}
   else if(i==1)board.a2=x;
   else if(i==2)board.a3=x;
   else if(i==3){dest=byId(sends,x)??head;conf.current.output=dest==null?"":dest.id;publication=null;conf.publishId="";}
   else{board.b2=x;board.publish2="";}
  },i!=0||routed);
  var target=targets()[i];F final=null;
  if(i>=3&&target!=null){
   if(target.vm)final=stack(gap(4),T("最终发布端 · 未确认",13,"sub"),
    devicePicker(publications,i==3?conf.publishId:board.publish2,x=>{if(i==3){conf.publishId=x;publication=byId(publications,x);}else board.publish2=x;}));
   else final=T("目标应用选 CABLE Output",13,"sub");
  }
  var stateText=T("",13,"sub");
  actions.Add(()=>{stateText.Text=busInfo(i);stateText.Foreground=color(stateText.Text=="写入中"?"ok":"sub");});
  var cut=miniButton(board.cuts[i]?"已静音":"静音",()=>{board.cuts[i]=!board.cuts[i];if(i<3){syncConsole();save();render();}else editRoute();},board.cuts[i]);
  string tag=new[]{"耳机","扬声器","备用","通话","直播"}[i];
  float original=board.gains[i];
  var mono=miniButton("Mono",()=>{board.mono[i+5]=!board.mono[i+5];syncConsole();save();render();},board.mono[i+5]);
  mono.ToolTip="单声道混音";
  var header=row("* 62 54 60",T(buses[i]+"  "+tag,14,i<3?"ok":"primary",true),stateText,mono,cut);
  var details=stack(final,gap(4),stripFader(original,x=>{board.gains[i]=x;syncConsole();},true),gap(3),meterBar(5+i,actions));
  F controls=target==null?(F)new Expander{Header="增益与电平",Foreground=color("sub"),FontSize=12,Content=details}:details;
  return pad(box(stack(header,gap(4),picker,controls),"card",8),0,0,0,6);
 }
 F mixSurface(List<Action> refresh){
  var strips=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=V.Top};
  var masters=stack();
  foreach(int i in new[]{3,4,0,1,2}){
   if(i==3||i==0)masters.Children.Add(pad(T(i==3?"B    外发  /  通话与直播":"A    监听  /  本地输出",15,i==3?"primary":"ok",true),0,3,0,6));
   masters.Children.Add(masterCard(i,refresh));
  }
  for(int i=0;i<5;i++)strips.Children.Add(stripCard(i,refresh));
  var channelScroll=new ScrollViewer{Content=strips,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var zoom=new ScaleTransform(1,1);
  strips.LayoutTransform=zoom;
  channelScroll.ScrollChanged+=(sender,e)=>{
   if(e.ViewportWidthChange!=0&&e.ViewportWidth>0){
    double scale=Math.Min(1,Math.Max(.86,(e.ViewportWidth-2)/990));
    zoom.ScaleX=zoom.ScaleY=scale;
   }
  };
  var masterScroll=new ScrollViewer{Content=masters,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  channelScroll.ScrollToHorizontalOffset(stripOffset);channelScroll.ScrollToVerticalOffset(channelY);
  masterScroll.ScrollToVerticalOffset(masterY);
  channelScroll.ScrollChanged+=(s,e)=>{stripOffset=e.HorizontalOffset;channelY=e.VerticalOffset;};
  masterScroll.ScrollChanged+=(s,e)=>masterY=e.VerticalOffset;
  return row("* 10 304",channelScroll,null,masterScroll);
 }
 F rackPane(){
  int i=fxChannel;var v=board.channels[i];var fresh=Board.strip((int)v[4]);
  bool linked=i<2&&board.enhance[i]>0;
  Func<int,string,string,F> knobFx=(k,name,u)=>dial(name,v[k],k==9?.2:lower[k],upper[k],fresh[k],u,x=>{v[k]=k==9?Math.Max(.2f,x):x;syncConsole();},false,k==6||k==7||k==8||k==14);
  var select=combo(channels,channels[i],s=>{fxChannel=Array.IndexOf(channels,s);render();});
  var on=btn(v[5]==0?"启用效果":"旁路效果",()=>{v[5]=v[5]==0?1:0;syncConsole();render();},"accent");
  var reset=btn("复位效果",()=>{if(i<2)board.enhance[i]=0;Array.Copy(fresh,5,v,5,13);syncConsole();render();});
  var agc=btn(v[11]==0?"自动增益 · 关":"自动增益 · 开",()=>{v[11]=v[11]==0?1:0;syncConsole();render();},v[11]>0?"selected":"");
  var a=stack(title("滤波与参数均衡"),gap(),knobFx(6,"高通","Hz"),knobFx(7,"低通","Hz"),knobFx(8,"中心频率","Hz"),knobFx(9,"带宽 Q",""),knobFx(10,"均衡增益","dB"),knobFx(12,"去齿音","%"));
  var manual=stack(knobFx(16,"噪声门","dB"),knobFx(17,"压缩比","×"));
  manual.IsEnabled=!linked;
  var b=stack(title("动态与空间"),gap(),agc,manual,knobFx(13,"混响","%"),knobFx(14,"延迟时间","ms"),knobFx(15,"延迟混合","%"));
  var note=T("麦克风效果在变声前生效，声像只用于直听和麦克风录音。变声通道的效果接在工作台处理之后。0 Hz 高通、20 kHz 低通及 −80 dB 门限代表旁路。",14,"sub");
  note.TextWrapping=TextWrapping.Wrap;
  var extra=i!=2?null:stack(line(),title("虚拟输入 · 三段均衡（独立）"),gap(),
   dial("Bass",board.tone[0],-12,12,0,"dB",x=>{board.tone[0]=x;syncConsole();}),
   dial("Mid",board.tone[1],-12,12,0,"dB",x=>{board.tone[1]=x;syncConsole();}),
   dial("Treble",board.tone[2],-12,12,0,"dB",x=>{board.tone[2]=x;syncConsole();}),
   btn("均衡归零",()=>{Array.Clear(board.tone,0,3);syncConsole();render();}));
  if(linked){
   on.IsEnabled=false;on.Content="联动中";
   b.Children.Insert(0,wrapNote("当前门限 "+(-80+4.5*board.enhance[i]).ToString("0.0")+" dB，压缩比 "+(1+.5*board.enhance[i]).ToString("0.0")+"。下方保留手动值。"));
   b.Children.Insert(0,btn("人声增强 "+board.enhance[i].ToString("0.0")+" · 返回手动值",()=>{board.enhance[i]=0;syncConsole();render();},"accent"));
  }
  var rack=box(stack(row("* 10 130 10 130 10 169",select,null,on,null,reset,null,btn("引擎与多段 EQ",()=>{navigateSection084(3,0);})),line(),row("* 24 *",a,null,b),gap(),note,extra));
  rack.MinWidth=850;return rack;
 }
 F preferencesPane(List<Action> actions){
  var modes=combo(monitorModes,monitorModes[board.listen],s=>{board.listen=Array.IndexOf(monitorModes,s);raw=solo=false;apply();save();render();});
  var taps=channels.Concat(buses.Select(s=>s+" 混音")).ToArray();
  var tap=combo(taps,taps[board.tap],s=>{board.tap=Array.IndexOf(taps,s);syncConsole();save();});
  tap.IsEnabled=!rec;
  var ex=btn(board.exclusive?"优先独占":"共享模式",()=>{board.exclusive=!board.exclusive;save();render();});
  ex.IsEnabled=!running;
  var info=T("录音在总线推子和静音之后、外发与耳返总开关之前取样。选麦克风会单独录制变声前的声音。独听只影响 A 总线。系统声请选择独立播放端，避免采入本机监听或通话声音。",15,"sub");info.TextWrapping=TextWrapping.Wrap;
  var msg=T("",14,"sub");
  var record=btn(rec?"停止录音":"开始录音",recordToggle);record.IsEnabled=running;
  var aux=devicePicker(inputs.Where(x=>x!=mic),board.aux,id=>{board.aux=id;if(id!=""){board.names[3]="硬件输入 2";board.channels[3][4]=(int)board.channels[3][4]&7;}else board.names[3]="伴奏";});
  aux.IsEnabled=!running&&!externalRvcActive&&string.IsNullOrEmpty(board.music);
  var buttons=stack(title("监听与录音"),line(),row("148 *",T("硬件输入 2"),aux),gap(5),
   T("与伴奏共用第四条，移除文件后可选第二支麦克风，仅监听或录音。",14,"sub"),line(),row("148 * 12 134",T("监听内容"),modes,null,listenButton()),gap(),
   row("148 * 12 134",T("录音来源"),tap,null,record),gap(),row("148 * 12 134",T("VB-CABLE"),T("独占不可用时使用共享模式",14,"sub"),null,ex),line(),info,gap(),msg,
   gap(),btn("设备与路由",()=>go(1)));
  actions.Add(()=>msg.Text=running?"系统环回 "+(boardMeters[42]>0?"已打开":"未打开")+"    丢块 "+boardMeters[39]+"    欠载 "+boardMeters[40]+"    总线欠载 "+boardMeters.Skip(25).Take(5).Sum():"停止后再选设备，路由更改后需重新确认外发");
  return box(buttons);
 }
 void restartInternal(){
  if(!running||rec||clipBusy||takeButton!=null||externalRvcActive)return;
  if(MessageBox.Show(this,"将中断内置声音并重新检测设备。重启后外发与监听保持关闭。继续吗？","重启内置引擎",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  if(!running||rec||clipBusy||externalRvcActive)return;
  bool silent=muted;stop();refresh();muted=silent;
  if(needScan||error!=""){render();return;}
  toggle();if(running&&silent)apply();
 }
 F consolePage(){
  var actions=new List<Action>();showOfficial=null;
  var statusLine=T("",14,"sub");statusLine.TextWrapping=TextWrapping.Wrap;var selection=scenePicker();
  var startButton=miniButton(running?"停止变声":needScan?"重新检测":"开始变声",toggle);
  startButton.IsEnabled=!externalRvcActive;
  var kill=btn(sendMuted?"开启外发":"关闭全部外发",sendSwitch,sendMuted?"accent":"main");
  kill.IsEnabled=running&&hasSend()&&!externalRvcActive;
  var all=miniButton(muted?"解除静音":"全局静音",()=>{muted=!muted;if(muted)lockSend("");apply();render();},muted);
  all.IsEnabled=running;
  var controls=row("111 6 94 6 141",startButton,null,all,null,kill);
  var control=ActualWidth>0&&ActualWidth<1000?(F)stack(selection,gap(4),controls):row("* 8 358",selection,null,controls);
  var top=stack(statusLine,gap(6),boardView==4?null:control,gap(6));
  var tabs=new[]{"通道与总线","效果器","设备与录音","场景管理","外部 Remote"};
  var list=new WrapPanel();
  for(int j=0;j<tabs.Length;j++){
   int idx=j;
   list.Children.Add(pad(miniButton(tabs[j],()=>{boardView=idx;render();},idx==boardView),0,0,7,0));
  }
  if(boardView!=4){
  list.Children.Add(pad(miniButton(listening?"关监听":"开监听",()=>{listening=!listening;raw=solo=false;apply();render();},listening),0,0,8,0));
  ((Button)list.Children[list.Children.Count-1]).IsEnabled=running&&hasMonitor();
  list.Children.Add(miniButton("送麦检查",()=>{navigateSection084(3,1);}));
  var restart=miniButton("重启内置",restartInternal);restart.IsEnabled=running&&!rec&&!externalRvcActive;
  list.Children.Add(pad(restart,7));}
  top.Children.Add(list);top.Children.Add(gap(9));
  var root=new DockPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  remoteTab=boardView==4;
  if(boardView==0)root.Children.Add(mixSurface(actions));
  else{
   var content=boardView==1?rackPane():boardView==2?preferencesPane(actions):boardView==3?scenePane():officialPane();
   content.MinWidth=Math.Max(content.MinWidth,750);content.VerticalAlignment=V.Top;
   var detailScroll=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   content.SetBinding(FrameworkElement.WidthProperty,new System.Windows.Data.Binding("ViewportWidth"){Source=detailScroll});
   root.Children.Add(detailScroll);
  }
  refreshBoard=()=>{
   var now=DateTime.UtcNow;
   if((now-cpuTime).TotalSeconds>=1){
    using(var process=Process.GetCurrentProcess()){
     var used=process.TotalProcessorTime;
     if(cpuUsed!=TimeSpan.Zero)cpuPercent=(used-cpuUsed).TotalSeconds/(now-cpuTime).TotalSeconds/Environment.ProcessorCount*100;
     cpuUsed=used;cpuTime=now;
    }
   }
   if(boardView==4&&!rec)state.Text="内置 · "+sessionText();
   statusLine.Text=boardView==4?"控制对象   /   官方 Voicemeeter   ·   "+(vmLogin?vmInfo:remote==null?"未连接":"连接中")+"     |     内置急停不控制官方路由":
    "内置调音台  0.9.0   ·   "+engineInfo()+"     B1 "+(board.cuts[3]?"静音":busInfo(3))+"    B2 "+(board.cuts[4]?"静音":busInfo(4))+"    外发"+(sendMuted?"关闭":"已启用")+"    /    48 kHz    CPU "+(cpuPercent<0?"—":cpuPercent.ToString("0.0")+"%")+"    ·    "+(vmLogin?vmInfo:"Remote 未连接");
   statusLine.Foreground=color(boardView==4?"primary":sendMuted?"ink":"bad");
   statusLine.ToolTip=statusLine.Text;
   foreach(var refresh in actions)refresh();
  };
  return root;
 }
}
