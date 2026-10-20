using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Auction.Infrastructure.Repositories;

public sealed class EfWalletRepository(AuctionDbContext db, IClock clock) : IWalletRepository
{
    private readonly IClock clock = clock;

    public Task<Wallet?> GetByUserIdAsync(Guid userId, CancellationToken ct)
    {
        return db.Wallets
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == userId, ct);
    }

    public async Task CreateAsync(Wallet wallet, CancellationToken ct)
    {
        db.Wallets.Add(wallet);
        await db.SaveChangesAsync(ct);
    }

    public async Task DepositAsync(Guid userId, decimal amount, CancellationToken ct)
    {
        if (amount <= 0) 
            throw new ArgumentException($"Deposit amount must be positive, got {amount}");

        await db.Wallets
            .Where(w => w.UserId == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance + amount)
                .SetProperty(w => w.LastUpdated, clock.UtcNow), ct);
    }

    public async Task<bool> TryReserveAsync(Guid userId, decimal amount, CancellationToken ct)
    {
        if (amount <= 0) 
            throw new ArgumentException($"Deposit amount must be positive, got {amount}");

        var rowsAffected = await db.Wallets
            .Where(w => w.UserId == userId && (w.AvailableBalance - w.ReservedBalance) >= amount)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance - amount) // Списываем из доступных
                .SetProperty(w => w.ReservedBalance, w => w.ReservedBalance + amount) // Добавляем в замороженные
                .SetProperty(w => w.LastUpdated, clock.UtcNow),
                ct);

        return rowsAffected > 0;
    }

    public async Task ReleaseReservedAsync(Guid userId, decimal amount, CancellationToken ct)
    {
        if (amount <= 0) return;

        await db.Wallets
            .Where(w => w.UserId == userId && w.ReservedBalance >= amount)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.ReservedBalance, w => w.ReservedBalance - amount)
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance + amount)
                .SetProperty(w => w.LastUpdated, clock.UtcNow), ct);
    }

    public async Task CommitReservedAsync(Guid userId, decimal amount, CancellationToken ct)
    {
        if (amount <= 0) return;

        await db.Wallets
            .Where(w => w.UserId == userId && w.ReservedBalance >= amount)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.ReservedBalance, w => w.ReservedBalance - amount)
                .SetProperty(w => w.LastUpdated, clock.UtcNow), ct);
    }

    public async Task ApplyBetResultAsync(Guid userId, decimal betAmount, decimal payout, CancellationToken ct)
    {
        var netChange = payout - betAmount;

        await db.Wallets
            .Where(w => w.UserId == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance + netChange)
                .SetProperty(w => w.LastUpdated, clock.UtcNow), ct);
    }
}
