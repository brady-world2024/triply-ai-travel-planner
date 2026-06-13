using System.Net;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Timeout;

namespace TriplyApi.Integrations.Common;

public static class ExternalHttpPolicyFactory
{
    public static IAsyncPolicy<HttpResponseMessage> Create(
        string provider,
        ExternalProviderOptions options,
        ILoggerFactory loggerFactory
    )
    {
        var logger = loggerFactory.CreateLogger($"{provider}Resilience");

        var timeoutPolicy = Policy.TimeoutAsync<HttpResponseMessage>(
            TimeSpan.FromSeconds(options.TimeoutSeconds)
        );

        var retryPolicy = Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .Or<TimeoutRejectedException>()
            .OrResult(ShouldRetryResponse)
            .WaitAndRetryAsync(
                retryCount: options.MaxRetryAttempts,
                sleepDurationProvider: (attempt, outcome, _) => ComputeRetryDelay(options, attempt, outcome.Result),
                onRetryAsync: (outcome, delay, attempt, _) =>
                {
                    logger.LogWarning(
                        "ExternalApiRetry Provider={Provider} Attempt={Attempt} DelayMs={DelayMs} Status={Status} ExceptionType={ExceptionType}",
                        provider,
                        attempt,
                        (int)delay.TotalMilliseconds,
                        (int?)outcome.Result?.StatusCode,
                        outcome.Exception?.GetType().Name
                    );
                    return Task.CompletedTask;
                }
            );

        if (!options.EnableCircuitBreaker)
        {
            return Policy.WrapAsync(retryPolicy, timeoutPolicy);
        }

        var circuitBreakerPolicy = Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .Or<TimeoutRejectedException>()
            .OrResult(ShouldRetryResponse)
            .AdvancedCircuitBreakerAsync(
                failureThreshold: options.CircuitBreakerFailureRatio,
                samplingDuration: TimeSpan.FromSeconds(options.CircuitBreakerSamplingDurationSeconds),
                minimumThroughput: options.CircuitBreakerMinimumThroughput,
                durationOfBreak: TimeSpan.FromSeconds(options.CircuitBreakerBreakDurationSeconds),
                onBreak: (outcome, breakDelay) =>
                {
                    logger.LogWarning(
                        "ExternalApiCircuitOpen Provider={Provider} BreakDurationMs={BreakDurationMs} Status={Status} ExceptionType={ExceptionType}",
                        provider,
                        (int)breakDelay.TotalMilliseconds,
                        (int?)outcome.Result?.StatusCode,
                        outcome.Exception?.GetType().Name
                    );
                },
                onReset: () =>
                {
                    logger.LogInformation(
                        "ExternalApiCircuitReset Provider={Provider}",
                        provider
                    );
                },
                onHalfOpen: () =>
                {
                    logger.LogInformation(
                        "ExternalApiCircuitHalfOpen Provider={Provider}",
                        provider
                    );
                }
            );

        return Policy.WrapAsync(retryPolicy, circuitBreakerPolicy, timeoutPolicy);
    }

    private static bool ShouldRetryResponse(HttpResponseMessage response)
    {
        var statusCode = response.StatusCode;
        return statusCode == HttpStatusCode.RequestTimeout
            || statusCode == HttpStatusCode.TooManyRequests
            || (int)statusCode >= 500;
    }

    private static TimeSpan ComputeRetryDelay(
        ExternalProviderOptions options,
        int attempt,
        HttpResponseMessage? response
    )
    {
        var providerRetryAfter = response is null
            ? null
            : ExternalFailureClassifier.GetRetryAfter(response.Headers);
        if (providerRetryAfter is { } retryAfter && retryAfter > TimeSpan.Zero)
        {
            return retryAfter;
        }

        var exponentialFactor = Math.Pow(2, Math.Max(0, attempt - 1));
        var baseDelayMs = Math.Min(options.RetryBaseDelayMs * exponentialFactor, 5_000);
        var jitterMs = Random.Shared.Next(0, Math.Max(1, options.RetryBaseDelayMs / 2));
        return TimeSpan.FromMilliseconds(baseDelayMs + jitterMs);
    }
}
