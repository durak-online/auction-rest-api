using Auction.Contracts.Events;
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

        // для страницы детальной информации
        await hubContext.Clients.Group($"lot-{message.LotId}")
            .SendAsync("LotFinished", message);

        // для страницы активных лотов
        await hubContext.Clients.Group("lots")
            .SendAsync("LotFinished", message);
    }
}