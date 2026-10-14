using Auction.Domain.Dtos;
using NUnit.Framework;
using FluentAssertions;

namespace Auction.Tests.Dtos;

[TestFixture]
public sealed class CreateLotDtoValidationTests
{
    private static CreateLotDto Valid() => new()
    {
        Title = "Retro console Sega",
        StartPrice = 1000m,
        DurationSeconds = 300,
    };

    [Test]
    public void Valid_Passes()
    {
        var errors = ValidationHelper.Validate(Valid());
        errors.Should().BeEmpty();
    }

    [TestCase("")]
    [TestCase(null)]
    public void Title_EmptyOrNull_Fails(string? title)
    {
        var dto = Valid() with { Title = title! };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.Title)).Should().BeTrue();
    }

    [Test]
    public void Title_ExactlyMaxLength_Passes()
    {
        var dto = Valid() with { Title = new string('x', 200) };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.Title)).Should().BeFalse();
    }

    [Test]
    public void Title_SingleChar_Passes()
    {
        var dto = Valid() with { Title = "A" };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.Title)).Should().BeFalse();
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(-1000)]
    public void StartPrice_NonPositive_Fails(decimal price)
    {
        var dto = Valid() with { StartPrice = price };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.StartPrice)).Should().BeTrue();
    }

    [TestCase(0.01)]
    [TestCase(1000)]
    [TestCase(1_000_000)]
    public void StartPrice_InRange_Passes(decimal price)
    {
        var dto = Valid() with { StartPrice = price };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.StartPrice)).Should().BeFalse();
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Duration_NonPositive_Fails(int duration)
    {
        var dto = Valid() with { DurationSeconds = duration };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.DurationSeconds)).Should().BeTrue();
    }

    [TestCase(1)]
    [TestCase(300)]
    [TestCase(86_400)]
    public void Duration_InRange_Passes(int duration)
    {
        var dto = Valid() with { DurationSeconds = duration };
        ValidationHelper.HasErrorFor(dto, nameof(CreateLotDto.DurationSeconds)).Should().BeFalse();
    }

    [Test]
    public void AllInvalid_ReportsAllErrors()
    {
        var dto = new CreateLotDto { Title = "", StartPrice = -1m, DurationSeconds = 0 };

        var errors = ValidationHelper.Validate(dto);

        errors.Should().HaveCountGreaterThanOrEqualTo(3);
        errors.SelectMany(r => r.MemberNames)
              .Should().Contain(new[]
              {
                  nameof(CreateLotDto.Title),
                  nameof(CreateLotDto.StartPrice),
                  nameof(CreateLotDto.DurationSeconds),
              });
    }
}
