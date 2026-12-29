using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net;
using Microsoft.Win32;
namespace Hub {
public partial class Desk:Window {
 const string Ink="#18243A",Muted="#637289",Light="#EFF3F9",Accent="#3758DC",Navy="#152139",White="#FFFFFF",Green="#087D6D",Red="#B33A38";
 public static Brush ColorOf(string c)=> (Brush)new BrushConverter().ConvertFromString(c);
 static TextBlock Txt(string s,double size=14,string c=Ink,bool bold=false,double gap=0)=>new TextBlock{Text=s,Foreground=ColorOf(c),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,gap),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
 static Border Box(UIElement child,string bg=White,double pad=0,int radius=0,string stroke=null)=>new Border{Child=child,Background=ColorOf(bg),Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),BorderBrush=ColorOf(stroke??bg),BorderThickness=new Thickness(stroke==null?0:1)};
 static StackPanel Row()=>new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
 static DockPanel Dock()=>new DockPanel{LastChildFill=true};
 static void Add(DockPanel d,UIElement w,Dock where=System.Windows.Controls.Dock.Top){DockPanel.SetDock(w,where);d.Children.Add(w);}
 static Button Btn(string text,Action handler,string bg=Light,string fg=Ink,double h=34){
  var btn=new Button{Content=text,Background=ColorOf(bg),Foreground=ColorOf(fg),Padding=new Thickness(12,0,12,0),Height=h,Cursor=Cursors.Hand,FontSize=13,FontWeight=FontWeights.Medium};
  btn.Click+=(o,e)=>handler();return btn;
 }
 static Button Primary(string s,Action a)=>Btn(s,a,Accent,White,38);
 static TextBox Input(string s,double height=35)=>new TextBox{Text=s,Height=height,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,4,8,4),BorderBrush=ColorOf("#CCD6E7"),FontSize=14,Foreground=ColorOf(Ink)};
 static ComboBox Combo(string[] options,int i)=>new ComboBox{Height=34,ItemsSource=options,SelectedIndex=i,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,0,6,0),FontSize=13};
 static ScrollViewer Scroll(UIElement child)=>new ScrollViewer{Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 static Border Avatar(Member a){
  int i=Math.Max(0,Array.IndexOf(Member.Engines,a?.Engine??""));
  var t=Txt(a==null?"·":a.Name.Substring(0,1).ToUpperInvariant(),16,White,true);t.HorizontalAlignment=HorizontalAlignment.Center;
  var b=Box(t,new[]{"#12806F","#3962E1","#C76645","#794CC3"}[i],0,12);
  b.Width=b.Height=36;b.VerticalAlignment=VerticalAlignment.Top;b.Margin=new Thickness(0,0,10,0);return b;
 }
 public static void StyleApp(Application app){
  app.Resources=(ResourceDictionary)XamlReader.Parse(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
  <Border x:Name='C' Background='{TemplateBinding Background}' CornerRadius='7' Padding='{TemplateBinding Padding}'>
  <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='C' Property='Opacity' Value='0.76'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter TargetName='C' Property='Opacity' Value='0.58'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter TargetName='C' Property='Opacity' Value='0.46'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter><Setter Property='HorizontalContentAlignment' Value='Center'/></Style></ResourceDictionary>");
 }
 State data;Room room;
 List<Member> Team=>room.Members.Select(id=>data.People.Find(m=>m.Id==id)).Where(a=>a!=null).ToList();
 DockPanel nav,side,center;StackPanel log;
 TextBlock hint;TextBox draft;Button send;ComboBox modes;ScrollViewer history;
 CancellationTokenSource busy;
 Dictionary<string,string> drafts=new Dictionary<string,string>();
 
 Dictionary<string,string> paths=new Dictionary<string,string>();
 static string[] ModeNames={"并行回答","顺序发言","交叉互评"};
 public Desk(State s){
  Title="AI-HUB-DJI";Width=Math.Min(SystemParameters.WorkArea.Width,1240);Height=Math.Min(SystemParameters.WorkArea.Height,820);
  MinWidth=960;MinHeight=580;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");FontSize=14;UseLayoutRounding=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  data=s;room=data.Rooms.Find(r=>r.Id==s.Active)??data.Rooms[0];
  Closing+=(o,e)=>{busy?.Cancel();};
  Draw();
 }
 void Save(){data.Save();}
 void Notify(string msg)=>MessageBox.Show(this,msg,"AI-HUB-DJI",MessageBoxButton.OK,MessageBoxImage.Information);
 bool Confirm(string msg)=>MessageBox.Show(this,msg,"AI-HUB-DJI",MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK;
 bool Idle(){if(busy==null)return true;Notify("请先停止当前讨论。");return false;}
 void Swap(Action update){
  if(!Idle())return;
  drafts[room.Id]=draft?.Text??"";update();data.Active=room.Id;Save();Draw();
 }
 void Mention(string name){
  if(busy!=null)return;
  var pos=draft.SelectionStart;var token=(pos==0?"":" ")+"@"+name+" ";draft.SelectedText=token;draft.Select(pos+token.Length,0);draft.Focus();
 }
 string Locate(Member a){if(!paths.ContainsKey(a.Engine))paths[a.Engine]=Engines.Find(a.Engine);return paths[a.Engine];}
 string Problem(Member a)=>Locate(a)==null?"缺少引擎":(!a.Local&&a.Secret=="")?"待填密钥":"";
 void Draw(){
  paths.Clear();
  var root=Dock();Content=root;
  nav=Dock();side=Dock();center=Dock();
  var left=Box(nav,Navy,16);left.Width=206;Add(root,left,System.Windows.Controls.Dock.Left);
  var right=Box(side,White,16);right.Width=268;Add(root,right,System.Windows.Controls.Dock.Right);
  Add(root,Box(center,"#F4F7FC",21));
  var brand=Row();brand.Margin=new Thickness(0,8,0,26);
  var mark=Box(Txt(" H ",18,White,true),Accent,6,10);mark.Margin=new Thickness(0,0,9,0);
  brand.Children.Add(mark);brand.Children.Add(Txt("AI-HUB-DJI",18,White,true));Add(nav,brand);
  Add(nav,Primary("＋  新建群聊",()=>Group(null)));
  Add(nav,Box(Txt("我的群聊    /    "+data.Rooms.Count,12,"#A4B4D1"),Navy,10));
  var bottom=new StackPanel();
  bottom.Children.Add(Btn("使用说明   ↗",Help,"#213251","#DAE5FF"));
  bottom.Children.Add(Box(Txt("桌面版   1.0     ·     本机保存",11,"#9AAECE"),Navy,8));
  Add(nav,bottom,System.Windows.Controls.Dock.Bottom);
  var chats=new StackPanel();foreach(var g in data.Rooms){
   var b=Btn("  #    "+g.Name.Clip(10),()=>Swap(()=>room=g),g==room?"#2B4168":Navy,g==room?White:"#C8D6F0",42);
   b.HorizontalContentAlignment=HorizontalAlignment.Left;b.ToolTip=g.Name;chats.Children.Add(b);
  }Add(nav,Scroll(chats));
  var hd=Dock();hd.Margin=new Thickness(0,0,0,17);var actions=Row();
  actions.Children.Add(Btn("导出",Export,White));actions.Children.Add(Btn("群设置",()=>Group(room),White));
  Add(hd,actions,System.Windows.Controls.Dock.Right);
  var title=new StackPanel();title.Children.Add(Txt(room.Name,22,Ink,true,5));title.Children.Add(Txt(Team.Count+" 位成员   ·   群内共享对话   ·   各群独立",12,Muted));Add(hd,title);Add(center,hd);
  var sh=Dock();sh.Margin=new Thickness(0,7,0,16);
  Add(sh,Btn("＋ 添加",()=>Edit(null),Light,Accent),System.Windows.Controls.Dock.Right);Add(sh,Txt("Agent 成员",17,Ink,true));Add(side,sh);
  var tools=new StackPanel();tools.Children.Add(Box(Txt("安装仅作用于本软件。密钥由当前 Windows 用户加密保存。",12,Muted),White,6));
  tools.Children.Add(Primary("配置引擎  /  一键安装",Setup));Add(side,tools,System.Windows.Controls.Dock.Bottom);
  var members=new StackPanel();
  foreach(var a in Team.Concat(data.People.Where(m=>!room.Members.Contains(m.Id)))){
   bool included=room.Members.Contains(a.Id);
   var card=new StackPanel();var row=Dock();
   Add(row,Avatar(a),System.Windows.Controls.Dock.Left);
   var detail=new StackPanel();detail.Children.Add(Txt(a.Name,14,Ink,true,3));detail.Children.Add(Txt(a.Engine,12,Muted));Add(row,detail);card.Children.Add(row);
   card.Children.Add(Box(Txt(a.Model,12,"#3B516D"),"#F6F8FC",6,5));
   string issue=Problem(a);
   var buttons=Dock();buttons.Margin=new Thickness(0,6,0,0);
   Add(buttons,Btn("编辑",()=>Edit(a),White,Muted,28),System.Windows.Controls.Dock.Right);
   Add(buttons,Btn(included?"@":"入群",()=>{if(included)Mention(a.Name);else Swap(()=>room.Members.Add(a.Id));},Light,Accent,28),System.Windows.Controls.Dock.Right);
   var status=Txt(included?(issue==""?"● 已配置":"● "+issue):"未入群",12,included?(issue==""?Green:"#946019"):Muted);
   buttons.Children.Add(status);card.Children.Add(buttons);
   var border=Box(card,White,11,12,"#DFE6F1");border.Margin=new Thickness(0,0,0,10);members.Children.Add(border);
  }
  Add(side,Scroll(members));
  var compose=new StackPanel();var opts=Dock();modes=Combo(ModeNames,room.Mode);modes.Width=111;
  modes.SelectionChanged+=(o,e)=>{room.Mode=modes.SelectedIndex;Save();Hint();};
  Add(opts,modes,System.Windows.Controls.Dock.Right);
  var shortcuts=Row();shortcuts.Children.Add(Btn("@all",()=>Mention("all"),"#E9EFFF",Accent,30));
  shortcuts.Children.Add(Btn("请全员互评",()=>{if(busy!=null)return;draft.Text="@all 请逐条评价群内其他成员刚才的回答，指出分歧、证据缺口与改进方案。";draft.CaretIndex=draft.Text.Length;modes.SelectedIndex=0;draft.Focus();},White,Accent,30));
  Add(opts,shortcuts);compose.Children.Add(opts);
  draft=Input(drafts.TryGetValue(room.Id,out var v)?v:"",78);draft.AcceptsReturn=true;draft.TextWrapping=TextWrapping.Wrap;draft.VerticalContentAlignment=VerticalAlignment.Top;
  draft.BorderThickness=new Thickness(0);draft.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;draft.MaxLength=20000;draft.CaretIndex=draft.Text.Length;
  draft.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(busy==null)Submit();}};
  draft.ToolTip="可点击右侧 @ 点名。Enter 发送，Shift + Enter 换行。";
  compose.Children.Add(draft);var footer=Dock();
  send=Primary("发送   ↗",()=>{if(busy==null)Submit();else busy.Cancel();});send.Width=92;Add(footer,send,System.Windows.Controls.Dock.Right);
  hint=Txt("",12,Muted);Add(footer,hint);compose.Children.Add(footer);
  var editor=Box(compose,White,13,14,"#D3DDEC");editor.Margin=new Thickness(0,12,0,0);Add(center,editor,System.Windows.Controls.Dock.Bottom);
  log=new StackPanel();history=Scroll(log);Add(center,history);Render();Hint();
 }
 void Hint(){hint.Text=room.Mode==2?"两轮调用 · 独立回答后阅读并互评":room.Mode==1?"按点名或列表顺序，后者可读前者":"不点名默认全员  ·  Shift + Enter 换行";}
 void Render(){
  log.Children.Clear();
  if(room.Log.Count==0){
   var welcome=new StackPanel();
   welcome.Children.Add(Txt("开始一场讨论",24,Ink,true,12));
   welcome.Children.Add(Txt("分别选择 Agent 和模型。快速配置可一次填好三位示例成员的密钥，再检查本机引擎。",14,Muted,false,18));
   var start=Primary("快速配置示例成员",Quick);start.HorizontalAlignment=HorizontalAlignment.Left;welcome.Children.Add(start);
   welcome.Children.Add(Box(Txt("试着发起一个议题",12,Muted),White,10));
   foreach(var topic in new[]{"@all 评审一款 NFC 儿童故事音箱的可行性","@all 各自提出一个方案，再互相审查"}){
    var b=Btn(topic,()=>{if(busy!=null)return;draft.Text=topic;draft.CaretIndex=topic.Length;modes.SelectedIndex=topic.EndsWith("审查")?2:0;draft.Focus();},Light,Accent,39);b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,0,0,6);welcome.Children.Add(b);
   }
   log.Children.Add(Box(welcome,White,24,16));return;
  }
  foreach(var m in room.Log.Skip(Math.Max(0,room.Log.Count-120))){
   var block=Dock();var a=data.People.Find(x=>x.Id==m.Author);bool user=m.Author=="";
   if(!user)Add(block,Avatar(a),System.Windows.Controls.Dock.Left);
   var body=new StackPanel();var info=Dock();var actions=Row();
   if(a!=null&&Team.Contains(a)&&!m.Error)actions.Children.Add(Btn("@",()=>Mention(a.Name),Light,Accent,26));
   actions.Children.Add(Btn("复制",()=>Clipboard.SetText(m.Body),Light,Muted,26));
   Add(info,actions,System.Windows.Controls.Dock.Right);Add(info,Txt(m.Who+"   "+m.At,13,user?Accent:Ink,true));body.Children.Add(info);
   if(!user)body.Children.Add(Txt(m.Tag,11,Muted,false,6));
   var t=Input(m.Body,double.NaN);t.IsReadOnly=true;t.BorderThickness=new Thickness(0);t.Background=Brushes.Transparent;t.Padding=new Thickness(0,4,0,0);t.Foreground=ColorOf(m.Error?Red:Ink);t.TextWrapping=TextWrapping.Wrap;t.AcceptsReturn=true;t.FontSize=15;TextBlock.SetLineHeight(t,24);body.Children.Add(t);
   Add(block,Box(body,user?"#E5EDFF":White,13,12));block.Margin=new Thickness(user?45:0,0,4,13);log.Children.Add(block);
  }
  history.ScrollToEnd();
 }
 async void Submit(){
  string q=draft.Text.Trim();if(q=="")return;
  try{
   var targets=Meeting.Targets(q,Team);if(targets.Count==0)throw new Exception("请先添加成员。");
   var missing=targets.Where(x=>Problem(x)!="").Select(a=>a.Name+" · "+Problem(a)).ToList();
   if(missing.Any())throw new Exception(string.Join("\n",missing)+"\n\n请编辑成员或点击「配置引擎」。也可以只 @ 已配置的成员。");
   busy=new CancellationTokenSource();draft.Clear();draft.IsReadOnly=true;send.Content="停止  ■";nav.IsEnabled=side.IsEnabled=modes.IsEnabled=false;
   await Meeting.Run(room,targets,q,room.Mode,Engines.Ask,s=>hint.Text=s,()=>{Save();Render();},busy.Token);
   if(!hint.Text.Contains("跳过"))Hint();
  }catch(OperationCanceledException){hint.Text="已停止，保留已收到的回复。";}catch(Exception e){Notify(e.Message);}
  finally{busy?.Dispose();busy=null;draft.IsReadOnly=false;send.Content="发送   ↗";nav.IsEnabled=side.IsEnabled=modes.IsEnabled=true;draft.Focus();}
 }
 void Export(){
  var f=new SaveFileDialog{Filter="Markdown|*.md",FileName="AI-HUB-DJI-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".md"};
  if(f.ShowDialog(this)==true)File.WriteAllText(f.FileName,"# "+room.Name+"\n\n"+string.Join("\n\n",room.Log.Select(m=>"## "+m.Who+" · "+m.At+" "+m.Tag+"\n\n"+m.Body)),Encoding.UTF8);
 }
 void Help()=>Notify("成员绑定引擎、模型和 API 服务。点击右侧 @ 点名，可同时点多人，@all 或不点名为全员。点名只决定谁回答，历史仍在本群共享，包括随后入群的成员。\n\n并行回答互不看本轮发言，顺序发言可看之前的回复，交叉互评会发起两轮调用。只评价已有答案可点「请全员互评」。\n\n外部 CLI 使用本地文本桥接，每次新开会话。仅发送近期群记录，界面显示最近 120 条，导出包含全部记录。聊天明文保存在\n"+State.Root+"\nAPI 密钥单独加密，服务商按调用计费。");
}
}
