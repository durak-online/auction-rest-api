using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class LotFinishedConsumer(IHubContext<AuctionHub> hubContext)
    : IConsumer<LotFinishedEvent>
{
    public async Task Consume(ConsumeContext<LotFinishedEvent> context)
    {
        var message = context.Message;

        await hubContext.Clients.Group($"lot-{message.LotId}")
            .SendAsync("LotFinished", message);
    }
}