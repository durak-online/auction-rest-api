using System.Net;
using System.Net.Http.Json;
using Auction.Domain.Dtos;
using Auction.Domain.Models;
using FluentAssertions;
using NUnit.Framework;

namespace Auction.Tests.Integration;

[TestFixture]
[Category("Integration")]
public sealed class WebApiIntegrationTests
{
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

    private IntegrationTestEnvironment env = null!;

    [Test]
    public async Task Health_Returns200()
    {
        using var client = env.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task ProtectedEndpoint_WithoutToken_Returns401()
    {
        using var client = env.CreateClient();

        var response = await client.PostAsJsonAsync("/api/lots", new CreateLotDto
        {
            Title = "Unauthorized Lot",
            StartPrice = 100m,
            DurationSeconds = 60
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task CreateLot_InvalidPayload_Returns400()
    {
        using var client = env.CreateClient();
        await env.RegisterAndAuthorizeAsync(client, $"val_{Guid.NewGuid():N}");

        var response = await client.PostAsJsonAsync("/api/lots", new CreateLotDto
        {
            Title = "   ",
            StartPrice = -10m,
            DurationSeconds = 0
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task FullBidLifecycle_UpdatesLotAndWallets()
    {
        using var sellerClient = env.CreateClient();
        using var bidder1Client = env.CreateClient();
        using var bidder2Client = env.CreateClient();

        var seller = await env.RegisterAndAuthorizeAsync(sellerClient, $"seller_{Guid.NewGuid():N}");
        var bidder1 = await env.RegisterAndAuthorizeAsync(bidder1Client, $"bid1_{Guid.NewGuid():N}");
        var bidder2 = await env.RegisterAndAuthorizeAsync(bidder2Client, $"bid2_{Guid.NewGuid():N}");

        // 1. Продавец создаёт лот
        var createResp = await sellerClient.PostAsJsonAsync("/api/lots", new CreateLotDto
        {
            Title = "Integration Sega",
            StartPrice = 1000m,
            DurationSeconds = 120
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var lot = (await createResp.Content.ReadFromJsonAsync<LotResponseDto>())!;
        lot.CreatorUserId.Should().Be(seller.UserId);

        // 2. Первый участник ставит 1500
        var bid1Resp =
            await bidder1Client.PostAsJsonAsync($"/api/lots/{lot.Id}/bid", new PlaceBidRequestDto { Amount = 1500m });
        bid1Resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var bid1 = (await bid1Resp.Content.ReadFromJsonAsync<BidResponseDto>())!;
        bid1.Status.Should().Be(BidStatus.Accepted);

        var wallet1AfterBid = await bidder1Client.GetFromJsonAsync<WalletResponseDto>("/api/wallet");
        wallet1AfterBid!.AvailableBalance.Should().Be(3500m);
        wallet1AfterBid.ReservedBalance.Should().Be(1500m);

        // 3. Второй участник перебивает ставкой 2000 — деньги первого возвращаются
        var bid2Resp =
            await bidder2Client.PostAsJsonAsync($"/api/lots/{lot.Id}/bid", new PlaceBidRequestDto { Amount = 2000m });
        bid2Resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var wallet1Refunded = await bidder1Client.GetFromJsonAsync<WalletResponseDto>("/api/wallet");
        wallet1Refunded!.AvailableBalance.Should().Be(5000m);
        wallet1Refunded.ReservedBalance.Should().Be(0m);

        var wallet2AfterBid = await bidder2Client.GetFromJsonAsync<WalletResponseDto>("/api/wallet");
        wallet2AfterBid!.AvailableBalance.Should().Be(3000m);
        wallet2AfterBid.ReservedBalance.Should().Be(2000m);

        // 4. Проверяем состояние лота и историю ставок
        var updatedLot = await bidder2Client.GetFromJsonAsync<LotResponseDto>($"/api/lots/{lot.Id}");
        updatedLot!.CurrentPrice.Should().Be(2000m);
        updatedLot.LeaderUserId.Should().Be(bidder2.UserId);
        updatedLot.LeaderUsername.Should().Be(bidder2.Username);

        var bids = await bidder2Client.GetFromJsonAsync<List<BidResponseDto>>($"/api/lots/{lot.Id}/bids");
        bids.Should().HaveCount(2);
        bids![0].Amount.Should().Be(2000m);
        bids[1].Amount.Should().Be(1500m);
    }

    [Test]
    public async Task AdminEndpoint_EnforcesAdminRole()
    {
        using var userClient = env.CreateClient();
        await env.RegisterAndAuthorizeAsync(userClient, $"reg_{Guid.NewGuid():N}");

        var forbidden = await userClient.GetAsync("/api/admin/users");
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var adminClient = env.CreateClient();
        await env.LoginAndAuthorizeAsync(adminClient, "admin", "admin123");

        var ok = await adminClient.GetAsync("/api/admin/users");
        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        var users = await ok.Content.ReadFromJsonAsync<List<UserResponseDto>>();
        users.Should().Contain(u => u.Username == "admin");
    }
}