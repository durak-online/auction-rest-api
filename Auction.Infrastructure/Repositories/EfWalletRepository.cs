using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Auction.Infrastructure.Repositories;

public sealed class EfWalletRepository(
    AuctionDbContext db,
    IClock clock,
    ILogger<EfWalletRepository> logger) : IWalletRepository
{
    private readonly IClock clock = clock;
    private readonly ILogger<EfWalletRepository> logger = logger;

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

        var walletBefore = await db.Wallets.AsNoTracking().FirstOrDefaultAsync(w => w.UserId == userId, ct);

        if (walletBefore is null)
        {
            logger.LogWarning("TryReserve Failed: Wallet not found. UserId={UserId}", userId);
            return false;
        }

        logger.LogDebug(
            "TryReserve Started. UserId={UserId}, RequestedAmount={Amount}, AvailableBefore={Available}, ReservedBefore={Reserved}",
            userId, amount, walletBefore.AvailableBalance, walletBefore.ReservedBalance);

        var rowsAffected = await db.Wallets
            .Where(w => w.UserId == userId && w.AvailableBalance >= amount)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance - amount)
                .SetProperty(w => w.ReservedBalance, w => w.ReservedBalance + amount)
                .SetProperty(w => w.LastUpdated, DateTimeOffset.UtcNow), ct);

        logger.LogDebug(
            "TryReserve Finished. UserId={UserId}, Amount={Amount}, RowsAffected={RowsAffected}",
            userId, amount, rowsAffected);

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

    public async Task<bool> ApplyBetResultAsync(Guid userId, decimal betAmount, decimal payout, CancellationToken ct)
    {
        var netChange = payout - betAmount;

        var rowsAffected = await db.Wallets
            .Where(w => w.UserId == userId && w.AvailableBalance >= betAmount)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance + netChange)
                .SetProperty(w => w.LastUpdated, clock.UtcNow), ct);
        
        return rowsAffected > 0;
    }

    public async Task WithdrawAsync(Guid userId, decimal amount, CancellationToken ct)
    {
        if (amount <= 0)
            throw new ArgumentException($"Withdraw amount must be positive, got {amount}");

        await db.Wallets
            .Where(w => w.UserId == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.AvailableBalance, w => w.AvailableBalance - amount)
                .SetProperty(w => w.LastUpdated, clock.UtcNow), ct);
    }
}