using System.Collections.Concurrent;
using Auction.Domain.Abstractions;
using Auction.Domain.Models;

namespace Auction.Infrastructure;

public sealed class InMemoryBidRepository : IBidRepository
{
    private readonly ConcurrentDictionary<Guid, Bid> bids = new();

    public Task CreateAsync(Bid bid, CancellationToken ct)
    {
        bids.TryAdd(bid.Id, bid);
        return Task.CompletedTask;
    }

    public Task UpdateStatusAsync(Guid bidId, BidStatus status, CancellationToken ct)
    {
        if (!bids.TryGetValue(bidId, out var bid))
            throw new InvalidOperationException($"Bid {bidId} does not exists");

        bid.Status = status;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Bid>> GetForLotAsync(Guid lotId, CancellationToken ct)
    {
        var result = bids.Values
            .Where(b => b.LotId == lotId)
            .OrderByDescending(b => b.PlacedAt)
            .ToList();
        return Task.FromResult<IReadOnlyList<Bid>>(result);
    }
}