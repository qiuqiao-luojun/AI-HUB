using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Net;

namespace Hub {
public partial class Desk {
 Window Form(string title,out StackPanel stack,double h=630){
  stack=new StackPanel{Margin=new Thickness(24)};
  stack.Children.Add(Txt(title,21,Ink,true,14));
  return new Window{Title=title+"  ·  AI-HUB-DJI",Width=540,Height=Math.Min(h,SystemParameters.WorkArea.Height-12),MinWidth=470,MinHeight=340,Owner=this,Background=ColorOf(White),FontFamily=FontFamily,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=Scroll(stack)};
 }
 static T Field<T>(StackPanel s,string label,T item)where T:FrameworkElement{
  var t=Txt(label,13,Muted,false,5);t.Margin=new Thickness(0,10,0,5);s.Children.Add(t);s.Children.Add(item);return item;
 }
 static PasswordBox Password()=>new PasswordBox{Height=36,Padding=new Thickness(8,4,8,4),VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=ColorOf("#CBD6E9")};
 static Button Accept(StackPanel s,string caption,Action action){
  var b=Primary(caption,action);b.Margin=new Thickness(0,16,0,0);s.Children.Add(b);return b;
 }
 void Group(Room r){
  if(!Idle())return;
  var w=Form(r==null?"新建群聊":"群设置",out var s,520);
  var name=Field(s,"群聊名称",Input(r?.Name??""));name.MaxLength=30;
  s.Children.Add(Box(Txt("勾选加入的成员  ·  新成员发言时可读本群近期记录",13,Muted),White,10));
  var boxes=new List<CheckBox>();
  foreach(var a in data.People){
   var c=new CheckBox{Content=a.Name+"   /   "+a.Engine,IsChecked=r!=null?r.Members.Contains(a.Id):true,Tag=a.Id,Margin=new Thickness(4,7,0,7)};boxes.Add(c);s.Children.Add(c);
  }
  Accept(s,"保存群聊",()=>{
   if(name.Text.Trim()==""){MessageBox.Show(w,"请填写群聊名称。");return;}
   var ids=boxes.Where(c=>c.IsChecked==true).Select(c=>(string)c.Tag).ToList();
   w.Close();Swap(()=>{room=r??new Room();if(r==null)data.Rooms.Add(room);room.Name=name.Text.Trim();room.Members=ids;});
  });
  if(r!=null&&data.Rooms.Count>1)s.Children.Add(Btn("删除群聊和本群记录",()=>{
   if(MessageBox.Show(w,"确认删除本群所有记录？","删除群聊",MessageBoxButton.OKCancel)==MessageBoxResult.OK){w.Close();Swap(()=>{data.Rooms.Remove(r);room=data.Rooms[0];});}
  },White,Red));
  w.ShowDialog();
 }
 void Quick(){
  if(!Idle())return;
  var w=Form("快速配置示例成员",out var s,490);
  s.Children.Add(Txt("仅更新下列官方地址的密钥，留空保留已有配置。自定义服务请在成员卡片中单独编辑。",13,Muted,false,10));
  var open=Field(s,"OpenAI  ·  https://api.openai.com/v1",Password());
  var deep=Field(s,"DeepSeek  ·  https://api.deepseek.com",Password());
  s.Children.Add(Box(Txt("ChatGPT 示例使用内置 Agent，通过 OpenAI API 调用模型。DeepSeek Harness 和 Claude Code 则使用本机 CLI 及独立文本桥接。",13,Muted),Light,10,8));
  Accept(s,"保存并检查引擎",()=>{
   foreach(var a in data.People){
    if(a.Url.TrimEnd('/')=="https://api.openai.com/v1"&&open.Password!="")a.Secret=J.Protect(open.Password.Trim());
    if(a.Url.TrimEnd('/')=="https://api.deepseek.com"&&deep.Password!="")a.Secret=J.Protect(deep.Password.Trim());
   }
   w.Close();Swap(()=>{});Setup();
  });w.ShowDialog();
 }
 void Edit(Member original){
  if(!Idle())return;
  var a=original?.Copy()??new Member{Model="deepseek-flash",Url="https://api.deepseek.com"};
  var w=Form(original==null?"添加 Agent":"编辑 Agent",out var s,795);
  var name=Field(s,"成员昵称  ·  用于 @ 点名",Input(a.Name));
  var engine=Field(s,"Agent 引擎  ·  选择执行对话的程序",Combo(Member.Engines,Array.IndexOf(Member.Engines,a.Engine)));
  var presets=Row();presets.Margin=new Thickness(0,12,0,0);s.Children.Add(presets);
  var protocol=Field(s,"上游 API 协议",Combo(Member.Protocols,Array.IndexOf(Member.Protocols,a.Protocol)));
  var url=Field(s,"Base URL  ·  可填完整请求端点",Input(a.Url));
  var model=Field(s,"模型 ID  ·  与 Agent 引擎独立",Input(a.Model));
  var pass=Field(s,a.Secret==""?"API Key  ·  仅本机服务可留空":"API Key  ·  已加密保存，留空沿用原密钥",Password());
  Action<string,string,string,int> preset=(n,u,m,p)=>presets.Children.Add(Btn(n,()=>{url.Text=u;model.Text=m;protocol.SelectedIndex=p;pass.Clear();},Light,Accent,31));
  preset("DeepSeek","https://api.deepseek.com","deepseek-flash",0);preset("OpenAI","https://api.openai.com/v1","gpt-6.3-astra",1);
  preset("Anthropic","https://api.anthropic.com","",2);preset("Ollama","http://127.0.0.1:11434/v1","",0);
  var role=Field(s,"角色职责  ·  每次独立注入",Input(a.Role,64));role.AcceptsReturn=true;role.TextWrapping=TextWrapping.Wrap;role.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;role.MaxLength=5000;
  var clear=new CheckBox{Content="清除已保存的密钥",Margin=new Thickness(0,8,0,4),Visibility=original?.Secret.Length>0?Visibility.Visible:Visibility.Collapsed};s.Children.Add(clear);
  var state=Txt("更改地址后需要重新填写密钥。测试会产生一次 API 调用。",12,Muted);s.Children.Add(state);
  Func<Member> read=()=>{
    var n=a.Copy();n.Name=name.Text.Trim();n.Engine=(string)engine.SelectedItem;n.Protocol=(string)protocol.SelectedItem;n.Url=url.Text.Trim().TrimEnd('/');n.Model=model.Text.Trim();n.Role=role.Text.Trim();
    if(n.Url!=a.Url.TrimEnd('/')||clear.IsChecked==true)n.Secret="";
    if(pass.Password.Trim()!="")n.Secret=J.Protect(pass.Password.Trim());
    if(n.Check()!="")throw new Exception(n.Check());
    if(data.People.Any(o=>o.Id!=a.Id&&o.Name.Equals(n.Name,StringComparison.OrdinalIgnoreCase)))throw new Exception("昵称重复，请换一个。");
    return n;
  };
  var buttons=Row();buttons.Margin=new Thickness(0,10,0,0);s.Children.Add(buttons);
  var test=Btn("测试连接",()=>{});buttons.Children.Add(test);
  var cts=new CancellationTokenSource();w.Closed+=(o,e)=>cts.Cancel();
  test.Click+=async(o,e)=>{
   try{test.IsEnabled=false;state.Text="正在通过所选 Agent 测试…";
    var n=read();var answer=await Engines.Ask(n,"AI-HUB-DJI 连接测试。只回复 OK。",cts.Token);state.Text="连接成功 · "+answer.Clip(60);}
   catch(Exception err){state.Text=err.Message.Clip(130);}finally{test.IsEnabled=true;}
  };
  buttons.Children.Add(Btn("安装引擎",()=>Setup((string)engine.SelectedItem,w)));
  buttons.Children.Add(Primary(original==null?"保存并入群":"保存修改",()=>{
   try{var n=read();w.Close();Swap(()=>{if(original==null){data.People.Add(n);room.Members.Add(n.Id);}else data.People[data.People.IndexOf(original)]=n;});}
   catch(Exception err){state.Text=err.Message;}
  }));
  if(original!=null)buttons.Children.Add(Btn("删除",()=>{
   if(MessageBox.Show(w,"将从所有群移除此成员，保留其历史发言。是否确认？","删除成员",MessageBoxButton.OKCancel)==MessageBoxResult.OK){
    w.Close();Swap(()=>{data.People.Remove(original);foreach(var r in data.Rooms)r.Members.Remove(original.Id);});}
  },White,Red));
  w.ShowDialog();
 }
 void Setup()=>Setup(null,null);
 void Setup(string only,Window parent){
  if(!Idle())return;
  var w=Form("Agent 引擎管理",out var s,610);if(parent!=null)w.Owner=parent;
  s.Children.Add(Txt("优先使用已有 CLI，缺少时从 npm 安装官方包，必要时下载并校验 Node.js 24 x64。仅在应用目录安装。随后用模拟回答检查本机通信，无需密钥。",13,Muted,false,12));
  var engines=Member.Engines.Skip(1).ToList();var labels=new Dictionary<string,TextBlock>();var buttons=new List<Button>();
  var cts=new CancellationTokenSource();w.Closed+=(o,e)=>cts.Cancel();
  var info=Txt("",13,Muted);var selected=only==null?Team.Select(a=>a.Engine).Distinct().Where(x=>x!=Member.Engines[0]).ToList():new List<string>{only};
  Func<List<string>,Task> install=async list=>{
   var errors=new List<string>();buttons.ForEach(b=>b.IsEnabled=false);
   try{
    foreach(var engine in list){
     if(engine==Member.Engines[0])continue;
     try{
      using(var limit=CancellationTokenSource.CreateLinkedTokenSource(cts.Token)){
       limit.CancelAfter(TimeSpan.FromMinutes(7));
       await Task.Run(()=>Engines.Setup(engine,t=>Dispatcher.InvokeAsync(()=>info.Text=t),limit.Token));
       labels[engine].Text="本机通信已验证";labels[engine].Foreground=ColorOf(Green);
      }
     }catch(Exception err){if(cts.IsCancellationRequested)return;errors.Add(engine+" · "+err.Message.Clip(190));}
    }
    info.Text=errors.Count==0?"检查完成。可在成员编辑页测试端到端连接。":string.Join("\n",errors);
   }finally{buttons.ForEach(b=>b.IsEnabled=true);paths.Clear();}
  };
  foreach(var e in engines){
   var row=Dock();var button=Btn("检查 / 安装",()=>{},White,Accent);buttons.Add(button);button.Click+=async(o,args)=>await install(new List<string>{e});Add(row,button,System.Windows.Controls.Dock.Right);
   var d=new StackPanel();d.Children.Add(Txt(e,15,Ink,true));d.Children.Add(Txt(Engines.Package(e),11,Muted));
   var f=Engines.Find(e);var line=Txt(f==null?"未安装":"已检测到",12,f==null?Muted:Green);line.ToolTip=f;labels[e]=line;d.Children.Add(line);Add(row,d);
   var card=Box(row,Light,10,8);card.Margin=new Thickness(0,0,0,6);s.Children.Add(card);
  }
  var go=Accept(s,only==null?"一键配置本群所需引擎":"配置 "+only,()=>{});go.Click+=async(o,e)=>await install(selected);buttons.Add(go);
  info.Margin=new Thickness(0,10,0,0);s.Children.Add(info);w.ShowDialog();if(parent==null)Swap(()=>{});
 }
}
}
