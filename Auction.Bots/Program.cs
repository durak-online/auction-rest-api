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
    x.AddConsumer<WalletBalanceChangedBotEvent>();

    x.AddConsumer<StartBotsConsumer>();
    x.AddConsumer<StopBotsConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"] ?? "localhost", "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:User"] ?? "guest");
            h.Password(builder.Configuration["RabbitMq:Password"] ?? "guest");
        });

        cfg.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
        cfg.UseConsumeFilter(typeof(CorrelationConsumeFilter<>), context);
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();
app.UseAuctionObservability();

app.Logger.LogInformation("Сервис ботов запущен и ожидает команды от администратора...");
app.Run();