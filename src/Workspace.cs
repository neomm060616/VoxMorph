using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 int selectedCue,category,listenSource;
 bool editCard;
 bool showLive{get{return conf.studioLive;}set{conf.studioLive=value;}}
 ProgressBar playMeter;
 DateTime playStart;
 double playLength;
 int navPage(){return page==3||page==5?0:page==2?1:page;}
 void libraryTab(int id){navigateSection084(6,id);}
 void workspaceKeys(object sender,KeyEventArgs e){
  if(logged && e.Key==Key.F12 && Keyboard.Modifiers==ModifierKeys.Control){
   e.Handled=true;if(!e.IsRepeat&&!emergency)emergencyAction(false);return;
  }
  if(!logged||clipBusy)return;
  if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){
   save();if(saveProject())error="已保存本机项目";e.Handled=true;
  }
  if(e.Key==Key.Space&&!(Keyboard.FocusedElement is TextBox)&&!(Keyboard.FocusedElement is Button)&&!(Keyboard.FocusedElement is ComboBox)&&page==7){
   if(playingClip!="")stopPreview();else playDub(null);e.Handled=true;
  }
  if(e.Key==Key.Escape&&playingClip!=""){stopPreview();e.Handled=true;}
 }
 F sectionTabs(){
  var bar=new WrapPanel();
  Action<string,bool,Action> add=(name,on,action)=>bar.Children.Add(pad(btn(name,action,on?"selected":"plain"),0,0,6,0));
  if(navPage()==0){
   add("智能音色匹配",page==0&&matchPage,open90);
   add("调音对比",page==0&&!showLive&&!matchPage,()=>{navigateSection084(0,0);});
   add("实时变声",page==0&&showLive,()=>{navigateSection084(0,1);});
   add("专业参数",page==3,()=>go(3));add("RVC 参数",page==5,()=>go(5));
  }else if(navPage()==1){
   add("设备与路由",page==1,()=>go(1));add("偏好与诊断",page==2,()=>go(2));
  }else if(page==6){
   add("素材库",maskTab==8,()=>libraryTab(8));add("参考音色",maskTab==3,()=>libraryTab(3));
   add("双向验证",maskTab==7,()=>libraryTab(7));add("音效与伴奏",maskTab==5,()=>libraryTab(5));
   add("模型仓库",maskTab==6,()=>libraryTab(6));
  }else return row("* 114 8 140",T("本机项目    /    "+project.lines.Count+" 句    ·    "+project.lines.Count(x=>cueState(x)=="已生成")+" 句已就绪",15,"sub"),
   btn("保存项目",()=>{if(saveProject())error="已保存本机项目";}),null,btn("生成待更新句",()=>generateCues(null),"main"));
  return bar;
 }
 void tickPlayer(){
  if(playMeter!=null)playMeter.Value=playingClip==""||playLength<=0?0:Math.Min(1,(DateTime.UtcNow-playStart).TotalSeconds/playLength);
 }
 F player(Action play,Action export,string caption){
  playingLabel=T(previewText(),13,"sub");
  playMeter=new ProgressBar{Minimum=0,Maximum=1,Height=5,Foreground=color("primary"),Background=color("line"),BorderThickness=new Thickness(0)};
  return box(row("138 8 92 18 * 18 130",btn("▶  "+caption,play,"main"),null,btn("停止  Esc",stopPreview),null,
   stack(playingLabel,gap(6),playMeter),null,btn("导出 WAV",export,"accent")),"card",14);
 }
 F audioGraph(float[] samples){
  if(samples==null)return box(stack(gap(34),wrapNote("导入录音或按住录一句，查看实际波形。"),gap(34)),"field",18);
  var g=new DrawingGroup();
  using(var dc=g.Open()){
   dc.DrawRectangle(color("field"),null,new Rect(0,0,720,126));
   var pen=new Pen(color("primary"),1.3);
   for(int i=0;i<720;i++){
    float peak=0;for(int j=i*samples.Length/720;j<(i+1)*samples.Length/720;j++)peak=Math.Max(peak,Math.Abs(samples[j]));
    double h=Math.Min(61,peak*69+.45);
    dc.DrawLine(pen,new Point(i,63-h),new Point(i,63+h));
   }
  }
  g.Freeze();return new Image{Height=126,Source=new DrawingImage(g),Stretch=Stretch.Fill};
 }
 F tuningPage(){
  if(matchPage)return matchEditor();
  if(showLive)return desk();
  var r=reportAB;
  float[][] clips={trialClip,referenceClip==null?null:selection(),r==null?null:r.before,r==null?null:r.after};
  if(clips[listenSource]==null)listenSource=0;
  string[] names={"原声","目标","A 当前","B 建议"};
  var clip=clips[listenSource];
  Func<float[]> activeAudio=()=>listenSource==1?selection():clip;
  var left=box(stack(title("音色选择"),gap(),T("当前引擎   /   "+kind,14,"primary",true),line(),
   btn("DSP Match",open90,matchMode?"selected":""),gap(7),btn("低延迟 DSP",()=>selectEngine(false),!aiMode&&!matchMode?"selected":""),gap(7),
   btn("男声  ·  p226",()=>chooseLocal("Mp226"),isRvc&&modelDir.EndsWith("Mp226")?"selected":""),gap(7),
   missing(bankDir(extraVoice),rvcModels)==""?btn("百灵女声",()=>chooseLocal(extraVoice),isRvc&&modelDir.EndsWith(extraVoice)?"selected":""):null,gap(7),btn("女声  ·  p231",()=>chooseLocal("Fp231"),isRvc&&modelDir.EndsWith("Fp231")?"selected":""),gap(7),
   btn(stack(T("AI 音色复刻",15,refMode?"primary":"ink",true),T("MeanVC2",12,"sub")),()=>selectEngine(true,true),refMode?"selected":""),line(),
   T("已选预设",13,"sub"),gap(6),wrapNote(isRvc?conf.aiName:refMode?conf.refName:conf.selected,"ink"),gap(),
   btn("浏览音色库",()=>libraryTab(8),"accent"),gap(7),btn("另存预设",storePreset)),"card",15);
  Func<int,F> pick=i=>btn(names[i],clips[i]==null?null:(Action)(()=>{stopPreview();listenSource=i;render();}),listenSource==i?"selected":"plain");
  var center=box(stack(row("* 126",title("声音对比"),quickTake(refMode)),gap(),
   row("* 6 * 6 * 6 *",pick(0),null,pick(1),null,pick(2),null,pick(3)),gap(10),audioGraph(clip),gap(6),
   row("* 86",T(listenSource==0?trialFile:listenSource==1?refFile:r==null?"":r.key==fingerprint()?"本次转换":"历史结果",13,"sub"),T(clip==null?"":timeAt(clip.Length)+" 秒",13,"sub")),
   gap(),row("* 8 * 8 *",btn("导入原声",()=>importClip(false)),null,btn("导入目标",()=>importClip(true)),null,btn("清空会话",()=>{forgetClips();render();})),
   gap(8),btn(sameSpeech?"✓ 已确认台词和录音条件相近":"确认同台词、相近录音条件",()=>{sameSpeech=!sameSpeech;render();},sameSpeech?"selected":"plain"),gap(8),
   btn("转换与对比",compareNow,"main")),"card",16);
  acceptClip(center,false);
  var right=box(stack(title("快速调节"),gap(),wrapNote("修改后重新转换，试听新参数。"),line(),
   refMode?wrapNote("参考引擎自动处理基频"):dial("音高",isRvc?mix.pitch:val[0],isRvc?-24:-12,isRvc?24:12,0,"半音",x=>{if(isRvc)mix.pitch=x;else val[0]=x;apply();invalidateReport();},true),
   gap(8),dial("增益 dB",mix.k[2],-18,12,0,"dB",x=>{mix.k[2]=x;apply();invalidateReport();},true),gap(8),
   dial("共振峰",aiMode?mix.k[14]:val[1],-8,8,0,"半音",x=>{if(aiMode)mix.k[14]=x;else val[1]=x;apply();invalidateReport();},true),line(),
   row("* 8 *",btn(lockPitch?"音高已锁":"锁定音高",()=>{lockPitch=!lockPitch;render();},lockPitch?"selected":""),null,
    btn(lockGain?"增益已锁":"锁定增益",()=>{lockGain=!lockGain;render();},lockGain?"selected":"")),gap(8),
   btn("选区与分析",()=>{showAnalysis=!showAnalysis;render();},showAnalysis?"selected":""),gap(8),
   btn("更多参数",()=>go(isRvc?5:3),"accent"),gap(8),btn("设备与路由",()=>go(1))),"card",16);
  reportPanel=stack(abView());
  return stack(row("202 12 * 12 298",left,null,center,null,right),gap(),
   player(clip==null?null:(Action)(()=>audition(listenSource<2?activeAudio():matched(clip,clips[5-listenSource]),names[listenSource])),
    clip==null?null:(Action)(()=>exportAudio(activeAudio())),"播放"+names[listenSource]),gap(),box(reportPanel),gap(),
   showAnalysis?box(stack(title("目标选区"),gap(),wavePanel(),referenceClip==null?null:selectionPane(),line(),
    trialData==null?null:stack(title("原声"),summaryView(trialData)),
    r==null?null:stack(line(),title("A · 当前输出"),summaryView(r.measured)),
    r==null||r.proposed==null?null:stack(line(),title("B · 建议输出"),summaryView(r.proposed)))):null);
 }
 StackPanel reportPanel;
 void invalidateReport(){
  if(reportPanel==null||reportAB==null)return;
  reportPanel.Children.Clear();reportPanel.Children.Add(abView());
 }
 void previewAsset(Asset x){
  float[] data=null;clipAction("正在读取素材…",()=>data=readAsset(x),()=>audition(data,x.name));
 }
 void openCardEditor(){category=0;editCard=true;libraryTab(8);}
 F cardEditor(){
  var prompt=activePrompt=editBox(promptText,500);prompt.TextChanged+=delegate{promptText=prompt.Text;};
  var area=box(stack(row("* 130 8 120 8 102",title("参考复刻    /    "+refFile),btn("导入参考音",()=>importClip(true)),null,
   btn("试听选区",referenceClip==null?null:(Action)(()=>audition(selection(),"参考选区"))),null,btn("收起",()=>{editCard=false;render();})),
   gap(),row("* 8 * 8 *",btn("收藏选区",()=>keepSelection(false)),null,btn("选区作原声",()=>keepSelection(true)),null,btn("原声作参考",keepDry)),
   gap(),wavePanel(),referenceClip==null?null:selectionPane(),gap(),row("80 * 14 78 164 10 114",T("选区原文"),prompt,null,T("音色名"),field(cardName,x=>cardName=x,32),null,btn("保存音色卡",bindCard,"main"))));
  acceptClip(area,true);return area;
 }

 const string extraVoice="百灵女声";
 string bankDir(string group){return Path.Combine(rootDir,"默认音源",group);}
 void bankPreview(string file){
  float[] samples=null;
  clipAction("载入默认音源…",()=>samples=decode(file),()=>audition(samples,Path.GetFileNameWithoutExtension(file)));
 }
 void bankUse(string file,int mode){
  if(running||externalRvcActive||clipBusy||rec||takeButton!=null){error="请先停止变声或录音";render();return;}
  if(mode<2){
   if(mode==0){navigateSection084(6,3);if(page!=6||maskTab!=3)return;}
   else{openCardEditor();if(page!=6||maskTab!=8)return;}
   readLocalClip(true,file);return;
  }
  if(mode==2&&!string.IsNullOrEmpty(board.aux)){error="伴奏通道正用作硬件输入 2，请先在调音台切换";render();return;}
  if(mode==2)board.music=file;else board.effect=file;
  stopPreview();editRoute();go(4);
 }
 F library(){
  string[] groups={"我的音色","模型音色","音频素材","生成记录","默认音源"};
  var tabs=new WrapPanel();
  for(int i=0;i<5;i++){int j=i;tabs.Children.Add(pad(btn(groups[i],()=>{category=j;editCard=false;render();},category==i?"selected":"plain"),0,0,6));}
  var list=new WrapPanel();
  Action<string,string,F> add=(name,meta,actions)=>{
   var label=T(name,17,"ink",true);label.ToolTip=name;
   var card=box(stack(label,gap(7),T(meta,13,"sub"),line(),actions),"card",15);
   card.Width=322;list.Children.Add(pad(card,0,0,12,12));
  };
  if(category==4){
   if(missing(bankDir(extraVoice),rvcModels)=="")add(extraVoice,"RVC v2  /  40 kHz  /  本地 ONNX",btn("用于实时变声",()=>chooseLocal(extraVoice),"accent"));
   foreach(string group in new[]{"参考人声","伴奏","音效"}){
    var dir=bankDir(group);if(!Directory.Exists(dir))continue;
    foreach(string path in Directory.GetFiles(dir,"*.wav").OrderBy(z=>z)){
     string file=path;int mode=group=="伴奏"?2:3;
     var listen=btn("试听",()=>bankPreview(file));
     add(Path.GetFileNameWithoutExtension(file),group=="参考人声"?"Kokoro  /  中文合成参考音":"Earshot  /  "+group,
       group=="参考人声"?(F)stack(row("* 5 * 5 *",listen,null,btn("复刻",()=>bankUse(file,0),"accent"),null,btn("配音",()=>bankUse(file,1))),gap(6),btn("用我的声音匹配",()=>default90(Path.GetFileNameWithoutExtension(file)),"accent")):
       row("80 6 *",listen,null,btn("载入"+group+"通道",()=>bankUse(file,mode),"accent")));
    }
   }
  }else if(category==1){
   if(missing(bankDir(extraVoice),rvcModels)=="")add(extraVoice,"RVC v2  /  40 kHz  /  本地 ONNX",btn("用于变声",()=>chooseLocal(extraVoice),"accent"));
   foreach(var name in new[]{"Mp226","Fp231"}){
    var path=Path.Combine(validationFolder("本地模型"),name);
    add(name=="Mp226"?"男声  p226":"女声  p231",missing(path,rvcModels)==""?"RVC v2  /  本地 ONNX":"缺少模型文件",btn("用于变声",()=>{chooseLocal(name);if(isRvc&&modelDir==path){navigateSection084(0,0);}},"accent"));
   }
   foreach(var entry in conf.imports.Where(e=>e.Key!="Mp226"&&e.Key!="Fp231"&&e.Key!=extraVoice)){
    var item=entry;add(item.Key,"RVC  /  已导入",btn("使用模型",()=>{
     if(running||externalRvcActive||rec){error="请先停止变声与录音";return;}
     if((error=missing(item.Value,rvcModels))!="")return;
     selectEngine(true);conf.ai.dir=conf.modelDir=item.Value;conf.aiName=item.Key;conf.ai.index="";apply();save();go(0);
    }));
   }
  }else{
   if(category==0)foreach(var key in conf.refs.Keys){
    string name=key;add(name,"MeanVC2  /  参考声纹",btn("用于实时变声",()=>useClone(name,true)));
   }
   foreach(var item in project.assets.AsEnumerable().Reverse().Where(x=>category==0?x.prompt!="":category==3?x.source=="生成":x.prompt==""&&x.source!="生成")){
    var x=item;
    add(x.name,(x.prompt!=""?"QwenTTS  /  ":x.source+"  /  ")+timeAt(x.end-x.start)+" 秒",
     row("* 6 * 6 *",btn("试听",()=>previewAsset(x)),null,
      btn(x.prompt!=""?"配音":"作原声",()=>{if(x.prompt!=""){project.active=x.id;saveProject();go(7);}else{navigateSection084(0,0);useAsset(x,false);}},"accent"),null,
      btn("作参考",()=>{openCardEditor();useAsset(x,true);})));
   }
  }
  playingLabel=T(previewText(),14,"sub");
  return stack(box(row("* 120 8 124 8 114",tabs,btn("导入原声",()=>{category=2;editCard=false;importClip(false);}),null,
   btn(category==1?"导入模型":"新建音色",()=>{if(category==1)go(5);else openCardEditor();},"main"),null,btn("资源目录",selectResourceFolder))),gap(),
   row("* 126",playingLabel,btn("停止试听",stopPreview)),gap(),editCard?cardEditor():null,gap(),
   list.Children.Count==0?box(wrapNote(category==4?"请先将音源包解压到 VoxMorph.exe 所在目录。":"暂无"+groups[category]+"。可导入已有文件，或从本人录音新建音色。")):null,list);
 }
 double listY;
 ScrollViewer cueScroll;
 Cue currentCue(){return project.lines.FirstOrDefault(x=>x.id==selectedCue)??project.lines.FirstOrDefault();}
 void focusCue(Cue c){
  if(cueScroll!=null){
   listY=cueScroll.VerticalOffset;double pos=project.lines.IndexOf(c)*46;
   if(pos<listY||pos+46>listY+300)listY=Math.Max(0,pos-92);
  }
  selectedCue=c.id;render();
 }
 F timeline(){
  var grid=new Grid{Height=36};
  int col=0;double total=0;
  foreach(var c in project.lines){
   var x=assetForCue(c);
   if(x==null)continue;
   double length=(x.end-x.start)/(double)clipRate;
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(length,GridUnitType.Star)});
   var item=btn("#"+c.id,()=>focusCue(c),selectedCue==c.id?"main":"selected");
   item.ToolTip="最近成功版  ·  "+length.ToString("0.00")+" s    "+c.text;
   item.Padding=new Thickness(0);item.Margin=new Thickness(0,0,2,0);
   Grid.SetColumn(item,col++);grid.Children.Add(item);total+=length;
   if(c!=project.lines.Last()&&c.pause>0){
    grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(c.pause/1000.0,GridUnitType.Star)});col++;total+=c.pause/1000.0;
   }
  }
  return col==0?wrapNote("生成后将在这里显示实际片段与停顿。"):row("172 * 90",T("最近成功片段  ·  点击定位",14,"sub"),grid,T("    "+total.ToString("0.00")+" s",14,"primary"));
 }
 Asset assetForCue(Cue c){return project.assets.FirstOrDefault(x=>x.path==c.audio&&x.source=="生成");}
 F dubPage(){
  var cards=project.assets.Where(x=>x.prompt!="").ToArray();
  var current=asset(project.active);var cue=currentCue();if(cue!=null)selectedCue=cue.id;
  var voices=stack(title("角色与音色"),line(),T("新句默认音色",14,"sub"),gap(6),
   cards.Length==0?(F)wrapNote("先用本人录音创建音色卡。"):combo(cards.Select(x=>x.display),current==null?null:current.display,s=>{project.active=cards.First(x=>x.display==s).id;saveProject();render();}),
   gap(),btn("新建音色卡",openCardEditor,"accent"),gap(6),btn("试听参考音",current==null?null:(Action)(()=>previewAsset(current))),line(),T("项目角色",14,"sub"),gap(7));
  foreach(var group in project.lines.GroupBy(x=>x.role)){
   var first=group.First();voices.Children.Add(btn(group.Key+"  ·  "+group.Count()+" 句",()=>focusCue(first),cue!=null&&cue.role==group.Key?"selected":"plain"));
  }
  voices.Children.Add(gap());voices.Children.Add(btn("音色与素材库",()=>libraryTab(8)));
  var draft=editBox(project.draft,6000);draft.Height=82;draft.AcceptsReturn=true;draft.TextWrapping=TextWrapping.Wrap;draft.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  draft.TextChanged+=delegate{project.draft=draft.Text;};
  var list=stack();
  TextBlock liveText=null,liveRole=null,liveState=null;
  foreach(var lineCue in project.lines){
   var c=lineCue;
   var content=T(c.text==""?"输入台词…":c.text,15);content.ToolTip=c.text;
   var role=T(c.role,13,"sub");var stateText=T(cueState(c),13,c.failure!=""?"bad":cueState(c)=="已生成"?"ok":"sub");
   stateText.ToolTip=c.failure;
   if(c==cue){liveText=content;liveRole=role;liveState=stateText;}
   var pick=btn(row("42 72 * 120",T("#"+c.id,13,"primary"),role,content,stateText),()=>focusCue(c),cue==c?"selected":"plain");
   pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;pick.Height=42;
   list.Children.Add(pad(pick,0,0,0,4));
  }
  if(cue==null)list.Children.Add(wrapNote("在上方输入新台词，按标点拆句，或添加空白句逐行输入。"));
  cueScroll=new ScrollViewer{Height=300,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  cueScroll.ScrollToVerticalOffset(listY);
  var center=stack(row("* 110 8 116",title("台词编辑"),btn("＋ 添加句",()=>{var n=appendCue("");selectedCue=n.id;listY=project.lines.Count*46;render();}),null,btn("拆句并追加",splitDraft,"accent")),gap(),
   draft,line(),row("42 72 * 122",T("编号",13,"sub"),T("角色",13,"sub"),T("台词",13,"sub"),T("状态",13,"sub")),gap(7),cueScroll);
  F right=stack(title("单句设置"),line(),wrapNote("选中台词后，可调整音色、停顿和音量。"));
  if(cue!=null){
   var c=cue;var card=asset(c.card);
   Action dirty=()=>{c.failure="";liveState.Text=cueState(c);liveState.Foreground=color("sub");};
   var words=editBox(c.text,Math.Max(300,c.text.Length));words.TextWrapping=TextWrapping.Wrap;words.Height=72;words.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
   words.TextChanged+=delegate{c.text=words.Text;liveText.Text=c.text;liveText.ToolTip=c.text;dirty();};
   var fields=stack(row("58 *",T("角色",14),field(c.role,x=>{c.role=x;liveRole.Text=x;},24)),gap(6),
    row("58 *",T("音色",14),cards.Length==0?(F)btn("新建音色卡",openCardEditor):combo(cards.Select(x=>x.display),card==null?null:card.display,x=>{c.card=cards.First(y=>y.display==x).id;dirty();})),gap(6),
    words,gap(6),row("* 8 *",btn("光标拆句",()=>{
     int pos=words.CaretIndex;if(pos<=0||pos>=c.text.Length){error="请先把光标放在句子中间";return;}
     var n=new Cue{id=project.next++,card=c.card,text=c.text.Substring(pos),role=c.role,note=c.note,gain=c.gain,pause=c.pause};
     c.text=c.text.Substring(0,pos);project.lines.Insert(project.lines.IndexOf(c)+1,n);dirty();saveProject();render();
    }),null,btn("合并下句",()=>mergeCue(c))),gap(7),
    dial("停顿 ms",c.pause,0,5000,300,"ms",x=>{c.pause=(int)x;refreshTimeline();},true,true),
    dial("音量 dB",c.gain,-18,12,0,"dB",x=>c.gain=x,true),gap(5),
    T("表达备注  ·  仅供人工参考",13,"sub"),gap(4),field(c.note,x=>c.note=x));
   fields.IsEnabled=!c.locked;
   right=stack(row("* 66 6 72",title("句子 #"+c.id),btn("移除",c.locked?null:(Action)(()=>{
    if(c.text!=""&&MessageBox.Show(this,"移除此句？已生成的音频仍保留在生成记录。","移除台词",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    project.lines.Remove(c);saveProject();render();
   })),null,btn(c.locked?"解锁":"锁定",()=>{c.locked=!c.locked;saveProject();render();})),line(),fields,gap(),
    btn("生成本句",c.locked?null:(Action)(()=>generateCues(c)),"main"),gap(7),
    row("* 5 * 5 *",btn("最近版",c.audio==""?null:(Action)(()=>playDub(c))),null,btn("上一版",c.old==""?null:(Action)(()=>playDub(c,false,true))),null,
    btn("导出",c.audio==""?null:(Action)(()=>playDub(c,true)))));
  }
  trackHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=timeline()};
  return stack(row("215 12 * 12 315",box(voices,"card",16),null,box(center,"card",16),null,box(right,"card",16)),gap(),
   box(trackHost,"card",12),gap(),player(()=>playDub(null),()=>playDub(null,true),"播放全篇"),gap(),
   box(row("230 *",T("听感记录 · 相似度 / 清晰度 / 语气",14),field(project.review,x=>project.review=x,500))));
 }
 ContentControl trackHost;
 void refreshTimeline(){if(trackHost!=null)trackHost.Content=timeline();}
}
