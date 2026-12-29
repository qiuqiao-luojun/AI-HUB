using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Hub.Desktop;

namespace Hub.Integration;
public sealed class SmokeApp : Application
{
    public override void Initialize(){RequestedThemeVariant=ThemeVariant.Light;Styles.Add(new StyleInclude(new Uri("avares://Hub.Desktop/")){Source=new Uri("avares://Hub.Desktop/HubStyles.axaml")});}
    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime lifetime) return;
        var root=Directory.CreateTempSubdirectory("HubUi-");
        var file=Path.Combine(root.FullName,"test.db");
        int calls=0;
        var area=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,".local","UiPackages-"+Guid.NewGuid().ToString("N"))).FullName;
        var packages=Path.Combine(area,"catalog");
        var agent=Hub.Agents.PackageCenter.Tools.Single(p=>p.Id=="qwen");
        Program.Fixture(packages,agent);
        var main=new MainWindow(file,()=>{
            calls++;
            return new Mock("application/json","{\"choices\":[{\"message\":{\"content\":\"已收到提问\"}}]}");
        },packages);
        lifetime.MainWindow=main;
        Dispatcher.UIThread.Post(async ()=>{
            try{
                await Task.Delay(650);
                void Snap(string name)
                {
                    if(Environment.GetEnvironmentVariable("HUB_RENDER") is not string dir)return;
                    var w=lifetime.Windows.Last();
                    using var bmp=new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width,(int)w.Bounds.Height));
                    bmp.Render(w);bmp.Save(Path.Combine(dir,name+".png"),PngBitmapEncoderOptions.Default);
                }
                async Task Click(string name)
                {
                    var w=lifetime.Windows.Last();
                    var items=w.GetVisualDescendants().OfType<Button>().Where(b=>b.IsVisible&&b.IsEnabled);
                    var button=items.First(b=>b.Name==name||b.Content as string==name||b.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text==name));
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(200);Console.WriteLine("PASS "+name);
                }
                Snap("home");await Click("体验示例");Snap("example");await Click("工作日报");Snap("pick");
                foreach(var check in main.GetVisualDescendants().OfType<CheckBox>().Where(x=>x.IsEnabled))check.IsChecked=true;
                await Click("预览并授权  →");Snap("confirm");await Click("授权一次并生成");Snap("draft");
                await Click("保存到本机");await Click("关闭");await Click("查看");await Click("关闭");
                await Click("退出示例");if(File.Exists(file))throw new Exception("Example persisted");
                await Click("我的分身");await Click("编辑分身与权限");Snap("person");
                lifetime.Windows.Last().GetVisualDescendants().OfType<CheckBox>().First().IsChecked=true;
                await Click("保存分身");await Click("工作记录");await Click("＋  新建记录");
                lifetime.Windows.Last().GetVisualDescendants().OfType<TextBox>().First(t=>t.AcceptsReturn).Text="测试日志";
                await Click("保存记录");await Click("工作日报");Snap("journal");
                main.GetVisualDescendants().OfType<CheckBox>().First(x=>x.IsEnabled).IsChecked=true;
                await Click("预览并授权  →");await Click("授权一次并生成");await Click("保存到本机");await Click("关闭");
                await Click("模型设置");Snap("settings");
                main.Width=940;await Task.Delay(220);Snap("compact");main.Width=1180;await Task.Delay(220);
                await Click("本机示例");Snap("offline");await Click("关闭");
                await Click("Group3");
                if(main.GetVisualDescendants().OfType<Button>().Any(x=>x.Name?.StartsWith("Install_")==true))throw new Exception("API-only offers install");
                await Click("Group0");
                await Click("Install_custom");await Click("知道了");
                if(OperatingSystem.IsWindows()){await Click("Install_qwen");await Click("取消");}
                var stored=new Hub.Storage.LocalJournal(file).Read<Hub.Core.Workspace>()!;
                if(stored.Reports.Single().Text.Contains("测试日志")&&stored.Entries.Length==1)Console.WriteLine("PASS report roundtrip");
                else throw new Exception("Missing report");
                await Click("＋  自定义接入");Snap("connection");
                var fields=lifetime.Windows.Last().GetVisualDescendants().OfType<TextBox>().Where(x=>x.MaxLength is 500 or 120 or 2048).OrderBy(x=>x.MaxLength==500?0:x.MaxLength==120?1:2).ToArray();
                fields[0].Text="https://test.invalid/v1";
                fields[1].Text="mock";
                await Task.Delay(100);
                fields[2].Text="sentinel_secret_no_save";
                var grant=lifetime.Windows.Last().GetVisualDescendants().OfType<CheckBox>().First(c=>c.Content as string=="分身问答");
                grant.IsChecked=true;
                await Click("保存并启用");Snap("activated");await Click("知道了");Snap("saved");await Click("安装中心");Snap("install");
                if(OperatingSystem.IsWindows()){
                    await Click("Install_qwen");
                    var input=lifetime.Windows.Last().GetVisualDescendants().OfType<TextBox>().First();
                    input.Text=Path.Combine(area,"destination");
                    await Click("确认安装");
                    for(int i=0;i<25&&!lifetime.Windows.Last().Title!.StartsWith("已安装");i++)await Task.Delay(80);
                    await Click("关闭");
                    if(!File.Exists(Path.Combine(area,"destination","qwen-1.0","model.gguf")))throw new Exception("missing install");
                    await Click("Location_qwen");await Click("配置本机连接");
                    var prefill=lifetime.Windows.Last().GetVisualDescendants().OfType<TextBox>().Select(t=>t.Text).ToArray();
                    if(!prefill.Contains("qwen")||!prefill.Contains("http://127.0.0.1:8080/v1"))throw new Exception("local example settings");
                    await Click("取消");
                    await Click("模型库");await Click("Group1");await Click("Location_qwen");await Click("关闭");
                    File.Delete(Path.Combine(area,"destination","qwen-1.0","model.gguf"));
                    await Click("刷新");await Click("Group2");
                    await Click("Install_qwen");await Click("取消");
                }
                await Click("我的分身");await Click("编辑分身与权限");
                lifetime.Windows.Last().GetVisualDescendants().OfType<CheckBox>().Last().IsChecked=true;
                await Click("保存分身");
                main.GetVisualDescendants().OfType<TextBox>().First(t=>t.AcceptsReturn).Text="如何验证？";
                await Task.Delay(100);
                await Click("预览并提问");await Click("取消");
                if(calls!=0)throw new Exception("request before approval");
                await Click("预览并提问");await Click("授权一次并发送");
                await Task.Delay(400);
                if(calls!=1||!main.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text=="已收到提问"))
                    throw new Exception("mock reply missing");
                if(System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("sentinel_secret_no_save"))
                    throw new Exception("key written to storage");
                Console.WriteLine("PASS cancel, approved request, in-memory credentials");
                foreach(var path in Directory.GetFiles(area,"*",SearchOption.AllDirectories))File.Delete(path);
                foreach(var dir in Directory.GetDirectories(area,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))Directory.Delete(dir);
                Directory.Delete(area);
                File.Delete(file);root.Delete();lifetime.Shutdown(0);
            }catch(Exception ex){Console.Error.WriteLine(ex);lifetime.Shutdown(1);}
        });
        base.OnFrameworkInitializationCompleted();
    }
}
