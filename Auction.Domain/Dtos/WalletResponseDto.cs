namespace Auction.Domain.Dtos;

public sealed record WalletResponseDto(
    Guid UserId,
    decimal AvailableBalance,
    decimal ReservedBalance,
    decimal TotalBalance // Available + Reserved
);
