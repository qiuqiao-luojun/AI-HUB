namespace Hub.Connectors;

// Resolve a single record after permission checks. No implicit directory scans.
public interface ISourceReader
{
    Task<Core.Source> ReadAsync(string projectId, string sourceId, CancellationToken cancellation);
}
