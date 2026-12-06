using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Repositories;
using Auction.Tests.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class LotRepositoryTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly Guid DefaultUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly string DefaultWorkerName = "worker-1";

    private DbContextOptions<AuctionDbContext> dbOptions = null!;
    private AuctionDbContext db = null!;
    private EfLotRepository lotRepo = null!;
    private FakeClock clock = null!;

    [SetUp]
    public void SetUp()
    {
        dbOptions = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        db = new AuctionDbContext(dbOptions);
        clock = new FakeClock();
        lotRepo = new EfLotRepository(db, clock, NullLogger<EfLotRepository>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        db.Dispose();
    }

    private async Task<Lot> SeedLotAsync(Lot lot)
    {
        if (!db.Users.Local.Any(u => u.Id == lot.CreatorUserId) &&
            !await db.Users.AnyAsync(u => u.Id == lot.CreatorUserId, Ct))
        {
            db.Users.Add(new User { Id = lot.CreatorUserId, Username = $"creator_{lot.CreatorUserId:N}" });
        }

        if (lot.LeaderUserId.HasValue &&
            !db.Users.Local.Any(u => u.Id == lot.LeaderUserId.Value) &&
            !await db.Users.AnyAsync(u => u.Id == lot.LeaderUserId.Value, Ct))
        {
            db.Users.Add(new User { Id = lot.LeaderUserId.Value, Username = $"leader_{lot.LeaderUserId.Value:N}" });
        }

        await lotRepo.CreateAsync(lot, Ct);
        return lot;
    }

    [Test]
    public async Task Create_AddsLot()
    {
        var lot = LotBuilder.Active();
        await SeedLotAsync(lot);

        var result = await lotRepo.GetByIdAsync(lot.Id, Ct);
        result.Should().NotBeNull();
        result!.Id.Should().Be(lot.Id);
    }

    [Test]
    public async Task GetById_Missing_ReturnsNull()
    {
        var result = await lotRepo.GetByIdAsync(Guid.NewGuid(), Ct);
        result.Should().BeNull();
    }

    [Test]
    public async Task TryPlaceBid_ValidBid_Accepts()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await SeedLotAsync(lot);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, Guid.NewGuid(), DefaultUserId, 1500m, Ct);

        result.Accepted.Should().BeTrue();
        result.CurrentPrice.Should().Be(1500m);
    }

    [Test]
    public async Task TryPlaceBid_UpdatesLotState()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await SeedLotAsync(lot);

        await lotRepo.TryPlaceBidAsync(lot.Id, Guid.NewGuid(), DefaultUserId, 1500m, Ct);

        await using var verifyDb = new AuctionDbContext(dbOptions);
        var updated = await verifyDb.Lots.FindAsync(lot.Id);

        updated.Should().NotBeNull();
        updated!.CurrentPrice.Should().Be(1500m);
        updated.LeaderUserId.Should().Be(DefaultUserId);
        updated.LastUpdated.Should().Be(clock.UtcNow);
    }

    [Test]
    public async Task TryPlaceBid_LotExpired_Rejects()
    {
        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, Guid.NewGuid(), DefaultUserId, 1500m, Ct);

        result.Accepted.Should().BeFalse();
    }

    [TestCase(1000)]
    [TestCase(999)]
    public async Task TryPlaceBid_BidNotHigher_Rejects(decimal amount)
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await SeedLotAsync(lot);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, Guid.NewGuid(), DefaultUserId, amount, Ct);

        result.Accepted.Should().BeFalse();
    }

    [Test]
    public async Task GetExpiredActive_ReturnsOnlyExpiredActiveLots()
    {
        var expired = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        var active = LotBuilder.Active(endsAt: clock.UtcNow.AddMinutes(1));
        var finished = LotBuilder.Finished(Guid.NewGuid());

        await SeedLotAsync(expired);
        await SeedLotAsync(active);
        await SeedLotAsync(finished);

        var result = await lotRepo.GetExpiredActiveAsync(10, Ct);

        result.Should().ContainSingle().Which.Id.Should().Be(expired.Id);
    }

    [Test]
    public async Task MarkFinished_SetsWinnerAndStatus()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await SeedLotAsync(lot);

        var acquired = await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        acquired.Should().BeTrue();

        var finished = await lotRepo.MarkFinishedAsync(lot.Id, DefaultUserId, 2500m, DefaultWorkerName, Ct);
        finished.Should().BeTrue();

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Finished);
        updated.CurrentPrice.Should().Be(2500m);
        updated.LeaderUserId.Should().Be(DefaultUserId);
    }

    [Test]
    public async Task TryAcquireLease_AlreadyLeased_ReturnsFalse()
    {
        var lot = LotBuilder.Active();
        await SeedLotAsync(lot);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);

        var second = await lotRepo.TryAcquireLeaseAsync(lot.Id, "worker-2", TimeSpan.FromSeconds(10), Ct);

        second.Should().BeFalse();
    }

    [Test]
    public async Task ReleaseLease_ByOwner_Releases()
    {
        var lot = LotBuilder.Active();
        await SeedLotAsync(lot);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        await lotRepo.ReleaseLeaseAsync(lot.Id, DefaultWorkerName, Ct);

        var canAcquire = await lotRepo.TryAcquireLeaseAsync(lot.Id, "worker-2", TimeSpan.FromSeconds(10), Ct);

        canAcquire.Should().BeTrue();
    }

    [Test]
    public async Task GetWonLots_ReturnsOnlyFinishedLotsForLeader()
    {
        var wonLot = LotBuilder.Finished(Guid.NewGuid(), leaderUserId: DefaultUserId);
        var lostLot = LotBuilder.Finished(Guid.NewGuid(), leaderUserId: Guid.NewGuid());
        var activeLot = LotBuilder.Active(leaderUserId: DefaultUserId);

        await SeedLotAsync(wonLot);
        await SeedLotAsync(lostLot);
        await SeedLotAsync(activeLot);

        var won = await lotRepo.GetWonLotsAsync(DefaultUserId, Ct);

        won.Should().ContainSingle().Which.Id.Should().Be(wonLot.Id);
    }
}