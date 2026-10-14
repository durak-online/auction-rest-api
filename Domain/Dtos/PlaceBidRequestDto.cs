using System.ComponentModel.DataAnnotations;

namespace Auction.Domain.Dtos;

public sealed record PlaceBidRequestDto
{
    [Required]
    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; init; }
}
