namespace Auction.Domain.Models;

public enum BidStatus 
{ 
    Pending,
    Accepted,
    Rejected,
}

public class Bid
{
    public Guid Id { get; init; }
    public Guid LotId { get; init; }
    public Guid UserId { get; init; }
    public User? User { get; set; } 
    public decimal Amount { get; init; }
    public BidStatus Status { get; set; } = BidStatus.Pending;
    public DateTimeOffset PlacedAt { get; init; } = DateTimeOffset.UtcNow;
}
