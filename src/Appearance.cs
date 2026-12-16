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
using F=System.Windows.FrameworkElement;
partial class Config {public Skin084 customSkin;}
public class Skin084 {
 public int schemaVersion=1;
 public string id="custom",name="我的主题";
 public string @base="builtin-light";
 public Dictionary<string,string> tokens=new Dictionary<string,string>();
 public Dictionary<string,string> font=new Dictionary<string,string>{{"ui","Microsoft YaHei UI"}};
 public int radius=9;
 public double panelOpacity=1;
}
partial class MainWindow {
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
   s.radius<0||s.radius>24||!(s.panelOpacity>=.8&&s.panelOpacity<=1)||s.font.Count!=1||!fonts084.Contains(s.font["ui"]))
   throw new InvalidDataException("主题版本、字体、名称或尺寸无效");
  var t=s.tokens;
  if(t.Keys.Except(mandatory.Concat(new[]{"bg","bg2"})).Any()||mandatory.Any(k=>!t.ContainsKey(k)))throw new InvalidDataException("颜色键缺少或不受支持");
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
  var family=new FontFamily(skin.font["ui"]);
  foreach(var key in mandatory)Resources[key]=brush(skin.tokens[key]);
  color("card").Opacity=skin.panelOpacity;
  Resources["radius"]=new CornerRadius(skin.radius);FontFamily=family;
  Foreground=color("ink");
  Background=new LinearGradientBrush(parseColor(skin.tokens["bg"]),parseColor(skin.tokens["bg2"]),45);
 }
 Skin084 copySkin(){
  if(conf.customSkin!=null)return json.Deserialize<Skin084>(json.Serialize(conf.customSkin));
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
  field("主题名",themeData.name,x=>themeData.name=x);
  foreach(var pair in themeData.tokens.ToArray()){string k=pair.Key;field(k,pair.Value,x=>themeData.tokens[k]=x);}
  panel.Children.Add(combo(fonts084,themeData.font["ui"],x=>themeData.font["ui"]=x));
  panel.Children.Add(dial("圆角",themeData.radius,0,24,9,"DIP",x=>themeData.radius=(int)x,false,true));
  panel.Children.Add(dial("面板透明度",(float)(themeData.panelOpacity*100),80,100,100,"%",x=>themeData.panelOpacity=x/100d,false,true));
  Action preview=delegate{
   checkSkin(themeData);
   var bg=new SolidColorBrush(parseColor(themeData.tokens["card"])){Opacity=themeData.panelOpacity};
   example.Background=bg;example.CornerRadius=new CornerRadius(themeData.radius);
   w.Background=new LinearGradientBrush(parseColor(themeData.tokens["bg"]),parseColor(themeData.tokens["bg2"]),45);
   var a=T(themeData.name,22,"ink",true);a.Foreground=brush(themeData.tokens["ink"]);a.FontFamily=new FontFamily(themeData.font["ui"]);
   var b=T("VoxMorph   /   0.8.4",14);b.Foreground=brush(themeData.tokens["primary"]);example.Child=stack(a,b);status.Text="预览已更新";
  };
  var dock=new DockPanel();var actions=stack(status,gap(),row("* 8 * 8 *",btn("预览",delegate{try{preview();}catch(Exception e){status.Text=e.Message;}}),null,
   btn("取消",w.Close),null,btn("保存并应用",delegate{
    try{preview();if(!canSave)throw new InvalidDataException("当前配置只读");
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
    if(z.Entries.Count!=1||z.Entries[0].FullName!="theme.json")throw new InvalidDataException("本版仅接受单个 theme.json，无图片");
    using(var f=z.Entries[0].Open()){
     var text=readLimited(f,65536);
     var raw=json.Deserialize<Dictionary<string,object>>(text);
     string[] fields={"schemaVersion","id","name","base","tokens","font","radius","panelOpacity"};
     if(!raw.ContainsKey("schemaVersion")||!raw.ContainsKey("tokens")||!raw.ContainsKey("base")||!raw.ContainsKey("id")||!raw.ContainsKey("name")||raw.Keys.Except(fields).Any())throw new InvalidDataException("主题字段错误");
     var skin=json.Deserialize<Skin084>(text);checkSkin(skin);return skin;
    }
   }
  }
 }
 void writeSkin(string path,Skin084 s){
  checkSkin(s);
  using(var stream=File.Create(path))using(var z=new ZipArchive(stream,ZipArchiveMode.Create))
  using(var writer=new StreamWriter(z.CreateEntry("theme.json").Open(),new UTF8Encoding(false)))writer.Write(json.Serialize(s));
 }
 void loadSkin(){
  var file=new Microsoft.Win32.OpenFileDialog{Filter="VoxMorph|*.vxtheme"};
  if(file.ShowDialog()!=true)return;
  try{showSkin(readSkin(file.FileName));}catch(Exception ex){error="主题未应用 · "+ex.Message;}
 }
 void exportSkin(){
  var file=new Microsoft.Win32.SaveFileDialog{Filter="VoxMorph|*.vxtheme",FileName="VoxMorph.vxtheme"};
  if(file.ShowDialog()!=true)return;
  try{writeSkin(file.FileName,copySkin());}catch(Exception ex){error="无法导出 · "+ex.Message;}
 }
}
