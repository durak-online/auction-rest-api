using Auction.Contracts.Events;
using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using Auction.Infrastructure.Repositories;
using Auction.Tests.Fixtures;
using Auction.Worker.Services;
using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class ExpiredLotsProcessorTests
{
    [SetUp]
    public void SetUp()
    {
        dbOptions = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        db = new AuctionDbContext(dbOptions);
        clock = new FakeClock();
        lotRepo = new EfLotRepository(db, clock, NullLogger<EfLotRepository>.Instance);
        walletRepo = new Mock<IWalletRepository>(MockBehavior.Strict);
        publishEndpointMock = new Mock<IPublishEndpoint>();

        var options = Options.Create(new ExpiredLotsWorkerOptions
        {
            ExpiredLotsBatchSize = 100,
            LeaseTtlSeconds = 10,
            ExpiredLotsScanIntervalSeconds = 5
        });

        sut = new ExpiredLotsProcessor(
            lotRepo,
            options,
            NullLogger<ExpiredLotsProcessor>.Instance,
            walletRepo.Object,
            db,
            publishEndpointMock.Object);
    }

    [TearDown]
    public void TearDown()
    {
        db.Dispose();
    }

    private static readonly CancellationToken Ct = CancellationToken.None;
    private const string Owner = "worker-A";
    private const string OtherOwner = "worker-B";

    private DbContextOptions<AuctionDbContext> dbOptions = null!;
    private AuctionDbContext db = null!;
    private EfLotRepository lotRepo = null!;
    private Mock<IWalletRepository> walletRepo = null!;
    private FakeClock clock = null!;
    private ExpiredLotsProcessor sut = null!;
    private Mock<IPublishEndpoint> publishEndpointMock = null!;

    private async Task<Lot> SeedLotAsync(Lot lot)
    {
        if (!db.Users.Local.Any(u => u.Id == lot.CreatorUserId) &&
            !await db.Users.AnyAsync(u => u.Id == lot.CreatorUserId, Ct))
            db.Users.Add(new User { Id = lot.CreatorUserId, Username = $"creator_{lot.CreatorUserId:N}" });

        if (lot.LeaderUserId.HasValue &&
            !db.Users.Local.Any(u => u.Id == lot.LeaderUserId.Value) &&
            !await db.Users.AnyAsync(u => u.Id == lot.LeaderUserId.Value, Ct))
            db.Users.Add(new User { Id = lot.LeaderUserId.Value, Username = $"leader_{lot.LeaderUserId.Value:N}" });

        await lotRepo.CreateAsync(lot, Ct);
        return lot;
    }

    [Test]
    public async Task ProcessBatch_NoExpiredLots_ReturnsZero()
    {
        var active = LotBuilder.Active(endsAt: clock.UtcNow.AddMinutes(5));
        await SeedLotAsync(active);

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(0);
    }

    [Test]
    public async Task ProcessBatch_NoLotsAtAll_ReturnsZero()
    {
        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(0);
    }

    [Test]
    public async Task ProcessBatch_ExpiredLotWithBid_FinishesAndSetsWinner()
    {
        var bidderId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var lot = LotBuilder.Active(
            startPrice: 1000m,
            currentPrice: 1500m,
            leaderUserId: bidderId,
            creatorUserId: creatorId,
            endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        walletRepo.Setup(x => x.CommitReservedAsync(bidderId, 1500m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.DepositAsync(creatorId, 1500m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.GetByUserIdAsync(bidderId, Ct))
            .ReturnsAsync(new Wallet { UserId = bidderId, AvailableBalance = 3500m, ReservedBalance = 0m });
        walletRepo.Setup(x => x.GetByUserIdAsync(creatorId, Ct))
            .ReturnsAsync(new Wallet { UserId = creatorId, AvailableBalance = 6500m, ReservedBalance = 0m });

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(1);

        publishEndpointMock.Verify(x => x.Publish(
                It.Is<LotFinishedEvent>(e => e.LotId == lot.Id && e.FinalPrice == 1500m && e.WinnerId == bidderId),
                It.IsAny<CancellationToken>()),
            Times.Once);

        publishEndpointMock.Verify(x => x.Publish(
                It.Is<WalletBalanceChangedEvent>(e => e.UserId == bidderId),
                It.IsAny<CancellationToken>()),
            Times.Once);

        publishEndpointMock.Verify(x => x.Publish(
                It.Is<WalletBalanceChangedEvent>(e => e.UserId == creatorId),
                It.IsAny<CancellationToken>()),
            Times.Once);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Finished);
        updated.LeaderUserId.Should().Be(bidderId);
        updated.CurrentPrice.Should().Be(1500m);
        updated.LeaseOwner.Should().BeNull();

        walletRepo.Verify(x => x.CommitReservedAsync(bidderId, 1500m, Ct), Times.Once);
        walletRepo.Verify(x => x.DepositAsync(creatorId, 1500m, Ct), Times.Once);
    }

    [Test]
    public async Task ProcessBatch_ExpiredLotWithoutBids_FinishesWithNullWinner()
    {
        var lot = LotBuilder.Active(
            startPrice: 1000m,
            endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(1);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Finished);
        updated.LeaderUserId.Should().BeNull();

        publishEndpointMock.Verify(x => x.Publish(
                It.Is<LotFinishedEvent>(e => e.LotId == lot.Id && e.WinnerId == null),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task ProcessBatch_MultipleExpiredLots_FinishesAll()
    {
        for (var i = 0; i < 5; i++) await SeedLotAsync(LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1)));

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(5);
    }

    [Test]
    public async Task ProcessBatch_NotYetExpired_Skips()
    {
        var active = LotBuilder.Active(endsAt: clock.UtcNow.AddMinutes(5));
        await SeedLotAsync(active);

        await sut.ProcessBatchAsync(Owner, Ct);

        var updated = await lotRepo.GetByIdAsync(active.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Active);
    }

    [Test]
    public async Task ProcessBatch_AlreadyFinished_Skips()
    {
        var finished = LotBuilder.Finished(Guid.NewGuid());
        await SeedLotAsync(finished);

        var result = await sut.ProcessBatchAsync(Owner, Ct);

        result.Should().Be(0);
    }

    [Test]
    public async Task ProcessBatch_LotLeasedByAnother_Skips()
    {
        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, OtherOwner, TimeSpan.FromSeconds(10), Ct);

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(0);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Active);
        updated.LeaseOwner.Should().Be(OtherOwner);
    }

    [Test]
    public async Task ProcessBatch_LeaseExpired_ReclaimsAndFinishes()
    {
        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        await lotRepo.TryAcquireLeaseAsync(lot.Id, OtherOwner, TimeSpan.FromSeconds(10), Ct);
        clock.Add(TimeSpan.FromSeconds(11));

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(1);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Finished);
    }

    [Test]
    public async Task ProcessBatch_AfterFinish_ReleasesLease()
    {
        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        await sut.ProcessBatchAsync(Owner, Ct);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.LeaseOwner.Should().BeNull();
        updated.LeaseUntil.Should().BeNull();
    }

    [Test]
    public async Task ProcessBatch_RespectsBatchSize()
    {
        var options = Options.Create(new ExpiredLotsWorkerOptions
        {
            ExpiredLotsBatchSize = 3,
            LeaseTtlSeconds = 10
        });
        var smallBatchProcessor = new ExpiredLotsProcessor(
            lotRepo,
            options,
            NullLogger<ExpiredLotsProcessor>.Instance,
            walletRepo.Object,
            db,
            publishEndpointMock.Object);

        for (var i = 0; i < 10; i++) await SeedLotAsync(LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1)));

        var finished = await smallBatchProcessor.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(3);
    }

    [Test]
    public async Task ProcessBatch_CalledTwice_FinishesOnlyOnce()
    {
        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        var first = await sut.ProcessBatchAsync(Owner, Ct);
        var second = await sut.ProcessBatchAsync(Owner, Ct);

        first.Should().Be(1);
        second.Should().Be(0);
    }

    [Test]
    public async Task ProcessBatch_ExpiredLotWithBid_CommitsReservedAndCreditsCreator()
    {
        var bidderId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var lot = LotBuilder.Active(
            startPrice: 1000m,
            currentPrice: 1500m,
            leaderUserId: bidderId,
            creatorUserId: creatorId,
            endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        walletRepo.Setup(x => x.CommitReservedAsync(bidderId, 1500m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.DepositAsync(creatorId, 1500m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.GetByUserIdAsync(bidderId, Ct))
            .ReturnsAsync(new Wallet { UserId = bidderId, AvailableBalance = 3500m, ReservedBalance = 0m });
        walletRepo.Setup(x => x.GetByUserIdAsync(creatorId, Ct))
            .ReturnsAsync(new Wallet { UserId = creatorId, AvailableBalance = 6500m, ReservedBalance = 0m });

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(1);

        var updated = await lotRepo.GetByIdAsync(lot.Id, Ct);
        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Finished);

        walletRepo.Verify(x => x.CommitReservedAsync(bidderId, 1500m, Ct), Times.Once);
        walletRepo.Verify(x => x.DepositAsync(creatorId, 1500m, Ct), Times.Once);
    }

    [Test]
    public async Task ProcessBatch_ExpiredLotWithoutBids_DoesNotTouchWallets()
    {
        var lot = LotBuilder.Active(
            startPrice: 1000m,
            creatorUserId: Guid.NewGuid(),
            endsAt: clock.UtcNow.AddSeconds(-1));
        await SeedLotAsync(lot);

        var finished = await sut.ProcessBatchAsync(Owner, Ct);

        finished.Should().Be(1);

        walletRepo.Verify(
            x => x.CommitReservedAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()),
            Times.Never);
        walletRepo.Verify(x => x.DepositAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}