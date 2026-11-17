using System.ComponentModel.DataAnnotations;

namespace Auction.Domain.Dtos;

public sealed record CreateLotDto
{
    [NotBlankString]
    public string Title { get; init; } = "Untitled lot";

    [Required]
    // максимум под numeric(18,2)
    [Range(0.01, 999_999_999_999_999.99, ErrorMessage = "Сумма пополнения должна быть от 0.01 до 999 999 999 999 999.99")]
    public decimal StartPrice { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int DurationSeconds { get; init; }
}
