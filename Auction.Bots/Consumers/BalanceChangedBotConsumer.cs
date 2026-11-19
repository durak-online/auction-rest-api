using Auction.Contracts.Events;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Auction.Bots.Consumers;

public class WalletBalanceChangedBotEvent(BotStateStore store, ILogger<WalletBalanceChangedBotEvent> logger)
    : IConsumer<WalletBalanceChangedEvent>
{
    public Task Consume(ConsumeContext<WalletBalanceChangedEvent> context)
    {
        var evt = context.Message;

        foreach (var state in store.GetAll())
        {
            if (state.UserId == evt.UserId)
            {
                state.AvailableBalance = evt.AvailableBalance;
                logger.LogDebug("WalletBalanceChanged: bot {BotId} balance = {Balance}", state.BotId, evt.AvailableBalance);
            }
        }
        return Task.CompletedTask;
    }
}
