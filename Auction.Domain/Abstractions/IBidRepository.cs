using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface IBidRepository
{
    Task CreateAsync(Bid bid, CancellationToken ct);
    Task UpdateStatusAsync(Guid bidId, BidStatus status, CancellationToken ct);
    Task<IReadOnlyList<Bid>> GetForLotAsync(Guid lotId, CancellationToken ct);
}
