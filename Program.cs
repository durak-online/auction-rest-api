using Auction.Domain.Abstractions;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using Auction.Infrastructure.Workers;
using Auction.Mapping;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
    "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}"));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

// DI
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<ILotRepository, InMemoryLotRepository>();
builder.Services.AddSingleton<IBidRepository, InMemoryBidRepository>();

builder.Services.AddAutoMapper(cfg =>
{
    cfg.AddMaps(typeof(LotProfile).Assembly);
    cfg.AddMaps(typeof(BidProfile).Assembly);
});

builder.Services
    .AddOptions<CorsOptions>()
    .Bind(builder.Configuration.GetSection(CorsOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services
    .AddOptions<ExpiredLotsWorkerOptions>()
    .Bind(builder.Configuration.GetSection(ExpiredLotsWorkerOptions.SectionName))
    .ValidateOnStart();

builder.Services.AddCors(o => o.AddDefaultPolicy(policy =>
{
    var opts = builder.Configuration
        .GetSection(CorsOptions.SectionName)
        .Get<CorsOptions>() ?? new CorsOptions();

    if (opts.AllowedOrigins.Length == 0)
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        return;
    }

    policy
        .WithOrigins(opts.AllowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();   // нужен для SignalR с JWT
}));

builder.Services.AddHostedService<ExpiredLotsWorker>();

var app = builder.Build();

app.UseSerilogRequestLogging(options =>
{
    options.GetLevel = (httpContext, elapsed, ex) =>
    {
        if (ex != null || httpContext.Response.StatusCode >= 500)
            return LogEventLevel.Error;

        if (httpContext.Response.StatusCode >= 400)
            return LogEventLevel.Warning;

        if (elapsed > 500)
            return LogEventLevel.Information;

        return LogEventLevel.Verbose;
    };
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // localhost:5000/scalar
}

app.MapControllers();

app.Run();