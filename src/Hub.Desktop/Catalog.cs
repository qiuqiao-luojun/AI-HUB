using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Hub.Core;
using Hub.Agents;
using Avalonia.VisualTree;
using Hub.Models;

namespace Hub.Desktop;

public partial class MainWindow
{
    sealed record Preset(string Name,string Icon,string Color,string Caption,ApiFormat Protocol=ApiFormat.Chat,string? Tool=null);
    static readonly Preset[] Catalog=[
        new("DeepSeek","DS","#2657EC","对话与推理",ApiFormat.Chat,"deepseek"),
        new("Claude","Cl","#B55331","Anthropic 接口",ApiFormat.Messages,"claude-code"),
        new("Codex","< >","#223450","编程模型接口",ApiFormat.Responses,"codex"),
        new("ChatGPT","G","#12785D","OpenAI 接口",ApiFormat.Responses),
        new("通义千问","Q","#6747C6","Qwen 系列",ApiFormat.Chat,"qwen"),
        new("Gemini","G","#326CC5","兼容网关"),
        new("Kimi","K","#162D59","Moonshot 系列"),
        new("智谱 GLM","Z","#175FAB","GLM 系列",ApiFormat.Chat,"glm"),
        new("豆包","豆","#00867B","火山引擎兼容网关"),
        new("Llama","L","#344CC7","开放权重模型",ApiFormat.Chat,"llama"),
        new("Ollama","O","#293543","本机推理服务",ApiFormat.Chat,"ollama"),
        new("DeepSeek Harness","DH","#2657EC","独立 Agent",ApiFormat.Chat,"deepseek-harness"),
        new("自定义","＋","#506683","填写服务与协议",ApiFormat.Chat,"custom")
    ];
    static readonly string[] Protocols=["Chat Completions","Responses","Claude Messages"];
    static Preset PresetFor(string name)=>Catalog.FirstOrDefault(x=>x.Name==name)??Catalog[^1];
    int section,inventoryFilter;
    string inventoryQuery="";
    static string Component(PackageSpec item)=>item.Model!=null?"本地模型包":item.Id=="ollama"?"推理服务":item.Title;
    string? highlight;
    void Tab(int i,string? tool=null){section=i;highlight=tool;Draw();Scroller.Offset=default;}
    static Control Mark(Preset row)
    {
        var label=T(row.Icon,16,"#FFFFFF",true);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        var mark=Panel(label,0,row.Color,null,11);mark.Height=40;mark.Width=40;return mark;
    }
    static Control Brand(Preset row,string? sub=null)=>Cols("Auto,*",11,Mark(row),
        Stack(3,T(row.Name,16,Ink,true),T(sub??row.Caption,12,Muted)));
    void Settings()
    {
        if(Demo){Body.Children.Add(Empty("示例空间禁止联网和安装","退出示例后，可配置个人的公司模型。",Btn("退出示例",ToggleDemo)));return;}
        var tabs=Row(6);
        var titles=new[]{"模型库",$"我的连接  {state.Connections().Length}","安装中心"};
        for(int i=0;i<titles.Length;i++){
            int dest=i;var tab=Btn(titles[i],()=>Tab(dest),section==i?1:2);
            if(section!=i)tab.Foreground=B(Muted);
            tabs.Children.Add(tab);
        }
        Body.Children.Add(Cols("*,Auto",6,tabs,Row(6,Btn("本机示例",LocalHelp,2),Btn("＋  自定义接入",()=>EditGateway(Catalog[^1])))));
        if(section==2){InstallerPage();return;}
        if(section==1){SavedConnections();return;}
        var inventory=PackageCenter.Tools.ToDictionary(p=>p.Id,Status);
        LocalStatus? StatusOf(Preset p)=>p.Tool==null?null:inventory[p.Tool];
        int Group(Preset p)=>StatusOf(p) switch{null=>3,{Found:true}=>1,_=>2};
        var filter=Input(inventoryQuery,"搜索模型、工具或协议",70);filter.Width=194;
        var bar=Row(4);
        var list=new Avalonia.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(-6)};
        void ResizeCards()=>list.Columns=list.Bounds.Width<826?2:3;
        list.SizeChanged+=(_,_)=>ResizeCards();
        void List(){
            list.Children.Clear();bar.Children.Clear();
            var names=new[]{"全部","已安装","待安装","仅 API"};
            for(int i=0;i<names.Length;i++){
                int index=i;
                int count=Catalog.Count(p=>index==0||Group(p)==index);
                var button=Btn(names[i]+" "+count,()=>{inventoryFilter=index;List();},inventoryFilter==i?0:2);
                button.Name="Group"+i;
                button.Padding=new Thickness(9,5);
                if(inventoryFilter!=i)button.Foreground=B(Muted);
                bar.Children.Add(button);
            }
            var rows=Catalog.Where(p=>(inventoryFilter==0||Group(p)==inventoryFilter)&&
                (p.Name+" "+p.Caption+" "+Protocols[(int)p.Protocol]+" "+p.Tool+" "+StatusOf(p)?.Item.Title)
                .Contains(inventoryQuery,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(rows.Length==0){list.Children.Add(Empty("没有匹配的项目","试试其他名称或切换安装状态。",Btn("显示全部",()=>{inventoryFilter=0;inventoryQuery="";filter.Text="";List();})));return;}
            foreach(var row in rows){
                    var status=StatusOf(row);
                    bool agentOnly=row.Tool=="deepseek-harness";
                    var n=state.Connections().Count(g=>g.Provider==row.Name);
                    var subtitle=status==null?Protocols[(int)row.Protocol]:agentOnly?"独立 Agent":Component(status.Item);
                    var badge=StateBadge(status);
                    var heading=Cols("*,Auto",6,Brand(row,subtitle),badge);
                    Control left=status==null?T("无需安装",12,Muted):ActionFor(status);
                    var open=Btn(agentOnly?"查看说明":n>0?$"连接 {n}  ›":"配置 API  ›",()=>{if(agentOnly)Tab(2,row.Tool);else EditGateway(row);},2);
                    var box=Panel(Stack(10,heading,Cols("*,Auto",2,left,open)),14);
                    box.Cursor=new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
                    box.PointerEntered+=(_,_)=>{box.BorderBrush=B("#7A99F2");box.Background=B("#FAFBFF");};
                    box.PointerExited+=(_,_)=>{box.BorderBrush=B(Line);box.Background=B("#FFFFFF");};
                    box.PointerReleased+=(_,e)=>{
                        if(e.Handled||e.InitialPressMouseButton!=Avalonia.Input.MouseButton.Left||
                           e.Source is Visual v&&(v is Button||v.FindAncestorOfType<Button>()!=null))return;
                        if(status!=null&&e.Source is Visual source&&(source==badge||badge.IsVisualAncestorOf(source))){
                            Manage(status);return;
                        }
                        if(agentOnly)Tab(2,row.Tool);else EditGateway(row);
                    };
                    box.Margin=new Thickness(6);
                    list.Children.Add(box);
            }
        }
        filter.TextChanged+=(_,_)=>{inventoryQuery=Val(filter);List();};
        List();
        Body.Children.Add(Cols("*,Auto",8,bar,Row(6,filter,Btn("刷新",Draw,2))));
        Body.Children.Add(T("检测常用工具目录和本平台安装的模型包。安装需已审核的离线包，API 连接需单独配置。",13,Muted));
        Body.Children.Add(list);
    }
    async void LocalHelp()
    {
        var info=Stack(10,T("01    不用密钥，先体验日报",16,Ink,true),
            T("点击下方「体验示例」，进入「工作日报」，勾选两条虚构记录，点「预览并授权」和「授权一次并生成」。退出示例后清空。"),
            Rule(),T("02    用自己的记录整理工作",16,Ink,true),
            T("在「我的分身」允许使用测试结果。在「工作记录」新建测试结果，例如「SPI 回环测试 100 次，失败 2 次」。到「工作日报」选择该记录，用本地模板生成，核对后保存。"),
            Rule(),T("03    已有本机推理服务时",16,Ink,true),
            T("例如已通过本平台安装通义千问包，在「查看位置」找到 Start-Local.cmd 并手动启动。点「配置本机连接」，核对模型 ID 为 qwen、地址为 http://127.0.0.1:8080/v1。"),
            T("先测试连接，只开启分身问答，保存后在「我的分身」允许调用。试问「给出三个 SPI 回环测试失败的排查步骤」。仅安装命令行工具无法提供该服务。",13,Muted));
        var w=Popup("本机示例",info,590);
        info.Children.Add(Row(8,Btn("关闭",()=>w.Close()),Btn("体验示例",()=>{w.Close();ToggleDemo();},1)));
        await w.ShowDialog(this);
    }
    void SavedConnections()
    {
        if(state.Connections().Length==0){
            Body.Children.Add(Empty("还没有模型连接","可以为同一模型保存多组配置，随时切换使用。",Btn("选择模型",()=>Tab(0),1)));return;
        }
        Body.Children.Add(T("每次只启用一个连接。切换后需重新确认分身权限，密钥仅在本次会话保留。",13,Muted));
        foreach(var item in state.Connections()){
            var row=PresetFor(item.Provider);
            bool active=state.Target.Id==item.Id;
            var status=active?Badge("当前使用",Green,"#E0F6EF"):Badge("备用");
            var error=T("",13,Red);
            var buttons=Row(7);
            if(!active) buttons.Children.Add(Btn("启用",async ()=>{
                if(!await Ask("切换当前连接",T(item.Provider+"  /  "+item.Model+"\n"+item.Url+"\n切换后将关闭分身模型权限并清空当前会话。"),"切换"))return;
                if(!Commit(state.Choose(item),error))return;
                ResetContext();Draw();
            }));
            buttons.Children.Add(Btn("编辑",()=>EditGateway(row,item)));
            buttons.Children.Add(Btn("移除",async ()=>{
                if(!await Ask("移除这个连接？",T(item.Provider+" / "+item.Model+"\n已保存的工作记录和日报不会被删除。"),"确认移除",true))return;
                if(!Commit(state.Forget(item.Id),error))return;
                sessions.Remove(item.Id);ResetContext();Draw();
            },3));
            var summary=$"{(item.Location==RunLocation.Local?"本机":"内网")}   ·   {Protocols[(int)item.Format]}   ·   "+
                (item.ChatAllowed?"问答已开":"问答关闭")+"   ·   "+(item.ReportAllowed?"日报已开":"日报关闭")+
                (sessions.ContainsKey(item.Id)?"   ·   会话密钥已填":"   ·   未填密钥");
            var desc=Stack(9,Cols("*,Auto",10,Brand(row,item.Model),status),T(item.Url,13,Muted),
                Cols("*,Auto",10,T(summary,13,Muted),buttons),error);
            if(active&&!Me.CanSend)desc.Children.Add(Btn("设置分身权限  →",EditPersona,2));
            Body.Children.Add(Panel(desc,18,"#FFFFFF",active?"#9EB3F5":Line));
        }
    }
    bool editorOpen;
    async void EditGateway(Preset row,Gateway? existing=null,string? installedId=null)
    {
        if(editorOpen)return;
        editorOpen=true;
        try{
            bool local=existing!=null?existing.Location==RunLocation.Local:row.Name=="Ollama"||installedId!=null;
            var location=Choice(["公司内网 API","本机服务"],local?1:0);
            var format=Choice(Protocols,(int)(existing?.Format??row.Protocol));
            var address=Input(existing?.Url??(local?(row.Name=="Ollama"?"http://127.0.0.1:11434/v1":"http://127.0.0.1:8080/v1"):""),
                "输入公司批准的 Base URL 或完整请求地址",500);
            var model=Input(existing?.Model??installedId??"","按公司分配的 ID 填写",120);
            var secret=Input(existing==null?"":sessions.GetValueOrDefault(existing.Id,""),"不落盘，无鉴权时可留空",2048);
            secret.PasswordChar='●';
            var chat=Check("分身问答",existing?.ChatAllowed??false);
            var report=Check("生成日报",existing?.ReportAllowed??false);
            var stream=Check("流式回复",existing?.Stream??true);
            var scopes=Kinds.Select((label,i)=>Check(label,existing?.Allows((Category)i)??false)).ToArray();
            var note=T("",13,Red);
            var preview=T("",12,Muted);
            var id=existing?.Id??Guid.NewGuid().ToString("N");
            var panel=Stack(10);
            var w=Popup((existing==null?"接入 ":"编辑 ")+row.Name,panel,696);
            Gateway Read(bool requireModel=true){
                if(requireModel&&Val(model).Length==0)throw new InvalidOperationException("请填写模型 ID。");
                var next=new Gateway(Val(address),Val(model),stream.IsChecked==true){
                    Id=id,Provider=row.Name,Location=(RunLocation)location.SelectedIndex,Format=(ApiFormat)format.SelectedIndex,
                    ChatAllowed=chat.IsChecked==true,ReportAllowed=report.IsChecked==true,
                    SourceMask=Enumerable.Range(0,scopes.Length).Where(i=>scopes[i].IsChecked==true).Sum(i=>1<<i)};
                _=ChatGateway.Endpoint(next);return next;
            }
            void Preview(){
                try{preview.Text="请求地址   "+ChatGateway.Endpoint(Read(false)).AbsoluteUri;preview.Foreground=B(Green);}
                catch(InvalidOperationException e){preview.Text=Val(address).Length==0?"仅使用经批准的内网接口，本机 HTTP 限回环地址。":e.Message;preview.Foreground=B(Muted);}
            }
            void Clear(){
                secret.Text="";
                foreach(var cb in scopes.Append(chat).Append(report))cb.IsChecked=false;
                Preview();
            }
            address.TextChanging+=(_,_)=>{if(Val(address)!=existing?.Url)Clear();else Preview();};
            location.SelectionChanged+=(_,_)=>{
                address.Text=location.SelectedIndex==0?"":row.Name=="Ollama"?"http://127.0.0.1:11434/v1":"http://127.0.0.1:8080/v1";Clear();};
            format.SelectionChanged+=(_,_)=>Clear();
            Preview();
            var save=Btn("保存并启用",async ()=>{
                try{
                    var next=Read();bool reset=next!=state.Target;
                    if(next.ReportAllowed && next.SourceMask==0)throw new InvalidOperationException("生成日报至少需要一种工作资料，请选择允许使用的资料类型。");
                    if(!Commit(state.Choose(next),note))return;
                    if(Val(secret)=="")sessions.Remove(id);else sessions[id]=Val(secret);
                    ResetContext();w.Close();Tab(1);
                    await Info(reset?"已启用此连接。请在「我的分身」确认允许调用模型。密钥仅在本次会话可用。":"已保存，密钥仅在本次会话可用。");
                }catch(Exception ex){note.Text=Failure(ex);}
            },1);
            var test=Btn("测试连接",async ()=>{
                try{
                    var next=Read();const string ping="仅回复 OK";
                    var q=Popup("确认发送一次测试请求",T(""));
                    var confirm=Stack(14,T("测试连接",19,Ink,true),T(ChatGateway.Endpoint(next).AbsoluteUri,14,Blue,true),T(next.Model),
                        T("测试可能消耗额度。仅发送下列固定内容，不含工作记录。"),T(ChatGateway.Instruction+"\n"+ping,13,Muted));
                    confirm.Children.Add(Row(10,Btn("取消",()=>q.Close(false)),Btn("确认测试",()=>q.Close(true),1)));
                    q.Content=new Border{Padding=new Thickness(24),Child=confirm};
                    if(!await q.ShowDialog<bool>(w))return;
                    string? value=await InvokeModel(next,Val(secret),ping,w);
                    note.Foreground=B(Green);note.Text="测试成功   "+value?[..Math.Min(85,value.Length)];
                }catch(Exception ex){note.Foreground=B(Red);note.Text=Failure(ex);}
            });
            var extra=row.Tool==null?null:Btn("前往安装中心",()=>{w.Close();Tab(2,row.Tool);},2);
            panel.Children.Add(Cols("*,Auto",10,T("01    接口与运行方式",15,Ink,true),stream));
            panel.Children.Add(Cols("*,*",14,Field("运行方式",location),Field("接口协议",format)));
            panel.Children.Add(Field("API 地址",address));panel.Children.Add(preview);
            panel.Children.Add(Cols("*,*",14,Field("模型 ID",model),Field("API Key   ·   仅本次会话",secret)));
            panel.Children.Add(Rule());panel.Children.Add(Cols("*,Auto",8,T("02    模型权限",15,Ink,true),Row(15,chat,report)));
            panel.Children.Add(T("允许发送的资料类型    ·    还需分身授权和本次任务确认",13,Muted));
            panel.Children.Add(Cols("*,*,*,*,*",4,scopes));
            panel.Children.Add(T("切换地址或协议会清空密钥和权限。保存后作为当前连接使用。",12,Muted));
            if(extra!=null)panel.Children.Add(Cols("*,Auto",8,T("API 接入不安装软件。安装独立程序需先通过审核。",12,Muted),extra));
            if(row.Name=="Codex")panel.Children.Add(T("这里配置模型请求。Codex CLI 是单独的工具，不会代你执行命令。",12,Muted));
            panel.Children.Add(note);
            panel.Children.Add(Cols("*,Auto",8,test,Row(8,Btn("取消",()=>w.Close(),2),save)));
            await w.ShowDialog(this);
        }finally{editorOpen=false;}
    }
}
