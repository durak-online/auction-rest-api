using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Auction.Infrastructure.Repositories;

public sealed class EfLotRepository(AuctionDbContext db, IClock clock, ILogger<EfLotRepository> logger) : ILotRepository
{
    public async Task<Lot?> GetByIdAsync(Guid id, CancellationToken ct) =>
        await db.Lots
            .Include(l => l.LeaderUser)
            .Include(l => l.CreatorUser)
            .FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task CreateAsync(Lot lot, CancellationToken ct)
    {
        db.Lots.Add(lot);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Lot>> GetExpiredActiveAsync(int limit, CancellationToken ct)
    {
        var now = clock.UtcNow;
        return await db.Lots
            .Include(l => l.LeaderUser)
            .Where(l => l.Status == LotStatus.Active
                     && l.EndsAt <= now
                     && l.Attempts < 10 //после 10 бросаем, битый
                     && (l.LeaseUntil == null || l.LeaseUntil <= now))
            .OrderBy(l => l.EndsAt)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<BidAttemptResult> TryPlaceBidAsync(Guid lotId, Guid bidId, Guid userId, decimal newAmount, CancellationToken ct)
    {
        var lot = await db.Lots.FindAsync([lotId], ct);
        if (lot is null) return BidAttemptResult.Reject(0);

        var now = clock.UtcNow;

        if (lot.Status != LotStatus.Active || lot.EndsAt <= now || newAmount <= lot.CurrentPrice)
            return BidAttemptResult.Reject(lot.CurrentPrice);

        lot.CurrentPrice = newAmount;
        lot.LeaderUserId = userId;
        lot.LastUpdated = now;

        try
        {
            await db.SaveChangesAsync(ct);
            return BidAttemptResult.Success(lot.CurrentPrice);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Кто-то другой успел поставить ставку раньше
            logger.LogWarning("Concurrency conflict placing bid for Lot {LotId}", lotId);
            return BidAttemptResult.Reject(lot.CurrentPrice);
        }
    }

    public async Task<bool> TryAcquireLeaseAsync(Guid lotId, string owner, TimeSpan ttl, CancellationToken ct)
    {
        var lot = await db.Lots.FindAsync([lotId], ct);
        if (lot is null) return false;

        var now = clock.UtcNow;
        if (lot.LeaseUntil != null && lot.LeaseUntil > now) return false;

        lot.LeaseOwner = owner;
        lot.LeaseUntil = now.Add(ttl);
        lot.Attempts++;
        lot.LastUpdated = now;
        
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false; // Другой worker перехватил Lease
        }
    }

    public async Task ReleaseLeaseAsync(Guid lotId, string owner, CancellationToken ct)
    {
        var lot = await db.Lots.FindAsync([lotId], ct);
        if (lot != null && lot.LeaseOwner == owner)
        {
            lot.LeaseOwner = null;
            lot.LeaseUntil = null;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> MarkFinishedAsync(Guid lotId, Guid? winnerId, decimal finalPrice, string owner, CancellationToken ct)
    {
        var lot = await db.Lots.FindAsync([lotId], ct);
        if (lot is null) return false;

        var now = clock.UtcNow;
        if (lot.LeaseOwner != owner || lot.LeaseUntil == null || lot.LeaseUntil <= now) return false;

        lot.Status = LotStatus.Finished;
        lot.CurrentPrice = finalPrice;
        lot.LeaderUserId = winnerId;
        lot.LeaseOwner = null;
        lot.LeaseUntil = null;
        lot.LastUpdated = now;

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<(IReadOnlyList<Lot> items, int totalCount)> GetActiveLotsAsync(int page, int pageSize, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var query = db.Lots
            .Include(l => l.CreatorUser)
            .Include(l => l.LeaderUser)
            .Where(l => l.Status == LotStatus.Active
                     && l.EndsAt > now);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.EndsAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<Lot> items, int totalCount)> GetFinishedLotsAsync(int page, int pageSize, CancellationToken ct)
    {
        var query = db.Lots
            .Include(l => l.CreatorUser)
            .Include(l => l.LeaderUser)
            .Where(l => l.Status == LotStatus.Finished);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.EndsAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Lot>> GetWonLotsAsync(Guid userId, CancellationToken ct) =>
        await db.Lots
            .Include(l => l.LeaderUser)
            .Include(l => l.CreatorUser)
            .Where(l => l.LeaderUserId == userId && l.Status == LotStatus.Finished)
            .OrderByDescending(l => l.EndsAt)
            .ToListAsync(ct);
}