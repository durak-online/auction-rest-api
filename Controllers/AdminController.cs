using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Auction.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(
    IUserRepository users,
    ILotRepository lots,
    IWalletRepository wallets,
    IMapper mapper,
    ILogger<AdminController> logger) : ControllerBase
{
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
        if (user.Role == "Admin") return BadRequest("Нельзя забанить администратора(");

        await users.UpdateBanStatusAsync(id, !user.IsBanned, ct);
        logger.LogInformation("Admin toggled ban for user {UserId}. New status: {IsBanned}", id, !user.IsBanned);

        return Ok(new { isBanned = !user.IsBanned });
    }

    [HttpPost("lots/{id:guid}/cancel")]
    [Transactional] // транзакция, т.к. возвращаем деньги
    public async Task<IActionResult> CancelLot(Guid id, CancellationToken ct)
    {
        var lot = await lots.GetByIdAsync(id, ct);
        if (lot == null) return NotFound("Лот не найден");
        if (lot.Status != LotStatus.Active) return BadRequest("Отменить можно только активный лот");
        
        if (lot.LeaderUserId.HasValue)
        {
            await wallets.ReleaseReservedAsync(lot.LeaderUserId.Value, lot.CurrentPrice, ct);
            logger.LogInformation("Admin cancelled lot {LotId}. Refunded {Amount} to user {UserId}",
                lot.Id, lot.CurrentPrice, lot.LeaderUserId.Value);
        }
        
        var db = HttpContext.RequestServices.GetRequiredService<AuctionDbContext>();
        lot.Status = LotStatus.Cancelled;
        lot.LastUpdated = DateTimeOffset.UtcNow;
        lot.LeaderUserId = null; // лидера нет и не будет, всё отменилось

        await db.SaveChangesAsync(ct);

        return Ok();
    }
}