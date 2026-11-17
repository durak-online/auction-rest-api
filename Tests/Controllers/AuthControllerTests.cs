using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure.Options;
using Auction.WebApi.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Auction.Tests.Controllers;

[TestFixture]
public sealed class AuthControllerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private Mock<IUserRepository> userRepo = null!;
    private Mock<IWalletRepository> walletRepo = null!;
    private AuthController sut = null!;

    [SetUp]
    public void SetUp()
    {
        userRepo = new Mock<IUserRepository>(MockBehavior.Strict);
        walletRepo = new Mock<IWalletRepository>(MockBehavior.Strict);

        var jwtOptions = Options.Create(new JwtOptions
        {
            SecretKey = "super-mega-secret-key-you-cant-guess-it",
            Issuer = "test-issuer",
            Audience = "test-audience",
            ExpirationHours = 1
        });

        sut = new AuthController(userRepo.Object, walletRepo.Object, jwtOptions);
    }

    [Test]
    public async Task Register_ExistingUser_ReturnsBadRequest()
    {
        userRepo.Setup(x => x.ExistsAsync("testuser", Ct)).ReturnsAsync(true);

        var action = await sut.Register(new RegisterRequest("testuser", "password"), Ct);

        var result = action.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        result.Value.Should().Be("User already exists.");

        userRepo.Verify(x => x.CreateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Register_NewUser_CreatesUserAndWallet_ReturnsOk()
    {
        userRepo.Setup(x => x.ExistsAsync("newuser", Ct)).ReturnsAsync(false);
        userRepo.Setup(x => x.CreateAsync(It.IsAny<User>(), Ct)).Returns(Task.CompletedTask);

        walletRepo.Setup(x => x.CreateAsync(It.IsAny<Wallet>(), Ct)).Returns(Task.CompletedTask);

        var action = await sut.Register(new RegisterRequest("newuser", "password"), Ct);

        var result = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = result.Value.Should().BeOfType<AuthResponse>().Subject;

        response.Username.Should().Be("newuser");
        response.Token.Should().NotBeNullOrEmpty();

        userRepo.Verify(x => x.CreateAsync(It.Is<User>(u => u.Username == "newuser"), Ct), Times.Once);
        walletRepo.Verify(x => x.CreateAsync(It.Is<Wallet>(w => w.AvailableBalance == 5000m), Ct), Times.Once);
    }

    [Test]
    public async Task Login_UserNotFound_ReturnsUnauthorized()
    {
        userRepo.Setup(x => x.GetByUsernameAsync("unknown", Ct)).ReturnsAsync((User?)null);

        var action = await sut.Login(new LoginRequest("unknown", "password"), Ct);

        action.Result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Test]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correct_password")
        };

        userRepo.Setup(x => x.GetByUsernameAsync("testuser", Ct)).ReturnsAsync(user);

        var action = await sut.Login(new LoginRequest("testuser", "wrong_password"), Ct);

        action.Result.Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Test]
    public async Task Login_ValidCredentials_ReturnsOkWithToken()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correct_password")
        };

        userRepo.Setup(x => x.GetByUsernameAsync("testuser", Ct)).ReturnsAsync(user);

        var action = await sut.Login(new LoginRequest("testuser", "correct_password"), Ct);

        var result = action.Result.Should().BeOfType<OkObjectResult>().Subject;
        var response = result.Value.Should().BeOfType<AuthResponse>().Subject;

        response.UserId.Should().Be(user.Id);
        response.Token.Should().NotBeNullOrEmpty();
    }
}