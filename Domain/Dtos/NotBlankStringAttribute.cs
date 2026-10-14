using System.ComponentModel.DataAnnotations;

namespace Auction.Domain.Dtos;

/// <summary>
/// Проверяет, что строка не null, не пустая и не состоит только из пробельных символов.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NotBlankStringAttribute : ValidationAttribute
{
    public NotBlankStringAttribute(string errorMessage) 
    {
        ErrorMessage = errorMessage;
    }

    public NotBlankStringAttribute()
    : base("Значение не может быть пустым или состоять только из пробелов")
    {
    }

    public override bool IsValid(object? value)
        => value is string s && !string.IsNullOrWhiteSpace(s);
}
