using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Hub.Core;
using Hub.Models;

namespace Hub.Desktop;

public partial class MainWindow
{
    TextBlock? count;
    void UpdateCount(){if(count!=null)count.Text=$"本次已选 {selected.Count} 条";}
    Control Picker()
    {
        var rows=Records;
        var list=Stack(13);
        count=T("",13,Blue,true);UpdateCount();
        list.Children.Add(Cols("*,Auto",8,T("本次授权资料",16,Ink,true),count));
        list.Children.Add(T("勾选仅对本次任务有效。未选资料不会交给起草器。",13,Muted));
        if(rows.Length==0)list.Children.Add(Empty("这一天还没有记录","添加资料后即可选择。",Btn("＋ 新建记录",()=>Edit(null))));
        if((page==2||remote)&&Ready)list.Children.Add(T("模型范围 · "+state.Target.Provider+" / "+state.Target.Model+"，只可选用分身与模型共同允许的类型。",13,Blue));
        if(rows.Any(x=>!Me.Allowed.Contains(x.Type)))list.Children.Add(Btn("设置分身权限",EditPersona));
        foreach(var r in rows){list.Children.Add(Rule());list.Children.Add(RecordRow(r,true));}
        return Panel(list);
    }
    void Reports()
    {
        Body.Children.Add(Dates());
        var choices=Choice(ReportReady?["本地模板",state.Target.Model]:["本地模板"],ReportReady&&remote?1:0);
        var effect=T("",13,Muted);
        void Changed(){remote=ReportReady&&choices.SelectedIndex==1;effect.Text=remote?"确认后仅向已配置的接口发送本次资料。":"按类型在本机整理原文，不调用 AI。";}
        choices.SelectionChanged+=(_,_)=>{Changed();selected.Clear();Draw();};Changed();
        var go=Btn("预览并授权  →",()=>Generate(false),1);
        go.HorizontalAlignment=HorizontalAlignment.Stretch;
        var options=Stack(14,T("生成日报",17,Ink,true),Field("起草方式",choices),effect,go,Rule(),
            T("结果为草稿。需本人确认后保存或复制，不会自动提交 OA。",13,Muted));
        if(!ReportReady&&!Demo)options.Children.Add(Btn(Me.CanSend?"配置模型日报权限":"允许分身调用模型",()=>{if(Me.CanSend)Go(4);else EditPersona();},2));
        var saved=state.Reports.Where(x=>x.Project==Me.Project).OrderByDescending(x=>x.Day).ToArray();
        var history=Stack(13,T($"历史草稿   {saved.Length}",16,Ink,true));
        foreach(var r in saved){
            history.Children.Add(Rule());history.Children.Add(Cols("*,Auto",6,Stack(4,T(r.Day.ToString("yyyy-MM-dd"),14,Ink,true),T(r.Method,12,Muted)),
                Btn("查看",()=>OpenReport(r),2)));
        }
        if(saved.Length==0) history.Children.Add(T("保存后的日报会出现在这里。",13,Muted));
        var aside=Stack(16,Panel(options),Panel(history));
        Body.Children.Add(Cols("*,276",16,Picker(),aside));
    }
    void PersonPage()
    {
        Body.Children.Add(Panel(Cols("*,Auto",12,Stack(6,T(Me.Name,18,Ink,true),T(Me.Role,14,Muted),
            T("已允许   "+(Me.Allowed.Length==0?"无":string.Join("、",Me.Allowed.Select(x=>Kinds[(int)x])))+
                (Me.CanSend?"   ·   模型调用需确认":"   ·   禁止调用模型"),13,Blue)),Btn("编辑分身与权限",EditPersona))));
        Body.Children.Add(Dates());
        var panel=Stack(13,T("询问分身",17,Ink,true));
        if(Demo)panel.Children.Add(T("示例空间仅支持本地日报。",13,Muted));
        else if(!ChatReady)panel.Children.Add(Stack(9,T(Me.CanSend?"请在模型设置中启用「分身问答」。":"请在分身设置中允许使用公司模型。",14,Muted),
            Btn(Me.CanSend?"模型设置":"编辑权限",()=>{if(Me.CanSend)Go(4);else EditPersona();})));
        else{
            var input=Input(question,"例如，列出仍缺少测试证据的结论…",3000,126);
            input.TextChanged+=(_,_)=>question=Val(input);
            panel.Children.Add(T("每次只发送当前问题、角色要求和勾选资料。历史问答仅在本窗口显示。",13,Muted));
            panel.Children.Add(input);
            panel.Children.Add(Btn("预览并提问",()=>{question=Val(input);Generate(true);},1));
        }
        if(conversation.Count>0){
            panel.Children.Add(Rule());panel.Children.Add(Btn("清空本次问答",()=>{conversation.Clear();Draw();},2));
            foreach(var (q,a) in conversation.AsEnumerable().Reverse()){
                panel.Children.Add(T(q,14,Blue,true));panel.Children.Add(T(a,14));panel.Children.Add(Rule());
            }
        }
        Body.Children.Add(Cols("*,*",16,Picker(),Panel(panel)));
    }
    async void Generate(bool chat)
    {
        bool send=chat||remote;
        if(chat&&string.IsNullOrWhiteSpace(question)){await Info("请输入问题。");return;}
        if(send&&!(chat?ChatReady:ReportReady)){await Info("模型未配置或分身无调用权限。");return;}
        try{
            var task=new Review(state,day,Picked.Select(r=>r.Id),send,chat?question:"",DateTimeOffset.UtcNow);
            var review=Stack(11,T($"{Me.Name}    /    {Me.Project}    /    {day:yyyy-MM-dd}",14,Ink,true),
                Badge(send?"一次模型请求":"仅在本地整理",send?"#97500F":Green,send?"#FFF0DE":"#E5F7F0"));
            if(send){
                review.Children.Add(T(state.Target.Provider+"  /  "+state.Target.Model+"\n"+ChatGateway.Endpoint(state.Target).AbsoluteUri,13,Blue,true));
                review.Children.Add(T(key==""?"未提供 API Key，仅使用无鉴权接口。":"使用本次会话的 API Key。仅向公司批准的地址发送。",13,Muted));
            }
            review.Children.Add(Scroll(Panel(T(send?ChatGateway.Instruction+"\n\n"+task.Payload:task.Content,14),14,"#F6F8FD",null),275));
            review.Children.Add(T("授权仅限本次，5 分钟内有效。没有写入 OA 或自动发送消息的权限。",13,Muted));
            var ok=await Ask(chat?"确认本次提问":"确认本次日报资料",review,send?"授权一次并发送":"授权一次并生成");
            if(!ok)return;
            if(!Demo)journal.EnsureCurrent();
            task.Approve(state,true,DateTimeOffset.UtcNow);
            string method=send?state.Target.Model:"本地模板";
            selected.Clear();remote=false;
            var answer=send?await InvokeModel(state.Target,key,task.Payload):task.LocalReport();
            if(answer==null){Draw();return;}
            if(!Demo)journal.EnsureCurrent();
            if(chat){conversation.Add((question,answer));question="";Draw();}
            else{
                var doc=new Report(Guid.NewGuid().ToString("N"),Me.Project,day,answer,task.SourceIds,method);
                Draw();OpenReport(doc,true);
            }
        }
        catch(Exception ex){await Info(Failure(ex));}
    }
    static string Failure(Exception ex)=>ex switch{
        UnauthorizedAccessException=>ex.Message,
        InvalidOperationException when ex.Message.Length<140 && ex.Message.Any(c=>c>0x3000)=>ex.Message,
        HttpRequestException=>"模型连接失败。请核对内网、服务地址和证书。未自动重试。",
        OperationCanceledException=>"调用已取消或超过 90 秒。已发出的内容无法撤回。",
        _=>"未能完成操作。请检查服务与所选协议、返回格式是否匹配。"};
    async Task<string?> InvokeModel(Gateway gateway,string secret,string content,Window? owner=null)
    {
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var preview=Input("等待模型回复…","",64000,210);preview.IsReadOnly=true;
        var panel=Stack(12,T(gateway.Model,14,Blue,true),preview);
        var w=Popup("正在请求模型",panel);
        panel.Children.Add(Btn("停止接收",()=>cts.Cancel(),3));
        w.Closing+=(_,_)=>cts.Cancel();
        var shown=w.ShowDialog(owner??this);
        try{
            string value=await ChatGateway.Send(gateway,secret,content,x=>preview.Text=x,cts.Token,transport?.Invoke());
            cts.Token.ThrowIfCancellationRequested();return value;
        }
        finally{if(w.IsVisible)w.Close();await shown;}
    }
    async void OpenReport(Report report,bool fresh=false)
    {
        var edit=Input(report.Text,"请核对后保存",64000,242);
        var status=T("",13,Red);
        var summary=Stack(8);
        int lost=0;
        for(int i=0;i<report.Sources.Length;i++){
            var r=state.Entries.FirstOrDefault(x=>x.Id==report.Sources[i]&&x.Project==report.Project);
            if(r==null)lost++;
            summary.Children.Add(T($"[{i+1}] "+(r?.Text??"记录已修改或删除，无法核对。"),13,r!=null?Muted:Red));
        }
        var references=new Expander{Header=$"核对来源  ·  {report.Sources.Length} 条",Content=Scroll(summary,140),
            HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var p=Stack(12,T($"{report.Project}    /    {report.Day:yyyy-MM-dd}    /    {report.Method}",13,Muted),
            T(lost>0?"有来源已失效，请重新核对。":"请核对序号、事实和测试结论。所有改动只在点击保存后写入本机。",13,lost>0?Red:Muted),
            edit,references,status);
        var w=Popup("核对日报草稿",p,690);
        string? baseline=fresh?null:Val(edit);
        bool closing=false;
        edit.TextChanged+=(_,_)=>status.Text="";
        var delete=Btn("删除草稿",async ()=>{
            var q=Popup("删除这份日报草稿？",T(""),410);
            q.Content=new Border{Padding=new Thickness(24),Child=Stack(14,T("本地草稿将被删除，原始工作记录保留。"),
                Row(8,Btn("取消",()=>q.Close(false)),Btn("确认删除",()=>q.Close(true),3)))};
            if(await q.ShowDialog<bool>(w)&&Commit(state with{Reports=state.Reports.Where(x=>x.Id!=report.Id).ToArray()},status)){
                closing=true;w.Close();Draw();}
        },3);
        delete.IsVisible=!fresh;
        var buttons=Row(8,delete,Btn("复制正文",async ()=>{
            try{
                if(Val(edit)==""){status.Text="没有可复制的正文。";return;}
                var clipboard=w.Clipboard??throw new InvalidOperationException();
                await clipboard.SetTextAsync(Val(edit));status.Text="已复制到系统剪贴板。";status.Foreground=B(Green);
            }catch{status.Text="复制未成功，请手工选取正文。";}
        }),Btn("保存到本机",()=>{
            status.Foreground=B(Red);
            if(Val(edit).Length==0){status.Text="草稿不能为空。";return;}
            var revised=report with{Text=Val(edit)};
            if(!Commit(state with{Reports=[revised,..state.Reports.Where(x=>x.Id!=report.Id)]},status))return;
            baseline=Val(edit);delete.IsVisible=true;status.Foreground=B(Green);status.Text=Demo?"已暂存到示例空间。":"已保存到本机。";Draw();
        },1),Btn("关闭",()=>w.Close(),2));
        p.Children.Add(buttons);
        bool asking=false;
        w.Closing+=async (_,e)=>{
            if(closing || Val(edit)==baseline)return;e.Cancel=true;if(asking)return;asking=true;
            await Task.Yield();
            var q=Popup("尚未保存",T(""),400);
            q.Content=new Border{Padding=new Thickness(24),Child=Stack(14,T("关闭后将丢失未保存的正文。"),Row(8,
                Btn("继续编辑",()=>q.Close(false)),Btn("放弃更改",()=>q.Close(true),3)))};
            if(await q.ShowDialog<bool>(w)){closing=true;w.Close();}
            asking=false;
        };
        await w.ShowDialog(this);
    }
}
