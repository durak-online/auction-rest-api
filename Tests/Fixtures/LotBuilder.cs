using Auction.Domain.Models;

namespace Auction.Tests.Fixtures;

internal static class LotBuilder
{
    public static Lot Active(
        Guid? id = null,
        string title = "Sega",
        decimal startPrice = 1000m,
        decimal? currentPrice = null,
        Guid? leaderUserId = null,
        Guid? creatorUserId = null,
        DateTimeOffset? endsAt = null)
    {
        return new Lot
        {
            Id = id ?? Guid.NewGuid(),
            Title = title,
            StartPrice = startPrice,
            CurrentPrice = currentPrice ?? startPrice,
            LeaderUserId = leaderUserId,
            CreatorUserId = creatorUserId ?? Guid.NewGuid(),
            EndsAt = endsAt ?? DateTimeOffset.UtcNow.AddMinutes(5),
        };
    }

    public static Lot Finished(Guid id, decimal currentPrice = 1000m, Guid? leaderUserId = null)
    {
        var lot = Active(id, currentPrice: currentPrice, leaderUserId: leaderUserId);
        lot.Status = LotStatus.Finished;
        return lot;
    }
}