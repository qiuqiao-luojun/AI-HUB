using Hub.Core;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
Source[] examples = [
    new("G1", "P17", Kind.Git, "提交 FPGA 转换工具的字节序修正，编译成功。"),
    new("T1", "P17", Kind.Test, "三组软件样例与参考文件一致，尚未完成样机回读。"),
    new("N1", "P17", Kind.Note, "明天借用样机，烧录后回读并逐字节比对。"),
    new("X1", "P18", Kind.Git, "另一个项目的记录，不应加入草稿。")
];
Console.WriteLine("AI-HUB-DJI  /  01  离线练习  /  工程师分身 · P17");
Console.WriteLine("仅使用虚构资料，不联网、不写入文件、不提交 OA。");
bool auto = args is ["--sample"];
if (args.Length != 0 && !auto)
{
    Console.Error.WriteLine("仅支持无参数交互运行或 --sample 内置示例。");
    return 1;
}
if (auto) Console.WriteLine("内置样例回放，模拟分身授权和本次任务确认。");
Console.WriteLine("\n1  允许分身使用哪些资料类型？ 1 提交摘要  2 测试结论  3 手工计划");
string allowed = auto ? "1 2 3" : Ask("输入编号，用空格分开，直接回车不授权");
var types = new List<Kind>();
foreach (var number in Split(allowed))
{
    switch (number)
    {
        case "1": types.Add(Kind.Git); break;
        case "2": types.Add(Kind.Test); break;
        case "3": types.Add(Kind.Note); break;
        default: Console.Error.WriteLine("无效编号，已退出。"); return 1;
    }
}
var profile = new Profile("demo", "P17", types.ToArray());
var choices = examples.Where(x => x.Project == profile.Project && profile.Allowed.Contains(x.Kind)).ToArray();
if (choices.Length == 0) { Console.WriteLine("未授权，已退出。"); return 0; }

Console.WriteLine("\n2  本次日报可选资料");
foreach (var row in choices) Console.WriteLine($"[{row.Id}] {row.Text}");
string[] ids = auto ? ["G1", "T1", "N1"] : Split(Ask("输入本次允许的资料 ID，用空格分开，直接回车取消").ToUpperInvariant());
if (ids.Length == 0) { Console.WriteLine("已取消。"); return 0; }
Console.WriteLine($"\n3  仅在本机生成一次草稿，所选资料为 {string.Join(", ", ids)}");
bool yes = auto || Ask("输入 Y 确认，其他输入取消").Equals("Y", StringComparison.OrdinalIgnoreCase);
if (!yes) { Console.WriteLine("已取消。"); return 0; }
var grant = new Grant("demo", "P17", ids, DateTimeOffset.UtcNow.AddMinutes(5), yes);
try
{
    Console.WriteLine(new DraftWorkflow(new LocalWriter()).Run("demo", profile, grant, examples, DateTimeOffset.UtcNow));
    return 0;
}
catch (UnauthorizedAccessException e) { Console.Error.WriteLine(e.Message); return 2; }

static string Ask(string text) { Console.Write(text + " > "); return Console.ReadLine()?.Trim() ?? ""; }
static string[] Split(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
