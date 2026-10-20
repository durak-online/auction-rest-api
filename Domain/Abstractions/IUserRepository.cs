using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct);
    Task<bool> ExistsAsync(string username, CancellationToken ct);
    Task CreateAsync(User user, CancellationToken ct);
}
