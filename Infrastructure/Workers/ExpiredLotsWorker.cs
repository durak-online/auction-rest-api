using Auction.Domain.Abstractions;
using Auction.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Auction.Infrastructure.Workers;

public sealed class ExpiredLotsWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ExpiredLotsWorkerOptions> options,
    ILogger<ExpiredLotsWorker> logger) : BackgroundService
{
    private readonly IServiceScopeFactory scopeFactory = scopeFactory;
    private readonly IOptions<ExpiredLotsWorkerOptions> options = options;
    private readonly ILogger<ExpiredLotsWorker> logger = logger;
    private readonly string ownerId = Environment.GetEnvironmentVariable("HOSTNAME")
                   ?? $"worker-{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanInterval = TimeSpan.FromSeconds(options.Value.ExpiredLotsScanIntervalSeconds);
        var leaseTtl = TimeSpan.FromSeconds(options.Value.LeaseTtlSeconds);
        var batchSize = options.Value.ExpiredLotsBatchSize;

        logger.LogInformation(
            "ExpiredLotsWorker started. Owner={Owner}, ScanInterval={Scan}, LeaseTtl={Ttl}",
            ownerId, scanInterval, leaseTtl);

        using var timer = new PeriodicTimer(scanInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var processor = scope.ServiceProvider.GetRequiredService<ExpiredLotsProcessor>();
                    await processor.ProcessBatchAsync(ownerId, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to process expired lots");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("ExpiredLotsWorker stopping");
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
                logger.LogDebug(
                    "Lot {LotId} is leased by another worker, skipping", candidate.Id);
                continue;
            }

            try
            {
                var finished = await lots.MarkFinishedAsync(
                    candidate.Id,
                    candidate.LeaderUserId,
                    candidate.CurrentPrice,
                    ownerId,
                    ct);

                if (!finished)
                {
                    logger.LogWarning(
                        "Lot {LotId} could not be finished: lease lost or taken by another worker",
                        candidate.Id);
                    continue;
                }

                // TODO: опубликовать LotFinished в RabbitMQ
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to finish lot {LotId}", candidate.Id);
            }
            finally
            {
                await lots.ReleaseLeaseAsync(candidate.Id, ownerId, ct);
            }
        }
    }
}