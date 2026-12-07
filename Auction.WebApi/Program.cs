using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using Auction.Infrastructure.Repositories;
using Auction.Observability;
using Auction.WebApi.Mapping;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.AddAuctionObservability(
    serviceName: "auction-webapi",
    includeNpgsql: true);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

builder.Services.AddSignalR(); 

builder.Services.AddMassTransit(x =>
{
    x.AddEntityFrameworkOutbox<AuctionDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });
    
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitPort = builder.Configuration.GetValue<ushort?>("RabbitMq:Port") ?? 5672; //для testcontainers
        cfg.Host(builder.Configuration["RabbitMq:Host"], rabbitPort, "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:User"]!);
            h.Password(builder.Configuration["RabbitMq:Password"]!);
        });
        
        cfg.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
        cfg.UseConsumeFilter(typeof(CorrelationConsumeFilter<>), context);

        cfg.UseMessageRetry(r => r.Immediate(3));
    });
});

// DB
builder.Services.AddDbContext<AuctionDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

//JWT auth
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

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
builder.Services.AddAuthorization();

// DI
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ILotRepository, EfLotRepository>();
builder.Services.AddScoped<IBidRepository, EfBidRepository>();
builder.Services.AddScoped<IWalletRepository, EfWalletRepository>();
builder.Services.AddScoped<IUserRepository, EfUserRepository>();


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

builder.Services
    .AddOptions<FeatureFlagsOptions>()
    .Bind(builder.Configuration.GetSection(FeatureFlagsOptions.SectionName))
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

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddNpgSql(builder.Configuration.GetConnectionString("Postgres")!,
        name: "postgres", tags: ["ready", "db"])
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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // localhost:5000/scalar
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuctionDbContext>();
    try
    {
        db.Database.Migrate();
        app.Logger.LogInformation("Миграции успешно применены.");
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Ошибка при применении миграций!");
        throw; // упадем, чтобы не запускаться с пустой БД
    }

    // Да, здесь, вопросы? (я не знаю где ещё это делать)
    var admin = db.Users.FirstOrDefault(u => u.Username == "admin");
    var passwordHash = BCrypt.Net.BCrypt.HashPassword(builder.Configuration["AdminPassword"]);
    using var transaction = db.Database.BeginTransaction();
    try
    {
        if (admin == null)
        {
            var adminId = Guid.NewGuid();
            
            db.Users.Add(new User
            {
                Id = adminId,
                Username = "admin",
                PasswordHash = passwordHash,
                Role = Role.Admin
            });
            db.Wallets.Add(new Wallet { UserId = adminId, AvailableBalance = 1000000m });
            
            app.Logger.LogInformation("Аккаунт администратора не найден и будет создан");
        }
        else
        {
            // если в секретах поменяется пароль, то обновим в базе
            admin.PasswordHash = passwordHash;
            db.Users.Update(admin);

            app.Logger.LogInformation("Аккаунт администратора найден и будет обновлен пароль");
        }

        db.SaveChanges();
        transaction.Commit();

        app.Logger.LogInformation("Успешно создан/обновлен аккаунт администратора");
    }
    catch (Exception ex)
    {
        transaction.Rollback();
        app.Logger.LogError(ex, "Не удалось создать/обновить аккаунт администратора");
    }
}

app.Run();
