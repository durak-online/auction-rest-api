using Auction.Contracts.Events;
using Auction.SignalR.Hubs;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace Auction.SignalR.Consumers;

public class ReportReadyConsumer(IHubContext<AuctionHub> hubContext) : IConsumer<ReportReadyEvent>
{
    public async Task Consume(ConsumeContext<ReportReadyEvent> context)
    {
        await hubContext.Clients.Group($"user-{context.Message.UserId}")
            .SendAsync("ReportReady", context.Message);
    }
}
