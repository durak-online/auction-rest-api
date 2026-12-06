namespace Auction.Domain.Models;

public enum LotStatus
{
    Active,
    Finished,
    Cancelled,
}

public class Lot
{
    public Guid Id { get; init; }
    public string Title { get; init; } = default!;
    public decimal StartPrice { get; init; }
    public decimal CurrentPrice { get; set; }

    public Guid CreatorUserId { get; set; }
    public User? CreatorUser { get; set; }
    public Guid? LeaderUserId { get; set; }
    public User? LeaderUser { get; set; }
    public DateTimeOffset EndsAt { get; init; }
    public LotStatus Status { get; set; } = LotStatus.Active;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastUpdated { get; set; } = DateTimeOffset.UtcNow;

    public string? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public int Attempts { get; set; }

    // Для оптимистичной блокировки Optimistic Concurrency (отслеживание версии)
    public uint Version { get; set; }
}