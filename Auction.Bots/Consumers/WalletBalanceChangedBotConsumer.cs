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
                state.ReservedBalance = evt.ReservedBalance;
                logger.LogDebug("WalletBalanceChanged: bot {BotId} available = {Available}, reserved = {Reserved}", 
                    state.BotId, evt.AvailableBalance, evt.ReservedBalance);
            }
        }
        return Task.CompletedTask;
    }
}
