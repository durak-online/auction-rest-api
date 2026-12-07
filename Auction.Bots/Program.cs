using Auction.Bots;
using Auction.Bots.Consumers;
using Auction.Observability;
using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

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

// Синглтон соединения для health чеков
builder.Services.AddSingleton<RabbitMQ.Client.IConnection>(sp =>
{
    var factory = new RabbitMQ.Client.ConnectionFactory
    {
        Uri = new Uri($"amqp://{builder.Configuration["RabbitMq:User"]}:{builder.Configuration["RabbitMq:Password"]}@{builder.Configuration["RabbitMq:Host"]}:{builder.Configuration.GetValue<ushort?>("RabbitMq:Port") ?? 5672}"),
        AutomaticRecoveryEnabled = true
    };
    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});

var apiUrl = Environment.GetEnvironmentVariable("API_URL") ?? "http://localhost:5000";
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddUrlGroup(new Uri($"{apiUrl.TrimEnd('/')}/health/ready"),
        name: "webapi", tags: ["ready", "http"])
    .AddRabbitMQ(factory: sp => sp.GetRequiredService<RabbitMQ.Client.IConnection>(),
        name: "rabbitmq", tags: ["ready", "messaging"]);

var app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.UseAuctionObservability();

app.Logger.LogInformation("Сервис ботов запущен и ожидает команды от администратора...");
app.Run();