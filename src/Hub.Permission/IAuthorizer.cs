namespace Hub.Permission;

public enum ActionKind { Read, SendToModel, SaveDraft, Export }
public sealed record Request(string UserId, string ProjectId, string GrantId, ActionKind Action,
    string TargetId, string ContentVersion);

// Implementations must resolve the current policy and user at the time of use.
// No provider is registered in the scaffold. An absent decision must block the action.
public interface IAuthorizer
{
    ValueTask<bool> AllowsAsync(Request request, CancellationToken cancellation);
}
