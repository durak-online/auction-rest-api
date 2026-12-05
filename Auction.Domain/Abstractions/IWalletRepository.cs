using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface IWalletRepository
{
    Task<Wallet?> GetByUserIdAsync(Guid userId, CancellationToken ct);
    Task CreateAsync(Wallet wallet, CancellationToken ct);
    Task DepositAsync(Guid userId, decimal amount, CancellationToken ct);
    Task<bool> TryReserveAsync(Guid userId, decimal amount, CancellationToken ct);
    Task ReleaseReservedAsync(Guid userId, decimal amount, CancellationToken ct);
    Task CommitReservedAsync(Guid userId, decimal amount, CancellationToken ct);
    Task<bool> ApplyBetResultAsync(Guid userId, decimal betAmount, decimal payout, CancellationToken ct);
    Task WithdrawAsync(Guid userId, decimal amount, CancellationToken ct);
    
}
