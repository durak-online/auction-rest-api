using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct);
    Task<bool> ExistsAsync(string username, CancellationToken ct);
    Task CreateAsync(User user, CancellationToken ct);
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<User>> GetAllAsync(CancellationToken ct);
    Task UpdateBanStatusAsync(Guid userId, bool isBanned, CancellationToken ct);
}
