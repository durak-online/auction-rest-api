using Auction.Contracts.Events;
using Auction.Domain.Abstractions;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure;
using AutoMapper;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Diagnostics;
using Auction.Observability;
using System.ComponentModel.DataAnnotations;

namespace Auction.WebApi.Controllers;

[ApiController]
[Route("api/lots")]
[Authorize]
public sealed class LotsController(
    IMapper mapper,
    ILotRepository lots,
    IBidRepository bids,
    IClock clock,
    ILogger<LotsController> logger,
    IWalletRepository wallets,
    IUserRepository users,
    AuctionDbContext db,
    IPublishEndpoint publishEndpoint) : ControllerBase
{
    private readonly IMapper mapper = mapper;
    private readonly ILotRepository lots = lots;
    private readonly IBidRepository bids = bids;
    private readonly IClock clock = clock;
    private readonly ILogger<LotsController> logger = logger;
    private readonly IWalletRepository wallets = wallets;
    private readonly IPublishEndpoint publishEndpoint = publishEndpoint;

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<LotResponseDto>> Create(
        [FromBody] CreateLotDto request, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var user = await users.GetByIdAsync(userId, ct);
        if (user == null || user.IsBanned)
            return StatusCode(StatusCodes.Status403Forbidden, "Ваш аккаунт заблокирован. Создание лотов недоступно");

        var now = clock.UtcNow;
        var lot = new Lot
        {
            Id = Guid.NewGuid(),
            Title = request.Title,
            StartPrice = request.StartPrice,
            CurrentPrice = request.StartPrice,
            EndsAt = now.AddSeconds(request.DurationSeconds),
            CreatedAt = now,
            LastUpdated = now,
            CreatorUserId = userId,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await lots.CreateAsync(lot, ct);
            AuctionTelemetry.LotsCreatedTotal.Add(1);
            logger.LogInformation(
                "Lot created. LotId={LotId}, Title={Title}, StartPrice={StartPrice}, EndsAt={EndsAt}",
                lot.Id, lot.Title, lot.StartPrice, lot.EndsAt);

            var response = mapper.Map<LotResponseDto>(lot);

            await publishEndpoint.Publish(new LotCreatedEvent
            (
                lot.Id,
                lot.Title,
                lot.StartPrice,
                lot.CreatorUserId,
                user.Username,
                lot.CreatedAt,
                lot.EndsAt,
                (LotStatusContract)LotStatus.Active
            ), ct);

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return CreatedAtAction(nameof(GetById), new { id = lot.Id }, response);
        }
        catch (InvalidOperationException)
        {
            await transaction.RollbackAsync(ct);
            return BadRequest($"Lot {lot.Id} already exists");
        }
    }

    /// <summary>Получить лот по id.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous] // тоже, наверное, можно?
    public async Task<ActionResult<LotResponseDto>> GetById(Guid id, CancellationToken ct)
    {
        var lot = await lots.GetByIdAsync(id, ct);
        if (lot is null)
            return NotFound();

        var response = mapper.Map<LotResponseDto>(lot);
        return Ok(response);
    }

    /// <summary>Поставить ставку. Принимается только если выше текущей и торги активны.</summary>
    [HttpPost("{id:guid}/bid")]
    [Authorize]
    public async Task<ActionResult<BidResponseDto>> PlaceBid(
        Guid id, [FromBody] PlaceBidRequestDto request, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var user = await users.GetByIdAsync(userId, ct);
        if (user == null || user.IsBanned)
            return StatusCode(StatusCodes.Status403Forbidden, "Аккаунт заблокирован или удалён");

        var lot = await lots.GetByIdAsync(id, ct);
        if (lot is null)
            return NotFound();

        if (lot.CreatorUserId == userId)
        {
            return BadRequest("Вы не можете делать ставки на свой собственный лот.");
        }
        
        using var activity = AuctionTelemetry.ActivitySource.StartActivity("PlaceBid");
        activity?.SetTag("lot.id", id.ToString());
        activity?.SetTag("bid.amount", request.Amount);
        activity?.SetTag("user.id", userId.ToString());
        
        var isAlreadyLeader = lot.LeaderUserId == userId;
        var oldLeaderId = lot.LeaderUserId;
        var oldPrice = lot.CurrentPrice;

        var amountToReserve = isAlreadyLeader
            ? request.Amount - oldPrice
            : request.Amount;

        if (amountToReserve <= 0)
            return BadRequest("Новая ставка должна быть выше текущей.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var reserved = await wallets.TryReserveAsync(userId, amountToReserve, ct);
            if (!reserved)
            {
                await transaction.RollbackAsync(ct);
                return BadRequest("Недостаточно средств на балансе для этой ставки.");
            }

            var now = clock.UtcNow;

            var bid = new Bid
            {
                Id = Guid.NewGuid(),
                LotId = id,
                UserId = userId,
                Amount = request.Amount,
                PlacedAt = now,
                Status = BidStatus.Pending,
            };

            var result = await lots.TryPlaceBidAsync(id, bid.Id, userId, request.Amount, ct);
            AuctionTelemetry.BidsTotal.Add(1, new KeyValuePair<string, object?>("status", result.Accepted ? "accepted" : "rejected"));
            activity?.SetTag("bid.accepted", result.Accepted);

            bid.Status = result.Accepted ? BidStatus.Accepted : BidStatus.Rejected;

            if (result.Accepted)
            {
                if (oldLeaderId.HasValue && oldLeaderId.Value != userId)
                {
                    await wallets.ReleaseReservedAsync(oldLeaderId.Value, oldPrice, ct);

                    var oldLeaderWallet = await wallets.GetByUserIdAsync(oldLeaderId.Value, ct);
                    if (oldLeaderWallet != null)
                    {
                        await publishEndpoint.Publish(new WalletBalanceChangedEvent
                        {
                            UserId = oldLeaderWallet.UserId,
                            AvailableBalance = oldLeaderWallet.AvailableBalance,
                            ReservedBalance = oldLeaderWallet.ReservedBalance,
                            UpdatedAt = DateTimeOffset.UtcNow
                        }, ct);
                    }
                }

                logger.LogInformation(
                    "Bid accepted. LotId={LotId}, BidId={BidId}, UserId={UserId}, Amount={Amount}, NewPrice={NewPrice}",
                    id, bid.Id, userId, request.Amount, result.CurrentPrice);
            }
            else
            {
                await wallets.ReleaseReservedAsync(userId, amountToReserve, ct);

                var rejectedBidderWallet = await wallets.GetByUserIdAsync(userId, ct);
                if (rejectedBidderWallet != null)
                {
                    await publishEndpoint.Publish(new WalletBalanceChangedEvent
                    {
                        UserId = rejectedBidderWallet.UserId,
                        AvailableBalance = rejectedBidderWallet.AvailableBalance,
                        ReservedBalance = rejectedBidderWallet.ReservedBalance,
                        UpdatedAt = DateTimeOffset.UtcNow
                    }, ct);
                }

                logger.LogWarning(
                    "Bid rejected. LotId={LotId}, BidId={BidId}, UserId={UserId}, Amount={Amount}, CurrentPrice={CurrentPrice}",
                    id, bid.Id, userId, request.Amount, result.CurrentPrice);
            }

            await bids.CreateAsync(bid, ct);

            await publishEndpoint.Publish(new BidPlacedEvent
            {
                LotId = id,
                BidId = bid.Id,
                UserId = userId,
                Username = user.Username,
                NewPrice = bid.Amount,
                PlacedAt = bid.PlacedAt,
                Status = (BidStatusContract)bid.Status
            }, ct);
            
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            
            return Ok(mapper.Map<BidResponseDto>(bid));
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync(ct);
            logger.LogWarning(ex, "Concurrency conflict placing bid for Lot {LotId}", id);
            return Conflict("Ставка не принята: состояние лота изменилось");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            logger.LogError(ex, "Error placing bid for Lot {LotId}", id);
            return Problem("Ошибка при обработке ставки");
        }
    }

    [HttpGet("{id:guid}/bids")]
    public async Task<ActionResult<IReadOnlyList<BidResponseDto>>> GetBids(Guid id, CancellationToken ct)
    {
        var lot = await lots.GetByIdAsync(id, ct);
        if (lot is null)
            return NotFound();

        var lotBids = await bids.GetForLotAsync(id, ct);

        return Ok(mapper.Map<IReadOnlyList<BidResponseDto>>(lotBids));
    }

    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<LotResponseDto>>> GetActiveLots(
    [FromQuery, Range(1, int.MaxValue)] int page = 1,
    [FromQuery, Range(1, 100)] int pageSize = 20,
    CancellationToken ct = default)
    {
        var (items, totalCount) = await lots.GetActiveLotsAsync(page, pageSize, ct);

        var response = new PagedResult<LotResponseDto>
        {
            Items = mapper.Map<IReadOnlyList<LotResponseDto>>(items),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
        return Ok(response);
    }

    [HttpGet("finished")]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<LotResponseDto>>> GetFinishedLots(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken ct = default)
    {
        var (items, totalCount) = await lots.GetFinishedLotsAsync(page, pageSize, ct);
        var response = new PagedResult<LotResponseDto>
        {
            Items = mapper.Map<IReadOnlyList<LotResponseDto>>(items),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
        return Ok(response);
    }

    [HttpGet("won")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<LotResponseDto>>> GetWonLots(CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var lots = await this.lots.GetWonLotsAsync(userId, ct);
        return Ok(mapper.Map<IReadOnlyList<LotResponseDto>>(lots));
    }
}