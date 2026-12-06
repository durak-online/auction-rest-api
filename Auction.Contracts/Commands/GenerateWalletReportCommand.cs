namespace Auction.Contracts.Commands;

public record GenerateWalletReportCommand(
    Guid ReportId, 
    Guid UserId, 
    DateTimeOffset PeriodFrom, 
    DateTimeOffset PeriodTo
);
