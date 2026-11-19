namespace Auction.Contracts.Events;

public enum BidStatusContract
{
    Pending,
    Accepted,
    Rejected
}
public record BidPlacedEvent
{
    public Guid LotId { get; init; }
    public Guid BidId { get; init; }
    public Guid UserId { get; init; }
    public string Username { get; init; } = default!;
    public decimal NewPrice { get; init; }
    public DateTimeOffset PlacedAt { get; init; }
    public BidStatusContract Status { get; init; }
}