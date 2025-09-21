namespace Search.Core;

public record SearchHit(string DocumentId, string Title, double Score, string? Snippet);

public interface ISearchLogic
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int topK = 10, CancellationToken ct = default);
}
