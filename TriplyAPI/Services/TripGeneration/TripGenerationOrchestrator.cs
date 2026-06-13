using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.TripGeneration;
using TriplyApi.Observability;

namespace TriplyApi.Services.TripGeneration;

public sealed class TripGenerationOrchestrator : ITripGenerationOrchestrator
{
    private readonly IReadOnlyDictionary<string, IStructuredTripGenerationClient> _clients;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<TripGenerationOrchestrator> _log;
    private readonly TriplyMetrics _metrics;

    public TripGenerationOrchestrator(
        IEnumerable<IStructuredTripGenerationClient> clients,
        IHttpContextAccessor httpContextAccessor,
        ILogger<TripGenerationOrchestrator> log,
        TriplyMetrics metrics
    )
    {
        _clients = clients.ToDictionary(client => client.ProviderName, StringComparer.OrdinalIgnoreCase);
        _httpContextAccessor = httpContextAccessor;
        _log = log;
        _metrics = metrics;
    }

    public async Task<TripGenerationExecutionResult<T>> ExecuteAsync<T>(
        StructuredTripGenerationRequest request,
        Func<StructuredTripGenerationResult, T> materialize,
        CancellationToken ct
    )
    {
        using var orchestrationActivity = TriplyTelemetry.ActivitySource.StartActivity(
            "trip.generation.orchestrate",
            ActivityKind.Internal
        );
        var primary = GetRequiredClient(TripGenerationProviderNames.OpenAI);
        var fallback = GetRequiredClient(TripGenerationProviderNames.Gemini);
        orchestrationActivity?.SetTag("trip.primary_provider", primary.ProviderName);
        orchestrationActivity?.SetTag("trip.fallback_provider", fallback.ProviderName);

        try
        {
            return await ExecuteProviderAsync(primary, request, materialize, isFallback: false, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (ExternalServiceException ex) when (TripGenerationFallbackPolicy.IsEligible(ex))
        {
            orchestrationActivity?.SetTag("error.category", ex.Category.ToString());
            _metrics.RecordTripGenerationFallback(
                primary.ProviderName,
                fallback.ProviderName,
                TriplyMetrics.NormalizeTagValue(ex.Category.ToString())
            );
            _log.LogWarning(
                "TripGenerationFallbackTriggered TraceId={TraceId} PrimaryProvider={PrimaryProvider} FallbackProvider={FallbackProvider} FailureCategory={FailureCategory} UpstreamStatus={UpstreamStatus}",
                GetTraceId(),
                primary.ProviderName,
                fallback.ProviderName,
                ex.Category,
                ex.StatusCode is { } statusCode ? (int)statusCode : null
            );

            return await ExecuteProviderAsync(fallback, request, materialize, isFallback: true, ct);
        }
    }

    private async Task<TripGenerationExecutionResult<T>> ExecuteProviderAsync<T>(
        IStructuredTripGenerationClient provider,
        StructuredTripGenerationRequest request,
        Func<StructuredTripGenerationResult, T> materialize,
        bool isFallback,
        CancellationToken ct
    )
    {
        using var providerActivity = TriplyTelemetry.ActivitySource.StartActivity(
            "trip.generation.provider",
            ActivityKind.Internal
        );
        providerActivity?.SetTag("ai.provider", provider.ProviderName);
        providerActivity?.SetTag("trip.is_fallback", isFallback);
        _log.LogDebug(
            "TripGenerationProviderAttempt TraceId={TraceId} Provider={Provider} IsFallback={IsFallback}",
            GetTraceId(),
            provider.ProviderName,
            isFallback
        );
        var sw = Stopwatch.StartNew();

        try
        {
            var result = await provider.GenerateStructuredTripAsync(request, ct);
            var value = materialize(result);
            sw.Stop();
            _metrics.RecordTripGenerationProviderCall(
                result.ProviderName,
                "success",
                isFallback,
                sw.Elapsed.TotalMilliseconds
            );
            providerActivity?.SetTag("ai.model", result.Model);
            providerActivity?.SetStatus(ActivityStatusCode.Ok);

            _log.LogInformation(
                "TripGenerationProviderSucceeded TraceId={TraceId} Provider={Provider} IsFallback={IsFallback} Model={Model}",
                GetTraceId(),
                result.ProviderName,
                isFallback,
                result.Model
            );

            return new TripGenerationExecutionResult<T>
            {
                Value = value,
                ProviderName = result.ProviderName,
                Model = result.Model,
                FinishReason = result.FinishReason,
                FallbackUsed = isFallback
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            sw.Stop();
            providerActivity?.SetStatus(ActivityStatusCode.Error, "request_cancelled");
            _metrics.RecordTripGenerationProviderCall(
                provider.ProviderName,
                "cancelled",
                isFallback,
                sw.Elapsed.TotalMilliseconds,
                "request_cancelled"
            );
            throw;
        }
        catch (ExternalServiceException ex)
        {
            sw.Stop();
            providerActivity?.SetStatus(ActivityStatusCode.Error, ex.Category.ToString());
            providerActivity?.SetTag("error.category", ex.Category.ToString());
            _metrics.RecordTripGenerationProviderCall(
                provider.ProviderName,
                "failure",
                isFallback,
                sw.Elapsed.TotalMilliseconds,
                TriplyMetrics.NormalizeTagValue(ex.Category.ToString())
            );
            _log.LogWarning(
                ex,
                "TripGenerationProviderFailed TraceId={TraceId} Provider={Provider} IsFallback={IsFallback} Category={Category} UpstreamStatus={UpstreamStatus} RetryAfterSeconds={RetryAfterSeconds}",
                GetTraceId(),
                provider.ProviderName,
                isFallback,
                ex.Category,
                ex.StatusCode is { } statusCode ? (int)statusCode : null,
                ex.RetryAfter is { } retryAfter ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)) : null
            );
            throw;
        }
    }

    private IStructuredTripGenerationClient GetRequiredClient(string providerName)
    {
        if (_clients.TryGetValue(providerName, out var provider))
        {
            return provider;
        }

        throw new InvalidOperationException(
            $"Trip generation provider '{providerName}' is not registered."
        );
    }

    private string? GetTraceId() => _httpContextAccessor.HttpContext?.TraceIdentifier;
}
