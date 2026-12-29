using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Hub.Agents;
using Hub.Core;

namespace Hub.Desktop;

public partial class MainWindow
{
    readonly string packageRoot=PackageCenter.Catalog;
    void InstallerPage()
    {
        var top=Stack(6,T("离线安装中心",20,Ink,true),T("选择已审核的 Windows x64 便携包，只需填写安装目录。不会启动工具、获取密钥或授予数据权限。",13,Muted));
        Body.Children.Add(Cols("*,Auto",12,top,Btn("刷新目录",Draw)));
        Body.Children.Add(Panel(Stack(5,T("公司审核目录",13,Blue,true),T(packageRoot,13,Ink),
            T("请由管理员发布对应的 ZIP 和审核清单。只有已通过校验的包才能安装。",12,Muted)),14,Tint,null));
        foreach(bool isModel in new[]{false,true}.OrderByDescending(m=>PackageCenter.Tools.Any(t=>t.Id==highlight&&(t.Model!=null)==m)))
        {
            Body.Children.Add(Stack(5,T(isModel?"本地模型与推理环境":"Agent 工具",17,Ink,true),
                T(isModel?"包含 GGUF 权重和 llama.cpp 推理服务，安装后由本人启动。":"安装独立命令行工具。它们不继承分身身份或当前模型连接。",13,Muted)));
            var group=Stack(10);
            foreach(var item in PackageCenter.Tools.Where(p=>(p.Model!=null)==isModel).OrderByDescending(p=>p.Id==highlight))
            {
                bool bad=false;Approval? approval=null;
                try{approval=PackageCenter.Inspect(packageRoot,item);}catch{bad=true;}
                var installed=state.Installs.GetValueOrDefault(item.Id);
                bool found=installed!=null&&File.Exists(Path.Combine(installed,item.Entry));
                bool available=approval!=null&&OperatingSystem.IsWindows()&&System.Runtime.InteropServices.RuntimeInformation.OSArchitecture==System.Runtime.InteropServices.Architecture.X64;
                string caption=bad?"清单无效，已阻止":approval==null?"未上架 · "+item.Id+".zip":!available?"仅限 Windows x64":"已审核  ·  "+approval.Version+"  /  "+approval.Reviewer;
                var icon=Catalog.FirstOrDefault(x=>x.Tool==item.Id)??(item.Id=="deepseek-harness"?Catalog[0]:Catalog[^1]);
                var action=Btn("一键安装",()=>InstallDialog(item,approval!),1);
                if(!available)action=Btn("上架要求",()=>ShowRequirements(item));
                action.Name="Install_"+item.Id;
                var controls=Row(8);
                if(found)controls.Children.Add(Btn("查看位置",()=>Installed(item,installed!),2));
                controls.Children.Add(action);
                var label=Stack(4,T(item.Title,15,Ink,true),T(caption,12,bad?Red:available?Green:Muted));
                if(found)label.Children.Add(T("已在本机安装",12,Green));
                else if(installed!=null)label.Children.Add(T("原安装目录未找到",12,Red));
                else if(item.Model==null&&ExistingTool(item))label.Children.Add(T("检测到已有命令，未自动接管",12,Green));
                group.Children.Add(Panel(Cols("Auto,*,Auto",13,Mark(icon),label,controls),14,"#FFFFFF",highlight==item.Id?Blue:Line));
            }
            Body.Children.Add(group);
        }
    }
    async void ShowRequirements(PackageSpec item)
    {
        var target=Input(packageRoot,"",1500);target.IsReadOnly=true;
        var info=Stack(14,T(item.Title,16,Blue,true),T("审核通过后，管理员将两份文件部署到此只读目录。",14),
            target,T(item.Id+".zip    +    "+item.Id+".json",14,Ink,true),
            T("ZIP 根目录需要 "+item.Entry+(item.Model==null?" 和配套运行文件。":"、配套运行库与 model.gguf。程序会生成本地启动入口。")),
            T("请使用随包的管理员指引，完成审核后点击刷新目录。本程序不会下载公网包。",13,Muted));
        var dialog=Popup("上架要求",info);info.Children.Add(Btn("知道了",()=>dialog.Close(),1));
        await dialog.ShowDialog(this);
    }
    static bool ExistingTool(PackageSpec item)
    {
        if(!OperatingSystem.IsWindows())return false;
        var bin=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm");
        return File.Exists(Path.Combine(bin,Path.GetFileNameWithoutExtension(item.Entry)+".cmd"));
    }
    async void Installed(PackageSpec item,string folder)
    {
        var where=Input(folder,"",1000);where.IsReadOnly=true;
        var p=Stack(11,Field("安装目录",where),T("入口文件   "+item.Entry,14,Blue,true));
        if(item.Model!=null){
            p.Children.Add(T("在上面的文件夹中双击 Start-Local.cmd，等待服务就绪。生成的服务只监听本机 127.0.0.1:8080。结束请关闭该终端。只在可信单用户电脑上运行。",14));
            p.Children.Add(T("模型 ID   "+item.Model+"     ·     不需要 API Key",13,Muted));
        }else p.Children.Add(T("工具已部署，未执行。登录、API 授权和文件访问仍需单独配置。",14));
        var w=Popup("已安装  ·  "+item.Title,p);
        var actions=Row(8,Btn("关闭",()=>w.Close()));
        if(item.Model!=null) actions.Children.Add(Btn("配置本机连接",()=>{
            w.Close();EditGateway(Catalog.FirstOrDefault(x=>x.Tool==item.Id)??Catalog[^1],null,item.Model);
        },1));
        p.Children.Add(actions);await w.ShowDialog(this);
    }
    async void InstallDialog(PackageSpec item,Approval approval)
    {
        var location=Input(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AI-HUB-DJI","tools"),"选择上级安装目录",500);
        var status=T("",13,Muted);var progress=new Progress<string>(s=>status.Text=s);
        var p=Stack(13,T(item.Title+"   /   "+approval.Version+"   /   Windows x64",15,Blue,true),
            T($"审核人  {approval.Reviewer}    ·    将新建 {item.Id}-{approval.Version}，已有文件不会被替换。",13,Muted));
        var w=Popup("安装到本机",p,590);
        var browse=Btn("浏览…",async ()=>{
            try{
                var folders=await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{AllowMultiple=false,Title="选择安装目录"});
                if(folders.Count>0){using var folder=folders[0];location.Text=folder.TryGetLocalPath()??location.Text;}
            }catch{status.Text="请选择可写入的本机目录。";}
        });
        p.Children.Add(Field("安装目录",Cols("*,Auto",7,location,browse)));
        p.Children.Add(T("核对审核清单和文件哈希后解压。不会配置全局 PATH，不会启动程序或开通业务权限。",13,Muted));
        p.Children.Add(status);
        CancellationTokenSource? cts=null;
        var cancel=Btn("取消",()=>{if(cts==null)w.Close();else cts.Cancel();});
        var install=Btn("确认安装",()=>{},1);
        w.Closing+=(_,e)=>{if(cts!=null){e.Cancel=true;cts.Cancel();}};
        install.Click+=async (_,_)=>{
            if(cts!=null)return;
            var parent=Val(location);
            cts=new CancellationTokenSource();var token=cts.Token;
            install.IsEnabled=browse.IsEnabled=location.IsEnabled=false;
            status.Foreground=B(Muted);
            InstallInfo? done=null;
            try{
                done=await Task.Run(()=>PackageCenter.Install(packageRoot,item,approval,parent,progress,token),token);
            }catch(Exception ex){
                status.Foreground=B(Red);
                status.Text=ex switch{
                    OperationCanceledException=>"已取消安装。",
                    InvalidDataException=>"安装包校验失败，或文件格式不符合要求。",
                    UnauthorizedAccessException=>"该位置不可写，请更换安装目录。",
                    InvalidOperationException=>ex.Message,
                    _=>"安装失败，请检查目录、磁盘空间和离线包完整性。"
                };
            }finally{cts.Dispose();cts=null;install.IsEnabled=browse.IsEnabled=location.IsEnabled=true;}
            if(done==null)return;
            var dirs=new Dictionary<string,string>(state.Installs){[item.Id]=done.Folder};
            bool saved=Commit(state with{Installs=dirs},status);
            w.Close();Draw();
            if(!saved)await Info("文件已安装，但未能保存目录记录。"+done.Folder);
            Installed(item,done.Folder);
        };
        p.Children.Add(Row(10,cancel,install));await w.ShowDialog(this);
    }
}
