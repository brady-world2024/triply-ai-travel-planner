using System.Net;

namespace TriplyApi.Integrations.Common;

public sealed class ExternalServiceException : Exception
{
    public ExternalServiceException(
        string provider,
        string operation,
        ExternalFailureCategory category,
        string message,
        Exception? innerException = null,
        HttpStatusCode? statusCode = null,
        TimeSpan? retryAfter = null,
        string? providerErrorCode = null
    ) : base(message, innerException)
    {
        Provider = provider;
        Operation = operation;
        Category = category;
        StatusCode = statusCode;
        RetryAfter = retryAfter;
        ProviderErrorCode = providerErrorCode;
    }

    public string Provider { get; }

    public string Operation { get; }

    public ExternalFailureCategory Category { get; }

    public HttpStatusCode? StatusCode { get; }

    public TimeSpan? RetryAfter { get; }

    public string? ProviderErrorCode { get; }

    public bool IsTransient =>
        Category is ExternalFailureCategory.UpstreamTimeout
            or ExternalFailureCategory.UpstreamRateLimited
            or ExternalFailureCategory.UpstreamServerError
            or ExternalFailureCategory.NetworkFailure
            or ExternalFailureCategory.CircuitBreakerOpen
            or ExternalFailureCategory.ProviderUnavailable;
}
