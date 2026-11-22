using Auction.Infrastructure.Options;
using Auction.SignalR.Consumers;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System.Text;
using Auction.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddAuctionObservability(
    serviceName: "auction-signalr",
    includeSignalR: true);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day));

builder.Services.AddSignalR();

builder.Services.AddCors(o => o.AddDefaultPolicy(policy =>
    policy.AllowAnyHeader()
          .AllowAnyMethod()
          .AllowCredentials())
);

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey))
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/auction"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<LotCreatedConsumer>();
    x.AddConsumer<BidPlacedConsumer>();
    x.AddConsumer<LotFinishedConsumer>();
    x.AddConsumer<WalletBalanceConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"], "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:User"]!);
            h.Password(builder.Configuration["RabbitMq:Password"]!);
        });

        cfg.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
        cfg.UseConsumeFilter(typeof(CorrelationConsumeFilter<>), context);
        // Эта строчка автоматически создаст очереди в RabbitMQ для всех AddConsumer
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();
app.UseAuctionObservability();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<AuctionHub>("/hubs/auction");

app.Run();