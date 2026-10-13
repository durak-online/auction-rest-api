using Auction.Domain.Models;

namespace Auction.Domain.Abstractions;

public interface ILotRepository
{
    Task<Lot?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Возвращает активные лоты, у которых время окончания торгов уже наступило
    /// </summary>
    Task<IReadOnlyList<Lot>> GetExpiredActiveAsync(int limit, CancellationToken ct = default);
    Task CreateAsync(Lot lot, CancellationToken ct = default);

    /// <summary>
    /// Атомарно пытается поставить ставку. Возвращает результат,
    /// при котором только одна из конкурирующих ставок станет лидирующей
    /// </summary>
    Task<BidAttemptResult> TryPlaceBidAsync(Guid lotId, Guid bidId, Guid userId, CancellationToken ct = default);

    /// <summary>Забрать лот под обработку (lease). Возвращает true, если lease получен.</summary>
    Task<bool> TryAcquireLeaseAsync(Guid lotId, string owner, TimeSpan ttl, CancellationToken ct = default);

    /// <summary>Освободить lease после завершения обработки</summary>
    Task ReleaseLeaseAsync(Guid lotId, string owner, CancellationToken ct = default);

    Task MarkFinishedAsync(Guid lotId, Guid? winnerId, decimal finalPrice, CancellationToken ct = default);
}

public sealed record BidAttemptResult(
    bool Accepted,
    decimal CurrentPrice);