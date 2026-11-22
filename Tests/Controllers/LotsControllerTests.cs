using System.Security.Claims;
using Auction.Contracts.Events;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Tests.Fixtures;
using Auction.WebApi.Controllers;
using Auction.WebApi.Mapping;
using AutoMapper;
using FluentAssertions;
using MassTransit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;

namespace Auction.Tests.Controllers;

[TestFixture]
public sealed class LotsControllerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static readonly Guid DefaultUserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherUserId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private Mock<ILotRepository> lotRepo = null!;
    private Mock<IBidRepository> bidRepo = null!;
    private Mock<IWalletRepository> walletRepo = null!;
    private FakeClock clock = null!;
    private IMapper mapper = null!;
    private LotsController lotsController = null!;
    private Mock<IUserRepository> userRepo = null!;
    private AuctionDbContext db = null!;
    private Mock<IPublishEndpoint> publishEndpointMock = null!;

    [SetUp]
    public void SetUp()
    {
        lotRepo = new Mock<ILotRepository>(MockBehavior.Strict);
        bidRepo = new Mock<IBidRepository>(MockBehavior.Strict);
        walletRepo = new Mock<IWalletRepository>(MockBehavior.Strict);
        userRepo = new Mock<IUserRepository>(MockBehavior.Strict);
        clock = new FakeClock();

        var config = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<LotProfile>();
            cfg.AddProfile<BidProfile>();
        }, NullLoggerFactory.Instance);
        config.AssertConfigurationIsValid();
        mapper = config.CreateMapper();

        var dbOptions = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        db = new AuctionDbContext(dbOptions);
        publishEndpointMock = new Mock<IPublishEndpoint>();

        lotsController = new LotsController(
            mapper,
            lotRepo.Object,
            bidRepo.Object,
            clock,
            NullLogger<LotsController>.Instance,
            walletRepo.Object,
            userRepo.Object,
            db,
            publishEndpointMock.Object);

        SetUser(DefaultUserId);
    }

    [TearDown]
    public void TearDown()
    {
        db.Dispose();
    }

    private void SetUser(Guid userId)
    {
        var claims = new List<Claim> { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        userRepo.Setup(x => x.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = userId, Username = "test_user", IsBanned = false });

        lotsController.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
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
        body.CreatorUserId.Should().Be(DefaultUserId);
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
        captured.CreatorUserId.Should().Be(DefaultUserId);

        lotRepo.Verify(x => x.CreateAsync(It.IsAny<Lot>(), Ct), Times.Once);
    }

    [Test]
    public async Task Create_ValidRequest_PublishesLotCreatedEvent()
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

        await lotsController.Create(request, Ct);

        publishEndpointMock.Verify(x => x.Publish(
            It.Is<LotCreatedEvent>(e =>
                e.Title == "Sega" &&
                e.StartPrice == 1000m &&
                e.CreatorId == DefaultUserId),
            It.IsAny<CancellationToken>()), Times.Once);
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
            .ReturnsAsync(LotBuilder.Active(id: lotId, creatorUserId: OtherUserId));

        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        walletRepo
            .Setup(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct))
            .ReturnsAsync(true);

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<BidResponseDto>().Subject;
        body.Status.Should().Be(BidStatus.Accepted);
        body.LotId.Should().Be(lotId);

        publishEndpointMock.Verify(x => x.Publish(
            It.Is<BidPlacedEvent>(e => e.LotId == lotId && e.NewPrice == 1500m && e.Status == BidStatusContract.Accepted),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task PlaceBid_Rejected_ReturnsRejectedBid()
    {
        var lotId = Guid.NewGuid();

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId, creatorUserId: OtherUserId));

        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1200m, Ct))
            .ReturnsAsync(BidAttemptResult.Reject(1500m));

        walletRepo.Setup(x => x.TryReserveAsync(DefaultUserId, 1200m, Ct)).ReturnsAsync(true);
        walletRepo.Setup(x => x.ReleaseReservedAsync(DefaultUserId, 1200m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.GetByUserIdAsync(DefaultUserId, Ct))
            .ReturnsAsync(new Wallet { UserId = DefaultUserId, AvailableBalance = 5000m, ReservedBalance = 0m });

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1200m }, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<BidResponseDto>().Subject;
        body.Status.Should().Be(BidStatus.Rejected);

        publishEndpointMock.Verify(x => x.Publish(
            It.Is<WalletBalanceChangedEvent>(e => e.UserId == DefaultUserId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task PlaceBid_PersistsBidBeforeTryingToPlace()
    {
        var lotId = Guid.NewGuid();
        Bid? captured = null;

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId, creatorUserId: OtherUserId));

        bidRepo
            .Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct))
            .Callback<Bid, CancellationToken>((b, _) => captured = b)
            .Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        walletRepo
            .Setup(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct))
            .ReturnsAsync(true);

        await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        captured.Should().NotBeNull();
        captured!.LotId.Should().Be(lotId);
        captured.Amount.Should().Be(1500m);

        bidRepo.Verify(x => x.CreateAsync(It.IsAny<Bid>(), Ct), Times.Once);
        lotRepo.Verify(x => x.TryPlaceBidAsync(
            lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct), Times.Once);
    }

    [Test]
    public async Task PlaceBid_UsesSameBidIdForPersistAndAttempt()
    {
        var lotId = Guid.NewGuid();
        var persistedBidId = Guid.Empty;
        var attemptedBidId = Guid.Empty;

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync(LotBuilder.Active(id: lotId, creatorUserId: OtherUserId));

        bidRepo
            .Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct))
            .Callback<Bid, CancellationToken>((b, _) => persistedBidId = b.Id)
            .Returns(Task.CompletedTask);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct))
            .Callback<Guid, Guid, Guid, decimal, CancellationToken>(
                (_, bidId, _, _, _) => attemptedBidId = bidId)
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        walletRepo
            .Setup(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct))
            .ReturnsAsync(true);

        await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        persistedBidId.Should().NotBe(Guid.Empty);
        attemptedBidId.Should().Be(persistedBidId);
    }

    [Test]
    public async Task PlaceBid_NotExisting_ReturnsNotFound()
    {
        var lotId = Guid.NewGuid();

        lotRepo
            .Setup(x => x.GetByIdAsync(lotId, Ct))
            .ReturnsAsync((Lot?)null);

        var action = await lotsController.PlaceBid(
            lotId,
            new PlaceBidRequestDto { Amount = 1500m },
            Ct);

        action.Result.Should().BeOfType<NotFoundResult>();

        bidRepo.Verify(x => x.CreateAsync(It.IsAny<Bid>(), Ct), Times.Never);
        lotRepo.Verify(x => x.TryPlaceBidAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<decimal>(), Ct), Times.Never);
    }

    [Test]
    public async Task GetBids_ExistingLot_ReturnsBids()
    {
        var lot = LotBuilder.Active();
        var lotBids = new List<Bid>
        {
            new() { Id = Guid.NewGuid(), LotId = lot.Id, UserId = Guid.NewGuid(), Amount = 1500m },
            new() { Id = Guid.NewGuid(), LotId = lot.Id, UserId = Guid.NewGuid(), Amount = 1700m },
        };

        lotRepo.Setup(x => x.GetByIdAsync(lot.Id, Ct)).ReturnsAsync(lot);
        bidRepo.Setup(x => x.GetForLotAsync(lot.Id, Ct)).ReturnsAsync(lotBids);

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

    [Test]
    public async Task PlaceBid_CreatorTriesToBidOwnLot_ReturnsBadRequest()
    {
        var lotId = Guid.NewGuid();
        var lot = LotBuilder.Active(id: lotId, creatorUserId: DefaultUserId);
        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        var badRequest = action.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().Be("Вы не можете делать ставки на свой собственный лот.");

        bidRepo.Verify(x => x.CreateAsync(It.IsAny<Bid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task GetWonLots_ReturnsLotsForCurrentUser()
    {
        var wonLots = new List<Lot> { LotBuilder.Finished(Guid.NewGuid(), leaderUserId: DefaultUserId) };

        lotRepo.Setup(x => x.GetWonLotsAsync(DefaultUserId, Ct)).ReturnsAsync(wonLots);

        var action = await lotsController.GetWonLots(Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeAssignableTo<IReadOnlyList<LotResponseDto>>().Subject;
        body.Should().HaveCount(1);
        body[0].Id.Should().Be(wonLots[0].Id);
    }

    [Test]
    public async Task UnauthorizedUser_PlaceBid_ReturnsUnauthorized()
    {
        lotsController.ControllerContext.HttpContext.User = new ClaimsPrincipal();

        var action = await lotsController.PlaceBid(Guid.NewGuid(), new PlaceBidRequestDto { Amount = 100m }, Ct);

        action.Result.Should().BeOfType<UnauthorizedResult>();
    }

    [Test]
    public async Task PlaceBid_Accepted_ReservesFundsAndReturnsAccepted()
    {
        var lotId = Guid.NewGuid();
        var lot = LotBuilder.Active(id: lotId, creatorUserId: OtherUserId, currentPrice: 1000m);

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);
        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);

        walletRepo.Setup(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct)).ReturnsAsync(true);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<BidResponseDto>().Subject;
        body.Status.Should().Be(BidStatus.Accepted);

        walletRepo.Verify(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct), Times.Once);
    }

    [Test]
    public async Task PlaceBid_Accepted_WithPreviousLeader_ReleasesOldLeaderFundsAndPublishesEvent()
    {
        var lotId = Guid.NewGuid();
        var oldLeaderId = Guid.NewGuid();
        var lot = LotBuilder.Active(
            id: lotId,
            creatorUserId: OtherUserId,
            currentPrice: 1000m,
            leaderUserId: oldLeaderId);

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);
        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);

        walletRepo.Setup(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct)).ReturnsAsync(true);
        lotRepo.Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        walletRepo.Setup(x => x.ReleaseReservedAsync(oldLeaderId, 1000m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.GetByUserIdAsync(oldLeaderId, Ct))
            .ReturnsAsync(new Wallet { UserId = oldLeaderId, AvailableBalance = 5000m, ReservedBalance = 0m });

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        action.Result.Should().BeOfType<OkObjectResult>();

        walletRepo.Verify(x => x.ReleaseReservedAsync(oldLeaderId, 1000m, Ct), Times.Once);
        publishEndpointMock.Verify(x => x.Publish(
            It.Is<WalletBalanceChangedEvent>(e => e.UserId == oldLeaderId && e.AvailableBalance == 5000m),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task PlaceBid_SelfOutbid_ReservesOnlyDifference()
    {
        var lotId = Guid.NewGuid();
        var lot = LotBuilder.Active(id: lotId, creatorUserId: OtherUserId, currentPrice: 1000m, leaderUserId: DefaultUserId);

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);
        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);

        walletRepo.Setup(x => x.TryReserveAsync(DefaultUserId, 500m, Ct)).ReturnsAsync(true);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1500m, Ct))
            .ReturnsAsync(BidAttemptResult.Success(1500m));

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        action.Result.Should().BeOfType<OkObjectResult>();

        walletRepo.Verify(x => x.TryReserveAsync(DefaultUserId, 500m, Ct), Times.Once);
    }

    [Test]
    public async Task PlaceBid_RejectedByLotLogic_RefundsReservedAmount()
    {
        var lotId = Guid.NewGuid();
        var lot = LotBuilder.Active(id: lotId, creatorUserId: OtherUserId, currentPrice: 1000m);

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);
        bidRepo.Setup(x => x.CreateAsync(It.IsAny<Bid>(), Ct)).Returns(Task.CompletedTask);

        walletRepo.Setup(x => x.TryReserveAsync(DefaultUserId, 1200m, Ct)).ReturnsAsync(true);

        lotRepo
            .Setup(x => x.TryPlaceBidAsync(lotId, It.IsAny<Guid>(), DefaultUserId, 1200m, Ct))
            .ReturnsAsync(BidAttemptResult.Reject(1500m));

        walletRepo.Setup(x => x.ReleaseReservedAsync(DefaultUserId, 1200m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.GetByUserIdAsync(DefaultUserId, Ct))
            .ReturnsAsync(new Wallet { UserId = DefaultUserId, AvailableBalance = 5000m, ReservedBalance = 0m });

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1200m }, Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<BidResponseDto>().Subject;
        body.Status.Should().Be(BidStatus.Rejected);

        walletRepo.Verify(x => x.ReleaseReservedAsync(DefaultUserId, 1200m, Ct), Times.Once);
    }

    [Test]
    public async Task PlaceBid_NotEnoughFunds_ReturnsBadRequest()
    {
        var lotId = Guid.NewGuid();
        var lot = LotBuilder.Active(id: lotId, creatorUserId: OtherUserId, currentPrice: 1000m);
        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);

        walletRepo.Setup(x => x.TryReserveAsync(DefaultUserId, 1500m, Ct)).ReturnsAsync(false);

        var action = await lotsController.PlaceBid(lotId, new PlaceBidRequestDto { Amount = 1500m }, Ct);

        action.Result.Should().BeOfType<BadRequestObjectResult>();

        bidRepo.Verify(x => x.CreateAsync(It.IsAny<Bid>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}