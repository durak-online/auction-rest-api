using Auction.Controllers;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Mapping;
using Auction.Tests.Fixtures;
using AutoMapper;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class LotsControllerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private Mock<ILotRepository> lotRepo = null!;
    private Mock<IBidRepository> bidRepo = null!;
    private FakeClock clock = null!;
    private IMapper mapper = null!;
    private LotsController lotsController = null!;

    [SetUp]
    public void SetUp()
    {
        lotRepo = new Mock<ILotRepository>(MockBehavior.Strict);
        bidRepo = new Mock<IBidRepository>(MockBehavior.Strict);
        clock = new FakeClock();

        var config = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<LotProfile>();
            cfg.AddProfile<BidProfile>();
        }, NullLoggerFactory.Instance);
        config.AssertConfigurationIsValid();
        mapper = config.CreateMapper();

        lotsController = new LotsController(mapper, lotRepo.Object, bidRepo.Object, clock, NullLogger<LotsController>.Instance);
    }

    [Test]
    public async Task Create_ValidRequest_Returns201WithLot()
    {
        lotRepo
            .Setup(x => x.CreateAsync(It.IsAny<Lot>(), Ct))
            .Returns(Task.CompletedTask);

        var request = new CreateLotDto
        {
            Title = "Sega",
            StartPrice = 1000m,
            DurationSeconds = 300,
        };

        var action = await lotsController.Create(request, Ct);

        var created = action.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.StatusCode.Should().Be(201);
        var body = created.Value.Should().BeOfType<LotResponseDto>().Subject;
        body.Title.Should().Be("Sega");
        body.CurrentPrice.Should().Be(1000m);
        body.Status.Should().Be(LotStatus.Active);
        body.EndsAt.Should().Be(clock.UtcNow.AddSeconds(300));
    }

    [Test]
    public async Task Create_PersistsLotWithCorrectFields()
    {
        Lot? captured = null;
        lotRepo
            .Setup(x => x.CreateAsync(It.IsAny<Lot>(), Ct))
            .Callback<Lot, CancellationToken>((lot, _) => captured = lot)
            .Returns(Task.CompletedTask);

        var request = new CreateLotDto
        {
            Title = "Sega",
            StartPrice = 1000m,
            DurationSeconds = 300,
        };

        await lotsController.Create(request, Ct);

        captured.Should().NotBeNull();
        captured!.Title.Should().Be("Sega");
        captured.StartPrice.Should().Be(1000m);
        captured.CurrentPrice.Should().Be(1000m);
        captured.Status.Should().Be(LotStatus.Active);
        captured.EndsAt.Should().Be(clock.UtcNow.AddSeconds(300));
        captured.CreatedAt.Should().Be(clock.UtcNow);

        lotRepo.Verify(x => x.CreateAsync(It.IsAny<Lot>(), Ct), Times.Once);
    }

    [Test]
    public async Task GetById_Existing_Returns200()
    {
        var lot = LotBuilder.Active();
        lotRepo.Setup(x => x.GetByIdAsync(lot.Id, Ct)).ReturnsAsync(lot);

        var action = await lotsController.GetById(lot.Id, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<LotResponseDto>().Subject;
        body.Id.Should().Be(lot.Id);
        body.Title.Should().Be(lot.Title);
    }

    [Test]
    public async Task GetById_Missing_Returns404()
    {
        lotRepo.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), Ct)).ReturnsAsync((Lot?)null);

        var action = await lotsController.GetById(Guid.NewGuid(), Ct);

        action.Result.Should().BeOfType<NotFoundResult>();
    }

    [Test]
    public async Task PlaceBid_Accepted_ReturnsAcceptedBid()
    {
        var lotId = Guid.NewGuid();

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId));

        bidRepo
            .Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct))
            .Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), It.IsAny<Guid>(), 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<BidResponseDto>().Subject;
        body.Status.Should().Be(BidStatus.Accepted);
        body.LotId.Should().Be(lotId);
    }

    [Test]
    public async Task PlaceBid_Rejected_ReturnsRejectedBid()
    {
        var lotId = Guid.NewGuid();

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId));

        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);
        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), It.IsAny<Guid>(), 1200m, Ct))
            .ReturnsAsync(BidAttemptResult.Reject(1500m));

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1200m }, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<BidResponseDto>().Subject;
        body.Status.Should().Be(BidStatus.Rejected);
    }

    [Test]
    public async Task PlaceBid_PersistsBidBeforeTryingToPlace()
    {
        var lotId = Guid.NewGuid();
        Bid? captured = null;

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId));

        bidRepo
            .Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct))
            .Callback<Bid, CancellationToken>((b, _) => captured = b)
            .Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), It.IsAny<Guid>(), 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        captured.Should().NotBeNull();
        captured!.LotId.Should().Be(lotId);
        captured.Amount.Should().Be(1500m);

        bidRepo.Verify(x => x.CreateAsync(It.IsAny<Bid>(), Ct), Times.Once);
        lotRepo.Verify(x => x.TryPlaceBidAsync(
            lotId, It.IsAny<Guid>(), It.IsAny<Guid>(), 1500m, Ct), Times.Once);
    }

    [Test]
    public async Task PlaceBid_UsesSameBidIdForPersistAndAttempt()
    {
        var lotId = Guid.NewGuid();
        var persistedBidId = Guid.Empty;
        var attemptedBidId = Guid.Empty;

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId));

        bidRepo
            .Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct))
            .Callback<Bid, CancellationToken>((b, _) => persistedBidId = b.Id)
            .Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), It.IsAny<Guid>(), 1500m, Ct))
            .Callback<Guid, Guid, Guid, decimal, CancellationToken>(
                (_, bidId, _, _, _) => attemptedBidId = bidId)
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        persistedBidId.Should().NotBe(Guid.Empty);
        attemptedBidId.Should().Be(persistedBidId);
    }

    [Test]
    public async Task PlaceBid_NotExisting_ReturnsNotFound()
    {
        var lotId = Guid.NewGuid();

        // Лот не существует
        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync((Lot?)null);

        var action = await lotsController.PlaceBid(
            lotId,
            new PlaceBidRequestDto { Amount = 1500m },
            Ct);

        action.Result.Should().BeOfType<NotFoundResult>();

        bidRepo.Verify(
            x => x.CreateAsync(It.IsAny<Bid>(), Ct),
            Times.Never);

        lotRepo.Verify(
            x => x.TryPlaceBidAsync(
                It.IsAny<Guid>(),
                It.IsAny<Guid>(),
                It.IsAny<Guid>(),
                It.IsAny<decimal>(),
                Ct),
            Times.Never);
    }

    [Test]
    public async Task GetBids_ExistingLot_ReturnsBids()
    {
        var lot = LotBuilder.Active();
        var bids = new List<Bid>
        {
            new() { Id = Guid.NewGuid(), LotId = lot.Id, UserId = Guid.NewGuid(), Amount = 1500m },
            new() { Id = Guid.NewGuid(), LotId = lot.Id, UserId = Guid.NewGuid(), Amount = 1700m },
        };

        lotRepo.Setup(x => x.GetByIdAsync(lot.Id, Ct)).ReturnsAsync(lot);
        bidRepo.Setup(x => x.GetForLotAsync(lot.Id, Ct)).ReturnsAsync(bids);

        var action = await lotsController.GetBids(lot.Id, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeAssignableTo<IReadOnlyList<BidResponseDto>>().Subject;
        body.Should().HaveCount(2);
    }

    [Test]
    public async Task GetBids_MissingLot_Returns404()
    {
        lotRepo.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), Ct)).ReturnsAsync((Lot?)null);

        var action = await lotsController.GetBids(Guid.NewGuid(), Ct);

        action.Result.Should().BeOfType<NotFoundResult>();
        bidRepo.Verify(x => x.GetForLotAsync(It.IsAny<Guid>(), Ct), Times.Never);
    }
}