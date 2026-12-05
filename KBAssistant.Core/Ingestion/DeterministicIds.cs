using System.Security.Cryptography;
using System.Text;

namespace KBAssistant.Core.Ingestion;

public static class DeterministicIds
{
    // Stable across runs so re-seeding upserts the same point instead of duplicating it.
    public static Guid ForChunk(string documentId, int chunkIndex)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{documentId}#{chunkIndex}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    public static string ContentHash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
