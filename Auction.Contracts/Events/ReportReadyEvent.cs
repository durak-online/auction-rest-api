namespace Auction.Contracts.Events;

public record ReportReadyEvent(Guid ReportId, Guid UserId, string ReportName);
