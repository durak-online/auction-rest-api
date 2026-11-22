using System.Diagnostics;
using MassTransit;

namespace Auction.Observability;

public sealed class CorrelationPublishFilter<T> : IFilter<PublishContext<T>> where T : class
{
    public Task Send(PublishContext<T> context, IPipe<PublishContext<T>> next)
    {
        var correlationId = Activity.Current?.GetBaggageItem("correlation_id");
        if (!string.IsNullOrEmpty(correlationId))
        {
            context.Headers.Set(CorrelationIdMiddleware.HeaderName, correlationId);
            if (Guid.TryParse(correlationId, out var guid))
                context.CorrelationId ??= guid;
        }

        return next.Send(context);
    }

    public void Probe(ProbeContext context) => context.CreateFilterScope("correlationPublish");
}

public sealed class CorrelationConsumeFilter<T> : IFilter<ConsumeContext<T>> where T : class
{
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        var correlationId =
            Activity.Current?.GetBaggageItem("correlation_id")
            ?? context.Headers.Get<string>(CorrelationIdMiddleware.HeaderName)
            ?? context.CorrelationId?.ToString();

        if (!string.IsNullOrEmpty(correlationId))
        {
            Activity.Current?.SetBaggage("correlation_id", correlationId);
            Activity.Current?.SetTag("correlation.id", correlationId);

            using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
            {
                await next.Send(context);
                return;
            }
        }

        await next.Send(context);
    }

    public void Probe(ProbeContext context) => context.CreateFilterScope("correlationConsume");
}