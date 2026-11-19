using Auction.Contracts.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Auction.Bots.Consumers;

public class LotCreatedBotConsumer(BotStateStore store, ILogger<LotCreatedBotConsumer> logger)
    : IConsumer<LotCreatedEvent>
{
    public Task Consume(ConsumeContext<LotCreatedEvent> context)
    {
        var evt = context.Message;
        var lot = new LotInfo(evt.LotId, evt.Title, evt.StartPrice, evt.CreatorId, null, evt.EndsAt);
        foreach (var state in store.GetAll())
            state.ActiveLots.TryAdd(lot.Id, lot);
        logger.LogDebug("LotCreated: {Title} added to all bots", evt.Title);
        return Task.CompletedTask;
    }
}
