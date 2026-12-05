using Auction.Contracts.Events;
using Auction.Observability;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class WalletBalanceChangedConsumer(IHubContext<AuctionHub> hubContext, ILogger<WalletBalanceChangedConsumer> logger)
    : IConsumer<WalletBalanceChangedEvent>
{
    public async Task Consume(ConsumeContext<WalletBalanceChangedEvent> context)
    {
        var message = context.Message;
        logger.LogInformation("WalletBalanceConsumer received message for {WalletId}", message.UserId);
        
        using var activity = AuctionTelemetry.ActivitySource.StartActivity("SignalR.BroadcastWalletBalanceChanged");
        activity?.SetTag("user.id", message.UserId);

        await hubContext.Clients.Group($"user-{message.UserId}")
            .SendAsync("BalanceChanged", message);
        
        AuctionTelemetry.SignalRMessagesSentTotal.Add(1, new KeyValuePair<string, object?>("event", "WalletBalanceChanged"));
    }
}
