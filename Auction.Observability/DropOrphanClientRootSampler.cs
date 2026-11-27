using System.Diagnostics;
using OpenTelemetry.Trace;

namespace Auction.Observability;
// Не вник, но работает
/// <summary>
/// Sampler для корневых спанов: отбрасывает "лишние" клиентские вызовы (фоновый polling БД/HTTP),
/// но сохраняет все серверные запросы, consumer-ы и фоновые задачи (Server / Consumer / Internal).
/// В связке с ParentBasedSampler все дочерние SQL/HTTP спаны внутри реальных операций записываются полностью
/// </summary>
public sealed class DropOrphanClientRootSampler : Sampler
{
    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters)
    {
        if (samplingParameters.Kind == ActivityKind.Client)
            return new SamplingResult(SamplingDecision.Drop);

        return new SamplingResult(SamplingDecision.RecordAndSample);
    }
}