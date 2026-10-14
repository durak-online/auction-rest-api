using System.ComponentModel.DataAnnotations;
using NUnit.Framework;

namespace Auction.Tests;

internal static class ValidationHelper
{
    public static IReadOnlyList<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model);
        Validator.TryValidateObject(model, context, results, validateAllProperties: true);
        return results;
    }

    public static bool HasErrorFor(object model, string propertyName) =>
        Validate(model).Any(r => r.MemberNames.Contains(propertyName));
}
