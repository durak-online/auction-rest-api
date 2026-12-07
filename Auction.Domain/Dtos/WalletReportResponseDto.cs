using Auction.Domain.Models;

namespace Auction.Domain.Dtos;

public record WalletReportResponseDto(
    Guid Id,
    ReportStatus Status,
    string? Content,
    string? ErrorMessage = null
);
