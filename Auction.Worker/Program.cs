using Auction.Domain.Abstractions;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using Auction.Infrastructure.Repositories;
using Auction.Observability;
using Auction.Worker;
using Auction.Worker.Consumers;
using Auction.Worker.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddAuctionObservability(
    serviceName: "auction-worker",
    includeNpgsql: true);

builder.Services.AddDbContext<AuctionDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ILotRepository, EfLotRepository>();
builder.Services.AddScoped<IWalletRepository, EfWalletRepository>();
builder.Services.AddScoped<ExpiredLotsProcessor>();
builder.Services.AddScoped<WalletReportGenerator>();

builder.Services
    .AddOptions<ExpiredLotsWorkerOptions>()
    .Bind(builder.Configuration.GetSection(ExpiredLotsWorkerOptions.SectionName))
    .ValidateOnStart();

builder.Services.AddHostedService<ExpiredLotsWorker>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<GenerateWalletReportConsumer>();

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

        cfg.UseMessageRetry(r => r.Immediate(3));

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

app.Run();
