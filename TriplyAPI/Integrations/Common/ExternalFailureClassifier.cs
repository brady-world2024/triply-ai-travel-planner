using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace TriplyApi.Integrations.Common;

public static class ExternalFailureClassifier
{
    public static ExternalServiceException FromResponse(
        string provider,
        string operation,
        HttpResponseMessage response,
        string? providerMessage = null,
        string? providerErrorCode = null
    )
    {
        var category = response.StatusCode switch
        {
            HttpStatusCode.RequestTimeout => ExternalFailureCategory.UpstreamTimeout,
            HttpStatusCode.TooManyRequests => ExternalFailureCategory.UpstreamRateLimited,
            HttpStatusCode.Unauthorized => ExternalFailureCategory.AuthenticationFailure,
            HttpStatusCode.Forbidden => ExternalFailureCategory.PermissionFailure,
            HttpStatusCode.NotFound => ExternalFailureCategory.NotFound,
            HttpStatusCode.BadRequest => ExternalFailureCategory.SchemaValidationFailed,
            HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout
                => ExternalFailureCategory.ProviderUnavailable,
            >= HttpStatusCode.InternalServerError => ExternalFailureCategory.UpstreamServerError,
            _ => ExternalFailureCategory.Unknown
        };

        var message = string.IsNullOrWhiteSpace(providerMessage)
            ? $"{provider} {operation} failed with status {(int)response.StatusCode}."
            : $"{provider} {operation} failed: {providerMessage}";

        return new ExternalServiceException(
            provider,
            operation,
            category,
            message,
            statusCode: response.StatusCode,
            retryAfter: GetRetryAfter(response.Headers),
            providerErrorCode: providerErrorCode
        );
    }

    public static ExternalServiceException FromException(
        string provider,
        string operation,
        Exception ex
    )
    {
        if (ex is ExternalServiceException externalServiceException)
        {
            return externalServiceException;
        }

        return ex switch
        {
            BrokenCircuitException => new ExternalServiceException(
                provider,
                operation,
                ExternalFailureCategory.CircuitBreakerOpen,
                $"{provider} {operation} circuit breaker is open.",
                ex
            ),
            TimeoutRejectedException => new ExternalServiceException(
                provider,
                operation,
                ExternalFailureCategory.UpstreamTimeout,
                $"{provider} {operation} timed out.",
                ex
            ),
            TaskCanceledException => new ExternalServiceException(
                provider,
                operation,
                ExternalFailureCategory.UpstreamTimeout,
                $"{provider} {operation} timed out.",
                ex
            ),
            HttpRequestException httpRequestException => new ExternalServiceException(
                provider,
                operation,
                ExternalFailureCategory.NetworkFailure,
                $"{provider} {operation} network failure.",
                httpRequestException,
                statusCode: httpRequestException.StatusCode
            ),
            JsonException => new ExternalServiceException(
                provider,
                operation,
                ExternalFailureCategory.ResponseParseFailed,
                $"{provider} {operation} response parsing failed.",
                ex
            ),
            _ => new ExternalServiceException(
                provider,
                operation,
                ExternalFailureCategory.Unknown,
                $"{provider} {operation} failed unexpectedly.",
                ex
            )
        };
    }

    public static TimeSpan? GetRetryAfter(HttpResponseHeaders headers)
    {
        var retryAfter = headers.RetryAfter;
        if (retryAfter is null)
        {
            return null;
        }

        if (retryAfter.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return delta;
        }

        if (retryAfter.Date is { } date)
        {
            var computed = date - DateTimeOffset.UtcNow;
            return computed > TimeSpan.Zero ? computed : null;
        }

        return null;
    }
}
