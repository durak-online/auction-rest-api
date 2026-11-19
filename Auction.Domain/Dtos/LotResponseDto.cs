using Auction.Domain.Models;

namespace Auction.Domain.Dtos;

public sealed record LotResponseDto(
    Guid Id, 
    string Title,
    decimal StartPrice,
    decimal CurrentPrice, 
    Guid? LeaderUserId,
    string? LeaderUsername,
    Guid CreatorUserId,
    string CreatorUsername,
    DateTimeOffset CreatedAt,
    DateTimeOffset EndsAt, 
    LotStatus Status);
