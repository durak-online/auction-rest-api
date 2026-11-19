using Auction.Bots;
using Auction.Bots.Consumers;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

Log.Logger = new LoggerConfiguration()
    //.MinimumLevel.Debug()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var services = new ServiceCollection();

services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddSerilog(Log.Logger);
});

services.AddSingleton<BotStateStore>();
services.AddMassTransit(x =>
{
    x.AddConsumer<LotCreatedBotConsumer>();
    x.AddConsumer<LotFinishedBotConsumer>();
    x.AddConsumer<BidPlacedBotConsumer>();
    x.AddConsumer<WalletBalanceChangedBotEvent>();

    // это всё прокинуть бы через .env
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });
        cfg.ConfigureEndpoints(context);
    });
});

var provider = services.BuildServiceProvider();
var bus = provider.GetRequiredService<IBusControl>();
await bus.StartAsync();

var apiUrl = "http://localhost:5000";
var botCount = 5;
var store = provider.GetRequiredService<BotStateStore>();

Log.Information($"Запуск {botCount} ботов...");

using var cts = new CancellationTokenSource();

var botTasks = Enumerable.Range(1, botCount)
    .Select(i =>
    {
        var logger = new SerilogLoggerFactory(Log.Logger).CreateLogger<BotWorker>();
        var bot = new BotWorker(i, apiUrl, store, logger);
        return bot.RunAsync(cts.Token);
    })
    .ToArray();

Log.Information("Боты запущены. Нажмите любую клавишу для остановки...");
Console.ReadKey();

cts.Cancel();
Log.Information("Остановка ботов...");
await Task.WhenAll(botTasks);
Log.Information("Боты успешно остановлены.");