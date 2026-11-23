using Auction.Bots;
using Auction.Bots.Consumers;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

var apiUrl = Environment.GetEnvironmentVariable("API_URL") ?? "http://localhost:5000";
var rabbitHost = Environment.GetEnvironmentVariable("RabbitMq__Host") ?? "localhost";
var rabbitUser = Environment.GetEnvironmentVariable("RabbitMq__User") ?? "guest";
var rabbitPass = Environment.GetEnvironmentVariable("RabbitMq__Password") ?? "guest";
var botCount = int.TryParse(Environment.GetEnvironmentVariable("BOT_COUNT"), out var bc) ? bc : 5;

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

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitHost, "/", h =>
        {
            h.Username(rabbitUser);
            h.Password(rabbitPass);
        });
        cfg.ConfigureEndpoints(context);
    });
});

var provider = services.BuildServiceProvider();
var bus = provider.GetRequiredService<IBusControl>();
await bus.StartAsync();

var store = provider.GetRequiredService<BotStateStore>();

Log.Information("Запуск {Count} ботов с сервером {Url}...", botCount, apiUrl);

using var cts = new CancellationTokenSource();

AppDomain.CurrentDomain.ProcessExit += (s, e) => cts.Cancel();

var botTasks = Enumerable.Range(1, botCount)
    .Select(i =>
    {
        var logger = new SerilogLoggerFactory(Log.Logger).CreateLogger<BotWorker>();
        var bot = new BotWorker(i, apiUrl, store, logger);
        return bot.RunAsync(cts.Token);
    })
    .ToArray();

Log.Information("Боты запущены.");
await Task.WhenAll(botTasks);