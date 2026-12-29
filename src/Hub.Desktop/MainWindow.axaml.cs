using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Hub.Core;
using Hub.Storage;
using Hub.Models;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;

namespace Hub.Desktop;

public partial class MainWindow : Window
{
    const string Ink="#182944", Muted="#62738E", Blue="#355BDA", Tint="#EAF0FF", Line="#E1E7F1", Green="#087665", Red="#B83848";
    static readonly string[] Names=["工作台","工作记录","我的分身","工作日报","模型设置"];
    static readonly string[] Kinds=["工作笔记","提交摘要","测试结果","阻塞事项","明日计划"];
    static readonly string[] Paths=[
        "M2,2 H9 V9 H2 Z M15,2 H22 V9 H15 Z M2,15 H9 V22 H2 Z M15,15 H22 V22 H15 Z",
        "M5,2 H19 V22 H5 Z M2,6 H7 M2,12 H7 M2,18 H7 M10,8 H16 M10,13 H16",
        "M3,7 Q3,5 5,5 H19 Q21,5 21,7 V18 Q21,20 19,20 H5 Q3,20 3,18 Z M12,1 V5 M8,10 V14 M16,10 V14 M0,10 V15 M24,10 V15",
        "M4,2 H14 L20,8 V22 H4 Z M14,2 V8 H20 M8,12 H16 M8,16 H14",
        "M2,6 H6 M11,6 H22 M2,17 H14 M19,17 H22 M6,3 H11 V9 H6 Z M14,14 H19 V20 H14 Z"];
    readonly LocalJournal journal;
    readonly Func<HttpMessageHandler>? transport;
    Workspace state=Workspace.Empty();
    Workspace? real;
    bool Demo=>real!=null;
    readonly Dictionary<string,string> sessions=new();
    string key=>sessions.GetValueOrDefault(state.Target.Id,"");
    string search="";
    bool readError;
    int page;
    DateTime day=DateTime.Today;
    readonly HashSet<string> selected=[];
    bool remote;
    string question="";
    readonly List<(string Q,string A)> conversation=[];
    Persona Me=>state.Person;
    Entry[] Records=>state.Entries.Where(x=>x.Project==Me.Project && x.At.Date==day).OrderByDescending(x=>x.At).ToArray();
    Entry[] Picked=>Records.Where(x=>selected.Contains(x.Id)).OrderBy(x=>x.At).ToArray();
    bool ChatReady=>Ready && state.Target.ChatAllowed;
    bool ReportReady=>Ready && state.Target.ReportAllowed;
    bool Ready=>!Demo && Me.CanSend && state.Target.Model.Length>0 && state.Target.Url.Length>0;

