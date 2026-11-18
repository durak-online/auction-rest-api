namespace Auction.Contracts.Events;

public record LotFinishedEvent
{
    public Guid LotId { get; init; }
    public Guid CreatorId { get; init; }
    public Guid? WinnerId { get; init; }
    public decimal FinalPrice { get; init; }
    public DateTimeOffset FinishedAt { get; init; }
}