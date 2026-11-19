using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class WalletBalanceConsumer(IHubContext<AuctionHub> hubContext, ILogger<WalletBalanceConsumer> logger)
    : IConsumer<WalletBalanceChangedEvent>
{
    public async Task Consume(ConsumeContext<WalletBalanceChangedEvent> context)
    {
        var message = context.Message;
        logger.LogInformation("WalletBalanceConsumer received message for {WalletId}", message.UserId);

        await hubContext.Clients.Group($"user-{message.UserId}")
            .SendAsync("BalanceChanged", message);
    }
}
