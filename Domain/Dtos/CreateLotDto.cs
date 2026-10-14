using System.ComponentModel.DataAnnotations;

namespace Auction.Domain.Dtos;

public sealed record CreateLotDto
{
    [NotBlankString]
    public string Title { get; init; } = "Untitled lot";

    [Required]
    [Range(0.01, double.MaxValue)]
    public decimal StartPrice { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int DurationSeconds { get; init; }
}
