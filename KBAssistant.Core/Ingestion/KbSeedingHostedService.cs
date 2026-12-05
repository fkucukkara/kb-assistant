using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace KBAssistant.Core.Ingestion;

/// <summary>Seeds before the host starts accepting requests so the first query never hits an empty index.</summary>
public sealed class KbSeedingHostedService(KbSeeder seeder, IOptions<KbOptions> options) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (options.Value.SeedOnStartup)
        {
            await seeder.SeedAsync(KbSeeder.LoadSampleDocuments(), cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
