using Auction.Domain.Models;

namespace Auction.Domain.Dtos;

public sealed record LotResponseDto(
    Guid Id, 
    string Title, 
    decimal CurrentPrice, 
    Guid? LeaderUserId,
    string? LeaderUsername,
    DateTimeOffset EndsAt, 
    LotStatus Status);
