using System;
using System.Reflection;
using System.IO;
using System.Windows;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
class ShellCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static object getConfig(Type t,Window w){return t.GetField("conf",flags).GetValue(w);}
 static void callHome(Type t,Window w,int n){t.GetMethod("home084",flags).Invoke(w,new object[]{n});Check((int)t.GetField("page",flags).GetValue(w)==(n==0?0:8));}
 static bool buttonText(DependencyObject root,string label){
  var b=root as System.Windows.Controls.Button;
  if(b!=null&&label.Equals(b.Content))return true;
  foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())if(buttonText(child,label))return true;
  return false;
 }
 static void Check(bool ok){if(!ok)throw new Exception("check failed");}
 [STAThread] static void Main(string[] args){
  try{Run(args);}catch(Exception ex){
   for(;ex!=null;ex=ex.InnerException)Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace);
   Environment.Exit(1);
  }
 }
 static void Run(string[] args){
  Directory.SetCurrentDirectory(args[0]);
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var asm=Assembly.LoadFrom(Path.Combine(args[0],"VoxMorph.exe"));
  var type=asm.GetTypes().Single(t=>t.Name=="MainWindow");
  var h=type.GetField("home",flags);
  Check(((string)h.GetValue(null)).EndsWith(@"VoxMorph\0.8.4\Guest"));
  h.SetValue(null,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid()));
  var sw=Stopwatch.StartNew();
  var w=(Window)Activator.CreateInstance(type,true);
  Console.WriteLine("Window constructor + enumeration ms: "+sw.ElapsedMilliseconds);
  foreach(var name in new[]{"logged","sendMuted","guest"})Check((bool)type.GetField(name,flags).GetValue(w));
  foreach(var name in new[]{"running","aiMode"})Check(!(bool)type.GetField(name,flags).GetValue(w));
  foreach(ProcessModule m in Process.GetCurrentProcess().Modules)Check(!m.ModuleName.Equals("onnxruntime.dll",StringComparison.OrdinalIgnoreCase));
  var cfg=getConfig(type,w);
  var aiCfg=cfg.GetType().GetField("ai",flags).GetValue(cfg);
  var refCfg=cfg.GetType().GetField("reference",flags).GetValue(cfg);
  Check((float)((float[])aiCfg.GetType().GetField("k",flags).GetValue(aiCfg))[25]==80);
  Check((float)((float[])refCfg.GetType().GetField("k",flags).GetValue(refCfg))[25]==0);
  Console.WriteLine("PASS RVC default and reference reserve 80/0 ms");
  var network=type.GetMethod("setNetwork",flags);
  network.Invoke(w,new object[]{0,true});
  network.Invoke(w,new object[]{-1,false});
  for(int i=0;i<3;i++){
   Check(!((bool[])type.GetField("netAllowed",flags).GetValue(w))[i]);
   try{
    type.GetMethod("fetchAsset",flags).Invoke(w,new object[]{i,new Uri("https://example.invalid/secret?token=secret"),new MemoryStream(),100L});
    throw new Exception("unexpected network access");
   }catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException);}
  }
  var events=(System.Collections.Generic.Queue<string>)type.GetField("netEvents",flags).GetValue(w);
  Check(events.Count==3 && !events.Any(x=>x.Contains("secret")));
  Console.WriteLine("PASS offline blocks all catalog purposes, no URL path or query logged");
  var colors=new System.Collections.Generic.HashSet<string>();
  type.GetMethod("go",flags).Invoke(w,new object[]{2});
  for(int i=0;i<4;i++){
   type.GetMethod("setPalette",flags).Invoke(w,new object[]{i});
   w.Measure(new Size(1280,800));w.Arrange(new Rect(0,0,1280,800));
   var skin=type.GetMethod("copySkin",flags).Invoke(w,null);
   var fileName=Path.Combine((string)h.GetValue(null),"theme.vxtheme");
   type.GetMethod("writeSkin",flags).Invoke(w,new object[]{fileName,skin});
   var imported=type.GetMethod("readSkin",flags).Invoke(w,new object[]{fileName});
   type.GetMethod("applySkin",flags).Invoke(w,new object[]{imported});
   colors.Add(w.Resources["primary"].ToString());
  }
  Check(colors.Count==4);
  var bad=type.GetMethod("copySkin",flags).Invoke(w,null);
  bad.GetType().GetField("radius").SetValue(bad,25);
  try{type.GetMethod("checkSkin",flags).Invoke(null,new object[]{bad});throw new Exception("bad radius");}
  catch(TargetInvocationException ex){Check(ex.InnerException is InvalidDataException);}
  Console.WriteLine("PASS theme pack roundtrip x4, reject radius 25");
  var config=getConfig(type,w);
  var loc=config.GetType().GetField("locale084");
  loc.SetValue(config,2);
  Check((string)type.GetMethod("local084",flags).Invoke(w,new object[]{"可视化工作区"})=="Visual Workspace");
  loc.SetValue(config,1);Check((string)type.GetMethod("local084",flags).Invoke(w,new object[]{"可视化工作区"})=="視覺化工作區");
  loc.SetValue(config,0);
  var td=type.GetNestedType("TextData",BindingFlags.NonPublic);
  string data="{\"schemaVersion\":1,\"culture\":\"fr\",\"strings\":{\"nav.workspace\":\"Atelier\"}}";
  var value=td.GetMethod("parse").Invoke(Activator.CreateInstance(td,new object[]{data}),null);
  Check(value!=null);
  try{td.GetMethod("parse").Invoke(Activator.CreateInstance(td,new object[]{data.Replace("1,","1,\"schemaVersion\":1,")}),null);throw new Exception("duplicate");}
  catch(TargetInvocationException ex){Check(ex.InnerException is InvalidDataException);}
  var strings=(string[][])type.GetField("translations",flags).GetValue(null);
  Check(strings.Select(s=>s[0]).Distinct().Count()==strings.Length&&strings.All(s=>s.Length==4&&s.All(x=>!string.IsNullOrWhiteSpace(x))));
  var counted=data.Replace("nav.workspace","count.items").Replace("Atelier","{count} objets");
  Check(td.GetMethod("parse").Invoke(Activator.CreateInstance(td,new object[]{counted}),null)!=null);
  foreach(string badArg in new[]{"{0}","{wrong}","{count}{count}","{count:0}","{count汉}"}){
   try{td.GetMethod("parse").Invoke(Activator.CreateInstance(td,new object[]{counted.Replace("{count}",badArg)}),null);throw new Exception("format");}
   catch(TargetInvocationException ex){Check(ex.InnerException is InvalidDataException);}
  }
  for(int language=0;language<=2;language++){
   loc.SetValue(config,language);
   Func<string,DependencyObject> buildPage=id=>(DependencyObject)type.GetMethod(id,flags).Invoke(w,null);
   Check(buttonText(buildPage("validationPage"),new[]{"试听结果","試聽結果","Play result"}[language]));
   Check(buttonText(buildPage("profilePanel084"),new[]{"整库迁移","整庫移轉","Migrate profile"}[language]));
   Check(buttonText(buildPage("networkPanel"),new[]{"一键离线","一鍵離線","Go offline"}[language]));
  }
  loc.SetValue(config,0);
  Console.WriteLine("PASS R66 {0} distinct keys with all locales, 9 WPF labels and named count validation",strings.Length);
  Console.WriteLine("PASS navigation translations and language pack validation");
  for(int i=0;i<3;i++){
   config.GetType().GetField("controlStyle").SetValue(config,i);
   callHome(type,w,i);type.GetMethod("go",flags).Invoke(w,new object[]{3});
   w.Measure(new Size(1280,800));w.Arrange(new Rect(0,0,1280,800));
  }
  Check((int)config.GetType().GetField("startPage").GetValue(config)==0);
  var initialStream=type.GetField("stream084",flags).GetValue(w);
  Check(!(bool)type.GetMethod("navigate084",flags).Invoke(w,new object[]{"view.nodes"}));
  Check(initialStream.Equals(type.GetField("stream084",flags).GetValue(w)));
  Console.WriteLine("PASS 3 home layouts + controls constructed, saved preference unchanged, unsupported view guarded");
  w.ShowInTaskbar=false;w.Opacity=0;w.Show();
  Func<string,object[],object> call=(name,x)=>type.GetMethod(name,flags).Invoke(w,x);
  Func<string,object> get=name=>type.GetField(name,flags).GetValue(w);
  var current=(float[])type.GetProperty("val",flags).GetValue(w,null);
  var savedCulture=System.Threading.Thread.CurrentThread.CurrentCulture;
  var scaleTest=new System.Windows.Controls.Slider{Minimum=-12,Maximum=12,SmallChange=.1};
  Func<string,bool> parseNumber=text=>(bool)call("number084",new object[]{text,scaleTest});
  try{
   System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("de-DE");
   Check(parseNumber("-2,55")&&scaleTest.Value==-2.6&&parseNumber("2.55")&&scaleTest.Value==2.6);
   foreach(string invalid in new[]{"NaN","Infinity","-12.001","12.01","1.2,3","","1e0"})Check(!parseNumber(invalid)&&scaleTest.Value==2.6);
  }finally{System.Threading.Thread.CurrentThread.CurrentCulture=savedCulture;}
  var sourceWindow=PresentationSource.FromVisual(w);
  var initialValues=(float[])current.Clone();
  for(int style=0;style<3;style++){
   config.GetType().GetField("controlStyle").SetValue(config,style);
   var dsp=(FrameworkElement)call("slider",new object[]{0,"音高",-12,12});
   dsp.Measure(new Size(480,80));dsp.Arrange(new Rect(0,0,480,80));
   int writes=0;float readback=0;
   Action<float> sink=sample=>{readback=sample;writes++;};
   var busGrid=(System.Windows.Controls.Grid)call("stripFader",new object[]{-4f,sink,true});
   var strip=(FrameworkElement)call("stripFader",new object[]{-4f,sink,false});
   strip.Measure(new Size(165,260));strip.Arrange(new Rect(0,0,165,260));
   Check(writes==0&&current.SequenceEqual(initialValues)&&(bool)get("sendMuted"));
   var widget=(FrameworkElement)busGrid.Children[0];
   Check(style==0?widget is System.Windows.Controls.Slider:style==1?widget.Focusable:buttonText(widget,"+"));
   var keys=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,sourceWindow,0,System.Windows.Input.Key.Up);
   keys.RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent;widget.RaiseEvent(keys);
   Check(keys.Handled&&writes==1&&readback==-3.9f);
   if(style==2){
    var plus=((System.Windows.Controls.Grid)widget).Children.OfType<System.Windows.Controls.Button>().Single(b=>b.Content.ToString()=="+");
    plus.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    Check(writes==2&&readback==-3.8f);
   }
  }
  Console.WriteLine("PASS R37 three styles, no construction writes, routed keyboard and step button, locale decimals, half-away rounding and bounds");
  float start=current[0];current[0]=6;
  call("observeDesk",null);
  const string legacy="{\"current\":{\"values\":[2,1,100,1,1,0,1],\"mic\":\"mock\"},\"presets\":{}}";
  var candidate=(System.Collections.IDictionary)call("planImport084",new object[]{legacy});
  Check(candidate.Count==1);
  call("commitDsp084",new object[]{candidate});
  Check(((System.Collections.IDictionary)call("planImport084",new object[]{legacy})).Count==1);
  Check(((System.Collections.IDictionary)call("planImport084",new object[]{legacy.Replace("[2,1","[4,1")})).Count==2);
  try{call("planImport084",new object[]{legacy.Replace("[2,1","[99,1")});throw new Exception("bad import");}
  catch(TargetInvocationException){}
  Console.WriteLine("PASS DSP preset import, conflict, duplicate and invalid input");
  call("openVisual",null);
  call("stepDesk",new object[]{false});
  Check(current[0]==start);
  Window desk=(Window)get("visual");
  desk.UpdateLayout();
  if(Environment.GetEnvironmentVariable("VM_DESK_IMAGE")=="1"){
   var img=new System.Windows.Media.Imaging.RenderTargetBitmap((int)desk.ActualWidth,(int)desk.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   img.Render(desk);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));
   using(var dest=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"desk.png")))png.Save(dest);
  }
  Check(((System.Windows.Controls.Canvas)get("surface")).Children.Count==6);
  var tone=Enumerable.Range(0,480).Select(i=>(float)Math.Sin(2*Math.PI*i/48)).ToArray();
  var pts=(System.Windows.Media.PointCollection)call("trace084",new object[]{tone,0,480,true,0});
  Check(pts.Count==240&&pts[9].Y<.1&&pts[9].X==20&&pts[49].Y>190);
  var clamp=(Rect)call("clamp084",new object[]{new Rect(-1600,0,1600,900),4000.0,-999.0,1700.0,1100.0});
  Check(clamp==new Rect(-1600,0,1600,900));
  float before=((float[])call("postFrame",null))[0];
  call("setDryDesk",new object[]{false});
  call("editPost",new object[]{0,-7f});
  call("editPost",new object[]{0,-8f});
  Check(((float[])call("postFrame",null))[0]==before);
  call("stepDesk",new object[]{false});
  Check(((float[])get("draft"))[0]==before);
  call("stepDesk",new object[]{true});
  call("setDryDesk",new object[]{true});
  Check(((float[])call("postFrame",null))[0]==-8f);
  call("stepDesk",new object[]{false});
  Check(((float[])call("postFrame",null))[0]==before);
  call("setDryDesk",new object[]{false});
  call("editPost",new object[]{0,-15f});
  call("setDryDesk",new object[]{false});
  call("stepDesk",new object[]{true});
  Check(((float[])call("postFrame",null))[0]==-8f);
  call("stepDesk",new object[]{false});
  Action<string> press=label=>{
   var history=(System.Windows.Controls.StackPanel)call("historyPanel",null);
   var button=history.Children.OfType<System.Windows.Controls.Grid>()
    .SelectMany(g=>g.Children.OfType<System.Windows.Controls.Button>())
    .First(b=>b.Content.ToString().Contains(label));
   Check(button.IsEnabled);button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  };
  call("editPost",new object[]{0,-4f});press("存入 A");press("存快照");
  call("editPost",new object[]{0,-9f});press("存入 B");
  press("切换 A");Check(((float[])call("postFrame",null))[0]==-4f);
  press("切换 B");Check(((float[])call("postFrame",null))[0]==-9f);
  var plan=get("deskPlan");
  plan.GetType().GetField("simple").SetValue(plan,true);
  call("rebuildDesk",null);
  Check(((System.Windows.Controls.Canvas)get("surface")).Children.Count==3);
  plan.GetType().GetField("simple").SetValue(plan,false);
  var p=((Array)plan.GetType().GetField("parts").GetValue(plan)).GetValue(1);
  p.GetType().GetField("floating").SetValue(p,true);
  p.GetType().GetField("screen").SetValue(p,"missing-device");
  p.GetType().GetField("left").SetValue(p,11900.0);
  call("rebuildDesk",null);
  var detached=((Window[])get("floats"))[1];
  Check(detached.IsVisible && detached.Left<SystemParameters.VirtualScreenWidth+SystemParameters.VirtualScreenLeft);
  call("savePlan",null);
  Check((string)p.GetType().GetField("screen").GetValue(p)=="missing-device");
  p.GetType().GetField("left").SetValue(p,120d);
  p.GetType().GetField("top").SetValue(p,80d);
  foreach(double scale in new[]{1.25,1.5,2.0}){
   var restored=(Rect)call("resolveDesk084",new object[]{p,new Rect(-1920,-200,1920,1080),scale,false});
   Check(restored==new Rect(-1920+120*scale,-200+80*scale,440*scale,Math.Floor(390*scale)));
   Check((Rect)call("resolveDesk084",new object[]{p,new Rect(0,0,300,150),scale,false})==new Rect(0,0,300,150));
  }
  var mainLayout=plan.GetType().GetField("main").GetValue(plan);
  var compactLayout=plan.GetType().GetField("compact").GetValue(plan);
  Check(mainLayout!=compactLayout);
  var leftField=mainLayout.GetType().GetField("left");
  var beforeSwitch=leftField.GetValue(mainLayout);
  plan.GetType().GetField("simple").SetValue(plan,true);
  call("rebuildDesk",null);call("storeLayout084",new object[]{true});
  Check(leftField.GetValue(mainLayout).Equals(beforeSwitch)&&(bool)p.GetType().GetField("floating").GetValue(p));
  plan.GetType().GetField("simple").SetValue(plan,false);call("rebuildDesk",null);
  Check(((Window[])get("floats"))[1].IsVisible&&(string)p.GetType().GetField("screen").GetValue(p)=="missing-device");
  Console.WriteLine("PASS R02 explicit compact save preserves professional bounds and detached target");
  var streamBefore=get("stream084");
  call("setDryDesk",new object[]{false});
  call("editPost",new object[]{0,-16f});
  for(int themeIndex=0;themeIndex<4;themeIndex++){
   call("setPalette",new object[]{themeIndex});
   var floating=((Window[])get("floats"))[1];
   Check(floating!=null&&floating.Background==w.Background&&desk.Background==w.Background);
   Check((bool)get("previewOnly")&&((float[])get("draft"))[0]==-16f&&streamBefore.Equals(get("stream084")));
  }
  Console.WriteLine("PASS four palette changes synchronize floating EQ and preserve ear draft and stream");
  string community=data.Replace("\"culture\"","\"baseCulture\":\"en\",\"culture\"").Replace("\"Atelier\"","\"Atelier\",\"other.test\":\"Unknown\"");
  call("changeLocale084",new object[]{3,community});
  Check(desk.Title.Contains("Atelier")&&((Window[])get("floats"))[1].Title.Contains("Post EQ"));
  Check(((System.Collections.IDictionary)get("pack084")).Count==1);
  string languageFile=Path.Combine((string)h.GetValue(null),"community.json");
  foreach(string invalidText in new[]{"../file.txt","www.example.org","\\u202Eabc","{wrong}","file:/asset","<img>"}){
   try{call("changeLocale084",new object[]{3,community.Replace("Atelier",invalidText)});throw new Exception("invalid language accepted");}
   catch(TargetInvocationException ex){Check(ex.InnerException is InvalidDataException);}
  }
  Check(File.ReadAllText(languageFile)==community&&desk.Title.Contains("Atelier"));
  call("changeLocale084",new object[]{1,null});
  Check(desk.Title.Contains("視覺化工作區")&&((Window[])get("floats"))[1].Title.Contains("後級均衡"));
  call("changeLocale084",new object[]{0,null});
  Check(desk.Title.Contains("可视化工作区")&&streamBefore.Equals(get("stream084"))&&(bool)get("previewOnly")&&((float[])get("draft"))[0]==-16f);
  call("setDryDesk",new object[]{false});
  Console.WriteLine("PASS R66 community fallback, unknown key, malformed pack isolation, live floating title, stream and ear-only draft");
  Check((string)p.GetType().GetField("screen").GetValue(p)=="missing-device");
  call("storeLayout084",new object[]{true});
  Check((string)p.GetType().GetField("screen").GetValue(p)!="missing-device");
  Console.WriteLine("PASS R02 disconnected target retained across automatic saves, explicit adoption and synthetic negative-origin DPI bounds");
  desk.Close();
  call("openVisual",null);
  press(":");Check(((float[])call("postFrame",null))[0]==-4f);
  Func<float[]> frame=()=> (float[])call("postFrame",null);
  float pitch=frame()[12],form=frame()[13];
  call("editPost",new object[]{12,7f});call("editPost",new object[]{13,2f});
  call("stepDesk",new object[]{false});Check(frame()[12]==7&&frame()[13]==form);
  call("stepDesk",new object[]{false});Check(frame()[12]==pitch);
  call("stepDesk",new object[]{true});Check(frame()[12]==7);
  var guard=get("memory");
  var undoGuard=(System.Collections.IList)guard.GetType().GetField("undo").GetValue(guard);
  var redoGuard=(System.Collections.IList)guard.GetType().GetField("redo").GetValue(guard);
  var beforeFrame=(float[])frame().Clone();var beforeDraft=((float[])get("draft")).ToArray();
  int undoCount=undoGuard.Count,redoCount=redoGuard.Count;
  var rejected=(float[])beforeFrame.Clone();rejected[0]+=1f;
  type.GetField("rejectHostNext084",flags).SetValue(w,true);
  call("recallDesk",new object[]{rejected});
  Check(frame().SequenceEqual(beforeFrame)&&((float[])get("draft")).SequenceEqual(beforeDraft));
  Check(undoGuard.Count==undoCount&&redoGuard.Count==redoCount);
  Check(!(bool)type.GetField("rejectHostNext084",flags).GetValue(w));
  type.GetField("rejectHostNext084",flags).SetValue(w,true);
  call("stepDesk",new object[]{false});
  Check(frame().SequenceEqual(beforeFrame)&&((float[])get("draft")).SequenceEqual(beforeDraft));
  Check(undoGuard.Count==undoCount&&redoGuard.Count==redoCount);
  Console.WriteLine("PASS host-rejected group restore keeps frame, draft and both history stacks");
  var old=frame().Take(12).ToArray();old[0]=-6;
  call("recallDesk",new object[]{old});Check(frame()[0]==-6&&frame()[12]==7);
  call("setDryDesk",new object[]{false});call("editPost",new object[]{12,-9f});
  Check(((float[])get("draft"))[12]==7);call("setDryDesk",new object[]{false});
  call("setDryDesk",new object[]{false});call("editPost",new object[]{0,-8f});
  Check(frame()[0]==-6&&((float[])get("draft"))[0]==-8f);
  type.GetField("rejectHostNext084",flags).SetValue(w,true);
  call("setDryDesk",new object[]{true});
  Check((bool)get("previewOnly")&&frame()[0]==-6&&((float[])get("draft"))[0]==-8f);
  Check(!(bool)type.GetField("rejectHostNext084",flags).GetValue(w));
  call("setDryDesk",new object[]{false});
  Console.WriteLine("PASS failed preview apply stays in draft and preserves the real-time frame");
  Action<bool,bool> engine=(ai,reference)=>{
   call("selectEngine",new object[]{ai,reference});call("tickDesk",new object[]{null,EventArgs.Empty});
  };
  engine(true,false);
  Check(frame()[12]==4);
  call("editPost",new object[]{12,-11f});call("editPost",new object[]{13,-61f});
  call("editPost",new object[]{14,1f});call("editPost",new object[]{15,14f});
  call("editPost",new object[]{16,320f});call("editPost",new object[]{17,5f});
  Check(frame()[12]==-11&&frame()[13]==-61&&frame()[14]==1&&frame()[15]==14&&frame()[16]==320&&frame()[17]==5);
  call("editPost",new object[]{25,110f});Check(frame()[25]==110);
  call("editPost",new object[]{25,111f});Check(frame()[25]==110);
  type.GetField("running",flags).SetValue(w,true);
  try{call("stepDesk",new object[]{false});Check(frame()[25]==110);}
  finally{type.GetField("running",flags).SetValue(w,false);}
  call("stepDesk",new object[]{false});Check(frame()[25]==0);
  var conf=get("conf");
  conf.GetType().GetField("modelDir").SetValue(conf,Path.Combine((string)h.GetValue(null),"other"));
  call("tickDesk",new object[]{null,EventArgs.Empty});
  var mem=get("memory");
  Check(((System.Collections.IList)mem.GetType().GetField("undo").GetValue(mem)).Count==0);
  conf.GetType().GetField("modelDir").SetValue(conf,"");
  call("tickDesk",new object[]{null,EventArgs.Empty});
  engine(true,true);
  Check(frame()[12]==0);
  call("editPost",new object[]{12,-3f});Check(frame()[12]==-3);
  engine(true,false);Check(frame()[12]==-11);
  call("stepDesk",new object[]{false});Check(frame()[17]==0);
  engine(false,false);Check(frame()[12]==7);
  call("speed084",new object[]{0});Check((int)call("currentSpeed",null)==0);
  call("speed084",new object[]{3});Check((int)call("currentSpeed",null)==3);
  var budgets=new ulong[]{0,1,90,100,0,0,1,2,400,0,0,0};
  Check((double)call("budgetPressure084",new object[]{budgets,2,null})==90);
  budgets[3]=0;Check((double)call("budgetPressure084",new object[]{budgets,2,null})==-1);
  Check((double)call("mergeLoad084",new object[]{30d,-1d,true})==-1);
  Check((double)call("mergeLoad084",new object[]{89d,-1d,true})==89);
  Check((double)call("mergeLoad084",new object[]{30d,90d,false})==90);
  for(int j=0;j<2;j++)call("adjust084",new object[]{91d,false,false});
  Check((int)get("stage084")==1);
  for(int j=0;j<9;j++)call("adjust084",new object[]{30d,false,false});
  call("adjust084",new object[]{-1d,false,false});
  Check((int)get("stage084")==1&&(int)get("calm084")==0);
  type.GetField("game084",flags).SetValue(w,true);
  for(int j=0;j<10;j++)call("adjust084",new object[]{30d,false,false});
  Check((int)get("stage084")==1);
  type.GetField("game084",flags).SetValue(w,false);
  Console.WriteLine("PASS R24 per-adapter budget ratio, zero budget, missing resets recovery and game floor");
  for(int j=0;j<10;j++)call("adjust084",new object[]{30d,false,false});
  Check((int)get("stage084")==0);
  engine(true,false);
  config.GetType().GetField("retry084").SetValue(config,true);
  Check((bool)call("mayRetry",new object[]{7}));
  Check(!(bool)call("retryConsent084",null));
  type.GetField("emergency",flags).SetValue(w,true);
  Check(!(bool)call("mayRetry",new object[]{7}));
  type.GetField("emergency",flags).SetValue(w,false);
  config.GetType().GetField("fallback084").SetValue(config,"清晰通话");
  call("useBackup084",null);Check(!(bool)get("aiMode")&&(bool)get("sendMuted")&&((float[])type.GetProperty("val",flags).GetValue(w,null))[2]==100);
  Console.WriteLine("PASS speed profiles, load hysteresis, retry interlock, explicit wet-only backup");
  Console.WriteLine("PASS DSP pitch, formant, legacy snapshot, RVC controls, restart lock, MeanVC2 isolation");
  Console.WriteLine("PASS spectrum 1 kHz, A/B, snapshot restore and compact layout");
  Check(((Window[])get("floats"))[1]!=null);
  ((Window[])get("floats"))[1].Close();
  w.Dispatcher.Invoke(new Action(delegate{}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
  Check(((System.Windows.Controls.Canvas)get("surface")).Children.Count==6);
  ((Window)get("visual")).Close();
  Console.WriteLine("PASS WPF workspace, float, re-dock, missing display, preview, undo/redo and apply");
  type.GetMethod("emergencyAction",flags).Invoke(w,new object[]{false});
  Check((bool)type.GetField("emergency",flags).GetValue(w));
  Console.WriteLine("CABLE enumerated: "+type.GetField("hasCable",flags).GetValue(w));
  w.Close();
  var reopened=(Window)Activator.CreateInstance(type,true);
  Check((int)type.GetProperty("paletteId",flags).GetValue(reopened,null)==3);
  reopened.Close();
  var oldHome=(string)h.GetValue(null);
  var beforeImport=Path.Combine(oldHome,"preferences-v084.json.before-import");
  Check(File.Exists(beforeImport));
  var migTarget=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vm-r64-target-"+Guid.NewGuid().ToString("N"));
  var migSource=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vm-r64-source-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(migTarget);
  Directory.CreateDirectory(Path.Combine(migSource,"Dubbing-083"));
  string targetCfg=Path.Combine(migTarget,"preferences-v084.json");
  string targetProject=Path.Combine(migTarget,"Dubbing-084.json");
  File.Copy(beforeImport,targetCfg);
  string oldProject=Path.Combine(oldHome,"Dubbing-084.json");
  Check(File.Exists(oldProject));
  File.Copy(oldProject,targetProject);
  byte[] oldCfgBytes=File.ReadAllBytes(targetCfg),oldProjectBytes=File.ReadAllBytes(targetProject);
  string oldCfgText=File.ReadAllText(Path.Combine(oldHome,"preferences-v084.json"));
  Check(oldCfgText.Contains("\"studioLive\":false"));
  string sourceCfgText=oldCfgText.Replace("\"studioLive\":false","\"studioLive\":true");
  File.WriteAllText(Path.Combine(migSource,"preferences-v083.json"),sourceCfgText,new UTF8Encoding(false));
  string srcWav=Path.Combine(migSource,"Dubbing-083","old.wav");
  type.GetMethod("writeClip",flags).Invoke(null,new object[]{srcWav,new float[4800]});
  long stamp=File.GetLastWriteTimeUtc(srcWav).Ticks;
  string esc=srcWav.Replace("\\","\\\\");
  string assetId="0123456789abcdef0123456789abcdef";
  string sourceProject="{\"next\":2,\"assets\":[{\"id\":\""+assetId+"\",\"path\":\""+esc+"\",\"source\":\"原声\",\"prompt\":\"\",\"name\":\"old.wav\",\"model\":\"\",\"start\":0,\"end\":4800,\"stamp\":"+stamp+"}],\"lines\":[{\"id\":1,\"pause\":300,\"text\":\"迁移测试\",\"role\":\"旁白\",\"card\":\"\",\"note\":\"\",\"audio\":\""+esc+"\",\"old\":\"\",\"version\":\"\",\"failure\":\"\",\"locked\":true,\"gain\":0}],\"active\":\"\",\"draft\":\"\",\"review\":\"\"}";
  File.WriteAllText(Path.Combine(migSource,"Dubbing-083.json"),sourceProject,new UTF8Encoding(false));
  Func<string,string> sha=path=>Convert.ToBase64String(SHA256.Create().ComputeHash(File.ReadAllBytes(path)));
  string srcCfgHash=sha(Path.Combine(migSource,"preferences-v083.json")),srcProjHash=sha(Path.Combine(migSource,"Dubbing-083.json"));
  h.SetValue(null,migTarget);
  var migWin=(Window)Activator.CreateInstance(type,true);
  var planMethod=type.GetMethod("planProfile084",flags);
  var applyMethod=type.GetMethod("applyProfile084",flags);
  string unused=Path.Combine(migSource,"Dubbing-083","unused.txt");
  File.WriteAllText(unused,"never import");
  string project083=Path.Combine(migSource,"Dubbing-083.json");
  foreach(string badProject in new[]{sourceProject.Replace("\"end\":4800","\"end\":4801"),sourceProject.Replace("\"card\":\"\"","\"card\":\"absent\""),sourceProject.Replace("\"next\":2","\"next\":1"),sourceProject.Replace(stamp.ToString(),"1")}){
   File.WriteAllText(project083,badProject,new UTF8Encoding(false));
   bool refused=false;
   try{planMethod.Invoke(migWin,new object[]{migSource});}catch(TargetInvocationException ex){refused=ex.InnerException is InvalidDataException;}
   Check(refused);
  }
  File.WriteAllText(project083,sourceProject,new UTF8Encoding(false));
  var migPlan=planMethod.Invoke(migWin,new object[]{migSource});
  object incoming=migPlan.GetType().GetField("config").GetValue(migPlan);
  object local=getConfig(type,migWin);
  Func<object,string,object> member=(o,k)=>o.GetType().GetField(k,flags).GetValue(o);
  Action<object,string,object> assign=(o,k,newValue)=>o.GetType().GetField(k,flags).SetValue(o,newValue);
  Func<object,System.Collections.IDictionary> presetsOf=o=>(System.Collections.IDictionary)member(o,"presets");
  var oldNamed=presetsOf(incoming);var currentNamed=presetsOf(local);
  oldNamed.Add("A-test",member(incoming,"current"));currentNamed.Add("A-test",member(local,"current"));
  oldNamed.Add("B-test",member(incoming,"current"));currentNamed.Add("B-test",member(incoming,"current"));
  float[] incomingValues=(float[])member(member(incoming,"current"),"values");
  float originalValue=incomingValues[0];incomingValues[0]=((float[])member(member(local,"current"),"values"))[0]==4?3:4;
  object selectedBefore=member(incoming,"selected");assign(incoming,"selected","A-test");
  var options=(System.Collections.IList)type.GetMethod("migrationRows084",flags).Invoke(migWin,new object[]{incoming});
  object conflict=options.Cast<object>().Single(o=>(string)member(o,"key")=="A-test");
  Check((int)member(conflict,"choice")==0&&(bool)member(options.Cast<object>().Single(o=>(string)member(o,"key")=="B-test"),"same"));
  Func<bool,object> merge=preferences=>type.GetMethod("mergeMigration084",flags).Invoke(migWin,new object[]{incoming,options,preferences});
  Check(((float[])member(presetsOf(merge(false))["A-test"],"values"))[0]!=incomingValues[0]);
  Check((string)member(merge(true),"selected")== (string)member(local,"selected"));
  assign(conflict,"choice",2);
  foreach(string name in new[]{" B-test ","自然男声"," "}){
   assign(conflict,"alias",name);
   try{merge(true);throw new Exception("accepted invalid alias");}
   catch(TargetInvocationException ex){Check(ex.InnerException is InvalidDataException);}
  }
  assign(conflict,"alias","  A-import  ");
  var merged=merge(true);
  Check(presetsOf(merged).Contains("A-import")&&!currentNamed.Contains("A-import")&&(string)member(merged,"selected")=="A-import");
  assign(conflict,"choice",1);
  Check(((float[])member(presetsOf(merge(false))["A-test"],"values"))[0]==incomingValues[0]);
  Console.WriteLine("PASS R64 identical skip, keep, reserved/duplicate rejection, rename with selection, explicit replace");
  migWin.ShowInTaskbar=false;migWin.Left=-30000;migWin.Top=-30000;migWin.ShowActivated=false;migWin.Show();
  bool opened=false;
  migWin.Dispatcher.BeginInvoke(new Action(delegate{
   var preview=migWin.OwnedWindows.Cast<Window>().Single(q=>q.Title.Contains("0.8.3"));
   preview.UpdateLayout();opened=preview.ActualHeight>350&&preview.ActualWidth>600;preview.Close();
  }),System.Windows.Threading.DispatcherPriority.Loaded);
  Check(!(bool)type.GetMethod("previewMigration084",flags).Invoke(migWin,new object[]{migPlan})&&opened);
  Check(File.ReadAllBytes(targetCfg).SequenceEqual(oldCfgBytes)&&File.ReadAllBytes(targetProject).SequenceEqual(oldProjectBytes));
  Console.WriteLine("PASS R64 WPF preview opened and cancelled without profile writes");
  oldNamed.Remove("A-test");oldNamed.Remove("B-test");currentNamed.Remove("A-test");currentNamed.Remove("B-test");
  incomingValues[0]=originalValue;assign(incoming,"selected",selectedBefore);
  File.AppendAllText(project083," ");
  bool stale=false;
  try{applyMethod.Invoke(migWin,new object[]{migPlan,0});}catch(TargetInvocationException ex){stale=ex.InnerException is IOException;}
  Check(stale&&File.ReadAllBytes(targetCfg).SequenceEqual(oldCfgBytes)&&!File.Exists(Path.Combine(migTarget,"profile-migration-084.json")));
  File.WriteAllText(project083,sourceProject,new UTF8Encoding(false));
  Console.WriteLine("PASS R64 rejects invalid cue, card, stamp, audio bounds and stale preview");
  bool crashed=false;
  try{applyMethod.Invoke(migWin,new object[]{migPlan,1});}
  catch(TargetInvocationException ex){crashed=ex.InnerException is IOException;}
  Check(crashed);
  string marker=Path.Combine(migTarget,"profile-migration-084.json");
  Check(File.Exists(marker));
  Check(!File.ReadAllBytes(targetCfg).SequenceEqual(oldCfgBytes));
  Check(File.ReadAllBytes(targetProject).SequenceEqual(oldProjectBytes));
  string assetDir=(string)migPlan.GetType().GetField("assetDir").GetValue(migPlan);
  Check(Directory.Exists(assetDir)&&!File.Exists(Path.Combine(assetDir,"unused.txt"))&&Directory.GetFiles(assetDir).Length==1);
  string backup=Directory.GetFiles(Path.Combine(migTarget,"Migration084"),"dubbing.bak",SearchOption.AllDirectories).Single();
  byte[] originalBackup=File.ReadAllBytes(backup);
  File.AppendAllText(backup,"damage");
  string activeHash=sha(targetCfg);
  Check(!(bool)type.GetMethod("recoverMigration084",flags).Invoke(migWin,null));
  Check(File.Exists(marker)&&sha(targetCfg)==activeHash&&File.ReadAllBytes(targetProject).SequenceEqual(oldProjectBytes));
  var lockedWindow=(Window)Activator.CreateInstance(type,true);
  Check(!(bool)member(lockedWindow,"logged")&&(bool)member(lockedWindow,"readOnlyMigration")&&!(bool)member(lockedWindow,"canSave"));
  Check(lockedWindow.Content is System.Windows.Controls.ScrollViewer);
  Func<Window,string> readStatus=window=>(string)type.GetMethod("describeRecovery084",flags).Invoke(window,null);
  string statusText=readStatus(lockedWindow);
  Check(statusText.Contains("摘要不符")&&!statusText.Contains(migTarget)&&!statusText.Contains("迁移测试"));
  lockedWindow.Close();
  byte[] originalMarker=File.ReadAllBytes(marker);
  File.WriteAllText(marker,"{broken");
  var damagedWindow=(Window)Activator.CreateInstance(type,true);
  Check(readStatus(damagedWindow).Contains("无法验证")&&!(bool)member(damagedWindow,"logged"));
  damagedWindow.Close();
  Check(File.ReadAllText(marker)=="{broken"&&sha(targetCfg)==activeHash&&File.ReadAllBytes(targetProject).SequenceEqual(oldProjectBytes));
  File.WriteAllBytes(marker,originalMarker);
  Console.WriteLine("PASS R64 read-only launch on invalid journal or damaged backup, redacted status and unchanged files");
  File.WriteAllBytes(backup,originalBackup);
  Console.WriteLine("PASS R64 damaged second backup leaves both current files untouched");
  type.GetField("logged",flags).SetValue(migWin,false);
  migWin.Close();
  var migRestart=(Window)Activator.CreateInstance(type,true);
  Check(!File.Exists(marker));
  Check(File.ReadAllBytes(targetCfg).SequenceEqual(oldCfgBytes));
  Check(File.ReadAllBytes(targetProject).SequenceEqual(oldProjectBytes));
  Check(!Directory.Exists(assetDir));
  Check(sha(Path.Combine(migSource,"preferences-v083.json"))==srcCfgHash);
  Check(sha(Path.Combine(migSource,"Dubbing-083.json"))==srcProjHash);
  var secondPlan=planMethod.Invoke(migRestart,new object[]{migSource});
  try{applyMethod.Invoke(migRestart,new object[]{secondPlan,2});throw new Exception("no simulated interruption");}
  catch(TargetInvocationException ex){Check(ex.InnerException is IOException);}
  string dir2=(string)secondPlan.GetType().GetField("assetDir").GetValue(secondPlan);
  string other=Path.Combine(dir2,"other.txt");
  File.WriteAllText(other,"preserve");
  Check((bool)type.GetMethod("recoverMigration084",flags).Invoke(migRestart,null));
  Check(File.ReadAllText(other)=="preserve"&&!File.Exists(Path.Combine(dir2,"old.wav")));
  Check(!File.Exists(marker)&&File.ReadAllBytes(targetCfg).SequenceEqual(oldCfgBytes)&&File.ReadAllBytes(targetProject).SequenceEqual(oldProjectBytes));
  Console.WriteLine("PASS R64 second interruption restores both files and preserves unrelated files");
  var plan2=planMethod.Invoke(migRestart,new object[]{migSource});
  applyMethod.Invoke(migRestart,new object[]{plan2,0});
  type.GetMethod("openProfile",flags).Invoke(migRestart,null);
  var migConfig=getConfig(type,migRestart);
  Check((bool)migConfig.GetType().GetField("studioLive").GetValue(migConfig));
  var migProject=type.GetField("project",flags).GetValue(migRestart);
  var migLines=(System.Collections.IList)migProject.GetType().GetField("lines").GetValue(migProject);
  var migAssets=(System.Collections.IList)migProject.GetType().GetField("assets").GetValue(migProject);
  Check(migLines.Count==1&&migAssets.Count==1);
  var migAsset=migAssets[0];
  string newAudio=(string)migAsset.GetType().GetField("path").GetValue(migAsset);
  Check(newAudio.StartsWith(Path.Combine(migTarget,"Dubbing-084"),StringComparison.OrdinalIgnoreCase)&&File.Exists(newAudio));
  var samples=(float[])type.GetMethod("readAsset",flags).Invoke(migRestart,new object[]{migAsset});
  Check(samples.Length==4800);
  Check((string)migLines[0].GetType().GetField("audio").GetValue(migLines[0])==newAudio);
  Check(sha(Path.Combine(migSource,"preferences-v083.json"))==srcCfgHash);
  Check(sha(Path.Combine(migSource,"Dubbing-083.json"))==srcProjHash);
  type.GetField("logged",flags).SetValue(migRestart,false);
  migRestart.Close();
  h.SetValue(null,oldHome);
  Console.WriteLine("PASS R64 whole-profile migration, simulated interrupt rollback and asset remap");
  var job=type.GetMethod("offlineJob084",flags);
  var opts=Activator.CreateInstance(asm.GetType("Mix"));
  var req=new object[]{new float[4800],opts,new float[]{4,2,1,0,0,0,1},null,false};
  try{job.Invoke(null,req);throw new Exception("silence");}
  catch(TargetInvocationException e){Check(e.InnerException is InvalidDataException);}
  req[0]=Enumerable.Range(0,4800).Select(i=>(float)(.25*Math.Sin(i*.05))).ToArray();
  var converted=(float[])job.Invoke(null,req);
  Check(converted.Length==4800&&converted.Any(v=>Math.Abs(v)>.01f));
  Console.WriteLine("PASS failed silent job followed by isolated DSP job");
  if(Environment.GetEnvironmentVariable("VM_MODEL_TEST")=="1"){
   req[0]=Enumerable.Range(0,48000).Select(i=>(float)(.25*Math.Sin(i*.05))).ToArray();
   req[3]=args[0];
   var k=(float[])opts.GetType().GetField("k").GetValue(opts);k[18]=1;
   var interrupted=(object[])req.Clone();
   var longSource=new float[48000*45];
   for(int i=0;i<45;i++)Array.Copy((float[])req[0],0,longSource,i*48000,48000);
   interrupted[0]=longSource;
   var pending=System.Threading.Tasks.Task.Run(delegate{
    try{job.Invoke(null,interrupted);return false;}
    catch(TargetInvocationException ex){return ex.InnerException is InvalidDataException;}
   });
   bool killed=false;
   var timer=Stopwatch.StartNew();
   string query="SELECT ProcessId,CommandLine FROM Win32_Process WHERE Name='VoxMorph.exe' AND ParentProcessId="+Process.GetCurrentProcess().Id;
   using(var search=new System.Management.ManagementObjectSearcher(query)){
    while(!killed&&!pending.IsCompleted&&timer.ElapsedMilliseconds<15000){
     using(var rows=search.Get())
     foreach(System.Management.ManagementObject row in rows){
      if(!Convert.ToString(row["CommandLine"]).EndsWith("--offline-084"))continue;
      using(var child=Process.GetProcessById(Convert.ToInt32(row["ProcessId"]))){
       Check(string.Equals(child.MainModule.FileName,asm.Location,StringComparison.OrdinalIgnoreCase));
       while(!child.HasExited&&timer.ElapsedMilliseconds<15000){
        child.Refresh();
        if(child.Modules.Cast<ProcessModule>().Any(m=>m.ModuleName.Equals("onnxruntime.dll",StringComparison.OrdinalIgnoreCase))){
         System.Threading.Thread.Sleep(250);
         child.Kill();Check(child.WaitForExit(3000));killed=true;break;
        }
        System.Threading.Thread.Sleep(25);
       }
      }
      break;
     }
     System.Threading.Thread.Sleep(40);
    }
   }
   Check(killed&&pending.Wait(5000)&&pending.Result);
   Console.WriteLine("PASS killed owned offline RVC worker after ORT load, no partial result");
   Check(((float[])job.Invoke(null,req)).Any(v=>Math.Abs(v)>.0001f));
   Console.WriteLine("PASS RVC isolated 48000 generated samples");
   var embedding=new float[256];embedding[0]=1;opts.GetType().GetField("id").SetValue(opts,embedding);
   req[4]=true;
   Check(((float[])job.Invoke(null,req)).Any(v=>Math.Abs(v)>.0001f));
   Console.WriteLine("PASS MeanVC2 isolated synthetic vector (not speaker validation)");
  }
  Console.WriteLine("PASS guest isolated, DSP idle, no ORT, four palettes, persistence, emergency");
 }
}
