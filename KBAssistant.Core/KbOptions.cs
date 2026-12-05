namespace KBAssistant.Core;

public sealed class KbOptions
{
    public const string SectionName = "Kb";

    public string CollectionName { get; set; } = "kb_chunks";

    public int ChunkSizeChars { get; set; } = 900;

    public int ChunkOverlapChars { get; set; } = 150;

    public int DefaultTopK { get; set; } = 5;

    // Cosine similarity floor; weaker matches are dropped so the model is not fed noise.
    public double MinScore { get; set; } = 0.25;

    public bool SeedOnStartup { get; set; } = true;

    // Groups assumed for callers that send no X-KB-Groups header (comma separated).
    public string DefaultGroups { get; set; } = "everyone,engineering";

    public string DefaultUserId { get; set; } = "demo.user@contoso.com";
}
