using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Hub.Core;
using System.Text;
using H=Avalonia.Layout.HorizontalAlignment;

namespace Hub.Desktop;

public partial class MainWindow
{
    string Stamp=>day.ToString("yyyy 年 M 月 d 日  dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
    void Shift(int days)
    {
        day=days==0?DateTime.Today:day.AddDays(days);
        selected.Clear();search="";Draw();
    }
    Control Dates()
    {
        var next=Btn("›",()=>Shift(1));next.IsEnabled=day<DateTime.Today;
        var pick=new CalendarDatePicker{SelectedDate=day,DisplayDateEnd=DateTime.Today,Width=158,
            SelectedDateFormat=CalendarDatePickerFormat.Custom,CustomDateFormatString="yyyy-MM-dd"};
        pick.SelectedDateChanged+=(_,_)=>{if(pick.SelectedDate is DateTime d && d.Date!=day && d.Date<=DateTime.Today){
            day=d.Date;selected.Clear();search="";Draw();}};
        return Row(6,Btn("‹",()=>Shift(-1)),pick,next,Btn("今天",()=>Shift(0),2));
    }
    void Home()
    {
        var layer=new Grid{ClipToBounds=true,MinHeight=181};
        layer.Children.Add(new BoardArt {IsHitTestVisible=false,HorizontalAlignment=H.Right,Width=350});
        var intro=Stack(12,T(Stamp,13,"#C2D6FF"),T(day==DateTime.Today?"今天，记录了哪些进展？":"回顾这一天的工作",24,"#FFFFFF",true),
            Row(10,Btn("＋  新建记录",()=>Edit(null),4),Btn("整理日报  →",()=>Go(3),1)));
        intro.Margin=new Thickness(28,24);intro.VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center;layer.Children.Add(intro);
        Body.Children.Add(new Border{Child=layer,CornerRadius=new CornerRadius(16),ClipToBounds=true,
            Background=new LinearGradientBrush{StartPoint=RelativePoint.TopLeft,EndPoint=RelativePoint.BottomRight,
                GradientStops=new GradientStops{new GradientStop(Color.Parse("#112855"),0),new GradientStop(Color.Parse("#294EAE"),0.74),new GradientStop(Color.Parse("#4164D7"),1)}}});
        Control Metric(string label,int n,string color)=>Stack(5,T(label,13,Muted),T(n.ToString("00"),26,color,true));
        var rows=Records;
        var list=Stack(14,Cols("*,Auto",6,T(day==DateTime.Today?"今日记录":"当日记录",17,Ink,true),Btn("全部记录  ›",()=>Go(1),2)),
            Cols("*,*,*",8,Metric("工作记录",rows.Length,Blue),Metric("阻塞事项",rows.Count(x=>x.Type==Category.Block),"#BA6420"),
                Metric("日报草稿",state.Reports.Count(x=>x.Project==Me.Project&&x.Day==day),Green)),Rule());
        foreach(var item in rows.Take(4)) list.Children.Add(RecordRow(item,false,true));
        if(rows.Length==0) list.Children.Add(Empty("从一条工作记录开始","可以写下进展、粘贴 Git 摘要，或导入一份测试结论。",Btn("＋ 添加第一条",()=>Edit(null))));
        var grants=Stack(14,Cols("*,Auto",4,T("我的分身",17,Ink,true),Btn("配置",EditPersona,2)),
            Row(10,Panel(T("AI",17,"#FFFFFF",true),11,Blue,null,12),Stack(3,T(Me.Name,15,Ink,true),T("个人研发助理",12,Muted))),
            T(Me.Role,13,Muted),Rule(),T("授权范围",13,Ink,true),
            T(Me.Allowed.Length==0?"尚未授权任何记录":string.Join("  ·  ",Me.Allowed.Select(t=>Kinds[(int)t])),13,Muted),
            Badge(Me.CanSend?"任务确认后可调用模型":"仅限本地整理",Green,"#E4F6F0"),
            T("每次使用资料都需重新选择。日报由本人核对，应用不会自动提交。",13,Muted));
        var action=Btn(Me.Allowed.Length==0?"设置分身权限":"进入我的分身",()=>{if(Me.Allowed.Length==0)EditPersona();else Go(2);});
        action.HorizontalAlignment=H.Stretch;grants.Children.Add(action);
        Body.Children.Add(Cols("*,268",17,Panel(list),Panel(grants)));
    }
    void Journal()
    {
        Body.Children.Add(Cols("*,Auto",8,Dates(),Btn("＋  新建记录",()=>Edit(null),1)));
        var filter=Input(search,"搜索当日记录内容或类型");
        var list=Stack(14);
        void Fill(){
            list.Children.Clear(); var rows=Records.Where(r=>(r.Label+r.Text).Contains(search,StringComparison.OrdinalIgnoreCase)).ToArray();
            list.Children.Add(T($"共 {rows.Length} 条记录    ·    仅显示当前项目",13,Muted));
            if(rows.Length==0)list.Children.Add(Empty("没有符合条件的记录","切换日期、清空搜索，或新建一条记录。"));
            foreach(var item in rows){list.Children.Add(Rule());list.Children.Add(RecordRow(item,false));}
        }
        filter.TextChanged+=(_,_)=>{search=Val(filter);Fill();};Fill();
        Body.Children.Add(Panel(Stack(16,filter,list)));
    }
    static Border TypeBadge(Entry e)=>e.Type switch {
        Category.Test=>Badge(e.Label,Green,"#E2F6EF"), Category.Block=>Badge(e.Label,"#A95711","#FFF0D9"),
        Category.Plan=>Badge(e.Label,"#7246B7","#F2EAFF"), _=>Badge(e.Label)};
    Control RecordRow(Entry item,bool choosing,bool compact=false)
    {
        var text=T(item.Text,14); if(compact){text.MaxLines=2;text.TextTrimming=TextTrimming.CharacterEllipsis;}
        var meta=Row(10,TypeBadge(item),T(item.At.ToString("HH:mm"),12,Muted));
        if(choosing){
            bool byPersona=Me.Allowed.Contains(item.Type);
            bool allowed=byPersona && (!(page==2||remote) || (Ready && state.Target.Allows(item.Type)));
            var cb=Check("",allowed&&selected.Contains(item.Id));cb.IsEnabled=allowed;
            if(!allowed)meta.Children.Add(T("未授权",12,Muted));
            cb.IsCheckedChanged+=(_,_)=>{if(cb.IsChecked==true)selected.Add(item.Id);else selected.Remove(item.Id);UpdateCount();};
            return Cols("Auto,*",4,cb,Stack(6,meta,allowed?text:T(byPersona?"请检查模型设置和分身调用权限。":"请先在分身中开启此类型。",13,Muted)));
        }
        return Stack(4,Cols("*,Auto",5,meta,Btn("编辑",()=>Edit(item),2)),text);
    }
    async void Edit(Entry? previous)
    {
        var kind=Choice(Kinds,previous==null?0:(int)previous.Type);
        var text=Input(previous?.Text??"","写下具体进展、测试结论或明日计划…",12000,180);
        var err=T("",13,Red);
        var p=Stack(12,T($"{Me.Project}   /   {Stamp}",13,Muted),Field("记录类型",kind),Field("记录内容",text));
        var w=Popup(previous==null?"新建记录":"编辑记录",p,610);
        var import=Btn("导入文本…",async ()=>{
            try{
                var files=await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions{
                    Title="仅打开选中的 UTF-8 文本",AllowMultiple=false,
                    FileTypeFilter=[new FilePickerFileType("文本 / 测试日志 / Markdown"){Patterns=["*.txt","*.md","*.log"]}]});
                if(files.Count==0)return;
                using var file=files[0];await using var stream=await file.OpenReadAsync();
                var bytes=new byte[48001];int len=await stream.ReadAtLeastAsync(bytes,bytes.Length,false);
                if(len==bytes.Length)throw new InvalidDataException();
                string content=new UTF8Encoding(false,true).GetString(bytes,0,len).TrimStart('\uFEFF');
                var addition=(Val(text)+"\n"+content).Trim();
                if(addition.Length>12000||content.Contains('\0')) throw new InvalidDataException();
                text.Text=addition;err.Text="";
            }catch{err.Text="无法导入。请选择 UTF-8 文本，合并后不超过 12000 字。";}
        },2);
        import.IsEnabled=!Demo;
        p.Children.Add(import);p.Children.Add(T(Demo?"只保留在本次示例中。":"仅将上面确认的文字保存到本机 SQLite，不保存文件路径。分身不会自动读取。",13,Muted));
        p.Children.Add(err);
        var actions=Row(8);
        if(previous!=null)actions.Children.Add(Btn("删除",async ()=>{
            var ask=Popup("删除这条工作记录？",T(""));var box=Stack(14,T("已有日报草稿中的文字会保留。删除记录后，草稿将标记来源已失效。"));
            ask.Content=new Border{Padding=new Thickness(25),Child=box};
            box.Children.Add(Row(8,Btn("取消",()=>ask.Close(false)),Btn("确认删除",()=>ask.Close(true),3)));
            if(await ask.ShowDialog<bool>(w)&&Commit(state with{Entries=state.Entries.Where(r=>r.Id!=previous.Id).ToArray()},err)){
                ResetContext();w.Close();Draw();}
        },3));
        actions.Children.Add(Btn("取消",()=>w.Close(),2));
        actions.Children.Add(Btn("保存记录",()=>{
            if(Val(text)==""||kind.SelectedIndex<0){err.Text="请填写记录内容并选择类型。";return;}
            var entry=Entry.New(Me.Project,previous?.At??day.Add(DateTime.Now.TimeOfDay),(Category)kind.SelectedIndex,Val(text));
            if(!Commit(state with{Entries=[..state.Entries.Where(r=>r.Id!=previous?.Id),entry]},err))return;
            selected.Clear();search="";w.Close();Draw();
        },1));p.Children.Add(actions);
        await w.ShowDialog(this);
    }
}
