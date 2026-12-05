# KB Assistant

Production-style RAG proof of concept for an enterprise knowledge base (HR, IT, Finance, Legal, Engineering), built with Microsoft Agent Framework, .NET Aspire, Microsoft Foundry and Qdrant. Two agents run side by side so you can compare plain RAG with agentic RAG in DevUI.

Document parsers (PDF, Word, Excel, Confluence) are intentionally out of scope. The index is fed from [sample documents](KBAssistant.Core/SampleData/documents.json) that mimic parsed output.

## Architecture

```mermaid
flowchart LR
    DevUI[DevUI] --> Agents
    subgraph Agents[KBAssistant.Agents]
        RAG[kb-rag<br/>retrieve before every call]
        AG[kb-agentic-rag<br/>search / read_document tools]
    end
    RAG --> Search[KbSearchService<br/>ACL + department filter]
    AG --> Search
    Search --> Qdrant[(Qdrant container)]
    Seeder[Startup seeder<br/>chunk, embed, upsert] --> Qdrant
    Agents -->|chat + embeddings| Foundry[Foundry project]
```

| Project | Purpose |
| --- | --- |
| `KBAssistant.AppHost` | Aspire orchestration: Qdrant container, agents service, DevUI |
| `KBAssistant.Agents` | Hosts both agents (OpenAI Responses endpoints) and a retrieval debug endpoint |
| `KBAssistant.Core` | Chunking, seeding, Qdrant store, ACL-aware search |
| `KBAssistant.ServiceDefaults` | Telemetry, health checks, resilience |

### The two agents

- **`kb-rag`**: a `TextSearchProvider` runs a vector search before every model call and injects the top chunks. One retrieval, one answer, with citations.
- **`kb-agentic-rag`**: the model decides how to research. It calls `search_knowledge_base` (query rewrite, optional department filter, retries) and `read_document` (full text of a hit) before answering.

### Retrieval features

- Paragraph-aware chunking with overlap; every chunk keeps its document id, title, department, source type, link and update date for citations.
- Document-level access control: allowed groups are stored per chunk and applied as a filter inside the Qdrant query, never after retrieval.
- Idempotent seeding: deterministic chunk ids plus a content hash, so restarts only embed new or changed chunks.

## Prerequisites

- [.NET SDK 11](https://dotnet.microsoft.com/download) and the [Aspire CLI](https://get.aspire.dev) 17+
- Docker (for the Qdrant container)
- A Microsoft Foundry project with a chat deployment (default `gpt-5-mini`) and an embedding deployment (`text-embedding-3-large`, 3072 dimensions)
- `az login` with the **Azure AI User** role on the Foundry project (authentication uses `DefaultAzureCredential`)

## Run

```powershell
dotnet user-secrets set "Parameters:foundry-project-endpoint" "https://<account>.services.ai.azure.com/api/projects/<project>" --project KBAssistant.AppHost
aspire run
```

Open the Aspire dashboard, start **DevUI**, and pick `kb-rag` or `kb-agentic-rag`. The first start embeds the sample documents; later starts skip unchanged chunks.

Optional AppHost parameters: `foundry-chat-deployment`, `foundry-embedding-deployment`, `kb-caller-groups`.

## Try it

| Question | What to look for |
| --- | --- |
| How many weeks of parental leave do I get, and can I return part time? | Single document, cited |
| I need to buy a 40,000 EUR analytics tool. Who must approve it and what security steps apply? | Agentic agent combines Procurement and IT software policies |
| Which license types can I use in a customer-facing service? | Open source policy, GPL/AGPL caveat |
| What is the L5 salary band? | Not found for the default caller (`everyone,engineering`) |

To test access control, set `Parameters:kb-caller-groups` to `hr` (or `legal`, `finance`, `executives`) and restart; the salary and restricted documents then become visible.

Without the LLM, inspect retrieval and ACL directly (find the `kb-agents` URL in the dashboard):

```powershell
curl "<kb-agents-url>/api/search?q=salary band L5" -H "X-KB-Groups: hr"
```

## Configuration

Settings live under `Kb` in [appsettings.json](KBAssistant.Agents/appsettings.json): collection name, chunk size and overlap, top-k, minimum score, seeding on startup and default caller groups.

## Limits of this PoC

- Identity is simulated (`X-KB-Groups` header or configured default); wire Entra ID claims in the `IUserContextProvider` for real use.
- Dense vector search only; hybrid search and reranking are the next retrieval upgrades.
- Re-seeding does not delete chunks of documents that were removed or shortened.
- DevUI is a development tool and is not meant to be exposed in production.

## License

[MIT](LICENSE)
