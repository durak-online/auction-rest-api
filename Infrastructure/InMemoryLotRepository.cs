using System.Collections.Concurrent;
using Auction.Domain.Abstractions;
using Auction.Domain.Models;

namespace Auction.Infrastructure;

public sealed class InMemoryLotRepository(IClock clock) : ILotRepository
{
    private readonly ConcurrentDictionary<Guid, Lot> lots = new();
    private readonly IClock clock = clock;

    public Task<Lot?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        lots.TryGetValue(id, out var lot);
        return Task.FromResult(lot);
    }

    public Task CreateAsync(Lot lot, CancellationToken ct)
    {
        if (!lots.TryAdd(lot.Id, lot))
            throw new InvalidOperationException($"Lot {lot.Id} already exists");
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Lot>> GetExpiredActiveAsync(int limit, CancellationToken ct)
    {
        var result = new List<Lot>();
        var now = clock.UtcNow;
        foreach (var lot in lots.Values)
        {
            if (result.Count >= limit)
                break;

            lock (lot)
            {
                if (lot.LeaseUntil is not null && lot.LeaseUntil > now
                    || lot.Status != LotStatus.Active
                    || lot.EndsAt > now)
                    continue;

                result.Add(lot);
            }
        }

        return Task.FromResult((IReadOnlyList<Lot>)result);
    }

    public Task<bool> MarkFinishedAsync(Guid lotId, Guid? winnerId, decimal finalPrice, string owner, CancellationToken ct)
    {
        if (!lots.TryGetValue(lotId, out var lot))
            throw new InvalidOperationException($"Lot {lotId} does not exists");

        var now = clock.UtcNow;
        lock (lot)
        {
            if (lot.LeaseOwner != owner
                || lot.LeaseUntil is null
                || lot.LeaseUntil <= now)
                return Task.FromResult(false);

            lot.Status = LotStatus.Finished;
            lot.CurrentPrice = finalPrice;
            lot.LeaderUserId = winnerId;

            lot.LeaseOwner = null;
            lot.LeaseUntil = null;
        }

        return Task.FromResult(true);
    }

    public Task<bool> TryAcquireLeaseAsync(Guid lotId, string owner, TimeSpan ttl, CancellationToken ct)
    {
        if (!lots.TryGetValue(lotId, out var lot))
            return Task.FromResult(false);

        var now = clock.UtcNow;

        lock (lot)
        {
            if (lot.LeaseUntil is null || lot.LeaseUntil <= now)
            {
                lot.LeaseOwner = owner;
                lot.LeaseUntil = now.Add(ttl);
                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }
    }

    public Task ReleaseLeaseAsync(Guid lotId, string owner, CancellationToken ct)
    {
        if (!lots.TryGetValue(lotId, out var lot))
            return Task.CompletedTask;

        lock (lot)
        {
            if (lot.LeaseOwner == owner)
            {
                lot.LeaseOwner = null;
                lot.LeaseUntil = null;
            }
        }

        return Task.CompletedTask;
    }

    public Task<BidAttemptResult> TryPlaceBidAsync(Guid lotId, Guid bidId, Guid userId, decimal newAmount, CancellationToken ct)
    {
        if (!lots.TryGetValue(lotId, out var lot))
            return Task.FromResult(BidAttemptResult.Reject(0m));

        var now = clock.UtcNow;
        lock (lot)
        {
            if (lot.Status != LotStatus.Active
                || lot.EndsAt <= now
                || newAmount <= lot.CurrentPrice)
                return Task.FromResult(BidAttemptResult.Reject(lot.CurrentPrice));

            lot.CurrentPrice = newAmount;
            lot.LeaderUserId = userId;
            lot.LastUpdated = now;

            return Task.FromResult(BidAttemptResult.Success(lot.CurrentPrice));
        }
    }

    public Task<IReadOnlyList<Lot>> GetAllAsync(CancellationToken ct)
    {
        var result = lots.Values
            .OrderByDescending(l => l.CreatedAt)
            .ToList();
        return Task.FromResult<IReadOnlyList<Lot>>(result);
    }

    public Task<IReadOnlyList<Lot>> GetWonLotsAsync(Guid userId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}