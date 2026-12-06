using Auction.Infrastructure.Options;
using Auction.Worker.Services;
using Microsoft.Extensions.Options;

namespace Auction.Worker;

public sealed class ExpiredLotsWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ExpiredLotsWorkerOptions> options,
    ILogger<ExpiredLotsWorker> logger) : BackgroundService
{
    private readonly IServiceScopeFactory scopeFactory = scopeFactory;
    private readonly IOptions<ExpiredLotsWorkerOptions> options = options;
    private readonly ILogger<ExpiredLotsWorker> logger = logger;
    private readonly string ownerId = $"worker-{Guid.NewGuid():N}";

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
                    await using var scope = scopeFactory.CreateAsyncScope();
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
}