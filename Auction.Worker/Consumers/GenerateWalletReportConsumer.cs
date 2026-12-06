using Auction.Contracts.Commands;
using Auction.Contracts.Events;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Worker.Services;
using MassTransit;

namespace Auction.Worker.Consumers;

public class GenerateWalletReportConsumer(
    AuctionDbContext db,
    IPublishEndpoint publishEndpoint,
    WalletReportGenerator reportGenerator,
    ILogger<GenerateWalletReportConsumer> logger) : IConsumer<GenerateWalletReportCommand>
{
    public async Task Consume(ConsumeContext<GenerateWalletReportCommand> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        logger.LogInformation("Starting generate wallet report {ReportId} for {UserId}", msg.ReportId, msg.UserId);

        var report = await db.WalletReports.FindAsync([msg.ReportId], ct);
        if (report == null)
        {
            logger.LogError("No report was found {ReportId}", msg.ReportId);
            return;
        }

        if (report.Status == ReportStatus.Ready || report.Status == ReportStatus.Processing)
        {
            logger.LogInformation("Wallet report {ReportId} is already {Status}. Skipping", report.Id, report.Status);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            report.Status = ReportStatus.Processing;
            await db.SaveChangesAsync(ct);



            report.CsvContent = await reportGenerator.GenerateCsvAsync(msg.UserId, msg.PeriodFrom, msg.PeriodTo, ct);
            report.Status = ReportStatus.Ready;

            await publishEndpoint.Publish(new ReportReadyEvent(report.Id, report.UserId, "Wallet Report"), ct);

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            logger.LogInformation("Wallet report {ReportId} was successfully generated", msg.ReportId);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);

            report.Status = ReportStatus.Failed;
            report.ErrorMessage = ex.Message;
            await db.SaveChangesAsync(ct);

            logger.LogError(ex, "Failed to generate wallet report {ReportId}", msg.ReportId);
            throw;
        }
    }
}