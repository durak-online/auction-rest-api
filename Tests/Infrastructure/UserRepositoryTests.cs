using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class UserRepositoryTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private AuctionDbContext db = null!;
    private EfUserRepository userRepo = null!;

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        db = new AuctionDbContext(options);
        userRepo = new EfUserRepository(db);
    }

    [TearDown]
    public void TearDown() => db.Dispose();

    [Test]
    public async Task CreateAsync_SavesUserToDatabase()
    {
        var user = new User { Id = Guid.NewGuid(), Username = "testuser", PasswordHash = "hash" };

        await userRepo.CreateAsync(user, Ct);

        var savedUser = await db.Users.FindAsync(user.Id);
        savedUser.Should().NotBeNull();
        savedUser!.Username.Should().Be("testuser");
    }

    [Test]
    public async Task ExistsAsync_ExistingUser_ReturnsTrue()
    {
        var user = new User { Id = Guid.NewGuid(), Username = "testuser", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var exists = await userRepo.ExistsAsync("testuser", Ct);

        exists.Should().BeTrue();
    }

    [Test]
    public async Task ExistsAsync_MissingUser_ReturnsFalse()
    {
        var exists = await userRepo.ExistsAsync("unknown", Ct);
        exists.Should().BeFalse();
    }

    [Test]
    public async Task GetByUsernameAsync_ExistingUser_ReturnsUser()
    {
        var user = new User { Id = Guid.NewGuid(), Username = "testuser", PasswordHash = "hash" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var result = await userRepo.GetByUsernameAsync("testuser", Ct);

        result.Should().NotBeNull();
        result!.Id.Should().Be(user.Id);
    }

    [Test]
    public async Task GetByUsernameAsync_MissingUser_ReturnsNull()
    {
        var result = await userRepo.GetByUsernameAsync("unknown", Ct);
        result.Should().BeNull();
    }
    
    [Test]
    public async Task GetAllAsync_ReturnsAllUsersOrderedByDateDesc()
    {
        var user1 = new User { Id = Guid.NewGuid(), Username = "old_user", CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-10) };
        var user2 = new User { Id = Guid.NewGuid(), Username = "new_user", CreatedAt = DateTimeOffset.UtcNow };

        await userRepo.CreateAsync(user1, Ct);
        await userRepo.CreateAsync(user2, Ct);

        var users = await userRepo.GetAllAsync(Ct);
        
        users.Should().HaveCount(2);
        users[0].Id.Should().Be(user2.Id); 
        users[1].Id.Should().Be(user1.Id);
    }
}