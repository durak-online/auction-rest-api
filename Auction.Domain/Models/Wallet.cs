namespace Auction.Domain.Models;

public sealed class Wallet
{
    public required Guid UserId { get; init; }

    public decimal AvailableBalance { get; set; }
    public decimal ReservedBalance { get; set; }

    public DateTimeOffset LastUpdated { get; set; }
    public int Version { get; set; }
}
