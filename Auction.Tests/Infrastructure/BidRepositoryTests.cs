using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class BidRepositoryTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private AuctionDbContext db = null!;
    private IBidRepository bidRepo = null!;
    private User testUser = null!;

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        db = new AuctionDbContext(options);
        bidRepo = new EfBidRepository(db);
        
        testUser = new User { Id = Guid.NewGuid(), Username = "test_bidder" };
        db.Users.Add(testUser);
        db.SaveChanges();
    }

    [TearDown]
    public void TearDown()
    {
        db.Dispose();
    }

    private Bid CreateTestBid(Guid lotId, decimal amount, DateTimeOffset placedAt) => new()
    {
        Id = Guid.NewGuid(),
        LotId = lotId,
        UserId = testUser.Id, 
        Amount = amount,
        PlacedAt = placedAt,
    };

    [Test]
    public async Task Insert_ThenGetForLot_ReturnsBid()
    {
        var lotId = Guid.NewGuid();
        var bid = CreateTestBid(lotId, 1500m, DateTimeOffset.UtcNow);

        await bidRepo.CreateAsync(bid, Ct);
        var result = await bidRepo.GetForLotAsync(lotId, Ct);

        result.Should().ContainSingle().Which.Id.Should().Be(bid.Id);
    }

    [Test]
    public async Task GetForLot_IgnoresOtherLots()
    {
        var lotA = Guid.NewGuid();
        var lotB = Guid.NewGuid();
        await bidRepo.CreateAsync(CreateTestBid(lotA, 1000m, DateTimeOffset.UtcNow), Ct);
        await bidRepo.CreateAsync(CreateTestBid(lotB, 2000m, DateTimeOffset.UtcNow), Ct);

        var result = await bidRepo.GetForLotAsync(lotA, Ct);

        result.Should().ContainSingle().Which.LotId.Should().Be(lotA);
    }

    [Test]
    public async Task GetForLot_OrdersByPlacedAtDescending()
    {
        var lotId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        
        await bidRepo.CreateAsync(CreateTestBid(lotId, 1000m, now.AddSeconds(-10)), Ct);
        await bidRepo.CreateAsync(CreateTestBid(lotId, 2000m, now), Ct);
        await bidRepo.CreateAsync(CreateTestBid(lotId, 1500m, now.AddSeconds(-5)), Ct);

        var result = await bidRepo.GetForLotAsync(lotId, Ct);

        // Проверяем, что первая ставка в списке - самая новая по времени
        result.Select(b => b.Amount).Should().ContainInOrder(2000m, 1500m, 1000m);
    }

    [Test]
    public async Task GetForLot_NoBids_ReturnsEmpty()
    {
        var result = await bidRepo.GetForLotAsync(Guid.NewGuid(), Ct);
        result.Should().BeEmpty();
    }

    [Test]
    public async Task UpdateStatusAsync_ChangesStatusInDb()
    {
        var bid = CreateTestBid(Guid.NewGuid(), 1000m, DateTimeOffset.UtcNow);
        await bidRepo.CreateAsync(bid, Ct);

        await bidRepo.UpdateStatusAsync(bid.Id, BidStatus.Accepted, Ct);

        var updatedBid = await db.Bids.FindAsync(bid.Id);
        updatedBid!.Status.Should().Be(BidStatus.Accepted);
    }
}