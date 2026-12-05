using KBAssistant.Core.Ingestion;
using KBAssistant.Core.Models;
using KBAssistant.Core.Search;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.VectorData;

using Qdrant.Client;

using QdrantVectorStoreImpl = Microsoft.SemanticKernel.Connectors.Qdrant.QdrantVectorStore;

namespace KBAssistant.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the Qdrant collection, search and seeding. Requires a <see cref="QdrantClient"/> and an embedding generator.</summary>
    public static IServiceCollection AddKnowledgeBase(this IServiceCollection services)
    {
        services.AddOptions<KbOptions>().BindConfiguration(KbOptions.SectionName);

        services.AddSingleton(sp => new QdrantVectorStoreImpl(sp.GetRequiredService<QdrantClient>(), ownsClient: false));
        services.AddSingleton<VectorStoreCollection<Guid, KbChunk>>(sp => sp
            .GetRequiredService<QdrantVectorStoreImpl>()
            .GetCollection<Guid, KbChunk>(sp.GetRequiredService<IOptions<KbOptions>>().Value.CollectionName));

        services.AddSingleton<KbSearchService>();
        services.AddSingleton<KbSeeder>();
        services.AddHostedService<KbSeedingHostedService>();

        return services;
    }
}
