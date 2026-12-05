using Auction.Bots;
using Auction.Bots.Consumers;
using Auction.Observability;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

builder.AddAuctionObservability(serviceName: "auction-bots");

builder.Services.AddSingleton<BotStateStore>();
builder.Services.AddSingleton<BotManager>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<LotCreatedBotConsumer>();
    x.AddConsumer<LotFinishedBotConsumer>();
    x.AddConsumer<BidPlacedBotConsumer>();
    x.AddConsumer<WalletBalanceChangedBotConsumer>();

    x.AddConsumer<StartBotsConsumer>();
    x.AddConsumer<StopBotsConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"] ?? "localhost", "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:User"] ?? "guest");
            h.Password(builder.Configuration["RabbitMq:Password"] ?? "guest");
        });

        cfg.UseDelayedMessageScheduler();

        cfg.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
        cfg.UseConsumeFilter(typeof(CorrelationConsumeFilter<>), context);
        cfg.ConfigureEndpoints(context);
    });

    x.AddConfigureEndpointsCallback((context, name, cfg) =>
    {
        cfg.UseMessageRetry(r => r.Intervals(
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(5)));

        cfg.UseDelayedRedelivery(r => r.Intervals(
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15)));
    });
});

var app = builder.Build();
app.UseAuctionObservability();

app.Logger.LogInformation("Сервис ботов запущен и ожидает команды от администратора...");
app.Run();