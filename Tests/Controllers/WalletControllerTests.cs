using System.Security.Claims;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.WebApi.Controllers;
using AutoMapper;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;

namespace Auction.Tests.Controllers;

[TestFixture]
public sealed class WalletControllerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly Guid DefaultUserId = Guid.NewGuid();

    private Mock<IWalletRepository> walletRepo = null!;
    private Mock<IMapper> mapper = null!;
    private WalletController sut = null!;

    [SetUp]
    public void SetUp()
    {
        walletRepo = new Mock<IWalletRepository>(MockBehavior.Strict);
        mapper = new Mock<IMapper>(MockBehavior.Strict);

        sut = new WalletController(
            walletRepo.Object,
            mapper.Object,
            NullLogger<WalletController>.Instance);

        var claims = new List<Claim> { new Claim(ClaimTypes.NameIdentifier, DefaultUserId.ToString()) };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
    }

    [Test]
    public async Task GetWallet_ExistingWallet_ReturnsOk()
    {
        var wallet = new Wallet { UserId = DefaultUserId, AvailableBalance = 1000m };
        var dto = new WalletResponseDto(DefaultUserId, 1000m, 0m, 1000m);

        walletRepo.Setup(x => x.GetByUserIdAsync(DefaultUserId, Ct)).ReturnsAsync(wallet);
        mapper.Setup(m => m.Map<WalletResponseDto>(wallet)).Returns(dto);

        var action = await sut.GetWallet(Ct);

        var result = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        result.Value.Should().Be(dto);
    }

    [Test]
    public async Task GetWallet_MissingWallet_ReturnsNotFound()
    {
        walletRepo.Setup(x => x.GetByUserIdAsync(DefaultUserId, Ct)).ReturnsAsync((Wallet?)null);

        var action = await sut.GetWallet(Ct);

        action.Result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Test]
    public async Task Deposit_ValidRequest_UpdatesBalanceAndReturnsOk()
    {
        var wallet = new Wallet { UserId = DefaultUserId, AvailableBalance = 1000m };
        var updatedWallet = new Wallet { UserId = DefaultUserId, AvailableBalance = 1500m };
        var dto = new WalletResponseDto(DefaultUserId, 1500m, 0m, 1500m);

        walletRepo.SetupSequence(x => x.GetByUserIdAsync(DefaultUserId, Ct))
            .ReturnsAsync(wallet)
            .ReturnsAsync(updatedWallet);

        walletRepo.Setup(x => x.DepositAsync(DefaultUserId, 500m, Ct)).Returns(Task.CompletedTask);
        mapper.Setup(m => m.Map<WalletResponseDto>(updatedWallet)).Returns(dto);

        var action = await sut.Deposit(new DepositRequestDto { Amount = 500m }, Ct);

        var result = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        result.Value.Should().Be(dto);

        walletRepo.Verify(x => x.DepositAsync(DefaultUserId, 500m, Ct), Times.Once);
    }

    [Test]
    public async Task ApplyBetResult_ValidRequest_CallsRepositoryAndReturnsOk()
    {
        var request = new BetResultRequestDto(100m, 200m);

        walletRepo.Setup(x => x.ApplyBetResultAsync(DefaultUserId, 100m, 200m, Ct)).ReturnsAsync(true);

        var action = await sut.ApplyBetResult(request, Ct);

        action.Should().BeOfType<OkResult>();
        walletRepo.Verify(x => x.ApplyBetResultAsync(DefaultUserId, 100m, 200m, Ct), Times.Once);
    }
    
    [Test]
    public async Task ApplyBetResult_InsufficientFunds_ReturnsBadRequest()
    {
        var request = new BetResultRequestDto(1000m, 2000m);

        walletRepo.Setup(x => x.ApplyBetResultAsync(DefaultUserId, 1000m, 2000m, Ct)).ReturnsAsync(false);

        var action = await sut.ApplyBetResult(request, Ct);

        action.Should().BeOfType<BadRequestObjectResult>();
    }

    [Test]
    public async Task Bailout_ValidRequest_Deposits1000AndReturnsOk()
    {
        walletRepo.Setup(x => x.DepositAsync(DefaultUserId, 1000m, Ct)).Returns(Task.CompletedTask);

        var action = await sut.Bailout(Ct);

        action.Should().BeOfType<OkResult>();
        walletRepo.Verify(x => x.DepositAsync(DefaultUserId, 1000m, Ct), Times.Once);
    }
}