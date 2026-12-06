using Auction.Domain.Abstractions;

namespace Auction.Tests.Fixtures;

public sealed class FakeClock(DateTimeOffset? start = null) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = start ?? new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public void Add(TimeSpan delta) => UtcNow = UtcNow.Add(delta);
}