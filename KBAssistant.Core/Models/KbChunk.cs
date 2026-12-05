using Microsoft.Extensions.VectorData;

namespace KBAssistant.Core.Models;

/// <summary>A searchable chunk of a knowledge-base document as stored in Qdrant.</summary>
public sealed record KbChunk
{
    // Must match the embedding deployment (text-embedding-3-large = 3072).
    public const int VectorDimensions = 3072;

    [VectorStoreKey]
    public Guid Id { get; set; }

    [VectorStoreData(IsIndexed = true)]
    public string DocumentId { get; set; } = string.Empty;

    [VectorStoreData]
    public int ChunkIndex { get; set; }

    [VectorStoreData]
    public string Title { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true)]
    public string Department { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true)]
    public string SourceType { get; set; } = string.Empty;

    [VectorStoreData]
    public string SourceUrl { get; set; } = string.Empty;

    [VectorStoreData]
    public string UpdatedOn { get; set; } = string.Empty;

    // Groups allowed to read this chunk; "everyone" marks public-to-employees content.
    [VectorStoreData(IsIndexed = true)]
    public string[] AllowedGroups { get; set; } = [];

    [VectorStoreData]
    public string ContentHash { get; set; } = string.Empty;

    [VectorStoreData]
    public string Content { get; set; } = string.Empty;

    [VectorStoreVector(VectorDimensions, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public ReadOnlyMemory<float> Embedding { get; set; }
}
