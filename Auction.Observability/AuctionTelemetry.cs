using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Auction.Observability;

public static class AuctionTelemetry
{
    public const string MeterName = "Auction.Metrics";
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<long> LotsCreatedTotal = Meter.CreateCounter<long>(
        "auction_lots_created_total",
        "{lot}",
        "Total number of created auction lots");

    public static readonly Counter<long> BidsTotal = Meter.CreateCounter<long>(
        "auction_bids_total",
        "{bid}",
        "Total number of bids placed (tagged by status)");

    public static readonly Counter<long> LotsFinishedTotal = Meter.CreateCounter<long>(
        "auction_lots_finished_total",
        "{lot}",
        "Total number of finished auction lots");

    public static readonly Histogram<double> LotFinishDurationSeconds = Meter.CreateHistogram<double>(
        "auction_lot_finish_duration_seconds",
        "s",
        "Duration of processing a single expired lot in Worker");

    public static readonly UpDownCounter<long> SignalRActiveConnections = Meter.CreateUpDownCounter<long>(
        "auction_signalr_connections_active",
        "{connection}",
        "Number of active SignalR connections");

    public static readonly Counter<long> SignalRMessagesSentTotal = Meter.CreateCounter<long>(
        "auction_signalr_messages_sent_total",
        "{message}",
        "Total number of SignalR notifications broadcasted");

    private static long _pendingExpiredLots;
    private static long _activeLots;

    static AuctionTelemetry()
    {
        Meter.CreateObservableGauge(
            "auction_lots_pending_expiration",
            () => Interlocked.Read(ref _pendingExpiredLots),
            "{lot}",
            "Number of expired active lots awaiting worker finalization");

        Meter.CreateObservableGauge(
            "auction_lots_active",
            () => Interlocked.Read(ref _activeLots),
            "{lot}",
            "Current number of active auction lots awaiting expiration");
    }

    public static ActivitySource ActivitySource { get; private set; } = new("Auction");

    public static void InitActivitySource(string serviceName)
    {
        ActivitySource = new ActivitySource(serviceName, "1.0.0");
    }

    public static void SetPendingExpiredLots(long count)
    {
        Interlocked.Exchange(ref _pendingExpiredLots, Math.Max(0, count));
    }

    public static void SetActiveLots(long count)
    {
        Interlocked.Exchange(ref _activeLots, Math.Max(0, count));
    }
}