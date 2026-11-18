using Auction.Contracts;
using Auction.Contracts.Events;
using Auction.Domain.Abstractions;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using MassTransit;
using Microsoft.Extensions.Options;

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

        if (candidates.Count == 0)
            return 0;

        var finished = 0;

        foreach (var candidate in candidates)
        {
            if (ct.IsCancellationRequested)
                break;

            var acquired = await lots.TryAcquireLeaseAsync(candidate.Id, owner, leaseTtl, ct);
            if (!acquired)
            {
                logger.LogDebug(
                    "Lot {LotId} is leased by another worker, skipping", candidate.Id);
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
                    await wallets.CommitReservedAsync(
                        candidate.LeaderUserId.Value,
                        candidate.CurrentPrice,
                        ct);

                    await wallets.DepositAsync(
                        candidate.CreatorUserId,
                        candidate.CurrentPrice,
                        ct
                        );

                    logger.LogInformation(
                        "Funds committed for lot {LotId}. Winner={WinnerId}, Amount={Price}",
                        candidate.Id, candidate.LeaderUserId, candidate.CurrentPrice);
                }

                await transaction.CommitAsync(ct);

                await publishEndpoint.Publish(new LotFinishedEvent
                {
                    LotId = candidate.Id,
                    CreatorId = candidate.CreatorUserId,
                    WinnerId = candidate.LeaderUserId,
                    FinalPrice = candidate.CurrentPrice,
                    FinishedAt = DateTimeOffset.UtcNow
                }, ct);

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
                }

                logger.LogInformation(
                    "Lot {LotId} finished. Winner={WinnerId}, Price={Price}",
                    candidate.Id, candidate.LeaderUserId, candidate.CurrentPrice);

                finished++;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to finish lot {LotId}", candidate.Id);
            }
            finally
            {
                await lots.ReleaseLeaseAsync(candidate.Id, owner, ct);
            }
        }

        return finished;
    }
}