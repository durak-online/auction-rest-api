namespace Auction.Contracts.Events;

public record LotFinishedEvent
{
    public Guid LotId { get; init; }
    public Guid? WinnerId { get; init; }
    public string? WinnerUsername { get; init; }
    public decimal FinalPrice { get; init; }
    public DateTimeOffset FinishedAt { get; init; }
}