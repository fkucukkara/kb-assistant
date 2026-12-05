var builder = DistributedApplication.CreateBuilder(args);

var foundryEndpoint = builder.AddParameter("foundry-project-endpoint");
var chatDeployment = builder.AddParameter("foundry-chat-deployment", "gpt-5-mini");
var embeddingDeployment = builder.AddParameter("foundry-embedding-deployment", "text-embedding-3-small");
// Simulated caller identity for DevUI (no auth in the PoC); change to e.g. "hr,finance" to test ACL filtering.
var callerGroups = builder.AddParameter("kb-caller-groups", "everyone,engineering");

var qdrant = builder.AddQdrant("qdrant")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

var agents = builder.AddDotnetProject("kb-agents", "../KBAssistant.Agents/KBAssistant.Agents.csproj")
    .WithReference(qdrant)
    .WaitFor(qdrant)
    .WithEnvironment("Foundry__ProjectEndpoint", foundryEndpoint)
    .WithEnvironment("Foundry__ChatDeployment", chatDeployment)
    .WithEnvironment("Foundry__EmbeddingDeployment", embeddingDeployment)
    .WithEnvironment("Kb__DefaultGroups", callerGroups)
    .WithHttpHealthCheck("/health");

// Agent names must match AddAIAgent registrations in KBAssistant.Agents.
builder.AddDevUI("devui")
    .WithAgentService(agents, agents: [new("kb-rag"), new("kb-agentic-rag")])
    .WaitFor(agents);

builder.Build().Run();
