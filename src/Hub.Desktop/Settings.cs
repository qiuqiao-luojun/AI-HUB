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
}
