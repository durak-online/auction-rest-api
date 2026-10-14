using Auction.Domain.Abstractions;
using Auction.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Auction.Infrastructure.Workers;

public sealed class ExpiredLotsWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ExpiredLotsWorkerOptions> options) : BackgroundService
{
    private readonly IServiceScopeFactory scopeFactory = scopeFactory;
    private readonly IOptions<ExpiredLotsWorkerOptions> options = options;
    private readonly string ownerId = Environment.GetEnvironmentVariable("HOSTNAME")
                   ?? $"worker-{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanInterval = TimeSpan.FromSeconds(options.Value.ExpiredLotsScanIntervalSeconds);
        var leaseTtl = TimeSpan.FromSeconds(options.Value.LeaseTtlSeconds);
        var batchSize = options.Value.ExpiredLotsBatchSize;

        using var timer = new PeriodicTimer(scanInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessBatchAsync(batchSize, leaseTtl, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessBatchAsync(
        int batchSize, TimeSpan leaseTtl, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var lots = scope.ServiceProvider.GetRequiredService<ILotRepository>();

        var candidates = await lots.GetExpiredActiveAsync(batchSize, ct);

        if (candidates.Count == 0)
            return;

        foreach (var candidate in candidates)
        {
            if (ct.IsCancellationRequested) 
                break;

            var acquired = await lots.TryAcquireLeaseAsync(
                candidate.Id, ownerId, leaseTtl, ct);

            if (!acquired)
            {
                continue;
            }

            try
            {
                await lots.MarkFinishedAsync(
                    candidate.Id,
                    candidate.LeaderUserId,
                    candidate.CurrentPrice,
                    ownerId,
                    ct);

                // TODO: опубликовать LotFinished в RabbitMQ
            }
            finally
            {
                await lots.ReleaseLeaseAsync(candidate.Id, ownerId, ct);
            }
        }
    }
}