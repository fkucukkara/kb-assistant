namespace KBAssistant.Core.Models;

/// <summary>A source document as authored in the sample data set (stand-in for parsed PDF/Word/Excel/Confluence content).</summary>
public sealed record KbDocument(
    string Id,
    string Title,
    string Department,
    string SourceType,
    string SourceUrl,
    string UpdatedOn,
    string[] AllowedGroups,
    string Content);

/// <summary>Caller identity used for document-level access control.</summary>
public sealed record UserContext(string UserId, IReadOnlyList<string> Groups)
{
    public const string Everyone = "everyone";
}

public sealed record KbSearchResult(KbChunk Chunk, double Score);
