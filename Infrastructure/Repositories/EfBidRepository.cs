using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Auction.Infrastructure.Repositories;

public sealed class EfBidRepository(AuctionDbContext db) : IBidRepository
{
    public async Task CreateAsync(Bid bid, CancellationToken ct)
    {
        db.Bids.Add(bid);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateStatusAsync(Guid bidId, BidStatus status, CancellationToken ct)
    {
        var bid = await db.Bids.FindAsync([bidId], ct);
        if (bid != null)
        {
            bid.Status = status;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<IReadOnlyList<Bid>> GetForLotAsync(Guid lotId, CancellationToken ct) =>
        await db.Bids
            .Include(b => b.User) 
            .Where(b => b.LotId == lotId)
            .OrderByDescending(b => b.PlacedAt)
            .ToListAsync(ct);
}