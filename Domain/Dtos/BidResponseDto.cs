using Auction.Domain.Models;

namespace Auction.Domain.Dtos;

public sealed record BidResponseDto(Guid BidId, Guid LotId, BidStatus Status);
