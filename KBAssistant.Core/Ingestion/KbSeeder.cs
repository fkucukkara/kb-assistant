using System.Text.Json;

using KBAssistant.Core.Models;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.VectorData;

namespace KBAssistant.Core.Ingestion;

public sealed record SeedResult(int Documents, int Upserted, int Skipped);

/// <summary>Chunks, embeds and upserts the sample documents; unchanged chunks are skipped via content hash.</summary>
public sealed class KbSeeder(
    VectorStoreCollection<Guid, KbChunk> collection,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    IOptions<KbOptions> options,
    ILogger<KbSeeder> logger)
{
    private readonly KbOptions _options = options.Value;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyList<KbDocument> LoadSampleDocuments()
    {
        using var stream = typeof(KbSeeder).Assembly.GetManifestResourceStream("documents.json")
            ?? throw new InvalidOperationException("Embedded resource documents.json not found.");

        return JsonSerializer.Deserialize<List<KbDocument>>(stream, JsonOptions)
            ?? throw new InvalidOperationException("documents.json is empty.");
    }

    public async Task<SeedResult> SeedAsync(IReadOnlyList<KbDocument> documents, CancellationToken cancellationToken = default)
    {
        await collection.EnsureCollectionExistsAsync(cancellationToken);

        int upserted = 0, skipped = 0;

        foreach (var document in documents)
        {
            var pending = new List<KbChunk>();
            var pieces = TextChunker.Chunk(document.Content, _options.ChunkSizeChars, _options.ChunkOverlapChars);

            for (var i = 0; i < pieces.Count; i++)
            {
                var chunk = ToChunk(document, i, pieces[i]);
                var existing = await collection.GetAsync(chunk.Id, new RecordRetrievalOptions { IncludeVectors = false }, cancellationToken);

                if (existing?.ContentHash == chunk.ContentHash)
                {
                    skipped++;
                    continue;
                }

                pending.Add(chunk);
            }

            if (pending.Count == 0)
            {
                continue;
            }

            var vectors = await embeddings.GenerateAsync(
                pending.Select(c => $"{c.Title}\n{c.Content}").ToList(),
                cancellationToken: cancellationToken);

            for (var i = 0; i < pending.Count; i++)
            {
                pending[i].Embedding = vectors[i].Vector;
            }

            await collection.UpsertAsync(pending, cancellationToken);
            upserted += pending.Count;
        }

        logger.LogInformation("Seed complete: {Documents} documents, {Upserted} chunks upserted, {Skipped} unchanged.",
            documents.Count, upserted, skipped);

        return new SeedResult(documents.Count, upserted, skipped);
    }

    private static KbChunk ToChunk(KbDocument document, int index, string text)
    {
        var groups = document.AllowedGroups.Select(g => g.Trim().ToLowerInvariant()).ToArray();

        // Metadata is part of the hash so ACL or title changes trigger a re-upsert.
        var hash = DeterministicIds.ContentHash(
            $"{document.Title}|{document.Department}|{document.SourceType}|{document.SourceUrl}|{document.UpdatedOn}|{string.Join(',', groups)}|{text}");

        return new KbChunk
        {
            Id = DeterministicIds.ForChunk(document.Id, index),
            DocumentId = document.Id,
            ChunkIndex = index,
            Title = document.Title,
            Department = document.Department,
            SourceType = document.SourceType,
            SourceUrl = document.SourceUrl,
            UpdatedOn = document.UpdatedOn,
            AllowedGroups = groups,
            ContentHash = hash,
            Content = text,
        };
    }
}
