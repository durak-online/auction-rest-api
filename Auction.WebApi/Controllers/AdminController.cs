using Auction.Contracts.Events;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure;
using AutoMapper;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using Auction.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Auction.Contracts.Commands;

namespace Auction.WebApi.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = nameof(Role.Admin))] 
public class AdminController(
    IUserRepository users,
    ILotRepository lots,
    IWalletRepository wallets,
    IMapper mapper,
    ILogger<AdminController> logger,
    AuctionDbContext db,
    IPublishEndpoint publishEndpoint,
    IOptions<FeatureFlagsOptions>? featureFlags = null) : ControllerBase
{
    private readonly FeatureFlagsOptions features = featureFlags?.Value ?? new FeatureFlagsOptions();
    
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<UserResponseDto>>> GetUsers(CancellationToken ct)
    {
        var allUsers = await users.GetAllAsync(ct);
        return Ok(mapper.Map<IReadOnlyList<UserResponseDto>>(allUsers));
    }

    [HttpPost("users/{id:guid}/toggle-ban")]
    public async Task<IActionResult> ToggleBan(Guid id, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(id, ct);
        if (user == null) return NotFound("Пользователь не найден");
        if (user.Role == Role.Admin) return BadRequest("Нельзя забанить администратора(");

        await users.UpdateBanStatusAsync(id, !user.IsBanned, ct);
        logger.LogInformation("Admin toggled ban for user {UserId}. New status: {IsBanned}", id, !user.IsBanned);

        return Ok(new { isBanned = !user.IsBanned });
    }

    [HttpPost("lots/{id:guid}/cancel")]
    public async Task<IActionResult> CancelLot(Guid id, CancellationToken ct)
    {
        var lot = await lots.GetByIdAsync(id, ct);
        if (lot == null) return NotFound("Лот не найден");
        if (lot.Status == LotStatus.Cancelled) return BadRequest("Лот уже отменен");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        try
        {
            if (lot.Status == LotStatus.Active)
            {
                if (lot.LeaderUserId.HasValue)
                {
                    await wallets.ReleaseReservedAsync(lot.LeaderUserId.Value, lot.CurrentPrice, ct);
                    logger.LogInformation("Admin cancelled active lot {LotId}. Released {Amount} for user {UserId}",
                        lot.Id, lot.CurrentPrice, lot.LeaderUserId.Value);
                }
            }
            else if (lot.Status == LotStatus.Finished)
            {
                if (lot.LeaderUserId.HasValue)
                {
                    await wallets.DepositAsync(lot.LeaderUserId.Value, lot.CurrentPrice, ct);

                    var sellerWallet = await wallets.GetByUserIdAsync(lot.CreatorUserId, ct);
                    if (sellerWallet != null)
                    {
                        //не больше, чем есть (остаток за наш счёт)
                        var amountToDeduct = Math.Min(sellerWallet.AvailableBalance, lot.CurrentPrice);
                        if (amountToDeduct > 0)
                        {
                            await wallets.WithdrawAsync(lot.CreatorUserId, amountToDeduct, ct);
                        }
                        var systemLoss = lot.CurrentPrice - amountToDeduct;
                        logger.LogInformation("Admin cancelled finished lot {LotId}. Buyer refunded {Price}. Seller deducted {Deducted}. System covered loss: {Loss}",
                            lot.Id, lot.CurrentPrice, amountToDeduct, systemLoss);
                    }
                }
            }

            lot.Status = LotStatus.Cancelled;
            lot.LastUpdated = DateTimeOffset.UtcNow;
            lot.LeaderUserId = null; //чтобы лот пропал из ЛК покупателя

            db.Lots.Update(lot);
            await db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
            return Ok();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            logger.LogError(ex, "Failed to cancel lot {LotId}", id);
            return Problem("Не удалось отменить лот");
        }
    }

    [HttpPost("bots/start")]
    public async Task<IActionResult> StartBots([FromQuery, Range(1, 50)] int count = 5, CancellationToken ct = default)
    {
        if (!features.EnableBots)
            return BadRequest("Запуск ботов отключён через feature flag (FeatureFlags:EnableBots)");
        
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await publishEndpoint.Publish(new StartBotsCommand(count), ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Админ запустил {Count} ботов.", count);
        return Ok();
    }

    [HttpPost("bots/stop")]
    public async Task<IActionResult> StopBots(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await publishEndpoint.Publish(new StopBotsCommand());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Админ остановил ботов.");
        return Ok();
    }
}