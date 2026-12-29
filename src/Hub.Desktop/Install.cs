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
    LocalStatus Status(PackageSpec item)=>LocalInventory.Check(item,state.Installs.GetValueOrDefault(item.Id));
    static Border StateBadge(LocalStatus? status)=>status switch{
        null=>Badge("仅 API"),
        {Found:true}=>Badge("已安装",Green,"#E1F6EF"),
        {Incomplete:true}=>Badge("需修复",Red,"#FDEEEF"),
        _=>Badge("未安装","#66738B","#EFF2F7")
    };
    static bool Supported=>OperatingSystem.IsWindows()&&System.Runtime.InteropServices.RuntimeInformation.OSArchitecture==System.Runtime.InteropServices.Architecture.X64;
    Approval? GetApproval(PackageSpec item,out string message)
    {
        try{
            var approval=PackageCenter.Inspect(packageRoot,item);
            message=!Supported?"仅支持 Windows x64":approval==null?"暂无已审核的安装包":"已上架  ·  "+approval.Version+"  /  "+approval.Reviewer;
            return Supported?approval:null;
        }catch{message="审核清单无效或无法读取，已阻止安装";return null;}
    }
    void Manage(LocalStatus status)
    {
            var item=status.Item;
            var current=Status(item);
            if(current.Found){Installed(item,current.Folder!,current.External);return;}
            if(status.Found){Draw();return;}
            var approval=GetApproval(item,out string message);
            if(approval!=null)InstallDialog(item,approval);
            else ShowRequirements(item,message);
    }
    Button ActionFor(LocalStatus status)
    {
        var item=status.Item;
        var button=Btn(status.Found?"查看位置":status.Incomplete?"重新安装":"安装",()=>Manage(status),status.Found?2:0);
        button.Name=(status.Found?"Location_":"Install_")+item.Id;
        if(!status.Found){
            button.Padding=new Thickness(12,5);
            GetApproval(item,out var hint);
            ToolTip.SetTip(button,hint);
        }
        return button;
    }
    void InstallerPage()
    {
        var top=Stack(6,T("离线安装中心",20,Ink,true),T("已安装的项目可查看位置。仅安装审核通过的便携包，不自动启动或授权。",13,Muted));
        Body.Children.Add(Cols("*,Auto",12,top,Btn("刷新目录",Draw)));
        Body.Children.Add(Panel(Stack(5,T("公司审核目录",13,Blue,true),T(packageRoot,13,Ink)),14,Tint,null));
        foreach(bool isModel in new[]{false,true}.OrderByDescending(m=>PackageCenter.Tools.Any(t=>t.Id==highlight&&(t.Model!=null)==m)))
        {
            Body.Children.Add(Stack(5,T(isModel?"本地模型与推理环境":"Agent 工具与服务",17,Ink,true),
                T(isModel?"检查本平台安装的模型权重、推理程序和启动入口。":"本机检测只说明文件存在，未验证登录或运行状态。",13,Muted)));
            var group=Stack(10);
            foreach(var item in PackageCenter.Tools.Where(p=>(p.Model!=null)==isModel).OrderByDescending(p=>p.Id==highlight))
            {
                var status=Status(item);
                var approval=GetApproval(item,out var caption);
                if(status.Found)caption=status.External?"本机已有  ·  独立安装":"通过 AI-HUB-DJI 安装";
                else if(status.Incomplete)caption="原目录或文件缺失  ·  "+caption;
                var icon=Catalog.First(x=>x.Tool==item.Id);
                var label=Stack(4,T(item.Title,15,Ink,true),T(caption,12,status.Incomplete?Red:Muted));
                var controls=Row(14,StateBadge(status),ActionFor(status));
                if(status.Found&&approval!=null)
                    controls.Children.Add(Btn("另装一份",()=>InstallDialog(item,approval),2));
                group.Children.Add(Panel(Cols("Auto,*,Auto",13,Mark(icon),label,controls),14,"#FFFFFF",highlight==item.Id?Blue:Line));
            }
            Body.Children.Add(group);
        }
    }
    async void ShowRequirements(PackageSpec item,string message)
    {
        var target=Input(packageRoot,"",1500);target.IsReadOnly=true;
        var info=Stack(14,T(message,16,Red,true),T("请管理员审核后将以下两份文件放入本机审核目录。已有离线包时，无需连接公司内网即可安装。",14),
            target,T(item.Id+".zip    +    "+item.Id+".json",14,Ink,true),
            T("ZIP 根目录需要 "+item.Entry+(item.Model==null?" 和配套运行文件。":"、配套运行库与 model.gguf。程序会生成本地启动入口。")),
            T("就绪后点击刷新，再选择安装。本程序不会从公网下载软件。",13,Muted));
        var dialog=Popup("安装 "+item.Title,info);info.Children.Add(Btn("知道了",()=>dialog.Close(),1));
        await dialog.ShowDialog(this);
    }
    async void Installed(PackageSpec item,string folder,bool external=false)
    {
        var where=Input(folder,"",1000);where.IsReadOnly=true;
        var p=Stack(11,Field(external?"本机已有工具目录（独立安装）":"安装目录",where),T("入口文件   "+item.Entry,14,Blue,true));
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
            if(section==0&&inventoryFilter==2)inventoryFilter=1;
            w.Close();Draw();
            if(!saved)await Info("文件已安装，但未能保存目录记录。"+done.Folder);
            Installed(item,done.Folder);
        };
        p.Children.Add(Row(10,cancel,install));await w.ShowDialog(this);
    }
}
