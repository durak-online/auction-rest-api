using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class WalletBalanceConsumer(IHubContext<AuctionHub> hubContext)
    : IConsumer<WalletBalanceChangedEvent>
{
    public async Task Consume(ConsumeContext<WalletBalanceChangedEvent> context)
    {
        var msg = context.Message;

        await hubContext.Clients.Group($"user-{msg.UserId}")
            .SendAsync("BalanceChanged", msg);
    }
}
