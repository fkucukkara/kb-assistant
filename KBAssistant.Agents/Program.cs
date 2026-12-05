using Azure.AI.Projects;
using Azure.Identity;

using KBAssistant.Agents;
using KBAssistant.Core;
using KBAssistant.Core.Search;

using Microsoft.Agents.AI.DevUI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddQdrantClient("qdrant");

var projectEndpoint = builder.Configuration["Foundry:ProjectEndpoint"]
    ?? throw new InvalidOperationException("Foundry:ProjectEndpoint is not configured.");
var chatDeployment = builder.Configuration["Foundry:ChatDeployment"] ?? "gpt-5-mini";
var embeddingDeployment = builder.Configuration["Foundry:EmbeddingDeployment"] ?? "text-embedding-3-large";

// DefaultAzureCredential is fine for local dev; pin ManagedIdentityCredential when deployed.
// Foundry:TenantId must be the tenant that owns the Foundry resource, otherwise the token is rejected (HTTP 400).
var tenantId = builder.Configuration["Foundry:TenantId"];
var projectClient = new AIProjectClient(new Uri(projectEndpoint), new DefaultAzureCredential(new DefaultAzureCredentialOptions
{
    TenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId,
}));

builder.Services.AddSingleton<IChatClient>(_ => projectClient
    .GetProjectOpenAIClient()
    .GetProjectResponsesClient()
    .AsIChatClient(chatDeployment));

builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ => projectClient
    .GetProjectOpenAIClient()
    .GetEmbeddingClient(embeddingDeployment)
    .AsIEmbeddingGenerator());

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IUserContextProvider, HeaderUserContextProvider>();
builder.Services.AddKnowledgeBase();

builder.AddAIAgent(KbAgentFactory.RagAgentName, KbAgentFactory.CreateRagAgent);
builder.AddAIAgent(KbAgentFactory.AgenticRagAgentName, KbAgentFactory.CreateAgenticRagAgent);

builder.Services.AddOpenAIResponses();
builder.Services.AddOpenAIConversations();
builder.AddDevUI();

var app = builder.Build();

app.MapOpenAIResponses();
app.MapOpenAIConversations();
app.MapDevUI();
app.MapDefaultEndpoints();

app.MapGet("/", () => "KB Assistant agents are running. Open DevUI from the Aspire dashboard.");

// Retrieval-only endpoint for debugging ranking and ACL without calling the LLM.
app.MapGet("/api/search", async (string q, string? department, KbSearchService search, IUserContextProvider users, CancellationToken ct) =>
{
    var user = users.Current;
    var hits = await search.SearchAsync(q, user, department, cancellationToken: ct);
    return Results.Ok(new
    {
        user = user.UserId,
        groups = user.Groups,
        results = hits.Select(h => new
        {
            h.Score,
            h.Chunk.DocumentId,
            h.Chunk.ChunkIndex,
            h.Chunk.Title,
            h.Chunk.Department,
            h.Chunk.SourceType,
            h.Chunk.SourceUrl,
            h.Chunk.AllowedGroups,
            Preview = h.Chunk.Content.Length > 200 ? h.Chunk.Content[..200] + "..." : h.Chunk.Content,
        }),
    });
});

app.Run();
