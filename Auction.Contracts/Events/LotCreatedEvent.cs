namespace Auction.Contracts.Events;

public enum LotStatusContract
{
    Active,
    Finished,
    Cancelled,
}

public sealed record LotCreatedEvent(
    Guid LotId,
    string Title,
    decimal StartPrice,
    Guid CreatorId,
    string CreatorUsername,
    DateTimeOffset CreatedAt,
    DateTimeOffset EndsAt,
    LotStatusContract Status);