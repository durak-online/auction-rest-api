using System.Collections.Concurrent;

namespace Auction.Bots;

public record LotInfo(
    Guid Id,
    string Title,
    decimal CurrentPrice,
    Guid CreatorUserId,
    Guid? LeaderUserId,
    DateTimeOffset EndsAt);

public class BotState(int botId)
{
    public int BotId { get; } = botId;
    public Guid UserId { get; set; }
    public string? Username { get; set; }
    public decimal AvailableBalance { get; set; }
    public decimal ReservedBalance { get; set; }
    public ConcurrentDictionary<Guid, LotInfo> ActiveLots { get; } = new();
}

public class BotStateStore
{
    private readonly ConcurrentDictionary<int, BotState> states = new();

    public BotState GetOrAdd(int botId) => states.GetOrAdd(botId, id => new BotState(id));
    public IEnumerable<BotState> GetAll() => states.Values;
}