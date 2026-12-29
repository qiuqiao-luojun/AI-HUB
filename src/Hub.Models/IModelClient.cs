namespace Hub.Models;

// Only send reviewed excerpts. Credentials belong to the transport implementation.
public interface IModelClient
{
    IAsyncEnumerable<string> StreamDraftAsync(
        string modelId, IReadOnlyList<Core.Excerpt> excerpts, CancellationToken cancellation);
}
