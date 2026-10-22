using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace Auction.Infrastructure.Repositories;

public sealed class EfUserRepository(AuctionDbContext db) : IUserRepository
{
    public Task<User?> GetByUsernameAsync(string username, CancellationToken ct)
    {
        return db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
    }

    public Task<bool> ExistsAsync(string username, CancellationToken ct)
    {
        return db.Users.AnyAsync(u => u.Username == username, ct);
    }

    public async Task CreateAsync(User user, CancellationToken ct)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
    }
}