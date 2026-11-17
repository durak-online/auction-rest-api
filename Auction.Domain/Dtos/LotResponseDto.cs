using Auction.Domain.Models;

namespace Auction.Domain.Dtos;

public sealed record LotResponseDto(
    Guid Id, 
    string Title, 
    decimal CurrentPrice, 
    Guid? LeaderUserId,
    string? LeaderUsername,
    Guid CreatorUserId,
    DateTimeOffset EndsAt, 
    LotStatus Status);
