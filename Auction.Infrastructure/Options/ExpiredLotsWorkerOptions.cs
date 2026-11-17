namespace Auction.Infrastructure.Options;

public sealed class ExpiredLotsWorkerOptions
{
    public const string SectionName = "ExpiredLotsWorker";

    /// <summary>
    /// Интервал сканирования истёкших лотов воркером (в секундах).
    /// </summary>
    public int ExpiredLotsScanIntervalSeconds { get; set; } = 5;

    /// <summary>
    /// Максимальное количество лотов, обрабатываемых за один тик воркера.
    /// </summary>
    public int ExpiredLotsBatchSize { get; set; } = 100;

    /// <summary>
    /// Время жизни lease (в секундах). Должно быть больше времени обработки одного лота,
    /// иначе lease истечёт в процессе и лот будет перезабран другим воркером.
    /// </summary>
    public int LeaseTtlSeconds { get; set; } = 10;
}