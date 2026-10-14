using Auction.Domain.Dtos;
using NUnit.Framework;
using FluentAssertions;

namespace Auction.Tests.Dtos;

[TestFixture]
public sealed class PlaceBidRequestDtoValidationTests
{
    private static PlaceBidRequestDto Valid() => new() { Amount = 1500m };

    [Test]
    public void Valid_Passes()
    {
        ValidationHelper.Validate(Valid()).Should().BeEmpty();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(-1000)]
    public void Amount_NonPositive_Fails(decimal amount)
    {
        var dto = new PlaceBidRequestDto() { Amount = amount };
        ValidationHelper.HasErrorFor(dto, nameof(PlaceBidRequestDto.Amount)).Should().BeTrue();
    }

    [TestCase(0.01)]
    [TestCase(1500)]
    [TestCase(1_000_000)]
    public void Amount_InRange_Passes(decimal amount)
    {
        var dto = new PlaceBidRequestDto() { Amount = amount };
        ValidationHelper.HasErrorFor(dto, nameof(PlaceBidRequestDto.Amount)).Should().BeFalse();
    }
}
