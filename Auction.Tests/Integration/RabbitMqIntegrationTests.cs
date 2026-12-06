using System.Net;
using System.Net.Http.Json;
using Auction.Contracts.Events;
using Auction.Domain.Dtos;
using FluentAssertions;
using MassTransit;
using NUnit.Framework;

namespace Auction.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class RabbitMqIntegrationTests
{
    private IntegrationTestEnvironment env = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        env = new IntegrationTestEnvironment();
        await env.StartAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await env.DisposeAsync();
    }

    [Test]
    public async Task CreateLotAndPlaceBid_PublishesEventsViaOutboxToRabbitMqConsumer()
    {
        var expectedTitle = $"RMQ Lot {Guid.NewGuid():N}";
        var lotCreatedTcs = new TaskCompletionSource<LotCreatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var bidPlacedTcs = new TaskCompletionSource<BidPlacedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

        // Поднимаем реального MassTransit-консьюмера на том же RabbitMQ
        var consumerBus = Bus.Factory.CreateUsingRabbitMq(cfg =>
        {
            cfg.Host(new Uri(env.RabbitMqConnectionString));
            cfg.ReceiveEndpoint($"test-events-{Guid.NewGuid():N}", e =>
            {
                e.AutoDelete = true;
                e.Handler<LotCreatedEvent>(ctx =>
                {
                    if (ctx.Message.Title == expectedTitle)
                        lotCreatedTcs.TrySetResult(ctx.Message);
                    return Task.CompletedTask;
                });
                e.Handler<BidPlacedEvent>(ctx =>
                {
                    bidPlacedTcs.TrySetResult(ctx.Message);
                    return Task.CompletedTask;
                });
            });
        });

        await consumerBus.StartAsync();
        try
        {
            using var sellerClient = env.CreateClient();
            using var bidderClient = env.CreateClient();

            var seller = await env.RegisterAndAuthorizeAsync(sellerClient, $"rmq_s_{Guid.NewGuid():N}");
            var bidder = await env.RegisterAndAuthorizeAsync(bidderClient, $"rmq_b_{Guid.NewGuid():N}");

            // Создаём лот -> событие уходит в Postgres Outbox -> доставляется в RabbitMQ
            var createResp = await sellerClient.PostAsJsonAsync("/api/lots", new CreateLotDto
            {
                Title = expectedTitle,
                StartPrice = 500m,
                DurationSeconds = 120
            });
            createResp.StatusCode.Should().Be(HttpStatusCode.Created);
            var lot = (await createResp.Content.ReadFromJsonAsync<LotResponseDto>())!;

            var createdEvt = await lotCreatedTcs.Task.WaitAsync(TimeSpan.FromSeconds(15));
            createdEvt.LotId.Should().Be(lot.Id);
            createdEvt.Title.Should().Be(expectedTitle);
            createdEvt.CreatorId.Should().Be(seller.UserId);
            createdEvt.CreatorUsername.Should().Be(seller.Username);

            // Делаем ставку -> BidPlacedEvent приходит консьюмеру через RabbitMQ
            var bidResp = await bidderClient.PostAsJsonAsync($"/api/lots/{lot.Id}/bid", new PlaceBidRequestDto { Amount = 750m });
            bidResp.StatusCode.Should().Be(HttpStatusCode.OK);

            var bidEvt = await bidPlacedTcs.Task.WaitAsync(TimeSpan.FromSeconds(15));
            bidEvt.LotId.Should().Be(lot.Id);
            bidEvt.UserId.Should().Be(bidder.UserId);
            bidEvt.Username.Should().Be(bidder.Username);
            bidEvt.NewPrice.Should().Be(750m);
            bidEvt.Status.Should().Be(BidStatusContract.Accepted);
        }
        finally
        {
            await consumerBus.StopAsync();
        }
    }
}