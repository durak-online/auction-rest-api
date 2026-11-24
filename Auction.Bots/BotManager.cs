using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Auction.Bots;

public class BotManager(IServiceProvider provider, ILogger<BotManager> logger)
{
    private CancellationTokenSource? cts;
    private Task[]? tasks;
    public bool IsRunning => cts != null && !cts.IsCancellationRequested;

    public async Task Start(int count, string apiUrl)
    {
        if (IsRunning) return;

        cts = new CancellationTokenSource();
        var token = cts.Token;
        var store = provider.GetRequiredService<BotStateStore>();
        var loggerFactory = provider.GetRequiredService<ILoggerFactory>();

        tasks = Enumerable.Range(1, count)
            .Select(i => Task.Run(async () =>
            {
                try
                {
                    var botLogger = loggerFactory.CreateLogger<BotWorker>();
                    var bot = new BotWorker(i, apiUrl, store, botLogger);
                    await bot.RunAsync(token);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Бот {BotId} упал с фатальной ошибкой", i);
                }
            }, token))
            .ToArray();

        logger.LogInformation("Запущено {Count} ботов", count);
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;

        cts?.Cancel();
        if (tasks != null)
        {
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Некоторые боты завершились с ошибкой при остановке");
            }
        }
        cts = null;
        tasks = null;

        logger.LogInformation("Все боты остановлены");
    }
}