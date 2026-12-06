using Auction.Domain.Abstractions;
using Auction.Domain.Models;
using Auction.Infrastructure;
using Auction.Infrastructure.Options;
using Auction.Infrastructure.Repositories;
using Auction.Tests.Fixtures;
using Auction.Worker;
using Auction.Worker.Services;
using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Auction.Tests.Infrastructure;

[TestFixture]
public sealed class ExpiredLotsWorkerTests
{
    [Test]
    public async Task StartAsync_ProcessesExpiredLotOnTick_AndStopsGracefully()
    {
        var dbName = Guid.NewGuid().ToString();
        var clock = new FakeClock();
        var services = new ServiceCollection();

        services.AddDbContext<AuctionDbContext>(o => o
            .UseInMemoryDatabase(dbName)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddSingleton<IClock>(clock);
        services.AddScoped<ILotRepository, EfLotRepository>();
        services.AddScoped(_ => new Mock<IWalletRepository>().Object);
        services.AddScoped(_ => new Mock<IPublishEndpoint>().Object);
        services.AddLogging();
        services.AddSingleton(Options.Create(new ExpiredLotsWorkerOptions
        {
            ExpiredLotsScanIntervalSeconds = 1,
            ExpiredLotsBatchSize = 10,
            LeaseTtlSeconds = 10
        }));
        services.AddScoped<ExpiredLotsProcessor>();

        await using var provider = services.BuildServiceProvider();

        var lot = LotBuilder.Active(endsAt: clock.UtcNow.AddSeconds(-5));
        await using (var seedScope = provider.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<AuctionDbContext>();
            db.Users.Add(new User { Id = lot.CreatorUserId, Username = "worker_test_creator" });
            db.Lots.Add(lot);
            await db.SaveChangesAsync();
        }

        var worker = new ExpiredLotsWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IOptions<ExpiredLotsWorkerOptions>>(),
            NullLogger<ExpiredLotsWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        Lot? updated = null;
        while (DateTime.UtcNow < deadline)
        {
            await using var checkScope = provider.CreateAsyncScope();
            var db = checkScope.ServiceProvider.GetRequiredService<AuctionDbContext>();
            updated = await db.Lots.FindAsync(lot.Id);
            if (updated?.Status == LotStatus.Finished)
                break;
            await Task.Delay(150);
        }

        await worker.StopAsync(CancellationToken.None);

        updated.Should().NotBeNull();
        updated!.Status.Should().Be(LotStatus.Finished);
    }
}