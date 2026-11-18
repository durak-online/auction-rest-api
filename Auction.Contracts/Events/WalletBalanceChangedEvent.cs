namespace Auction.Contracts.Events;

public record WalletBalanceChangedEvent
{
    public Guid UserId { get; init; }
    public decimal AvailableBalance { get; init; }
    public decimal ReservedBalance { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}