using Auction.Contracts;
using Auction.Contracts.Events;
using Auction.Domain.Abstractions;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using MassTransit;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using Auction.Domain.Models;
using Auction.Observability;
using Microsoft.EntityFrameworkCore;
using Serilog.Context;

namespace Auction.Worker;

public sealed class ExpiredLotsProcessor(
    ILotRepository lots,
    IOptions<ExpiredLotsWorkerOptions> options,
    ILogger<ExpiredLotsProcessor> logger,
    IWalletRepository wallets,
    AuctionDbContext db,
    IPublishEndpoint publishEndpoint)
{
    private readonly ILotRepository lots = lots;
    private readonly ExpiredLotsWorkerOptions options = options.Value;
    private readonly ILogger<ExpiredLotsProcessor> logger = logger;
    private readonly IWalletRepository wallets = wallets;
    private readonly AuctionDbContext db = db;
    private readonly IPublishEndpoint publishEndpoint = publishEndpoint;

    /// <summary>
    /// Обрабатывает один батч истёкших лотов. Возвращает количество успешно завершённых.
    /// </summary>
    public async Task<int> ProcessBatchAsync(string owner, CancellationToken ct)
    {
        var leaseTtl = TimeSpan.FromSeconds(options.LeaseTtlSeconds);
        var batchSize = options.ExpiredLotsBatchSize;

        var candidates = await lots.GetExpiredActiveAsync(batchSize, ct);
        AuctionTelemetry.SetPendingExpiredLots(candidates.Count);

        var activeCount = await db.Lots.CountAsync(l => l.Status == LotStatus.Active, ct);
        AuctionTelemetry.SetActiveLots(activeCount); 
        
        if (candidates.Count == 0)
            return 0;

        var finished = 0;

        foreach (var candidate in candidates)
        {
            if (ct.IsCancellationRequested)
                break;
            
            var sw = Stopwatch.StartNew();
            var lotCorrelationId = candidate.Id.ToString("N");
            
            using var activity = AuctionTelemetry.ActivitySource.StartActivity("ProcessExpiredLot", ActivityKind.Internal);
            activity?.SetTag("lot.id", candidate.Id.ToString());
            activity?.SetTag("worker.owner", owner);
            activity?.SetBaggage("correlation_id", lotCorrelationId);

            using var _ = Serilog.Context.LogContext.PushProperty("CorrelationId", lotCorrelationId);

            var acquired = await lots.TryAcquireLeaseAsync(candidate.Id, owner, leaseTtl, ct);
            if (!acquired)
            {
                activity?.SetTag("lease.acquired", false);
                continue;
            }

            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);

                var isFinished = await lots.MarkFinishedAsync(
                    candidate.Id,
                    candidate.LeaderUserId,
                    candidate.CurrentPrice,
                    owner,
                    ct);

                if (!isFinished)
                {
                    logger.LogWarning(
                        "Lot {LotId} could not be finished: lease lost or taken by another worker",
                        candidate.Id);
                    continue;
                }

                if (candidate.LeaderUserId.HasValue)
                {
                    await wallets.CommitReservedAsync(candidate.LeaderUserId.Value, candidate.CurrentPrice, ct);
                    await wallets.DepositAsync(candidate.CreatorUserId, candidate.CurrentPrice, ct);

                    var buyerWallet = await wallets.GetByUserIdAsync(candidate.LeaderUserId.Value, ct);
                    var sellerWallet = await wallets.GetByUserIdAsync(candidate.CreatorUserId, ct);

                    if (buyerWallet != null)
                    {
                        await publishEndpoint.Publish(new WalletBalanceChangedEvent
                        {
                            UserId = buyerWallet.UserId,
                            AvailableBalance = buyerWallet.AvailableBalance,
                            ReservedBalance = buyerWallet.ReservedBalance,
                            UpdatedAt = DateTimeOffset.UtcNow
                        }, ct);
                    }

                    if (sellerWallet != null)
                    {
                        await publishEndpoint.Publish(new WalletBalanceChangedEvent
                        {
                            UserId = sellerWallet.UserId,
                            AvailableBalance = sellerWallet.AvailableBalance,
                            ReservedBalance = sellerWallet.ReservedBalance,
                            UpdatedAt = DateTimeOffset.UtcNow
                        }, ct);
                    }

                    logger.LogInformation(
                        "Funds committed for lot {LotId}. Winner={WinnerId}, Amount={Price}",
                        candidate.Id, candidate.LeaderUserId, candidate.CurrentPrice);
                }

                await publishEndpoint.Publish(new LotFinishedEvent
                {
                    LotId = candidate.Id,
                    WinnerId = candidate.LeaderUserId,
                    WinnerUsername = candidate.LeaderUser?.Username,
                    FinalPrice = candidate.CurrentPrice,
                    FinishedAt = DateTimeOffset.UtcNow
                }, ct);
                
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                sw.Stop();
                AuctionTelemetry.LotFinishDurationSeconds.Record(sw.Elapsed.TotalSeconds);
                AuctionTelemetry.LotsFinishedTotal.Add(1,
                    new KeyValuePair<string, object?>("has_winner", candidate.LeaderUserId.HasValue));

                finished++;
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                logger.LogError(ex, "Failed to finish lot {LotId}", candidate.Id);
            }
            finally
            {
                await lots.ReleaseLeaseAsync(candidate.Id, owner, ct);
            }
        }
        
        AuctionTelemetry.SetPendingExpiredLots(Math.Max(0, candidates.Count - finished));
        return finished;
    }
}