namespace Hub.Agents;

// The selected model is independent of the agent. Adapters get only approved inputs.
public sealed record AgentProfile(string AgentId, string ModelId, string Role);
public interface IAgent
{
    Task<string> DraftAsync(AgentProfile agent, IReadOnlyList<Core.Excerpt> excerpts,
        CancellationToken cancellation);
}
