using System.ComponentModel.DataAnnotations;

namespace Auction.Domain.Dtos;

public sealed record BetResultRequestDto(
    [Range(0.01, 999_999_999_999_999.99, ErrorMessage = "Ставка должна быть положительной")]
    decimal BetAmount,
    [Range(0, 999_999_999_999_999.99, ErrorMessage = "Выигрыш не может быть отрицательным")]
    decimal Payout) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Payout > BetAmount * 10m)
        {
            yield return new ValidationResult(
                "Выплата не может превышать ставку более чем в 10 раз",
                [nameof(Payout)]);
        }
    }
}
