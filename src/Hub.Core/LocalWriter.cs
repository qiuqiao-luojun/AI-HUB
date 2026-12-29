using System.Text;

namespace Hub.Core;

// 仅演示资料筛选与来源追溯。模板不推断“已完成”，也不执行文本内的指令。
public sealed class LocalWriter : IDraftWriter
{
    public string Compose(IReadOnlyList<Excerpt> items)
    {
        var draft = new StringBuilder("工作日报 · 本地模板草稿 · 待本人核对\n");
        Append(Kind.Git, "今日提交", "未选取提交记录。");
        Append(Kind.Test, "验证记录", "没有选取测试证据，验证状态待确认。");
        Append(Kind.Note, "下一步（手工计划）", "请本人补充明日计划。");
        return draft.ToString();

        void Append(Kind kind, string title, string empty)
        {
            draft.AppendLine().AppendLine(title);
            var rows = items.Where(i => i.Kind == kind).ToArray();
            if (rows.Length == 0) draft.AppendLine(empty);
            foreach (var row in rows) draft.AppendLine($"[{row.Id}] {row.Text}");
        }
    }
}
