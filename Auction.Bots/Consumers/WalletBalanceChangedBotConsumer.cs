using Auction.Contracts.Events;
using MassTransit;

namespace Auction.Bots.Consumers;

public class WalletBalanceChangedBotConsumer(BotStateStore store, ILogger<WalletBalanceChangedBotConsumer> logger)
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
