using Auction.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

namespace Auction.Observability;

public static class ObservabilityExtensions
{
    public static WebApplicationBuilder AddAuctionObservability(
        this WebApplicationBuilder builder,
        string serviceName,
        bool includeNpgsql = false,
        bool includeSignalR = false)
    {
        DotEnvLoader.LoadFromParents();
        builder.Configuration.AddEnvironmentVariables();

        AuctionTelemetry.InitActivitySource(serviceName);

        var useJsonLogs = builder.Configuration.GetValue("Telemetry:JsonLogs", true);

        builder.Host.UseSerilog((ctx, cfg) =>
        {
            cfg.MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Npgsql", LogEventLevel.Warning)
                .MinimumLevel.Override("System", LogEventLevel.Warning)
                .MinimumLevel.Override("MassTransit", LogEventLevel.Warning)
                .MinimumLevel.Override("Auction", LogEventLevel.Information)
                .ReadFrom.Configuration(ctx.Configuration)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Service", serviceName)
                .Enrich.With<ActivityEnricher>();

            if (useJsonLogs)
                cfg.WriteTo.Console(new JsonLogFormatter()); //теперь явно указываем правильный формат для grafana|elk
            else
                cfg.WriteTo.Console(outputTemplate:
                    "[{Timestamp:HH:mm:ss} {Level:u3}] [{SourceContext}] [TraceId={TraceId} Corr={CorrelationId}] {Message:lj}{NewLine}{Exception}");
        });

        var otlpEndpoint = builder.Configuration["Telemetry:OtlpEndpoint"]
                           ?? builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
                           ?? "http://localhost:4318";

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r
                .AddService(
                    serviceName: serviceName,
                    serviceVersion: "1.0.0",
                    serviceInstanceId: Environment.MachineName))
            .WithTracing(tracing =>
            {
                tracing
                    .SetSampler(new ParentBasedSampler(new DropOrphanClientRootSampler())) //избавляет от лишних trace'ов
                    .AddSource(serviceName)
                    .AddSource("MassTransit")
                    .AddAspNetCoreInstrumentation(opts =>
                    {
                        opts.RecordException = true;
                        opts.Filter = ctx =>
                            !ctx.Request.Path.StartsWithSegments("/metrics") &&
                            !ctx.Request.Path.StartsWithSegments("/health");
                    })
                    .AddHttpClientInstrumentation(opts => opts.RecordException = true);

                if (includeNpgsql)
                    tracing.AddNpgsql();

                if (includeSignalR)
                    tracing.AddSource("Microsoft.AspNetCore.SignalR.Server");

                tracing
                    .AddOtlpExporter(opt =>
                    {
                        opt.Endpoint = new Uri($"{otlpEndpoint.TrimEnd('/')}/v1/traces");
                        opt.Protocol = OtlpExportProtocol.HttpProtobuf;
                        opt.HttpClientFactory = () => new HttpClient(new SocketsHttpHandler
                        {
                            UseProxy = false
                        });
                    });
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(AuctionTelemetry.MeterName)
                    .AddMeter("MassTransit")
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddView("auction_lot_finish_duration_seconds", new ExplicitBucketHistogramConfiguration
                    {
                        Boundaries = [0.001, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5]
                    })
                    .AddPrometheusExporter();
            });
        
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddHealthChecks();

        return builder;
    }

    public static WebApplication UseAuctionObservability(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();

        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (httpContext, elapsed, ex) =>
            {
                if (httpContext.Request.Path.StartsWithSegments("/metrics") ||
                    httpContext.Request.Path.StartsWithSegments("/health"))
                    return LogEventLevel.Verbose;

                if (ex != null || httpContext.Response.StatusCode >= 500)
                    return LogEventLevel.Error;

                if (httpContext.Response.StatusCode >= 400)
                    return LogEventLevel.Warning;

                return elapsed > 500 ? LogEventLevel.Information : LogEventLevel.Verbose;
            };
        });

        app.MapPrometheusScrapingEndpoint("/metrics");
        app.MapHealthChecks("/health");

        return app;
    }
}