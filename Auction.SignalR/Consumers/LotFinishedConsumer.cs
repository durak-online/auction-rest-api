using Auction.Contracts.Events;
using Auction.Observability;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class LotFinishedConsumer(IHubContext<AuctionHub> hubContext, ILogger<LotFinishedConsumer> logger)
    : IConsumer<LotFinishedEvent>
{
    public async Task Consume(ConsumeContext<LotFinishedEvent> context)
    {
        var message = context.Message;
        logger.LogInformation("LotFinishedConsumer received message for {LotId}", message.LotId);
        
        using var activity = AuctionTelemetry.ActivitySource.StartActivity("SignalR.BroadcastLotFinished");
        activity?.SetTag("lot.id", message.LotId.ToString());

        // для страницы детальной информации
        await hubContext.Clients.Group($"lot-{message.LotId}")
            .SendAsync("LotFinished", message);

        // для страницы активных лотов
        await hubContext.Clients.Group("lots")
            .SendAsync("LotFinished", message);
        
        AuctionTelemetry.SignalRMessagesSentTotal.Add(1, new KeyValuePair<string, object?>("event", "LotFinished"));
    }
}