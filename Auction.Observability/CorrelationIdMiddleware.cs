using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace Auction.Observability;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Activity.Current?.GetBaggageItem("correlation_id")
                            ?? Guid.NewGuid().ToString("N");
        }

        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            context.Response.Headers["X-Server-Time"] = DateTimeOffset.UtcNow.ToString("O");
            return Task.CompletedTask;
        });

        // уйдёт в RabbitMQ/HTTP автоматически с таким способом
        Activity.Current?.SetBaggage("correlation_id", correlationId);
        Activity.Current?.SetTag("correlation.id", correlationId);

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}