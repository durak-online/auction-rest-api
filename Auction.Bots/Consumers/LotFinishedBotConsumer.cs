using Auction.Contracts.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Auction.Bots.Consumers;

public class LotFinishedBotConsumer(BotStateStore store, ILogger<LotFinishedBotConsumer> logger)
    : IConsumer<LotFinishedEvent>
{
    public Task Consume(ConsumeContext<LotFinishedEvent> context)
    {
        var lotId = context.Message.LotId;
        foreach (var state in store.GetAll())
            state.ActiveLots.TryRemove(lotId, out _);
        logger.LogDebug("LotFinished: {LotId} removed from all bots", lotId);
        return Task.CompletedTask;
    }
}