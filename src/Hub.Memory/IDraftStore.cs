namespace Hub.Memory;

public sealed record Draft(string OwnerId, string ProjectId, string Text, DateTimeOffset Created);
public interface IDraftStore
{
    Task SaveAsync(Draft draft, CancellationToken cancellation);
}
