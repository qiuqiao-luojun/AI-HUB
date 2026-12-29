using System;
using System.Windows;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Reflection;
[assembly: AssemblyTitle("AI-HUB-DJI")]
[assembly: AssemblyProduct("AI-HUB-DJI")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace Hub {
public class App {
 [STAThread]public static void Main(string[] args){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  ServicePointManager.DefaultConnectionLimit=32;
  var app=new Application();
  Desk.StyleApp(app);
  if(args.Contains("--selftest")){Checks.Test(app);return;}
  using(var single=new Mutex(true,@"Local\AI-HUB-DJI-1.0",out var first)){
   if(!first){MessageBox.Show("AI-HUB-DJI 已打开，请切换至原窗口。");return;}
   try{
    State.Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AI-HUB-DJI");Directory.CreateDirectory(State.Root);
    var state=State.Load();var win=new Desk(state);app.DispatcherUnhandledException+=(o,e)=>{MessageBox.Show(e.Exception.Message,"AI-HUB-DJI");e.Handled=true;};
    app.Run(win);
   }catch(Exception e){MessageBox.Show(e.ToString(),"AI-HUB-DJI · 无法启动");}
  }
 }
}
}
