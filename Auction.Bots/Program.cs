using Auction.Bots;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var apiUrl = "http://localhost:5000";
var botCount = 5;

Log.Information($"Запуск {botCount} ботов...");

using var cts = new CancellationTokenSource();

var botTasks = Enumerable.Range(1, botCount)
    .Select(i =>
    {
        var logger = new SerilogLoggerFactory(Log.Logger).CreateLogger<BotWorker>();
        var bot = new BotWorker(i, apiUrl, logger);
        return bot.RunAsync(cts.Token);
    })
    .ToArray();

Log.Information("Боты запущены. Нажмите любую клавишу для остановки...");
Console.ReadKey();

cts.Cancel();
Log.Information("Остановка ботов...");
await Task.WhenAll(botTasks);
Log.Information("Боты успешно остановлены.");