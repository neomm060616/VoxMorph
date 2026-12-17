using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class MainWindow {
 sealed class ImportRow084 {
  public string kind,key,alias;
  public bool exists,same;
  public int choice; // 0 skip, 1 add or replace, 2 save as
 }
 static System.Collections.IDictionary items084(Config c,string kind){
  switch(kind){
   case "DSP":return c.presets;
   case "场景":return c.scenes;
   case "模型音色":return c.voices;
   case "参考音色":return c.refs;
   default:throw new InvalidDataException("未知类别");
  }
 }
 List<ImportRow084> migrationRows084(Config source){
  var rows=new List<ImportRow084>();
  foreach(string kind in new[]{"DSP","场景","模型音色","参考音色"}){
   var from=items084(source,kind);var current=items084(conf,kind);
   foreach(string key in from.Keys){
    bool exists=current.Contains(key);
    bool same=exists&&json.Serialize(current[key])==json.Serialize(from[key]);
    rows.Add(new ImportRow084{kind=kind,key=key,exists=exists,same=same,alias=key+"（旧版）",
     choice=exists||kind=="参考音色"?0:1});
   }
  }
  return rows;
 }
 Config mergeMigration084(Config source,List<ImportRow084> rows,bool preferences){
  var result=snapshot(conf);
  if(preferences){
   result.studioAnalysis=source.studioAnalysis;result.studioLive=source.studioLive;
   result.dark=source.dark;result.palette=source.palette;result.customSkin=null;
   result.current=snapshot(source.current);result.selected=source.selected;
   result.board=snapshot(source.board);result.scene=source.scene;
   result.ai=snapshot(source.ai);result.aiName=source.aiName;
   result.modelDir=source.modelDir;result.referenceDir=source.referenceDir;
  }
  foreach(var item in rows){
   if(item.same)continue;
   if(item.choice==0){
    if(preferences){
     if(item.kind=="DSP"&&result.selected==item.key){result.current=snapshot(conf.current);result.selected=conf.selected;}
     if(item.kind=="场景"&&result.scene==item.key){result.board=snapshot(conf.board);result.scene=conf.scene;}
     if(item.kind=="模型音色"&&result.aiName==item.key){result.ai=snapshot(conf.ai);result.aiName=conf.aiName;result.modelDir=conf.modelDir;}
    }
    continue;
   }
   var target=items084(result,item.kind);var sourceItems=items084(source,item.kind);
   string key=item.choice==2?(item.alias??"").Trim():item.key.Trim();
   if(key.Length<1||key.Length>36||key.Any(char.IsControl)||
     (item.kind=="DSP"&&defaults.ContainsKey(key))||(item.kind=="场景"&&factory.Contains(key))||
     (item.kind=="模型音色"&&key=="默认音色")||(item.kind=="参考音色"&&key=="未创建"))
    throw new InvalidDataException(item.kind+" · "+item.key+" 请使用 1–36 字非保留名称");
   if(item.choice==2||!item.exists||key!=item.key){
    if(target.Contains(key)||key!=item.key&&sourceItems.Contains(key))throw new InvalidDataException(item.kind+" · "+key+" 已存在，请另取名称");
   }
   if(item.kind=="DSP"&&((Preset)sourceItems[item.key]).mix.id!=null||
      item.kind=="模型音色"&&((Mix)sourceItems[item.key]).id!=null)
    throw new InvalidDataException("检测到非参考类别中的音色特征，请跳过该项");
   target[key]=sourceItems[item.key];
   if(preferences){
    if(item.kind=="DSP"&&result.selected==item.key)result.selected=key;
    if(item.kind=="场景"&&result.scene==item.key)result.scene=key;
    if(item.kind=="模型音色"&&result.aiName==item.key)result.aiName=key;
   }
  }
  if(preferences&&(result.current.mix.id!=null||result.ai.id!=null))
   throw new InvalidDataException("旧偏好含音色特征，请取消偏好迁移");
  validateMigrationConfig084(result);return result;
 }
 bool previewMigration084(ProfileMigrationPlan084 plan){
  var source=plan.config;var rows=migrationRows084(source);
  var dialog=new Window{Owner=this,Title="从 0.8.3 迁移 · 预览",Width=790,Height=615,
   MinWidth=630,MinHeight=430,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Resources=Resources,Background=color("card"),Foreground=color("ink")};
  var prefs=new CheckBox{Content="采用旧版外观、工作模式、当前 DSP、AI 与混音设置（保留本档案授权和当前参考）",Foreground=color("ink")};
  var projectChoice=new CheckBox{Content=plan.hasProject?
    plan.externalRefs>0?"有 "+plan.externalRefs+" 处外部引用待重连，本次保留当前工程":
    "以旧工程替换活动工程，先备份当前版本 · "+plan.cueCount+" 句 / "+plan.internalFiles.Count+" 个内部文件":
    "未发现旧工程，保留当前工程",IsEnabled=plan.hasProject&&plan.externalRefs==0,Foreground=color("ink")};
  var list=new StackPanel();
  var status=T("",14,"primary");
  var accept=btn("确认选择",null,"main");accept.IsEnabled=true;
  bool edited=false;
  Action update=delegate{
   edited=true;
   int chosen=rows.Count(x=>x.choice!=0);
   status.Text="已选 "+chosen+" / "+rows.Count+" 项 · 同值跳过 "+rows.Count(x=>x.same)+
    " · 同名异值 "+rows.Count(x=>x.exists&&!x.same)+" · 替换 "+rows.Count(x=>x.exists&&x.choice==1);
   accept.IsEnabled=chosen>0||prefs.IsChecked==true||projectChoice.IsChecked==true;
   if(!accept.IsEnabled)status.Text+=" · 没有需要迁移的内容";
  };
  prefs.Click+=delegate{update();};projectChoice.Click+=delegate{update();};
  foreach(var item in rows){
   if(item.same)continue;
   var mode=new ComboBox{ItemsSource=new[]{local084(item.exists?"保留当前":"跳过"),local084(item.exists?"替换同名":"导入"),local084("另存为")},SelectedIndex=item.choice};
   var alias=new TextBox{Text=item.alias,MaxLength=36,IsEnabled=false,Background=color("field"),Foreground=color("ink"),Padding=new Thickness(6)};
   mode.SelectionChanged+=delegate{item.choice=mode.SelectedIndex;alias.IsEnabled=item.choice==2;update();};
   alias.TextChanged+=delegate{item.alias=alias.Text;update();};
   list.Children.Add(row("92 * 120 10 190",T(item.kind,14,"sub"),T(item.key,14),mode,null,alias));
   list.Children.Add(gap(6));
  }
  update();edited=false;
  bool done=false;
  dialog.Closing+=(sender,e)=>{
   if(!done&&edited&&MessageBox.Show(dialog,"放弃这次迁移选择？尚未写入。","取消迁移",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
  };
  accept.Click+=delegate{
   try{
    var merged=mergeMigration084(source,rows,prefs.IsChecked==true);
    bool useProject=projectChoice.IsChecked==true;
    if(!useProject&&json.Serialize(merged)==json.Serialize(conf)){status.Text="没有需要迁移的内容";return;}
    if(MessageBox.Show(dialog,status.Text+"\n"+(useProject?"将替换活动工程。":"保留当前工程。")+
     "写入前会备份受影响的档案文件。继续？","确认迁移",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    plan.config=merged;plan.hasProject=useProject;done=true;dialog.DialogResult=true;
   }catch(InvalidDataException ex){status.Text=ex.Message;}
  };
  var panel=new DockPanel{Margin=new Thickness(20)};
  var top=stack(title("逐项选择要迁移的内容"),gap(),prefs,gap(),projectChoice,gap(),
   T("同名异值默认保留。参考音色可能包含声纹，请逐项确认。外部文件不复制。",14,"sub"),line());
  DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
  var bottom=stack(line(),status,gap(),row("* 110 10 140",null,btn("取消",()=>dialog.Close()),null,accept));
  DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
  panel.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  dialog.Content=panel;
  return dialog.ShowDialog()==true;
 }
}
