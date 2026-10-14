using FluentAssertions;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Tests.Fixtures;
using NUnit.Framework;
using Auction.Domain.Abstractions;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class LotRepositoryTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly Guid DefaultUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid DefaultBidId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly string DefaultWorkerName = "worker-1";

    private ILotRepository lotRepo = null!;
    private FakeClock clock = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new FakeClock();
        lotRepo = new InMemoryLotRepository(clock); // пока тестируем эту реализацию
    }

    [Test]
    public async Task Create_AddsLot()
    {
        var lot = LotBuilder.Active();

        await lotRepo.CreateAsync(lot, Ct);

        var result = await lotRepo.GetByIdAsync(lot.Id, Ct);
        result.Should().BeSameAs(lot);
    }

    [Test]
    public async Task Create_SameIdTwice_Throws()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        var act = () => lotRepo.CreateAsync(lot, Ct);

        await act.Should().ThrowAsync<InvalidOperationException>();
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
        await lotRepo.CreateAsync(lot, Ct);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, DefaultBidId, DefaultUserId, 1500m, Ct);

        result.Accepted.Should().BeTrue();
        result.CurrentPrice.Should().Be(1500m);
    }

    [Test]
    public async Task TryPlaceBid_UpdatesLotState()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryPlaceBidAsync(lot.Id, DefaultBidId, DefaultUserId, 1500m, Ct);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.CurrentPrice.Should().Be(1500m);
        updated.LeaderUserId.Should().Be(DefaultUserId);
        updated.LastUpdated.Should().Be(clock.UtcNow);
    }

    [Test]
    public async Task TryPlaceBid_LotNotFound_Rejects()
    {
        var result = await lotRepo.TryPlaceBidAsync(
            Guid.NewGuid(), DefaultBidId, DefaultUserId, 1500m, Ct);

        result.Accepted.Should().BeFalse();
    }

    [Test]
    public async Task TryPlaceBid_LotFinished_Rejects()
    {
        var lot = LotBuilder.Finished(Guid.NewGuid());
        await lotRepo.CreateAsync(lot, Ct);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, DefaultBidId, DefaultUserId, 1500m, Ct);

        result.Accepted.Should().BeFalse();
    }

    [Test]
    public async Task TryPlaceBid_LotExpired_Rejects()
    {
        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await lotRepo.CreateAsync(lot, Ct);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, DefaultBidId, DefaultUserId, 1500m, Ct);

        result.Accepted.Should().BeFalse();
    }

    [TestCase(1000)] // равно текущей
    [TestCase(999)]  // ниже текущей
    [TestCase(1)]
    public async Task TryPlaceBid_BidNotHigher_Rejects(decimal amount)
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        var result = await lotRepo.TryPlaceBidAsync(lot.Id, DefaultBidId, DefaultUserId, amount, Ct);

        result.Accepted.Should().BeFalse();
    }

    [Test]
    public async Task TryPlaceBid_Rejected_DoesNotChangeLotState()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryPlaceBidAsync(lot.Id, DefaultBidId, DefaultUserId, 500m, Ct);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.CurrentPrice.Should().Be(1000m);
        updated.LeaderUserId.Should().BeNull();
    }

    [Test]
    public async Task TryPlaceBid_Concurrent_SameAmount_OnlyOneAccepted()
    {
        const int parallelCount = 20;
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        // в конкурентном тесте userId и bidId должны быть уникальны для каждой попытки
        var tasks = Enumerable.Range(0, parallelCount)
            .Select(_ => Task.Run(() => lotRepo.TryPlaceBidAsync(
                lot.Id, Guid.NewGuid(), Guid.NewGuid(), 1500m, Ct)))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        results.Count(r => r.Accepted).Should().Be(1);
        results.Count(r => !r.Accepted).Should().Be(parallelCount - 1);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.CurrentPrice.Should().Be(1500m);
    }

    [Test]
    public async Task TryPlaceBid_Concurrent_IncreasingAmounts_FinalPriceIsMax()
    {
        const int parallelCount = 50;
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        // в конкурентном тесте userId и bidId должны быть уникальны для каждой попытки
        var tasks = Enumerable.Range(1, parallelCount)
            .Select(i => Task.Run(() => lotRepo.TryPlaceBidAsync(
                lot.Id, Guid.NewGuid(), Guid.NewGuid(), 1000m + i, Ct)))
            .ToArray();

        await Task.WhenAll(tasks);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.CurrentPrice.Should().Be(1000m + parallelCount);
    }

    [Test]
    public async Task GetExpiredActive_ReturnsOnlyExpiredActiveLots()
    {
        var expired = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        var active = LotBuilder.Active(endsAt: clock.UtcNow.AddMinutes(1));
        var finished = LotBuilder.Finished(Guid.NewGuid());
        await lotRepo.CreateAsync(expired, Ct);
        await lotRepo.CreateAsync(active, Ct);
        await lotRepo.CreateAsync(finished, Ct);

        var result = await lotRepo.GetExpiredActiveAsync(10, Ct);

        result.Should().ContainSingle().Which.Id.Should().Be(expired.Id);
    }

    [Test]
    public async Task GetExpiredActive_RespectsLimit()
    {
        for (int i = 0; i < 5; i++)
            await lotRepo.CreateAsync(LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1)), Ct);

        var result = await lotRepo.GetExpiredActiveAsync(3, Ct);

        result.Should().HaveCount(3);
    }

    [Test]
    public async Task GetExpiredActive_NoExpiredLots_ReturnsEmpty()
    {
        await lotRepo.CreateAsync(LotBuilder.Active(endsAt: clock.UtcNow.AddMinutes(5)), Ct);

        var result = await lotRepo.GetExpiredActiveAsync(10, Ct);

        result.Should().BeEmpty();
    }

    [Test]
    public async Task MarkFinished_SetsWinnerAndStatus()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        var acquired = await lotRepo.TryAcquireLeaseAsync(
            lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        acquired.Should().BeTrue();

        var finished = await lotRepo.MarkFinishedAsync(
            lot.Id, DefaultUserId, 2500m, DefaultWorkerName, Ct);
        finished.Should().BeTrue();

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.Status.Should().Be(LotStatus.Finished);
        updated.CurrentPrice.Should().Be(2500m);
        updated.LeaderUserId.Should().Be(DefaultUserId);
    }

    [Test]
    public async Task MarkFinished_NoBids_SetsNullWinner()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(
            lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);

        var finished = await lotRepo.MarkFinishedAsync(
            lot.Id, null, 1000m, DefaultWorkerName, Ct);
        finished.Should().BeTrue();

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.Status.Should().Be(LotStatus.Finished);
        updated.LeaderUserId.Should().BeNull();
    }

    [Test]
    public async Task MarkFinished_LotNotFound_Throws()
    {
        var act = () => lotRepo.MarkFinishedAsync(Guid.NewGuid(), DefaultUserId, 100m, DefaultWorkerName, Ct);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Test]
    public async Task TryAcquireLease_FreeLot_Acquires()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        var acquired = await lotRepo.TryAcquireLeaseAsync(
            lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);

        acquired.Should().BeTrue();
    }

    [Test]
    public async Task TryAcquireLease_AlreadyLeased_ReturnsFalse()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        var second = await lotRepo.TryAcquireLeaseAsync(lot.Id, "worker-2", TimeSpan.FromSeconds(10), Ct);

        second.Should().BeFalse();
    }

    [Test]
    public async Task TryAcquireLease_ExpiredLease_Acquires()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);

        // Продвигаем время вперёд — lease истёк
        clock.Add(TimeSpan.FromSeconds(11));

        var second = await lotRepo.TryAcquireLeaseAsync(lot.Id, "worker-2", TimeSpan.FromSeconds(10), Ct);

        second.Should().BeTrue();
    }

    [Test]
    public async Task ReleaseLease_ByOwner_Releases()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        await lotRepo.ReleaseLeaseAsync(lot.Id, DefaultWorkerName, Ct);

        var canAcquire = await lotRepo.TryAcquireLeaseAsync(
            lot.Id, "worker-2", TimeSpan.FromSeconds(10), Ct);

        canAcquire.Should().BeTrue();
    }

    [Test]
    public async Task ReleaseLease_ByNonOwner_DoesNotRelease()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        await lotRepo.ReleaseLeaseAsync(lot.Id, "worker-2", Ct);   // чужой

        var canAcquire = await lotRepo.TryAcquireLeaseAsync(
            lot.Id, "worker-2", TimeSpan.FromSeconds(10), Ct);

        canAcquire.Should().BeFalse();   // lease всё ещё у worker-1
    }

    [Test]
    public async Task MarkFinished_WithValidLease_Succeeds()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        await lotRepo.MarkFinishedAsync(lot.Id, DefaultUserId, 2500m, DefaultWorkerName, Ct);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.Status.Should().Be(LotStatus.Finished);
        updated.CurrentPrice.Should().Be(2500m);
        updated.LeaseOwner.Should().BeNull();   // lease освобождён
    }

    [Test]
    public async Task GetExpiredActive_SkipsLeasedLots()
    {
        var expired = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await lotRepo.CreateAsync(expired, Ct);

        await lotRepo.TryAcquireLeaseAsync(expired.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);

        var result = await lotRepo.GetExpiredActiveAsync(10, Ct);

        result.Should().BeEmpty();   // залоченный пропущен
    }

    [Test]
    public async Task GetExpiredActive_IncludesExpiredLease()
    {
        var expired = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await lotRepo.CreateAsync(expired, Ct);

        await lotRepo.TryAcquireLeaseAsync(expired.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        clock.Add(TimeSpan.FromSeconds(11));   // lease протух

        var result = await lotRepo.GetExpiredActiveAsync(10, Ct);

        result.Should().HaveCount(1);   // можно перезабрать
    }

    [Test]
    public async Task MarkFinished_WithoutLease_ReturnsFalse()
    {
        var lot = LotBuilder.Active(startPrice: 1000m);
        await lotRepo.CreateAsync(lot, Ct);

        var finished = await lotRepo.MarkFinishedAsync(
            lot.Id, DefaultUserId, 2500m, DefaultWorkerName, Ct);

        finished.Should().BeFalse();

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.Status.Should().Be(LotStatus.Active);   // не изменился
        updated.CurrentPrice.Should().Be(1000m);
    }

    [Test]
    public async Task MarkFinished_WrongOwner_ReturnsFalse()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);

        var finished = await lotRepo.MarkFinishedAsync(
            lot.Id, DefaultUserId, 2500m, "worker-B", Ct);   // чужой owner

        finished.Should().BeFalse();
    }

    [Test]
    public async Task MarkFinished_ExpiredLease_ReturnsFalse()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        clock.Add(TimeSpan.FromSeconds(11));   // lease истёк

        var finished = await lotRepo.MarkFinishedAsync(
            lot.Id, DefaultUserId, 2500m, DefaultWorkerName, Ct);

        finished.Should().BeFalse();
    }

    [Test]
    public async Task MarkFinished_ReleasesLeaseOnSuccess()
    {
        var lot = LotBuilder.Active();
        await lotRepo.CreateAsync(lot, Ct);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, DefaultWorkerName, TimeSpan.FromSeconds(10), Ct);
        var finished = await lotRepo.MarkFinishedAsync(
            lot.Id, DefaultUserId, 2500m, DefaultWorkerName, Ct);

        finished.Should().BeTrue();

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated!.LeaseOwner.Should().BeNull();
        updated.LeaseUntil.Should().BeNull();
    }
}