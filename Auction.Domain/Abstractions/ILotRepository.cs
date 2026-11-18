using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface ILotRepository
{
    Task<Lot?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Возвращает активные лоты, у которых время окончания торгов уже наступило
    /// </summary>
    Task<IReadOnlyList<Lot>> GetExpiredActiveAsync(int limit, CancellationToken ct);
    Task CreateAsync(Lot lot, CancellationToken ct);

    /// <summary>
    /// Атомарно пытается поставить ставку. Возвращает результат,
    /// при котором только одна из конкурирующих ставок станет лидирующей
    /// </summary>
    Task<BidAttemptResult> TryPlaceBidAsync(Guid lotId, Guid bidId, Guid userId, decimal newAmount, CancellationToken ct);

    /// <summary>Забрать лот под обработку (lease). Возвращает true, если lease получен.</summary>
    Task<bool> TryAcquireLeaseAsync(Guid lotId, string owner, TimeSpan ttl, CancellationToken ct);

    /// <summary>Освободить lease после завершения обработки</summary>
    Task ReleaseLeaseAsync(Guid lotId, string owner, CancellationToken ct);

    Task<bool> MarkFinishedAsync(Guid lotId, Guid? winnerId, decimal finalPrice, string owner, CancellationToken ct);

    Task<(IReadOnlyList<Lot> items, int totalCount)> GetActiveLotsAsync(int page, int pageSize, CancellationToken ct);
    Task<(IReadOnlyList<Lot> items, int totalCount)> GetFinishedLotsAsync(int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<Lot>> GetWonLotsAsync(Guid userId, CancellationToken ct);
}

public sealed record BidAttemptResult(bool Accepted, decimal CurrentPrice)
{
    public static BidAttemptResult Success(decimal currentPrice) => new(true, currentPrice);
    public static BidAttemptResult Reject(decimal currentPrice) => new(false, currentPrice);
}