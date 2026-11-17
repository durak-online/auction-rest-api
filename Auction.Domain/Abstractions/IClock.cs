namespace Auction.Domain.Abstractions;

// интерфейс для тестов
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
