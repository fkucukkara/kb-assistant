using KBAssistant.Core.Models;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.VectorData;

using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace KBAssistant.Core.Search;

/// <summary>Resolves the caller for the current request (ACL source).</summary>
public interface IUserContextProvider
{
    UserContext Current { get; }
}

public sealed class KbSearchService(
    QdrantClient qdrant,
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

        // Ranking goes straight to Qdrant: the SK connector's SearchAsync throws TypeLoadException against VectorData 10.10.
        var points = await qdrant.QueryAsync(
            _options.CollectionName,
            query: embedding.Vector.ToArray(),
            filter: BuildFilter(user, department),
            scoreThreshold: (float)_options.MinScore,
            limit: (ulong)(top ?? _options.DefaultTopK),
            payloadSelector: false,
            cancellationToken: cancellationToken);

        if (points.Count == 0)
        {
            return [];
        }

        var scores = points.ToDictionary(p => Guid.Parse(p.Id.Uuid), p => p.Score);
        var results = new List<KbSearchResult>();

        await foreach (var chunk in collection.GetAsync(scores.Keys, new RecordRetrievalOptions { IncludeVectors = false }, cancellationToken))
        {
            results.Add(new KbSearchResult(chunk, scores[chunk.Id]));
        }

        return results.OrderByDescending(r => r.Score).ToList();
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
    internal static Filter BuildFilter(UserContext user, string? department)
    {
        var filter = new Filter();
        filter.Must.Add(Conditions.Match(nameof(KbChunk.AllowedGroups), NormalizeGroups(user)));

        if (!string.IsNullOrWhiteSpace(department))
        {
            filter.Must.Add(Conditions.MatchKeyword(nameof(KbChunk.Department), department));
        }

        return filter;
    }

    private static string[] NormalizeGroups(UserContext user) =>
        user.Groups.Append(UserContext.Everyone)
            .Select(g => g.Trim().ToLowerInvariant())
            .Distinct()
            .ToArray();
}
