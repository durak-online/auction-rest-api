using Auction.Contracts.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Auction.Bots.Consumers;

public class BidPlacedBotConsumer(BotStateStore store, ILogger<BidPlacedBotConsumer> logger)
    : IConsumer<BidPlacedEvent>
{
    public Task Consume(ConsumeContext<BidPlacedEvent> context)
    {
        var evt = context.Message;
        
        foreach (var state in store.GetAll())
        {
            if (state.ActiveLots.TryGetValue(evt.LotId, out var lot))
            {
                var updated = lot with
                {
                    CurrentPrice = evt.NewPrice,
                    LeaderUserId = evt.UserId
                };
                state.ActiveLots.TryUpdate(evt.LotId, updated, lot);
            }
        }
        return Task.CompletedTask;
    }
}
