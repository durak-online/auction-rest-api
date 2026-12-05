using System.Security.Claims;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Auction.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Auction.WebApi.Controllers;

[ApiController]
[Route("api/wallet")]
[Authorize]
public sealed class WalletController(
    IWalletRepository wallets,
    IMapper mapper,
    ILogger<WalletController> logger,
    IOptions<FeatureFlagsOptions>? featureFlags = null) : ControllerBase
{
    private readonly IWalletRepository wallets = wallets;
    private readonly IMapper mapper = mapper;
    private readonly ILogger<WalletController> logger = logger;
    private readonly FeatureFlagsOptions features = featureFlags?.Value ?? new FeatureFlagsOptions();

    /// <summary> Получить баланс текущего пользователя </summary>
    [HttpGet]
    public async Task<ActionResult<WalletResponseDto>> GetWallet(CancellationToken ct)
    {
        var userId = GetUserId();

        var wallet = await wallets.GetByUserIdAsync(userId, ct);
        if (wallet is null)
            return NotFound("Кошелек не найден");

        return Ok(mapper.Map<WalletResponseDto>(wallet));
    }

    /// <summary> Пополнить баланс </summary>
    [HttpPost("deposit")]
    public async Task<ActionResult<WalletResponseDto>> Deposit(
        [FromBody] DepositRequestDto request,
        CancellationToken ct)
    {
        var userId = GetUserId();

        var wallet = await wallets.GetByUserIdAsync(userId, ct);
        if (wallet is null)
            return NotFound("Кошелек не найден");

        await wallets.DepositAsync(userId, request.Amount, ct);

        logger.LogInformation(
            "User {UserId} deposited {Amount}.",
            userId, request.Amount);

        var updatedWallet = await wallets.GetByUserIdAsync(userId, ct);
        return Ok(mapper.Map<WalletResponseDto>(updatedWallet));
    }

    [HttpPost("bet-result")]
    public async Task<IActionResult> ApplyBetResult([FromBody] BetResultRequestDto request, CancellationToken ct)
    {
        if (!features.EnableSlotMachine)
            return BadRequest("Функция казино временно отключена");
        
        var userId = GetUserId();
        var applied = await wallets.ApplyBetResultAsync(userId, request.BetAmount, request.Payout, ct);
        if (!applied)
            return BadRequest("Недостаточно средств на балансе для этой ставки");

        return Ok();
    }

    [HttpPost("bailout")]
    public async Task<IActionResult> Bailout(CancellationToken ct)
    {
        if (!features.EnableBailout)
            return BadRequest("Спонсорская помощь временно отключена");
        
        var userId = GetUserId();
        // Спонсорская помощь банкротам
        await wallets.DepositAsync(userId, 1000m, ct);
        return Ok();
    }

    private Guid GetUserId()
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier)
                           ?? User.FindFirstValue("sub");

        if (string.IsNullOrEmpty(userIdString) || !Guid.TryParse(userIdString, out var userId))
        {
            throw new UnauthorizedAccessException("Неверный формат ID пользователя в токене");
        }

        return userId;
    }
}