    static SolidColorBrush B(string c)=>new(Color.Parse(c));
    public MainWindow() : this(null){}
    internal MainWindow(string? testFile, Func<HttpMessageHandler>? transport=null,string? testCatalog=null)
    {
        InitializeComponent();
        this.transport=transport;
        if(testFile!=null&&transport!=null&&testCatalog!=null)packageRoot=testCatalog;
        journal=new LocalJournal(testFile??System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AI-HUB-DJI","workbench-v01","journal.db"));
        try {state=journal.Read<Workspace>()??Workspace.Empty();}
        catch {readError=true;}
        if(OperatingSystem.IsWindows()) FontFamily=new FontFamily("Microsoft YaHei UI");
        Draw();
    }
    static TextBlock T(string text,double size=14,string ink=Ink,bool bold=false)=>new(){
        Text=text,FontSize=size,Foreground=B(ink),FontWeight=bold?FontWeight.SemiBold:FontWeight.Normal,
        TextWrapping=TextWrapping.Wrap,VerticalAlignment=V.Center };
    static StackPanel Stack(double gap,params Control[] items)
    {
        var p=new StackPanel{Spacing=gap};
        foreach(var c in items)p.Children.Add(c);return p;
    }
    static StackPanel Row(double gap,params Control[] items)
    {
        var p=Stack(gap,items);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=V.Center;return p;
    }
    static Grid Cols(string columns,double space,params Control[] items)
    {
        var g=new Grid{ColumnDefinitions=new ColumnDefinitions(columns),ColumnSpacing=space};
        for(int i=0;i<items.Length;i++){ Grid.SetColumn(items[i],i);g.Children.Add(items[i]); } return g;
    }
    static Border Panel(Control child,double pad=20,string bg="#FFFFFF",string? border=Line,double radius=13)=>new(){
        Child=child,Padding=new Thickness(pad),Background=B(bg),CornerRadius=new CornerRadius(radius),
        BorderThickness=new Thickness(border==null?0:1),BorderBrush=B(border??bg)};
    static Border Badge(string text,string ink=Blue,string bg=Tint)=>new(){
        Child=T(text,12,ink,true),Background=B(bg),CornerRadius=new CornerRadius(6),
        Padding=new Thickness(9,5),VerticalAlignment=V.Center,HorizontalAlignment=H.Left};
    static Border Rule()=>new(){Height=1,Background=B(Line)};
    static Button Btn(string caption,Action action,int style=0)
    {
        var c=new Button{Content=caption,Background=B(style switch{1=>Blue,2=>"#00000000",3=>"#FDEEEF",4=>"#FFFFFF",_=>Tint}),
            Foreground=B(style switch{1=>"#FFFFFF",3=>Red,_=>Blue}),VerticalAlignment=V.Center,
            HorizontalAlignment=H.Left,FontWeight=FontWeight.Medium,Cursor=new Cursor(StandardCursorType.Hand)};
        c.Classes.Add("hub"); if(style==1)c.Classes.Add("primary");
        if(style==2)c.Padding=new Thickness(7,4);
        c.Click+=(_,_)=>action();return c;
    }
    static TextBox Input(string value,string hint,int max=160,double height=0)
    {
        var t=new TextBox{Text=value,PlaceholderText=hint,MaxLength=max,HorizontalAlignment=H.Stretch};
        if(height>0){t.Height=height;t.AcceptsReturn=true;t.TextWrapping=TextWrapping.Wrap;ScrollViewer.SetVerticalScrollBarVisibility(t,ScrollBarVisibility.Auto);}
        return t;
    }
    static CheckBox Check(string label,bool yes=false)=>new(){Content=label,IsChecked=yes,FontSize=14,Foreground=B(Ink)};
    static string Val(TextBox t)=>(t.Text??"").Trim();
    static Control Field(string name,Control input)=>Stack(7,T(name,13,Muted,true),input);
    static ComboBox Choice(string[] options,int active)=>new(){ItemsSource=options,SelectedIndex=active,HorizontalAlignment=H.Stretch,MinHeight=39};
    static Border Empty(string title,string help,Control? action=null)
    {
        var p=Stack(9,T(title,16,Ink,true),T(help,13,Muted));
        if(action!=null)p.Children.Add(action);
        return Panel(p,22,"#F6F8FD",null,9);
    }
    static Control Scroll(Control c,double max)=>new ScrollViewer{Content=c,MaxHeight=max,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    Window Popup(string title,Control body,int width=570)
    {
        var w=new Window{Title=title+"    ·    AI-HUB-DJI",CanResize=false,ShowInTaskbar=false,
            Width=width,MaxHeight=Math.Min(760,Math.Max(490,Bounds.Height-32)),SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B("#FFFFFF"),FontFamily=FontFamily};
        w.Content=new ScrollViewer{Content=new Border{Padding=new Thickness(26),Child=Stack(16,T(title,22,Ink,true),body)}};
        return w;
    }
    async Task<bool> Ask(string heading,Control contents,string yes="确定",bool danger=false)
    {
        var panel=Stack(16,contents,Rule());var w=Popup(heading,panel);
        var buttons=Row(10,Btn("取消",()=>w.Close(false)),Btn(yes,()=>w.Close(true),danger?3:1));
        buttons.HorizontalAlignment=H.Right; panel.Children.Add(buttons);
        return await w.ShowDialog<bool>(this);
    }
    async Task Info(string message)
    {
        var p=Stack(20,T(message,15));var w=Popup("提示",p,450);
        p.Children.Add(Btn("知道了",()=>w.Close(),1));await w.ShowDialog(this);
    }
    bool Commit(Workspace changed,TextBlock feedback)
    {
        try{
            if(!Demo){
                if(readError)throw new InvalidOperationException("本地资料读取失败，已禁止覆盖。");
                journal.Save(changed);
            }
            state=changed; return true;
        }
        catch(InvalidOperationException e){feedback.Text=e.Message;}
        catch{feedback.Text="本地保存失败，请检查目录权限、磁盘空间或数据库占用。";}
        return false;
    }
    void ResetContext(){selected.Clear();conversation.Clear();question="";search="";remote=false;}
    void Go(int dest){if(page!=dest){selected.Clear();remote=false;search="";}page=dest;Draw();Scroller.Offset=default;}
    void Draw()
    {
        Menu.Children.Clear();Foot.Children.Clear();Body.Children.Clear();
        void Nav(int idx,StackPanel container)
        {
            string ink=idx==page?Blue:"#536681";
            var b=Btn("",()=>Go(idx),2);
            b.Content=Row(13,new Viewbox{Height=19,Width=19,Child=new Canvas{Width=26,Height=26,Children={
                new Avalonia.Controls.Shapes.Path{Data=Geometry.Parse(Paths[idx]),Stroke=B(ink),StrokeThickness=1.9,Margin=new Thickness(1)}
            }}},T(Names[idx],15,ink,idx==page));
            b.HorizontalAlignment=H.Stretch;b.HorizontalContentAlignment=H.Left;b.Height=46;
            b.Padding=new Thickness(15,9);b.Background=B(idx==page?Tint:"#FFFFFF");container.Children.Add(b);
        }
        for(int i=0;i<4;i++)Nav(i,Menu);
        Nav(4,Foot);Foot.Children.Add(Rule());
        Foot.Children.Add(Row(10,Panel(T("H",15,"#FFFFFF",true),10,"#243E78",null,10),
            Stack(3,T("个人版   v0.1.1",13,Ink,true),T(Demo?"示例 · 仅内存":"本地工作空间",12,Muted))));
        var toggle=Btn(Demo?"退出示例":"体验示例",ToggleDemo,Demo?1:0);
        Heading.Content=Cols("*,Auto",10,Stack(3,T(Names[page],20,Ink,true),T(Me.Project,12,Muted)),
            Row(13,Badge(Demo?"●  虚构数据":Ready?"●  已配置模型":"●  离线可用",Green,"#E4F6F0"),toggle));
        if(readError&&!Demo)Body.Children.Add(T("本地数据库读取失败，为保护已有资料，已暂停保存。",14,Red,true));
        if(Demo)Body.Children.Add(T("示例空间使用虚构资料，退出即清空。不会写入个人工作区或调用模型。",13,Blue));
        switch(page){case 0:Home();break;case 1:Journal();break;case 2:PersonPage();break;case 3:Reports();break;case 4:Settings();break;}
    }
    void ToggleDemo()
    {
        if(Demo){state=real!;real=null;}else{real=state;state=Workspace.Example();}
        ResetContext();day=DateTime.Today;Go(0);
    }
}
