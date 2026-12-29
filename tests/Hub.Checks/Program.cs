using Hub.Core;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
var now = DateTimeOffset.UnixEpoch;
var p = new Profile("me", "P17", [Kind.Git, Kind.Test]);
var g = new Grant("me", "P17", ["G1"], now.AddMinutes(1), true);
Source[] docs = [
    new("G1", "P17", Kind.Git, "编译成功"),
    new("T1", "P17", Kind.Test, "样机验证失败"),
    new("N1", "P17", Kind.Note, "未授权备注"),
    new("X1", "P18", Kind.Git, "其他项目")
];
var spy = new ProbeWriter();
var flow = new DraftWorkflow(spy);
int count = 0;
string Run(Grant task) => flow.Run("me", p, task, docs, now);
string one = Run(g);
Check("只把所选资料交给起草器", spy.Items is [{ Id: "G1" }] && one.Contains("[G1]") && !one.Contains("样机验证失败"));
Check("没有测试记录时不推断验证通过", one.Contains("验证状态待确认") && !one.Contains("验证通过"));
string both = Run(g with { SourceIds = ["G1", "T1"] });
Check("保留失败结果及来源", both.Contains("[T1] 样机验证失败"));
Reject("无分身权限", () => flow.Run("me", p with {Allowed = []}, g, docs, now));
Reject("未确认", () => Run(g with { Confirmed = false }));
Reject("授权恰好过期", () => Run(g with { Expires = now }));
Reject("身份不符", () => flow.Run("other", p, g, docs, now));
Reject("任务与分身项目不符", () => Run(g with { Project = "P18" }));
Reject("混入其他项目", () => Run(g with { SourceIds = ["G1", "X1"] }));
Reject("任务超过分身权限", () => Run(g with { SourceIds = ["N1"] }));
Reject("未选择资料", () => Run(g with { SourceIds = [] }));
Reject("未知资料", () => Run(g with { SourceIds = ["UNKNOWN"] }));
Reject("来源 ID 不唯一", () => flow.Run("me", p, g, [..docs, docs[0]], now));
Reject("重复选取", () => Run(g with { SourceIds = ["G1", "G1"] }));
Console.WriteLine($"全部通过，共 {count} 项。");

void Reject(string name, Action attempt)
{
    int before = spy.Calls;
    try { attempt(); }
    catch (UnauthorizedAccessException) { Check(name, spy.Calls == before); return; }
    throw new Exception("错误放行 " + name);
}

void Check(string name, bool ok)
{
    if (!ok) throw new Exception("检查失败 " + name);
    Console.WriteLine($"[PASS] {++count:00}  {name}");
}

sealed class ProbeWriter : IDraftWriter
{
    public int Calls { get; private set; }
    public IReadOnlyList<Excerpt> Items { get; private set; } = [];
    public string Compose(IReadOnlyList<Excerpt> items)
    {
        Calls++;
        Items = items;
        return new LocalWriter().Compose(items);
    }
}
