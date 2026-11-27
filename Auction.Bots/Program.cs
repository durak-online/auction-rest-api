using Auction.Bots;
using Auction.Bots.Consumers;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Auction.Infrastructure;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

DotEnvLoader.LoadFromParents();

var rabbitHost = Environment.GetEnvironmentVariable("RabbitMq__Host") ?? "localhost";
var rabbitUser = Environment.GetEnvironmentVariable("RabbitMq__User") ?? "guest";
var rabbitPass = Environment.GetEnvironmentVariable("RabbitMq__Password") ?? "guest";

var services = new ServiceCollection();

services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddFilter("MassTransit", LogLevel.Warning);
    logging.AddSerilog(Log.Logger);
});

services.AddSingleton<BotStateStore>();
services.AddSingleton<BotManager>();

services.AddMassTransit(x =>
{
    x.AddConsumer<LotCreatedBotConsumer>();
    x.AddConsumer<LotFinishedBotConsumer>();
    x.AddConsumer<BidPlacedBotConsumer>();
    x.AddConsumer<WalletBalanceChangedBotEvent>();

    x.AddConsumer<StartBotsConsumer>();
    x.AddConsumer<StopBotsConsumer>();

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

Log.Information("Сервис ботов запущен и ожидает команды от администратора...");
await Task.Delay(Timeout.Infinite);