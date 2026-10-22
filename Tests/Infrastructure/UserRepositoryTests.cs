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
}