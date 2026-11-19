using Auction.Domain.Dtos;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Auction.Bots;

public class BotWorker(int botId, string baseUrl, BotStateStore store, ILogger logger)
{
    private readonly HttpClient http = new() { BaseAddress = new Uri(baseUrl) };
    private readonly Random random = new();
    private DateTimeOffset lastLotCreatedAt = DateTimeOffset.MinValue;
    private readonly TimeSpan minLotCreationInterval = TimeSpan.FromSeconds(30);

    public async Task RunAsync(CancellationToken ct)
    {
        var state = store.GetOrAdd(botId);
        var botUsername = $"bot_{botId}";
        var botPassword = "bot123";

        try { await http.PostAsJsonAsync("/api/auth/register", new { Username = botUsername, Password = botPassword }, ct); }
        catch { /* уже зарегистрирован */ }

        var loginResponse = await http.PostAsJsonAsync("/api/auth/login", new { Username = botUsername, Password = botPassword }, ct);
        if (!loginResponse.IsSuccessStatusCode)
        {
            logger.LogError("{Username} Не удалось авторизоваться!", botUsername);
            return;
        }

        var authData = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(ct);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authData!.Token);
        state.UserId = authData.UserId;
        state.Username = botUsername;

        logger.LogInformation("{Username} Успешно вошел в систему.", botUsername);

        await LoadWalletAsync(botUsername, state, ct);
        await LoadInitialLotsAsync(botUsername, state, ct);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var action = random.Next(1, 21);
                var canCreateLot = (DateTimeOffset.UtcNow - lastLotCreatedAt) >= minLotCreationInterval;

                if (action == 1 && canCreateLot)
                {
                    await CreateLotAsync(botUsername, ct);
                    lastLotCreatedAt = DateTimeOffset.UtcNow;
                }
                else
                {
                    await PlaceBidAsync(botUsername, state, ct);
                }

                await Task.Delay(random.Next(2000, 4000), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogWarning("{Username} Ошибка: {Message}", botUsername, ex.Message);
                await Task.Delay(3000, ct);
            }
        }
    }

    private async Task CreateLotAsync(string username, CancellationToken ct)
    {
        try
        {
            var lotRequest = new
            {
                Title = LotTitles.GetRandom(),
                StartPrice = random.Next(10, 100000),
                DurationSeconds = random.Next(15, 45)
            };
            var response = await http.PostAsJsonAsync("/api/lots", lotRequest, ct);
            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation("{Username} Создал новый лот: {Title} за {StartPrice}",
                    username, lotRequest.Title, lotRequest.StartPrice);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            logger.LogWarning("{Username} create lot failed: {Error}", username, ex.Message);
        }
    }

    private async Task PlaceBidAsync(string username, BotState state, CancellationToken ct)
    {
        if (state.AvailableBalance < 50)
        {
            try
            {
                await http.PostAsync("/api/wallet/bailout", null, ct);
                logger.LogDebug("{Username} попросил финансовую помощь (баланс был {Balance})", username, state.AvailableBalance);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                logger.LogWarning("{Username} bailout failed: {Error}", username, ex.Message);
            }
            return;
        }

        try
        {
            var now = DateTimeOffset.UtcNow;

            var affordableLots = state.ActiveLots.Values
                .Where(l => (l.CurrentPrice + 5) <= state.AvailableBalance
                        && l.EndsAt >= now
                        && l.CreatorUserId != state.UserId
                        && l.LeaderUserId != state.UserId)
                .ToList();

            if (affordableLots.Count == 0) return;

            var targetLot = affordableLots[random.Next(affordableLots.Count)];
            var markup = random.Next(5, 1000);
            var bidAmount = Math.Min(targetLot.CurrentPrice + markup, state.AvailableBalance);

            var response = await http.PostAsJsonAsync($"/api/lots/{targetLot.Id}/bid", new { Amount = bidAmount }, ct);
            if (response.IsSuccessStatusCode)
            {
                // Локально обновляем кэш, не ждём события
                var updated = targetLot with { CurrentPrice = bidAmount, LeaderUserId = state.UserId };
                state.ActiveLots.TryUpdate(targetLot.Id, updated, targetLot);

                logger.LogInformation("{Username} сделал ставку {BidAmount} на '{LotTitle}' (было {CurrentPrice})",
                    username, bidAmount, targetLot.Title, targetLot.CurrentPrice);
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning("{Username} не смог сделать ставку: {Error}", username, error);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            logger.LogWarning("{Username} place bid failed: {Error}", username, ex.Message);
        }
    }

    private async Task LoadWalletAsync(string username, BotState state, CancellationToken ct)
    {
        try
        {
            var response = await http.GetAsync("/api/wallet", ct);
            if (response.IsSuccessStatusCode)
            {
                var wallet = await response.Content.ReadFromJsonAsync<WalletResponseDto>(ct);
                if (wallet != null)
                {
                    state.AvailableBalance = wallet.AvailableBalance;
                    logger.LogInformation("[{Username}] Баланс загружен: {Balance}", username, state.AvailableBalance);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[{Username}] Не удалось загрузить баланс", username);
        }
    }

    private async Task LoadInitialLotsAsync(string username, BotState state, CancellationToken ct)
    {
        try
        {
            var response = await http.GetAsync("/api/lots/active", ct);
            if (response.IsSuccessStatusCode)
            {
                var paged = await response.Content.ReadFromJsonAsync<PagedResult<LotResponseDto>>(
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, ct);
                if (paged?.Items != null)
                {
                    foreach (var lot in paged.Items)
                    {
                        var info = new LotInfo(
                            lot.Id, lot.Title, lot.CurrentPrice,
                            lot.CreatorUserId,
                            lot.LeaderUserId != null ? lot.LeaderUserId : null,
                            lot.EndsAt);
                        state.ActiveLots.TryAdd(info.Id, info);
                    }
                    logger.LogInformation("[{Username}] Loaded {Count} active lots", username, state.ActiveLots.Count);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[{Username}] Failed to load initial lots", username);
        }
    }
}