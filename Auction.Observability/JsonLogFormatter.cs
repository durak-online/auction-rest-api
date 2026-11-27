using System.Buffers;
using System.Text;
using System.Text.Json;
using Serilog.Events;
using Serilog.Formatting;

namespace Auction.Observability;

public sealed class JsonLogFormatter : ITextFormatter
{
    public void Format(LogEvent logEvent, TextWriter output)
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("timestamp", logEvent.Timestamp.UtcDateTime.ToString("O"));
            writer.WriteString("level", logEvent.Level.ToString());
            writer.WriteString("message", logEvent.RenderMessage());

            WriteScalar(writer, logEvent, "Service", "serviceName");
            WriteScalar(writer, logEvent, "SourceContext", "sourceContext");
            WriteScalar(writer, logEvent, "TraceId", "traceId");
            WriteScalar(writer, logEvent, "SpanId", "spanId");
            WriteScalar(writer, logEvent, "CorrelationId", "correlationId");

            if (logEvent.Exception is not null)
                writer.WriteString("exception", logEvent.Exception.ToString());

            writer.WriteEndObject();
        }

        output.WriteLine(Encoding.UTF8.GetString(buffer.WrittenSpan));
    }

    private static void WriteScalar(Utf8JsonWriter writer, LogEvent logEvent, string sourceKey, string targetKey)
    {
        if (logEvent.Properties.TryGetValue(sourceKey, out var value) && value is ScalarValue { Value: not null } scalar)
        {
            writer.WriteString(targetKey, scalar.Value.ToString());
        }
    }
}