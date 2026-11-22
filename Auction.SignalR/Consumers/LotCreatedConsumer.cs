using Auction.Contracts.Events;
using Auction.Observability;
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
        logger.LogInformation("LotCreatedConsumer received message for {LotId} ({LotTitle})", message.LotId, message.Title);
        
        using var activity = AuctionTelemetry.ActivitySource.StartActivity("SignalR.BroadcastLotCreated");
        activity?.SetTag("lot.id", message.LotId.ToString());

        await hubContext.Clients.Group($"lots")
            .SendAsync("LotCreated", message);
        
        AuctionTelemetry.SignalRMessagesSentTotal.Add(1, new KeyValuePair<string, object?>("event", "LotCreated"));
    }
}
