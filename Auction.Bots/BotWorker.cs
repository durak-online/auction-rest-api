using Auction.Domain.Dtos;
using Auction.Domain.Models;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Auction.Bots;

public class BotWorker(int botId, string baseUrl, ILogger logger)
{
    private readonly HttpClient http = new() { BaseAddress = new Uri(baseUrl) };
    private readonly Random random = new();
    private Guid botUuid;

    public async Task RunAsync(CancellationToken ct)
    {
        var username = $"bot_{botId}";
        var password = "bot123";

        var authRequest = new { Username = username, Password = password };
        await http.PostAsJsonAsync("/api/auth/register", authRequest, ct);

        var loginResponse = await http.PostAsJsonAsync("/api/auth/login", authRequest, ct);
        if (!loginResponse.IsSuccessStatusCode)
        {
            logger.LogError("[{Username}] Не удалось авторизоваться!", username);
            return;
        }

        var authData = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(ct);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authData!.Token);
        botUuid = authData.UserId;

        logger.LogInformation("[{Username}] Успешно вошел в систему.", username);

        int delayMs;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var action = random.Next(1, 21);

                if (action == 1)
                {
                    await CreateLotAsync(username, ct);
                    delayMs = random.Next(60 * 1000, 120 * 1000);
                }
                else
                {
                    await PlaceBidAsync(username, ct);
                    delayMs = random.Next(500, 1000);
                }

                await Task.Delay(delayMs, ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning("[{Username}] Ошибка: {Message}", username, ex.Message);
                await Task.Delay(3000, ct);
            }
        }
    }

    private async Task CreateLotAsync(string username, CancellationToken ct)
    {
        var lotRequest = new
        {
            Title = LotTitles.GetRandom(),
            StartPrice = random.Next(10, 1000),
            DurationSeconds = random.Next(15, 30)
        };

        var response = await http.PostAsJsonAsync("/api/lots", lotRequest, ct);
        if (response.IsSuccessStatusCode)
        {
            logger.LogInformation("[{Username}] Создал новый лот: {Title} за {StartPrice}", username, lotRequest.Title, lotRequest.StartPrice);
        }
    }

    private async Task PlaceBidAsync(string username, CancellationToken ct)
    {
        var walletResponse = await http.GetAsync("/api/wallet", ct);
        if (!walletResponse.IsSuccessStatusCode) return;

        var wallet = await walletResponse.Content.ReadFromJsonAsync<WalletResponseDto>(cancellationToken: ct);

        if (wallet == null || wallet.AvailableBalance < 50)
        {
            await http.PostAsync("/api/wallet/bailout", null, ct);
            logger.LogDebug("{Username} попросил финансовую помощь (баланс был {Balance})", username, wallet?.AvailableBalance ?? 0);
            return;
        }

        var lots = await http.GetFromJsonAsync<List<LotResponseDto>>("/api/lots", ct);
        if (lots == null || lots.Count == 0) return;

        var affordableLots = lots
            .Where(l => l.Status == LotStatus.Active && (l.CurrentPrice + 5) <= wallet.AvailableBalance && l.CreatorUserId != botUuid && l.LeaderUserId != botUuid)
            .ToList();

        if (affordableLots.Count == 0)
        {
            return;
        }

        var targetLot = affordableLots[random.Next(affordableLots.Count)];

        var markup = random.Next(5, 50);
        var bidAmount = targetLot.CurrentPrice + markup;

        if (bidAmount > wallet.AvailableBalance)
        {
            bidAmount = wallet.AvailableBalance;
        }

        var bidRequest = new { Amount = bidAmount };
        var response = await http.PostAsJsonAsync($"/api/lots/{targetLot.Id}/bid", bidRequest, ct);

        if (response.IsSuccessStatusCode)
        {
            logger.LogInformation("{Username} сделал ставку {BidAmount}$ на '{LotTitle}' (Текущая: {CurrentPrice})",
                username, bidAmount, targetLot.Title, targetLot.CurrentPrice);
        }
        else
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("{Username} не смог сделать ставку: {Error}", username, error);
        }
    }
}