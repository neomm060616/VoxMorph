using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Windows;
using System.Text;
using System.Security.Cryptography;
class ProfileCheck {
 const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
 static void Require(bool ok){if(!ok)throw new Exception("profile check");}
 [STAThread] static void Main(string[] args){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  Directory.SetCurrentDirectory(args[0]);
  var asm=Assembly.LoadFrom(Path.Combine(args[0],"VoxMorph.exe"));
  var type=asm.GetType("MainWindow",true);
  bool guest=(bool)type.GetField("guest",flags).GetValue(null);
  string folder=guest?"Guest":"Account";
  var root=type.GetField("home",flags);
  Require(((string)root.GetValue(null)).EndsWith(Path.Combine("0.8.4",folder)));
  string dir=Path.Combine(args[1],folder);
  root.SetValue(null,dir);
  var w=(Window)Activator.CreateInstance(type,true);
  Func<string,object> get=k=>type.GetField(k,flags).GetValue(w);
  Action<string,object> set=(k,v)=>type.GetField(k,flags).SetValue(w,v);
  Func<string,object[],object> call=(k,v)=>type.GetMethod(k,flags).Invoke(w,v);
  Require(guest==(bool)get("logged")&&!(bool)get("accountAvailable")&&!(bool)get("running")&&(bool)get("sendMuted"));
  Require(!((bool[])get("netAllowed")).Any(x=>x));
  string session=Path.Combine(dir,"session.bin");
  if(guest){
   Require(!(bool)call("readyToSwitch084",null));
   w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-30000;w.Top=-30000;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();
   System.ComponentModel.CancelEventHandler cancel=(sender,e)=>e.Cancel=true;
   w.Closing+=cancel;
   call("closeForSwitch084",null);
   w.Closing-=cancel;
   Require(w.IsVisible&&!(bool)get("switching084")&&((System.Windows.Threading.DispatcherTimer)get("timer")).IsEnabled);
   Console.WriteLine("PASS cancelled window close keeps original session active");
   call("remember",null);Require(!File.Exists(session));
   if(args.Length>2){
    var cfg=get("conf");
    Require((int)get("shownHome")==2&&(int)get("page")==8);
    Require((int)cfg.GetType().GetField("startPage").GetValue(cfg)==2);
    var choice=cfg.GetType().GetField("selected").GetValue(cfg);
    Require((string)choice==File.ReadAllText(Path.Combine(dir,"test-selection.txt")));
    var epoch=get("stream084");
    call("home084",new object[]{0});
    Require((int)get("page")==0&&epoch.Equals(get("stream084"))&&!(bool)get("running"));
    Require(choice.Equals(cfg.GetType().GetField("selected").GetValue(cfg)));
    Require((int)cfg.GetType().GetField("startPage").GetValue(cfg)==2);
    Console.WriteLine("PASS R36 default cards after process restart, classic switch preserves preset and idle stream");
    Require((int)cfg.GetType().GetField("palette").GetValue(cfg)==2);
    Require(!File.Exists(Path.Combine(dir,"session.bin.revoked")));
    Console.WriteLine("PASS guest reopened with independent preferences and no account session");
   }else{
    call("home084",new object[]{2});
    var landing=(System.Windows.Controls.StackPanel)call("landing084",null);
    var saveHome=landing.Children.OfType<System.Windows.Controls.Button>().Single(x=>x.Content.ToString()=="将此布局设为默认");
    saveHome.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    File.WriteAllText(Path.Combine(dir,"test-selection.txt"),(string)get("conf").GetType().GetField("selected").GetValue(get("conf")));
    get("conf").GetType().GetField("palette").SetValue(get("conf"),2);
    Console.WriteLine("PASS guest default entry with no credentials or permissions");
   }
  }else{
   // Test the account branch with synthetic values injected only into this test instance.
   Require(!File.Exists(Path.Combine(dir,"preferences-v084.json"))&&get("memory")==null);
   var secret=Guid.NewGuid().ToString("N");
   var salt=Guid.NewGuid().ToByteArray();
   string verifier;
   using(var kdf=new Rfc2898DeriveBytes(secret,salt,600000,HashAlgorithmName.SHA256))
    verifier=BitConverter.ToString(salt.Concat(kdf.GetBytes(32)).ToArray()).Replace("-","");
   set("user","fixture");set("account",verifier);set("accountAvailable",true);
   Require(!(bool)call("verify",new object[]{"fixture","incorrect"})&&(bool)call("verify",new object[]{"fixture",secret}));
   call("remember",null);
   Require((bool)call("remembered",null));
   byte[] protectedBytes=File.ReadAllBytes(session);
   Require(!Encoding.UTF8.GetString(protectedBytes).Contains(verifier));
   call("openProfile",null);
   Require((bool)get("logged")&&(bool)call("readyToSwitch084",null));
   foreach(string flag in new[]{"running","rec","clipBusy","dubbing"}){
    set(flag,true);Require(!(bool)call("sealProfile084",null));set(flag,false);
   }
   call("setNetwork",new object[]{0,true});
   set("trialClip",new float[150]);
   string actual=(string)get("cfg");
   set("cfg",dir);
   Require(!(bool)call("sealProfile084",null)&&(bool)get("logged")&&File.Exists(session)&&!((bool[])get("netAllowed")).Any(x=>x));
   set("cfg",actual);
   using(var hold=File.Open(session,FileMode.Open,FileAccess.Read,FileShare.Read)){
    Require(!(bool)call("sealProfile084",null)&&!(bool)get("logged")&&(bool)get("sessionLocked084"));
    Require(!(bool)call("remembered",null)&&get("trialClip")==null);
   }
   Require((bool)call("revokeSession084",null)&&!File.Exists(session));
   File.WriteAllBytes(session,protectedBytes);Require(!(bool)call("remembered",null));
   Require((bool)call("revokeSession084",null));
   Console.WriteLine("PASS simulated account auth, DPAPI, busy guards, failed save, locked session, retry and stale session rejection");
  }
  w.Close();
 }
}
