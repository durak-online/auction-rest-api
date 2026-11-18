namespace Auction.Contracts.Events;

public record LotCreatedEvent
{
    public Guid LotId { get; init; }
    public Guid CreatorId { get; init; }
    public string Title { get; init; } = default!;
    public decimal StartPrice { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}