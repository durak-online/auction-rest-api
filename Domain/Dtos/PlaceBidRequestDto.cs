namespace Auction.Domain.Dtos;

public sealed record PlaceBidRequestDto(Guid LotId, decimal Amount);
