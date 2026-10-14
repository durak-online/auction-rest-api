using Auction.Domain.Abstractions;
using Auction.Infrastructure;
using Auction.Mapping;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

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

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // localhost:5000/scalar
}

app.MapControllers();

app.Run();