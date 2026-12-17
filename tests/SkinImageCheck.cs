using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;

static class SkinImageCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static Type app;
 static Window window;
 static object Call(string method,params object[] args){
  try{return app.GetMethod(method,flags).Invoke(window,args);}
  catch(TargetInvocationException e){throw e.InnerException;}
 }
 static object Get(object obj,string name){return obj.GetType().GetField(name,flags).GetValue(obj);}
 static void Reject(Action action){
  try{action();}catch(InvalidDataException){return;}
  throw new Exception("invalid theme accepted");
 }
 static void Check(bool value,string what){if(!value)throw new Exception(what);}
 static byte[] Picture(int width,int height,bool jpeg){
  var pixels=new byte[width*height*3];
  for(int i=0;i<width*height;i++)pixels[3*i+(i%width<width/2?0:2)]=255;
  var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr24,null,pixels,width*3);
  BitmapEncoder enc=jpeg?(BitmapEncoder)new JpegBitmapEncoder():new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bitmap));
  using(var dest=new MemoryStream()){enc.Save(dest);return dest.ToArray();}
 }
 static void RenderCheck(){
  Check(window.Background is DrawingBrush,"image brush");
  var v=new DrawingVisual();
  using(var dc=v.RenderOpen())dc.DrawRectangle(window.Background,null,new Rect(0,0,120,80));
  var output=new RenderTargetBitmap(120,80,96,96,PixelFormats.Pbgra32);
  output.Render(v);
  var px=new byte[120*80*4];output.CopyPixels(px,120*4,0);
  int left=(40*120+20)*4,right=(40*120+100)*4;
  Check(px[left]>px[right]&&px[left+2]<px[right+2],"image must be visible, left blue/right red");
 }
 [STAThread] static int Main(string[] args){
  try{Run(args);return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
 static void Run(string[] args){
  string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme-fixture-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  Directory.SetCurrentDirectory(args[0]);
  var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app=Assembly.LoadFrom(Path.Combine(args[0],"VoxMorph.exe")).GetTypes().Single(t=>t.Name=="MainWindow");
  app.GetField("home",flags).SetValue(null,root);
  window=(Window)Activator.CreateInstance(app,true);
  var file=Path.Combine(root,"pack.vxtheme");var json=new JavaScriptSerializer();
  for(int i=0;i<4;i++){
   Call("setPalette",i);
   foreach(bool jpeg in new[]{false,true}){
    string entry=jpeg?"background.jpg":"background.png";
    var theme=Call("copySkin");
    Call("setSkinImage",theme,Picture(128,80,jpeg),entry);
    Call("writeSkin",file,theme);
    using(var f=File.OpenRead(file))using(var z=new ZipArchive(f,ZipArchiveMode.Read)){
     Check(z.Entries.Count==2&&z.GetEntry(entry)!=null,"theme contents");
     using(var reader=new StreamReader(z.GetEntry("theme.json").Open())){
      var text=reader.ReadToEnd();
      Check(!text.Contains("imageKey")&&!text.Contains(root)&&!text.Contains("imageData"),"no private reference");
     }
    }
    var loaded=Call("readSkin",file);
    Call("applySkin",loaded);RenderCheck();
    Call("storeSkinImage",loaded);
    string persisted=json.Serialize(loaded);
    Check(persisted.Length<4096&&!persisted.Contains(root),"settings use reference");
    object restored=json.Deserialize(persisted,theme.GetType());
    Call("applySkin",restored);RenderCheck();
    var original=(Dictionary<string,string>)Get(theme,"tokens");
    var actual=(Dictionary<string,string>)Get(restored,"tokens");
    Check(original.All(kv=>actual[kv.Key]==kv.Value),"color mismatch");
    Call("writeSkin",file,restored);
    var key=(string)Get(restored,"imageKey");
    File.Delete(Path.Combine(root,"ThemeImages",key));
    Call("applySkin",json.Deserialize(persisted,theme.GetType()));
    Check(window.Background is LinearGradientBrush,"missing background fallback");
   }
  }
  Console.WriteLine("PASS 4 palettes x PNG/JPEG: pack, pixels, colors, local hash restore, re-export, missing image fallback");
  var skin=Call("copySkin");
  ((Dictionary<string,string>)Get(skin,"font"))["ui"]="../font.ttf";
  Reject(()=>Call("checkSkin",skin));
  Reject(()=>Call("setSkinImage",skin,Picture(4097,2,false),"background.png"));
  Reject(()=>Call("setSkinImage",skin,Picture(2,2305,true),"background.jpg"));
  Reject(()=>Call("setSkinImage",skin,new byte[2097153],"background.png"));
  Reject(()=>Call("setSkinImage",skin,Picture(32,32,false),"background.jpg"));
  Reject(()=>Call("setSkinImage",skin,new byte[24],"background.png"));
  foreach(string name in new[]{"../background.png","file:///bad.png","theme.json","unexpected.png","x.exe"}){
   Call("writeSkin",file,Call("copySkin"));
   using(var f=File.Open(file,FileMode.Open))using(var z=new ZipArchive(f,ZipArchiveMode.Update))z.CreateEntry(name);
   Reject(()=>Call("readSkin",file));
  }
  Console.WriteLine("PASS reject font path, image dimensions, size, format, corrupt bytes, traversal, duplicates and extras");
  var current=Call("copySkin");
  Call("setSkinImage",current,Picture(128,80,false),"background.png");
  Call("storeSkinImage",current);
  var conf=Get(window,"conf");conf.GetType().GetField("customSkin").SetValue(conf,current);
  Call("save");
  window.Close();
  window=(Window)Activator.CreateInstance(app,true);
  RenderCheck();
  Check(Get(Get(window,"conf"),"customSkin")!=null,"config restore");
  Console.WriteLine("PASS new guest window restored background from preferences and rendered both color regions");
  window.Close();
 }
}
