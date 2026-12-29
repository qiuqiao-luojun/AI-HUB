namespace Hub.Core;

public enum Kind { Git, Test, Note }
public record Source(string Id, string Project, Kind Kind, string Text);
public record Profile(string Owner, string Project, Kind[] Allowed);
public record Grant(string Owner, string Project, string[] SourceIds, DateTimeOffset Expires, bool Confirmed);

// 这里只向起草器提供授权后的最小输入，不传仓库、文件路径或用户凭据。
public record Excerpt(string Id, Kind Kind, string Text);
public interface IDraftWriter
{
    string Compose(IReadOnlyList<Excerpt> items);
}

public sealed class DraftWorkflow(IDraftWriter writer)
{
    // 单进程、单次任务演示。未来由可信服务解析当前身份、记录和授权。
    public string Run(string actor, Profile profile, Grant grant, IReadOnlyList<Source> catalog,
                      DateTimeOffset now)
    {
        if (!grant.Confirmed || grant.Expires <= now)
            throw new UnauthorizedAccessException("任务未确认或已过期。");
        if (string.IsNullOrWhiteSpace(actor) || actor != profile.Owner || actor != grant.Owner)
            throw new UnauthorizedAccessException("当前用户与授权人不一致。");
        if (string.IsNullOrWhiteSpace(profile.Project) || profile.Project != grant.Project)
            throw new UnauthorizedAccessException("任务超出分身的项目范围。");
        if (grant.SourceIds.Length == 0 ||
            grant.SourceIds.Distinct().Count() != grant.SourceIds.Length)
            throw new UnauthorizedAccessException("请选择资料，每条只能选择一次。");

        var selected = new List<Excerpt>();
        foreach (string id in grant.SourceIds)
        {
            var matches = catalog.Where(x => x.Id == id).Take(2).ToArray();
            if (string.IsNullOrWhiteSpace(id) || matches.Length != 1 ||
                matches[0].Project != grant.Project || !Enum.IsDefined(matches[0].Kind) ||
                !profile.Allowed.Contains(matches[0].Kind))
                throw new UnauthorizedAccessException("存在越权或无效的资料，整次任务已取消。");
            Source entry = matches[0];
            selected.Add(new(entry.Id, entry.Kind, entry.Text));
        }
        return writer.Compose(selected);
    }
}
