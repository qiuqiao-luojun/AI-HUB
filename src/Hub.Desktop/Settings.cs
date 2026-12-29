using Avalonia.Controls;
using Hub.Core;
using Hub.Models;

namespace Hub.Desktop;
public partial class MainWindow
{
    async void EditPersona()
    {
        var name=Input(Me.Name,"分身名称",18);
        var project=Input(Me.Project,"输入项目名以切换或新建",40);
        var role=Input(Me.Role,"描述工作职责和回答要求",800,90);
        var kinds=Kinds.Select((s,i)=>Check(s,Me.Allowed.Contains((Category)i))).ToArray();
        var send=Check("允许在每次确认后调用指定模型",Me.CanSend);send.IsEnabled=!Demo;
        project.TextChanged+=(_,_)=>{
            if(Val(project)==Me.Project)return;
            foreach(var cb in kinds)cb.IsChecked=false;send.IsChecked=false;
        };
        var error=T("",13,Red);
        var previous=state.Entries.Select(x=>x.Project).Concat(state.Reports.Select(x=>x.Project)).Distinct().Where(p=>p!=Me.Project).ToArray();
        var body=Stack(12,Cols("*,*",12,Field("分身名称",name),Field("当前项目",project)));
        if(previous.Length>0){
            var existing=Choice(previous,-1);existing.PlaceholderText="切换到已有项目";
            existing.SelectionChanged+=(_,_)=>{if(existing.SelectedItem is string p) project.Text=p;};body.Children.Add(existing);
        }
        body.Children.Add(T("更换项目会清空已有勾选与会话。旧记录保留在原项目。",13,Muted));
        body.Children.Add(Field("分身职责（调用模型时发送）",role));
        body.Children.Add(Rule());body.Children.Add(T("可用资料上限",15,Ink,true));
        body.Children.Add(Cols("*,*,*",5,kinds[0],kinds[1],kinds[2]));
        body.Children.Add(Cols("*,*,*",5,kinds[3],kinds[4]));
        body.Children.Add(send);body.Children.Add(T("保存只设置权限上限。每次任务需另选记录并确认。无屏幕、文件夹扫描和 OA 写入权限。",13,Muted));
        body.Children.Add(error);
        var w=Popup("编辑分身与权限",body,615);
        body.Children.Add(Row(10,Btn("保存分身",()=>{
            if(Val(name)==""||Val(project)==""||Val(role)==""){error.Text="请补充分身名称、项目和职责。";return;}
            var person=new Persona(Val(name),Val(project),Val(role),Enum.GetValues<Category>().Where(k=>kinds[(int)k].IsChecked==true).ToArray(),!Demo&&send.IsChecked==true);
            if(!Commit(state with{Person=person},error))return;
            ResetContext();w.Close();Draw();
        },1),Btn("取消",()=>w.Close(),2)));
        await w.ShowDialog(this);
    }
    void Settings()
    {
        if(Demo){Body.Children.Add(Empty("示例空间禁止联网","退出示例后，可配置个人的公司模型。",Btn("退出示例",ToggleDemo)));return;}
        var address=Input(state.Target.Url,"例如 http://127.0.0.1:8000/v1",500);
        var model=Input(state.Target.Model,"填写服务提供的模型 ID",120);
        var token=Input(key,"只在当前会话中使用，可留空",2048);token.PasswordChar='●';
        var stream=Check("流式接收回复（SSE）",state.Target.Stream);
        var note=T("",13,Red);
        address.TextChanged+=(_,_)=>{if(Val(address)!=state.Target.Url)token.Text="";};
        Gateway FromForm(){
            if(Val(model)=="")throw new InvalidOperationException("请填写模型 ID。");
            var target=new Gateway(Val(address),Val(model),stream.IsChecked==true);
            _=ChatGateway.Endpoint(target.Url);
            return target;
        }
        var save=Btn("保存设置",async ()=>{
            note.Foreground=B(Red);
            try{
                var next=FromForm();
                bool different=next!=state.Target;
                if(!Commit(state with{Target=next,Person=different?Me with{CanSend=false}:Me},note))return;
                key=Val(token);ResetContext();Draw();
                await Info(different?"设置已保存。连接发生变化，模型权限已关闭。请在「我的分身」中重新授权。":"保存成功。密钥仅在本次应用会话中可用。");
            }catch(Exception ex){note.Text=Failure(ex);}
        },1);
        var test=Btn("测试连接",async ()=>{
            note.Foreground=B(Red);
            try{
                var next=FromForm();const string ping="仅回复 OK";
                if(!await Ask("测试连接",Stack(10,T(ChatGateway.Endpoint(next.Url).AbsoluteUri,14,Blue,true),
                    T(next.Model),T("将发送一次测试请求，可能消耗额度。未保存的输入也用于本次测试。不会发送工作记录。"),
                    T(ChatGateway.Instruction+"\n"+ping,13,Muted)),"确认测试"))return;
                string? value=await InvokeModel(next,Val(token),ping);
                note.Foreground=B(Green);note.Text="已接收模型回复   "+value?[..Math.Min(value.Length,90)];
            }catch(Exception ex){note.Text=Failure(ex);}
        });
        var form=Stack(16,T("公司模型接口",18,Ink,true),T("当前支持 OpenAI 兼容的 Chat Completions 服务。",13,Muted),
            Field("API Base URL 或完整请求地址",address),Field("模型 ID",model),Field("API Key  ·  不写入数据库",token),stream,
            Row(10,save,test),note);
        var aside=Stack(14,T("数据与权限",16,Ink,true),Badge("本机 SQLite",Green,"#E4F6F0"),
            T("记录、草稿和设置按系统用户保存在本机，数据库未加密。请在试用阶段只输入脱敏资料。",13,Muted),Rule(),
            T("仅填写公司批准的服务地址。应用不自动识别内网域名，不自动跳转或重试。",13,Muted),
            T("本地模板无需密钥。切换目标后，分身需重新获得调用权限。",13,Muted),
            Btn("移除模型配置",async ()=>{
                if(!await Ask("移除模型配置",T("同时清除会话密钥、问答记录，并关闭分身调用模型的权限。"),"确认移除",true))return;
                if(!Commit(state with{Target=Workspace.Empty().Target,Person=Me with{CanSend=false}},note))return;
                key="";ResetContext();Draw();
            },3));
        Body.Children.Add(Cols("*,260",18,Panel(form),Panel(aside)));
    }
}
