using Auction.Domain.Models;
using Auction.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;

namespace Auction.Worker.Services;

public record WalletTransaction(
    DateTimeOffset Date,
    string Action,
    string Details,
    decimal Amount
);

public class WalletReportGenerator(AuctionDbContext db)
{
    public async Task<string> GenerateCsvAsync(Guid userId, DateTimeOffset dateFrom, DateTimeOffset dateTo, CancellationToken ct)
    {
        var transactions = new List<WalletTransaction>();

        var bids = await db.Bids
            .Where(b => b.UserId == userId && b.PlacedAt >= dateFrom && b.PlacedAt <= dateTo)
            .Join(db.Lots,
                b => b.LotId,
                l => l.Id,
                (b, l) => new { b.PlacedAt, b.Amount, b.Status, LotTitle = l.Title })
            .AsNoTracking()
            .ToListAsync(ct);

        foreach (var b in bids)
        {
            transactions.Add(new WalletTransaction(
                b.PlacedAt,
                "Ставка",
                $"Ставка {b.Amount.ToString("F2", CultureInfo.InvariantCulture)}₽ на лот '{b.LotTitle}'. " +
                $"Статус: {BidStatusToRus(b.Status)}",
                0m
            ));
        }

        var wonLots = await db.Lots
            .Where(l => l.LeaderUserId == userId 
                && l.Status == LotStatus.Finished 
                && l.EndsAt >= dateFrom && l.EndsAt <= dateTo)
            .Select(l => new { l.EndsAt, l.CurrentPrice, l.Title })
            .AsNoTracking()
            .ToListAsync(ct);

        foreach (var l in wonLots)
        {
            transactions.Add(new WalletTransaction(
                l.EndsAt,
                "Выигрыш лота",
                $"Покупка лота '{l.Title}'",
                -l.CurrentPrice
            ));
        }

        var soldLots = await db.Lots
            .Where(l => l.CreatorUserId == userId 
                && l.Status == LotStatus.Finished
                && l.LeaderUser != null
                && l.EndsAt >= dateFrom && l.EndsAt <= dateTo)
            .Select(l => new { l.EndsAt, l.CurrentPrice, l.Title })
            .ToListAsync(ct);

        foreach (var l in soldLots)
        {
            transactions.Add(new WalletTransaction(
                l.EndsAt,
                "Продажа лота",
                $"Продажа лота '{l.Title}'",
                l.CurrentPrice
            ));
        }

        var sorted = transactions
            .OrderBy(t => t.Date)
            .ToList();

        var total = sorted.Sum(t => t.Amount);

        var sb = new StringBuilder();
        sb.AppendLine("Дата,Действие,Детали,Сумма");

        foreach (var t in sorted)
        {
            var dateStr = t.Date.ToString("yyyy-MM-dd HH:mm:ss");
            var amountStr = t.Amount.ToString("F2", CultureInfo.InvariantCulture).Replace(",", ".");

            var safeDetails = t.Details.Replace("\"", "\"\"");

            sb.AppendLine($"{dateStr},{t.Action},\"{safeDetails}\",{amountStr}");
        }

        sb.AppendLine($",,ИТОГО:,{total.ToString("F2", CultureInfo.InvariantCulture)}");

        return sb.ToString().Replace("\r\n", "\n");
    }

    private static string BidStatusToRus(BidStatus status)
    {
        return status switch
        {
            BidStatus.Pending => "Поставлено",
            BidStatus.Accepted => "Принято",
            BidStatus.Rejected => "Отклонено",
            _ => throw new NotImplementedException($"BidStatus {status} has no RU translation")
        };
    }
}