using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Auction.WebApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    IUserRepository users,
    IWalletRepository wallets,
    IOptions<JwtOptions> jwtOptions) : ControllerBase
{
    private readonly JwtOptions jwtOptions = jwtOptions.Value;
    private readonly IUserRepository users = users;
    private readonly IWalletRepository wallets = wallets;

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        if (await users.ExistsAsync(request.Username, ct))
            return BadRequest("User already exists.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password)
        };

        await users.CreateAsync(user, ct);

        await wallets.CreateAsync(new Wallet
        {
            UserId = user.Id,
            AvailableBalance = 5000m
        }, ct);

        return Ok(new AuthResponse(GenerateToken(user), user.Id, user.Username, user.Role.ToString(), user.IsBanned));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await users.GetByUsernameAsync(request.Username, ct);
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return Unauthorized("Неверное имя пользователя или пароль.");

        if (user.IsBanned)
            return StatusCode(StatusCodes.Status403Forbidden, "Ваш аккаунт ЗАБЛОКИРОВАН администратором");
        
        return Ok(new AuthResponse(GenerateToken(user), user.Id, user.Username, user.Role.ToString(), user.IsBanned));
    }

    private string GenerateToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(jwtOptions.ExpirationHours),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}