using System.Security.Claims;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure;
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
public sealed class AdminControllerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private Mock<IUserRepository> userRepo = null!;
    private Mock<ILotRepository> lotRepo = null!;
    private Mock<IWalletRepository> walletRepo = null!;
    private IMapper mapper = null!;
    private AuctionDbContext db = null!;
    private AdminController sut = null!;

    [SetUp]
    public void SetUp()
    {
        userRepo = new Mock<IUserRepository>(MockBehavior.Strict);
        lotRepo = new Mock<ILotRepository>(MockBehavior.Strict);
        walletRepo = new Mock<IWalletRepository>(MockBehavior.Strict);

        var config = new MapperConfiguration(cfg => cfg.AddProfile<UserProfile>(), NullLoggerFactory.Instance);
        mapper = config.CreateMapper();

        var dbOptions = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        db = new AuctionDbContext(dbOptions);

        sut = new AdminController(
            userRepo.Object,
            lotRepo.Object,
            walletRepo.Object,
            mapper,
            NullLogger<AdminController>.Instance,
            db,
            new Mock<IPublishEndpoint>().Object);

        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider.Setup(x => x.GetService(typeof(AuctionDbContext))).Returns(db);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, "Admin")
        }, "TestAuth"));

        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = principal,
                RequestServices = serviceProvider.Object
            }
        };
    }

    [TearDown]
    public void TearDown()
    {
        db.Dispose();
    }

    [Test]
    public async Task GetUsers_ReturnsMappedUsers()
    {
        var users = new List<User>
        {
            new() { Id = Guid.NewGuid(), Username = "user1" },
            new() { Id = Guid.NewGuid(), Username = "user2" }
        };
        userRepo.Setup(x => x.GetAllAsync(Ct)).ReturnsAsync(users);

        var action = await sut.GetUsers(Ct);

        var ok = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeAssignableTo<IReadOnlyList<UserResponseDto>>().Subject;
        body.Should().HaveCount(2);
    }

    [Test]
    public async Task ToggleBan_UserNotFound_ReturnsNotFound()
    {
        userRepo.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), Ct)).ReturnsAsync((User?)null);

        var action = await sut.ToggleBan(Guid.NewGuid(), Ct);

        var result = action.Should().BeOfType<NotFoundObjectResult>().Subject;
        result.Value.Should().Be("Пользователь не найден");
    }

    [Test]
    public async Task ToggleBan_ValidUser_TogglesAndReturnsOk()
    {
        var user = new User { Id = Guid.NewGuid(), Role = Role.User, IsBanned = false };
        userRepo.Setup(x => x.GetByIdAsync(user.Id, Ct)).ReturnsAsync(user);
        userRepo.Setup(x => x.UpdateBanStatusAsync(user.Id, true, Ct)).Returns(Task.CompletedTask);

        var action = await sut.ToggleBan(user.Id, Ct);

        var ok = action.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value!.GetType().GetProperty("isBanned")!.GetValue(ok.Value).Should().Be(true);
    }

    [Test]
    public async Task CancelLot_AlreadyCancelled_ReturnsBadRequest()
    {
        var lot = new Lot { Id = Guid.NewGuid(), Status = LotStatus.Cancelled };
        lotRepo.Setup(x => x.GetByIdAsync(lot.Id, Ct)).ReturnsAsync(lot);

        var action = await sut.CancelLot(lot.Id, Ct);

        var result = action.Should().BeOfType<BadRequestObjectResult>().Subject;
        result.Value.Should().Be("Лот уже отменен");
    }

    [Test]
    public async Task ToggleBan_TargetIsAdmin_ReturnsBadRequest()
    {
        var adminUser = new User { Id = Guid.NewGuid(), Role = Role.Admin };
        userRepo.Setup(x => x.GetByIdAsync(adminUser.Id, Ct)).ReturnsAsync(adminUser);

        var action = await sut.ToggleBan(adminUser.Id, Ct);

        var result = action.Should().BeOfType<BadRequestObjectResult>().Subject;
        result.Value.Should().Be("Нельзя забанить администратора(");
    }

    [Test]
    public async Task CancelLot_ActiveLot_WithLeader_ReleasesReservedAndCancels()
    {
        var lotId = Guid.NewGuid();
        var leaderId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();

        db.Users.Add(new User { Id = leaderId, Username = "leader" });
        db.Users.Add(new User { Id = creatorId, Username = "creator" });

        var lot = new Lot
        {
            Id = lotId,
            Title = "Test Lot",
            Status = LotStatus.Active,
            LeaderUserId = leaderId,
            CreatorUserId = creatorId,
            CurrentPrice = 1500m
        };
        db.Lots.Add(lot);
        await db.SaveChangesAsync();

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);
        walletRepo.Setup(x => x.ReleaseReservedAsync(leaderId, 1500m, Ct)).Returns(Task.CompletedTask);

        var action = await sut.CancelLot(lotId, Ct);

        action.Should().BeOfType<OkResult>();
        lot.Status.Should().Be(LotStatus.Cancelled);
        lot.LeaderUserId.Should().BeNull();
        walletRepo.Verify(x => x.ReleaseReservedAsync(leaderId, 1500m, Ct), Times.Once);
    }

    [Test]
    public async Task CancelLot_FinishedLot_RefundsBuyerAndDeductsSeller()
    {
        var lotId = Guid.NewGuid();
        var buyerId = Guid.NewGuid();
        var sellerId = Guid.NewGuid();

        db.Users.Add(new User { Id = buyerId, Username = "buyer" });
        db.Users.Add(new User { Id = sellerId, Username = "seller" });

        var lot = new Lot
        {
            Id = lotId,
            Title = "Test Lot",
            Status = LotStatus.Finished,
            LeaderUserId = buyerId,
            CreatorUserId = sellerId,
            CurrentPrice = 2000m
        };
        db.Lots.Add(lot);
        await db.SaveChangesAsync();

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);

        var sellerWallet = new Wallet { UserId = sellerId, AvailableBalance = 5000m };
        walletRepo.Setup(x => x.GetByUserIdAsync(sellerId, Ct)).ReturnsAsync(sellerWallet);

        walletRepo.Setup(x => x.DepositAsync(buyerId, 2000m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.WithdrawAsync(sellerId, 2000m, Ct)).Returns(Task.CompletedTask);

        var action = await sut.CancelLot(lotId, Ct);

        action.Should().BeOfType<OkResult>();
        lot.Status.Should().Be(LotStatus.Cancelled);

        walletRepo.Verify(x => x.DepositAsync(buyerId, 2000m, Ct), Times.Once);
        walletRepo.Verify(x => x.WithdrawAsync(sellerId, 2000m, Ct), Times.Once);
    }

    [Test]
    public async Task CancelLot_FinishedLot_SellerHasLessMoney_WithdrawsOnlyAvailable()
    {
        var lotId = Guid.NewGuid();
        var buyerId = Guid.NewGuid();
        var sellerId = Guid.NewGuid();

        db.Users.Add(new User { Id = buyerId, Username = "buyer" });
        db.Users.Add(new User { Id = sellerId, Username = "seller" });

        var lot = new Lot
        {
            Id = lotId,
            Title = "Test Lot",
            Status = LotStatus.Finished,
            LeaderUserId = buyerId,
            CreatorUserId = sellerId,
            CurrentPrice = 2000m
        };
        db.Lots.Add(lot);
        await db.SaveChangesAsync();

        lotRepo.Setup(x => x.GetByIdAsync(lotId, Ct)).ReturnsAsync(lot);

        var sellerWallet = new Wallet { UserId = sellerId, AvailableBalance = 300m };
        walletRepo.Setup(x => x.GetByUserIdAsync(sellerId, Ct)).ReturnsAsync(sellerWallet);

        walletRepo.Setup(x => x.DepositAsync(buyerId, 2000m, Ct)).Returns(Task.CompletedTask);
        walletRepo.Setup(x => x.WithdrawAsync(sellerId, 300m, Ct)).Returns(Task.CompletedTask);

        var action = await sut.CancelLot(lotId, Ct);

        action.Should().BeOfType<OkResult>();

        walletRepo.Verify(x => x.DepositAsync(buyerId, 2000m, Ct), Times.Once);
        walletRepo.Verify(x => x.WithdrawAsync(sellerId, 300m, Ct), Times.Once);
    }
}