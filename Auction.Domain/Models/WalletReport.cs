namespace Auction.Domain.Models;

public class WalletReport
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public string? CsvContent { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}