using Auction.Contracts.Commands;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Auction.Infrastructure;
using AutoMapper;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Auction.WebApi.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController(
    IMapper mapper,
    AuctionDbContext db,
    IPublishEndpoint publishEndpoint,
    ILogger<ReportsController> logger) : ControllerBase
{
    private readonly IMapper mapper = mapper;
    private readonly AuctionDbContext db = db;
    private readonly IPublishEndpoint publishEndpoint = publishEndpoint;
    private readonly ILogger<ReportsController> logger = logger;

    [HttpPost("wallet")]
    [Authorize]
    public async Task<IActionResult> RequestWalletReport([FromQuery] DateTimeOffset from, [FromQuery] DateTimeOffset to, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var report = new WalletReport { Id = Guid.NewGuid(), UserId = userId };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.WalletReports.Add(report);
            await publishEndpoint.Publish(new GenerateWalletReportCommand(report.Id, userId, from, to), ct);

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            logger.LogError("Can't create WalletReport task: {Ex}", ex);
            return Problem($"Can't create wallet report. Server error");
        }

        return Accepted(new WalletReportAcceptedDto(report.Id));
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<IActionResult> GetReportStatus(Guid id, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return Unauthorized();

        var report = await db.WalletReports.FindAsync([id], ct);
        if (report == null) 
            return NotFound();

        if (report.UserId != userId) 
            return Forbid("This isn't your report");

        return Ok(mapper.Map<WalletReportResponseDto>(report));
    }
}
