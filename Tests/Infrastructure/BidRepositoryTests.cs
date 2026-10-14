using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Auction.Infrastructure;
using FluentAssertions;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class BidRepositoryTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private IBidRepository bidRepo = null!;

    [SetUp]
    public void SetUp() => bidRepo = new InMemoryBidRepository();

    private static Bid Bid(Guid lotId, decimal amount, DateTimeOffset placedAt) => new()
    {
        Id = Guid.NewGuid(),
        LotId = lotId,
        UserId = Guid.NewGuid(),
        Amount = amount,
        PlacedAt = placedAt,
    };

    [Test]
    public async Task Insert_ThenGetForLot_ReturnsBid()
    {
        var lotId = Guid.NewGuid();
        var bid = Bid(lotId, 1500m, DateTimeOffset.UtcNow);

        await bidRepo.CreateAsync(bid, Ct);
        var result = await bidRepo.GetForLotAsync(lotId, Ct);

        result.Should().ContainSingle().Which.Id.Should().Be(bid.Id);
    }

    [Test]
    public async Task GetForLot_IgnoresOtherLots()
    {
        var lotA = Guid.NewGuid();
        var lotB = Guid.NewGuid();
        await bidRepo.CreateAsync(Bid(lotA, 1000m, DateTimeOffset.UtcNow), Ct);
        await bidRepo.CreateAsync(Bid(lotB, 2000m, DateTimeOffset.UtcNow), Ct);

        var result = await bidRepo.GetForLotAsync(lotA, Ct);

        result.Should().ContainSingle().Which.LotId.Should().Be(lotA);
    }

    [Test]
    public async Task GetForLot_OrdersByPlacedAtDescending()
    {
        var lotId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await bidRepo.CreateAsync(Bid(lotId, 1000m, now.AddSeconds(-10)), Ct);
        await bidRepo.CreateAsync(Bid(lotId, 2000m, now), Ct);
        await bidRepo.CreateAsync(Bid(lotId, 1500m, now.AddSeconds(-5)), Ct);

        var result = await bidRepo.GetForLotAsync(lotId, Ct);

        result.Select(b => b.Amount).Should().ContainInOrder(2000m, 1500m, 1000m);
    }

    [Test]
    public async Task GetForLot_NoBids_ReturnsEmpty()
    {
        var result = await bidRepo.GetForLotAsync(Guid.NewGuid(), Ct);

        result.Should().BeEmpty();
    }
}