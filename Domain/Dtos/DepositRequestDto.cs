using System.ComponentModel.DataAnnotations;

namespace Auction.Domain.Dtos;

public sealed record DepositRequestDto
{
    [Range(0.01, float.MaxValue, ErrorMessage = "Сумма пополнения должна быть больше нуля")]
    public decimal Amount { get; init; }
}
