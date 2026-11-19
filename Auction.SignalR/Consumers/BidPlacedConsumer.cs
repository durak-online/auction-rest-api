using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class BidPlacedConsumer(IHubContext<AuctionHub> hubContext, ILogger<BidPlacedConsumer> logger)
    : IConsumer<BidPlacedEvent>
{
    public async Task Consume(ConsumeContext<BidPlacedEvent> context)
    {
        var message = context.Message;
        logger.LogInformation("BidPlacedConsumer received message for LotId={LotId}", message.LotId);

        await hubContext.Clients.Group($"lot-{message.LotId}")
            .SendAsync("BidPlaced", message);
    }
}
