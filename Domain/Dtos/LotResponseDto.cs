using Auction.Domain.Models;

namespace Auction.Domain.Dtos;

public sealed record LotResponseDto(Guid Id, string Title, decimal CurrentPrice, Guid? LeaderUserId,
                                 DateTimeOffset EndsAt, LotStatus Status);
