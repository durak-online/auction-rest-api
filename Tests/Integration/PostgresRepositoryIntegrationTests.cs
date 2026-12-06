using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace Auction.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class PostgresRepositoryIntegrationTests
{
    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        postgres = new PostgreSqlBuilder()
            .WithImage("postgres:18-alpine")
            .Build();
        await postgres.StartAsync();

        dbOptions = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseNpgsql(postgres.GetConnectionString())
            .Options;

        await using var db = new AuctionDbContext(dbOptions);
        await db.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await postgres.DisposeAsync();
    }

    private PostgreSqlContainer postgres = null!;
    private DbContextOptions<AuctionDbContext> dbOptions = null!;

    [Test]
    public async Task WalletRepository_ReserveReleaseCommit_UpdatesBalancesAtomicallyInPostgres()
    {
        var userId = Guid.NewGuid();
        await using (var setupDb = new AuctionDbContext(dbOptions))
        {
            setupDb.Users.Add(new User { Id = userId, Username = $"u_{userId:N}", PasswordHash = "hash" });
            setupDb.Wallets.Add(new Wallet { UserId = userId, AvailableBalance = 5000m, ReservedBalance = 0m });
            await setupDb.SaveChangesAsync();
        }

        await using var db = new AuctionDbContext(dbOptions);
        var repo = new EfWalletRepository(db, new SystemClock(), NullLogger<EfWalletRepository>.Instance);

        // Попытка зарезервировать больше баланса должна вернуть false
        var overReserve = await repo.TryReserveAsync(userId, 6000m, CancellationToken.None);
        overReserve.Should().BeFalse();

        // Успешный резерв
        var reserved = await repo.TryReserveAsync(userId, 2000m, CancellationToken.None);
        reserved.Should().BeTrue();
        var afterReserve = await repo.GetByUserIdAsync(userId, CancellationToken.None);
        afterReserve!.AvailableBalance.Should().Be(3000m);
        afterReserve.ReservedBalance.Should().Be(2000m);

        // Возврат части резерва
        await repo.ReleaseReservedAsync(userId, 500m, CancellationToken.None);
        var afterRelease = await repo.GetByUserIdAsync(userId, CancellationToken.None);
        afterRelease!.AvailableBalance.Should().Be(3500m);
        afterRelease.ReservedBalance.Should().Be(1500m);

        // Списание резерва (победа в торгах)
        await repo.CommitReservedAsync(userId, 1500m, CancellationToken.None);
        var afterCommit = await repo.GetByUserIdAsync(userId, CancellationToken.None);
        afterCommit!.AvailableBalance.Should().Be(3500m);
        afterCommit.ReservedBalance.Should().Be(0m);
    }

    [Test]
    public async Task LotRepository_ConcurrentBid_DetectsXminConflictAndRejectsSecond()
    {
        var creatorId = Guid.NewGuid();
        var bidder1 = Guid.NewGuid();
        var bidder2 = Guid.NewGuid();
        var lotId = Guid.NewGuid();

        await using (var setupDb = new AuctionDbContext(dbOptions))
        {
            setupDb.Users.AddRange(
                new User { Id = creatorId, Username = $"c_{creatorId:N}", PasswordHash = "h" },
                new User { Id = bidder1, Username = $"b1_{bidder1:N}", PasswordHash = "h" },
                new User { Id = bidder2, Username = $"b2_{bidder2:N}", PasswordHash = "h" });
            setupDb.Lots.Add(new Lot
            {
                Id = lotId,
                Title = "Concurrency Lot",
                StartPrice = 1000m,
                CurrentPrice = 1000m,
                CreatorUserId = creatorId,
                EndsAt = DateTimeOffset.UtcNow.AddMinutes(5),
                Status = LotStatus.Active
            });
            await setupDb.SaveChangesAsync();
        }

        await using var db1 = new AuctionDbContext(dbOptions);
        await using var db2 = new AuctionDbContext(dbOptions);

        // Оба контекста читают одну и ту же версию строки (одинаковый xmin)
        _ = await db1.Lots.FindAsync(lotId);
        _ = await db2.Lots.FindAsync(lotId);

        var repo1 = new EfLotRepository(db1, new SystemClock(), NullLogger<EfLotRepository>.Instance);
        var repo2 = new EfLotRepository(db2, new SystemClock(), NullLogger<EfLotRepository>.Instance);

        var first = await repo1.TryPlaceBidAsync(lotId, Guid.NewGuid(), bidder1, 1500m, CancellationToken.None);
        var second = await repo2.TryPlaceBidAsync(lotId, Guid.NewGuid(), bidder2, 1600m, CancellationToken.None);

        first.Accepted.Should().BeTrue();
        second.Accepted.Should().BeFalse();
    }
}