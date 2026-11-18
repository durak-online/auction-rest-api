using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class BidPlacedConsumer(IHubContext<AuctionHub> hubContext)
    : IConsumer<BidPlacedEvent>
{
    public async Task Consume(ConsumeContext<BidPlacedEvent> context)
    {
        var message = context.Message;

        await hubContext.Clients.Group($"lot-{message.LotId}")
            .SendAsync("BidPlaced", message);
    }
}
