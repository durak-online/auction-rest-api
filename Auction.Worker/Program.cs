using Auction.Domain.Abstractions;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using Auction.Infrastructure.Repositories;
using Auction.Worker;
using Auction.Observability;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddAuctionObservability(
    serviceName: "auction-worker",
    includeNpgsql: true);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day));

builder.Services.AddDbContext<AuctionDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ILotRepository, EfLotRepository>();
builder.Services.AddScoped<IWalletRepository, EfWalletRepository>();
builder.Services.AddScoped<ExpiredLotsProcessor>();

builder.Services
    .AddOptions<ExpiredLotsWorkerOptions>()
    .Bind(builder.Configuration.GetSection(ExpiredLotsWorkerOptions.SectionName))
    .ValidateOnStart();

builder.Services.AddHostedService<ExpiredLotsWorker>();

builder.Services.AddMassTransit(x =>
{
    // по-хорошему должно сохраняться в бд, если RMQ вдруг лежит
    // но у меня не работает, так что TODO
    x.AddEntityFrameworkOutbox<AuctionDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"], "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:User"]!);
            h.Password(builder.Configuration["RabbitMq:Password"]!);
        });

        cfg.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
        cfg.UseConsumeFilter(typeof(CorrelationConsumeFilter<>), context);
        cfg.ConfigureEndpoints(context);
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

var app = builder.Build();
app.UseAuctionObservability();

app.Run();
