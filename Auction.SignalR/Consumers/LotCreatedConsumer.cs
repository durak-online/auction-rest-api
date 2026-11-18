using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class LotCreatedConsumer(IHubContext<AuctionHub> hubContext, ILogger<LotCreatedConsumer> logger)
    : IConsumer<LotCreatedEvent>
{
    public async Task Consume(ConsumeContext<LotCreatedEvent> context)
    {
        var message = context.Message;

        await hubContext.Clients.Group($"lots")
            .SendAsync("LotCreated", message);
    }
}
