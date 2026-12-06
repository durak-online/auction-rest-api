using Auction.Contracts.Commands;
using MassTransit;

namespace Auction.Bots.Consumers;

public class StartBotsConsumer(BotManager manager) : IConsumer<StartBotsCommand>
{
    public async Task Consume(ConsumeContext<StartBotsCommand> context)
    {
        await manager.Start(context.Message.Count, Environment.GetEnvironmentVariable("API_URL")!);
    }
}

public class StopBotsConsumer(BotManager manager) : IConsumer<StopBotsCommand>
{
    public async Task Consume(ConsumeContext<StopBotsCommand> context)
    {
        await manager.StopAsync();
    }
}