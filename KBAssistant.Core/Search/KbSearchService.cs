using System.Linq.Expressions;
using KBAssistant.Core.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.VectorData;

namespace KBAssistant.Core.Search;

/// <summary>Resolves the caller for the current request (ACL source).</summary>
public interface IUserContextProvider
{
    UserContext Current { get; }
}

public sealed class KbSearchService(
    VectorStoreCollection<Guid, KbChunk> collection,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IOptions<KbOptions> options)
{
    private readonly KbOptions _options = options.Value;

    public async Task<IReadOnlyList<KbSearchResult>> SearchAsync(
        string query,
        UserContext user,
        string? department = null,
        int? top = null,
        CancellationToken cancellationToken = default)
    {
        var embedding = await embeddings.GenerateAsync(query, cancellationToken: cancellationToken);

        var searchOptions = new VectorSearchOptions<KbChunk> { Filter = BuildFilter(user, department) };
        var results = new List<KbSearchResult>();

        await foreach (var hit in collection.SearchAsync(embedding.Vector, top ?? _options.DefaultTopK, searchOptions, cancellationToken))
        {
            if (hit.Score is { } score && score < _options.MinScore)
            {
                continue;
            }

            results.Add(new KbSearchResult(hit.Record, hit.Score ?? 0));
        }

        return results;
    }

    /// <summary>Returns all chunks of a document in order, or empty if missing or not visible to the caller.</summary>
    public async Task<IReadOnlyList<KbChunk>> GetDocumentAsync(
        string documentId,
        UserContext user,
        CancellationToken cancellationToken = default)
    {
        var groups = NormalizeGroups(user);
        var chunks = new List<KbChunk>();

        await foreach (var chunk in collection.GetAsync(
            c => c.DocumentId == documentId && c.AllowedGroups.Any(g => groups.Contains(g)),
            top: 100,
            cancellationToken: cancellationToken))
        {
            chunks.Add(chunk);
        }

        return chunks.OrderBy(c => c.ChunkIndex).ToList();
    }

    // ACL is always enforced inside the vector query, never by post-filtering.
    internal static Expression<Func<KbChunk, bool>> BuildFilter(UserContext user, string? department)
    {
        var groups = NormalizeGroups(user);

        if (string.IsNullOrWhiteSpace(department))
        {
            return c => c.AllowedGroups.Any(g => groups.Contains(g));
        }

        return c => c.Department == department && c.AllowedGroups.Any(g => groups.Contains(g));
    }

    private static string[] NormalizeGroups(UserContext user) =>
        user.Groups.Append(UserContext.Everyone)
            .Select(g => g.Trim().ToLowerInvariant())
            .Distinct()
            .ToArray();
}
