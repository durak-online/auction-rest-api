using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface IBidRepository
{
    Task CreateAsync(Bid bid, CancellationToken ct = default);
    Task UpdateStatusAsync(Guid bidId, BidStatus status, string? rejectReason, CancellationToken ct = default);
    Task<IReadOnlyList<Bid>> GetForLotAsync(Guid lotId, CancellationToken ct = default);
}
