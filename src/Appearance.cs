using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using F=System.Windows.FrameworkElement;
partial class Config {public Skin084 customSkin;}
public class SkinBackground084 {public string mode,image;}
public class Skin084 {
 public SkinBackground084 background;
 public string imageKey;
 internal byte[] imageData;
 internal BitmapSource picture;
 public int schemaVersion=1;
 public string id="custom",name="我的主题";
 public string @base="builtin-light";
 public Dictionary<string,string> tokens=new Dictionary<string,string>();
 public Dictionary<string,string> font=new Dictionary<string,string>{{"ui","Microsoft YaHei UI"}};
 public int radius=9;
 public double panelOpacity=1;
}
partial class MainWindow {
 const int imageLimit084=2*1024*1024;
 static byte[] boundedImage(Stream source){
  using(var buf=new MemoryStream()){
   var chunk=new byte[16384];int n;
   while((n=source.Read(chunk,0,chunk.Length))>0){
    if(buf.Length+n>imageLimit084)throw new InvalidDataException("背景图或预览超过 2 MiB");
    buf.Write(chunk,0,n);
   }
   return buf.ToArray();
  }
 }
 static bool validImagePath(string path){
  return Regex.IsMatch(path??"", @"\A(?:[a-zA-Z0-9_-]+/)*[a-zA-Z0-9_-]+\.(?:png|jpe?g)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)
   &&path.Length<=160&&!string.Equals(path,"preview.png",StringComparison.OrdinalIgnoreCase);
 }
 static int big32(byte[] a,int pos){
  return a[pos]<<24|a[pos+1]<<16|a[pos+2]<<8|a[pos+3];
 }
 static BitmapSource decodeSkinImage(byte[] a,string path){
  if(a==null||a.Length<24||a.Length>imageLimit084)throw new InvalidDataException("主题图片长度无效");
  bool png=path.EndsWith(".png",StringComparison.OrdinalIgnoreCase);
  if(png){
   if(big32(a,0)!=unchecked((int)0x89504E47)||big32(a,4)!=0x0d0a1a0a)
    throw new InvalidDataException("PNG 文件内容与扩展名不符");
   int pos=8;
   while(pos<=a.Length-12){
    int length=big32(a,pos);
    if(length<0||length>a.Length-pos-12)throw new InvalidDataException("PNG 数据不完整");
    if(big32(a,pos+4)==0x6163544c)throw new InvalidDataException("不支持动画图片");
    pos+=length+12;
   }
   if(pos!=a.Length||big32(a,pos-8)!=0x49454E44)throw new InvalidDataException("PNG 结尾无效");
  }else if(a[0]!=255||a[1]!=216||a[2]!=255||a[a.Length-2]!=255||a[a.Length-1]!=217)
   throw new InvalidDataException("JPEG 文件内容与扩展名不符");
  // Inspect dimensions before allocating pixels. Copy only pixels, never EXIF or private paths.
  using(var input=new MemoryStream(a,false)){
   var flags=BitmapCreateOptions.IgnoreColorProfile|BitmapCreateOptions.DelayCreation;
   BitmapDecoder decoder=png?(BitmapDecoder)new PngBitmapDecoder(input,flags,BitmapCacheOption.None):
    new JpegBitmapDecoder(input,flags,BitmapCacheOption.None);
   if(decoder.Frames.Count!=1)throw new InvalidDataException("只支持单帧图片");
   var frame=decoder.Frames[0];int width=frame.PixelWidth,height=frame.PixelHeight;
   if(width<1||width>4096||height<1||height>2304)throw new InvalidDataException("图片尺寸上限为 4096 × 2304");
   var format=png?PixelFormats.Bgra32:PixelFormats.Bgr24;
   var converted=new FormatConvertedBitmap(frame,format,null,0);
   int stride=width*(format.BitsPerPixel/8);
   var pixels=new byte[stride*height];converted.CopyPixels(pixels,stride,0);
   var bitmap=BitmapSource.Create(width,height,96,96,format,null,pixels,stride);
   bitmap.Freeze();return bitmap;
  }
 }
 static void setSkinImage(Skin084 skin,byte[] bytes,string path){
  bool png=path.EndsWith(".png",StringComparison.OrdinalIgnoreCase);
  var pixels=decodeSkinImage(bytes,path);
  BitmapEncoder encoder=png?(BitmapEncoder)new PngBitmapEncoder():new JpegBitmapEncoder{QualityLevel=92};
  encoder.Frames.Add(BitmapFrame.Create(pixels));
  using(var data=new MemoryStream()){
   encoder.Save(data);
   if(data.Length>imageLimit084)throw new InvalidDataException("去除元数据后超过 2 MiB，请缩小图片");
   var normalized=data.ToArray();
   skin.picture=decodeSkinImage(normalized,path);
   skin.imageData=normalized;
  }
  skin.background=new SkinBackground084{mode="image",image=png?"background.png":"background.jpg"};
  skin.imageKey=null;
 }
 static string imageKey084(byte[] bytes){
  using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
 }
 string themeImages{get{return Path.Combine(home,"ThemeImages");}}
 void storeSkinImage(Skin084 skin){
  if(skin.imageData==null)return;
  var key=imageKey084(skin.imageData);Directory.CreateDirectory(themeImages);
  var file=Path.Combine(themeImages,key);
  if(!File.Exists(file)){
   var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{File.WriteAllBytes(temp,skin.imageData);File.Move(temp,file);}
   finally{if(File.Exists(temp))File.Delete(temp);}
  }
  using(var stream=File.OpenRead(file))if(imageKey084(boundedImage(stream))!=key)
   throw new InvalidDataException("本地图片校验失败，未替换当前主题");
  skin.imageKey=key;
 }
 void restoreSkinImage(Skin084 skin){
  if(skin.background==null||skin.background.mode!="image"||skin.picture!=null)return;
  try{
   if(!Regex.IsMatch(skin.imageKey??"",@"\A[A-F0-9]{64}\z"))throw new InvalidDataException();
   byte[] bytes;
   using(var input=File.OpenRead(Path.Combine(themeImages,skin.imageKey)))bytes=boundedImage(input);
   if(imageKey084(bytes)!=skin.imageKey)throw new InvalidDataException();
   skin.picture=decodeSkinImage(bytes,skin.background.image);
   skin.imageData=bytes;
  }catch{
   skin.background=null;skin.imageKey=null;
   error="主题图片缺失或损坏，已恢复原背景色";
  }
 }
 static Brush skinBrush(Skin084 skin){
  var t=skin.tokens;
  var first=parseColor(t["bg"]);var second=parseColor(t["bg2"]);
  if(skin.background!=null&&skin.background.mode=="solid")return new SolidColorBrush(first);
  var gradient=new LinearGradientBrush(first,second,45);
  if(skin.background==null||skin.background.mode!="image"||skin.picture==null)return gradient;
  // Bound every pixel by compositing against both black and white. Reduce
  // the photo's contribution until even the worst case keeps text readable.
  double weight=.45;
  for(;weight>.009;weight-=.01){
   try{
    foreach(var extreme in new[]{Colors.White,Colors.Black}){
     Color b=mixSkinColor(first,extreme,weight);
     contrast084(parseColor(t["ink"]),b,4.5);
     Color panel=mixSkinColor(b,parseColor(t["card"]),skin.panelOpacity);
     foreach(string key in new[]{"ink","sub","primary","bad","ok"})
      contrast084(parseColor(t[key]),panel,key=="ink"||key=="sub"?4.5:3);
    }
    break;
   }catch(InvalidDataException){}
  }
  if(weight<=.009)throw new InvalidDataException("背景图与文字对比不足，请调高面板不透明度或改色");
  var area=new Rect(0,0,skin.picture.PixelWidth,skin.picture.PixelHeight);var group=new DrawingGroup();
  using(var g=group.Open()){
   g.DrawRectangle(new SolidColorBrush(first),null,area);
   g.DrawRectangle(new ImageBrush(skin.picture){Stretch=Stretch.UniformToFill,Opacity=weight},null,area);
  }
  var brush=new DrawingBrush(group){Stretch=Stretch.UniformToFill};brush.Freeze();return brush;
 }
 static Color mixSkinColor(Color a,Color b,double portion){
  return Color.FromRgb((byte)(a.R*(1-portion)+b.R*portion),(byte)(a.G*(1-portion)+b.G*portion),(byte)(a.B*(1-portion)+b.B*portion));
 }
 static readonly string[] baseNames={"builtin-light","builtin-violet","builtin-studio","builtin-neon"};
 static readonly string[] fonts084={"Microsoft YaHei UI","Microsoft YaHei","Segoe UI","SimSun"};
 static readonly string[] mandatory={"card","ink","sub","line","primary","on","tint","side","field","warn","bad","ok"};
 static Color parseColor(string s){
  if(s==null||!Regex.IsMatch(s,@"\A#[0-9a-fA-F]{6}\z"))throw new InvalidDataException("请输入 #RRGGBB 颜色");
  return (Color)ColorConverter.ConvertFromString(s);
 }
 static double luminance084(Color c){
  Func<double,double> f=x=>x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
  return .2126*f(c.R/255d)+.7152*f(c.G/255d)+.0722*f(c.B/255d);
 }
 static void contrast084(Color c,Color b,double threshold){
  double a=luminance084(c)+.05,d=luminance084(b)+.05;
  if(Math.Max(a/d,d/a)<threshold)throw new InvalidDataException("对比不足，请调整背景、正文或强调色");
 }
 static void checkSkin(Skin084 s){
  if(s==null||s.schemaVersion!=1||!baseNames.Contains(s.@base)||!Regex.IsMatch(s.id??"",@"\A[a-z0-9._-]{1,48}\z")||
   string.IsNullOrWhiteSpace(s.name)||s.name.Length>48||s.name.Any(char.IsControl)||s.name.IndexOfAny("<>:/\\".ToCharArray())>=0||
   s.radius<0||s.radius>24||!(s.panelOpacity>=.8&&s.panelOpacity<=1)||s.font==null||s.font.Count!=1||!s.font.ContainsKey("ui")||!fonts084.Contains(s.font["ui"]))
   throw new InvalidDataException("主题版本、字体、名称或尺寸无效");
  var bgSpec=s.background;
  if(bgSpec!=null&&(bgSpec.mode=="image"?!validImagePath(bgSpec.image):
   (bgSpec.mode!="solid"&&bgSpec.mode!="gradient")||bgSpec.image!=null))throw new InvalidDataException("主题背景类型或图片路径无效");
  var t=s.tokens;
  if(t==null||t.Keys.Except(mandatory.Concat(new[]{"bg","bg2"})).Any()||mandatory.Any(k=>!t.ContainsKey(k)))throw new InvalidDataException("颜色键缺少或不受支持");
  foreach(var key in t.Keys)parseColor(t[key]);
  if(!t.ContainsKey("bg"))t["bg"]=t["side"];
  if(!t.ContainsKey("bg2"))t["bg2"]=t["bg"];
  var card=parseColor(t["card"]);double v=s.panelOpacity;
  foreach(string bg in new[]{"bg","bg2","field","side","tint","card"}){
   var b=parseColor(t[bg]);
   contrast084(parseColor(t["ink"]),b,4.5);
   if(bg=="tint")contrast084(parseColor(t["primary"]),b,3);
   if(bg=="bg"||bg=="bg2"||bg=="card"){
    var mixed=Color.FromRgb((byte)(v*card.R+(1-v)*b.R),(byte)(v*card.G+(1-v)*b.G),(byte)(v*card.B+(1-v)*b.B));
    foreach(var key in new[]{"ink","sub","primary","bad","ok"})contrast084(parseColor(t[key]),mixed,key=="ink"||key=="sub"?4.5:3);
   }
  }
  contrast084(parseColor(t["on"]),parseColor(t["primary"]),4.5);
 }
 void applySkin(Skin084 skin){
  checkSkin(skin);
  restoreSkinImage(skin);var background=skinBrush(skin);
  var family=new FontFamily(skin.font["ui"]);
  foreach(var key in mandatory)Resources[key]=brush(skin.tokens[key]);
  color("card").Opacity=skin.panelOpacity;
  Resources["radius"]=new CornerRadius(skin.radius);FontFamily=family;
  Foreground=color("ink");
  Background=background;
 }
 Skin084 copySkin(){
  if(conf.customSkin!=null){
   var copy=json.Deserialize<Skin084>(json.Serialize(conf.customSkin));
   copy.picture=conf.customSkin.picture;copy.imageData=conf.customSkin.imageData;
   restoreSkinImage(copy);return copy;
  }
  var s=new Skin084{@base=baseNames[paletteId]};
  foreach(string k in mandatory)s.tokens[k]="#"+((SolidColorBrush)color(k)).Color.ToString().Substring(3);
  s.tokens["bg"]=new[]{"#F3F6FC","#201638","#191B20","#080E1D"}[paletteId];
  s.tokens["bg2"]=paletteId==1?"#372754":s.tokens["bg"];
  return s;
 }
 void editSkin(){showSkin(copySkin());}
 void showSkin(Skin084 themeData){
  var w=new Window{Owner=this,Title="主题预览 · 保存后生效",Width=600,Height=620,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Resources=Resources};
  var panel=stack();var status=T("",14,"bad");
  var example=box(stack(T("VoxMorph",22,"ink",true),T("预览文字",15,"primary")));
  Action<string,string,Action<string>> field=(caption,value,change)=>{
   var input=new TextBox{Text=value,MinHeight=28,Padding=new Thickness(5)};
   input.TextChanged+=delegate{change(input.Text);};
   panel.Children.Add(row("160 *",T(caption,14),input));panel.Children.Add(gap(5));
  };
  var bgHelp=wrapNote("可选本地 PNG / JPEG，最大 4096 × 2304、2 MiB。导出会包含背景图。");
  panel.Children.Add(bgHelp);
  var kind=T("",14,"sub");
  Action refreshKind=delegate{
   kind.Text=themeData.background==null?"两色渐变":themeData.background.mode=="solid"?"纯色背景":
    themeData.picture==null?"两色渐变":"图片 · "+themeData.picture.PixelWidth+" × "+themeData.picture.PixelHeight;
  };
  Action<bool> plain=solid=>{
   themeData.picture=null;themeData.imageData=null;themeData.imageKey=null;
   themeData.background=solid?new SkinBackground084{mode="solid"}:null;
   refreshKind();status.Text="点击预览查看效果";
  };
  var pick=btn("选择背景图",delegate{
   var dialog=new Microsoft.Win32.OpenFileDialog{Filter="PNG / JPEG|*.png;*.jpg;*.jpeg"};
   if(dialog.ShowDialog(w)!=true)return;
   try{
    if(!localFolder(Path.GetDirectoryName(dialog.FileName)))throw new InvalidDataException("请使用本地图片");
    string ext=Path.GetExtension(dialog.FileName);
    if(!validImagePath("background"+ext))throw new InvalidDataException("仅支持 PNG / JPEG");
    using(var source=File.OpenRead(dialog.FileName))setSkinImage(themeData,boundedImage(source),ext);
    refreshKind();status.Text="点击预览查看效果";
   }catch(InvalidDataException e){status.Text=e.Message;}
    catch(Exception){status.Text="图片读取失败，请检查格式和尺寸";}
  },"accent");
  refreshKind();panel.Children.Add(kind);
  panel.Children.Add(row("* 8 * 8 *",pick,null,btn("纯色",()=>plain(true)),null,btn("两色渐变",()=>plain(false))));
  panel.Children.Add(gap());
  field("主题名",themeData.name,x=>themeData.name=x);
  foreach(var pair in themeData.tokens.ToArray()){string k=pair.Key;field(k,pair.Value,x=>themeData.tokens[k]=x);}
  panel.Children.Add(combo(fonts084,themeData.font["ui"],x=>themeData.font["ui"]=x));
  panel.Children.Add(dial("圆角",themeData.radius,0,24,9,"DIP",x=>themeData.radius=(int)x,false,true));
  panel.Children.Add(dial("面板透明度",(float)(themeData.panelOpacity*100),80,100,100,"%",x=>themeData.panelOpacity=x/100d,false,true));
  Action preview=delegate{
   checkSkin(themeData);
   var bg=new SolidColorBrush(parseColor(themeData.tokens["card"])){Opacity=themeData.panelOpacity};
   example.Background=bg;example.CornerRadius=new CornerRadius(themeData.radius);
   w.Background=skinBrush(themeData);
   var a=T(themeData.name,22,"ink",true);a.Foreground=brush(themeData.tokens["ink"]);a.FontFamily=new FontFamily(themeData.font["ui"]);
   var b=T("VoxMorph   /   0.8.5",14);b.Foreground=brush(themeData.tokens["primary"]);example.Child=stack(a,b);status.Text="预览已更新";
  };
  var dock=new DockPanel();var actions=stack(status,gap(),row("* 8 * 8 *",btn("预览",delegate{try{preview();}catch(Exception e){status.Text=e.Message;}}),null,
   btn("取消",w.Close),null,btn("保存并应用",delegate{
    try{preview();if(!canSave)throw new InvalidDataException("当前配置只读");
     storeSkinImage(themeData);
     int id=Array.IndexOf(baseNames,themeData.@base);
     var proposed=json.Deserialize<Config>(json.Serialize(conf));proposed.customSkin=themeData;proposed.palette=id;proposed.dark=id!=0;
     File.WriteAllText(cfg+".skin",json.Serialize(proposed));
     if(File.Exists(cfg))File.Replace(cfg+".skin",cfg,cfg+".before-theme");else File.Move(cfg+".skin",cfg);
     conf.customSkin=themeData;conf.palette=id;conf.dark=id!=0;w.Close();render();
    }catch(Exception e){status.Text=e.Message;}
   },"main")));
  DockPanel.SetDock(example,Dock.Top);DockPanel.SetDock(actions,Dock.Bottom);
  dock.Children.Add(example);dock.Children.Add(actions);dock.Children.Add(new ScrollViewer{Content=panel,Margin=new Thickness(0,10,0,0)});
  w.Content=pad(dock,16,16,16,16);w.ShowDialog();
 }
 static string readLimited(Stream source,int limit){
  using(var dest=new MemoryStream()){
   byte[] b=new byte[8192];int n;
   while((n=source.Read(b,0,b.Length))>0){if(dest.Length+n>limit)throw new InvalidDataException("数据超限");dest.Write(b,0,n);}
   return new UTF8Encoding(false,true).GetString(dest.ToArray());
  }
 }
 Skin084 readSkin(string path){
  using(var stream=File.OpenRead(path)){
   if(stream.Length>4194304)throw new InvalidDataException("主题超过 4 MiB");
   using(var z=new ZipArchive(stream,ZipArchiveMode.Read)){
    var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
    if(z.Entries.Count>8)throw new InvalidDataException("主题文件过多");
    foreach(var entry in z.Entries){
     var key=entry.FullName;
     if(files.ContainsKey(key)||entry.Length>(key=="theme.json"?65536:imageLimit084)||
      (key!="theme.json"&&key!="preview.png"&&!validImagePath(key)))
      throw new InvalidDataException("主题文件重复、超限或路径无效");
     files.Add(key,entry);
    }
    if(!files.ContainsKey("theme.json"))throw new InvalidDataException("缺少 theme.json");
    string text;
    using(var f=files["theme.json"].Open())text=readLimited(f,65536);
    var raw=json.Deserialize<Dictionary<string,object>>(text);
    string[] fields={"schemaVersion","id","name","base","tokens","font","radius","panelOpacity","background"};
    if(raw==null||!raw.ContainsKey("schemaVersion")||!raw.ContainsKey("tokens")||!raw.ContainsKey("base")||!raw.ContainsKey("id")||!raw.ContainsKey("name")||raw.Keys.Except(fields).Any())throw new InvalidDataException("主题字段错误");
    if(raw.ContainsKey("background")&&raw["background"]!=null){
     var bg=raw["background"] as Dictionary<string,object>;
     if(bg==null||bg.Keys.Except(new[]{"mode","image"}).Any())throw new InvalidDataException("背景字段错误");
    }
    var skin=json.Deserialize<Skin084>(text);checkSkin(skin);
    files.Remove("theme.json");
    if(files.ContainsKey("preview.png")){
     using(var f=files["preview.png"].Open())decodeSkinImage(boundedImage(f),"preview.png");
     files.Remove("preview.png");
    }
    if(skin.background!=null&&skin.background.mode=="image"){
     string key=skin.background.image;
     if(!files.ContainsKey(key))throw new InvalidDataException("主题缺少指定的背景图");
     using(var f=files[key].Open())setSkinImage(skin,boundedImage(f),key);
     files.Remove(key);
    }
    if(files.Count!=0)throw new InvalidDataException("主题含有未引用文件");
    skinBrush(skin);
    return skin;
   }
  }
 }
 void writeSkin(string path,Skin084 s){
  checkSkin(s);skinBrush(s);
  bool image=s.background!=null&&s.background.mode=="image";
  if(image&&(s.picture==null||s.imageData==null))throw new InvalidDataException("背景图不可用");
  var export=new Dictionary<string,object>{{"schemaVersion",s.schemaVersion},{"id",s.id},{"name",s.name},
   {"base",s.@base},{"tokens",s.tokens},{"font",s.font},{"radius",s.radius},{"panelOpacity",s.panelOpacity}};
  if(s.background!=null)export["background"]=s.background;
  var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var stream=File.Create(tmp))using(var z=new ZipArchive(stream,ZipArchiveMode.Create)){
    using(var writer=new StreamWriter(z.CreateEntry("theme.json").Open(),new UTF8Encoding(false)))writer.Write(json.Serialize(export));
    if(image)using(var output=z.CreateEntry(s.background.image).Open())output.Write(s.imageData,0,s.imageData.Length);
   }
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void loadSkin(){
  var file=new Microsoft.Win32.OpenFileDialog{Filter="VoxMorph|*.vxtheme"};
  if(file.ShowDialog()!=true)return;
  try{showSkin(readSkin(file.FileName));}catch(Exception ex){error="主题未应用 · "+ex.Message;}
 }
 void exportSkin(){
  if(conf.customSkin!=null&&conf.customSkin.background!=null&&conf.customSkin.background.mode=="image"&&
   MessageBox.Show(this,"主题包会包含背景图片。请确认允许复制和分享此图。","导出主题",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  var file=new Microsoft.Win32.SaveFileDialog{Filter="VoxMorph|*.vxtheme",FileName="VoxMorph.vxtheme"};
  if(file.ShowDialog()!=true)return;
  try{writeSkin(file.FileName,copySkin());}catch(Exception ex){error="无法导出 · "+ex.Message;}
 }
}
