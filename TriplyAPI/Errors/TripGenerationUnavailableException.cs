using Microsoft.AspNetCore.Http;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Errors;

public sealed class TripGenerationUnavailableException : ApiErrorException
{
    public TripGenerationUnavailableException(ExternalServiceException? externalFailure = null)
        : base(
            StatusCodes.Status503ServiceUnavailable,
            "trip_generation_unavailable",
            "Trip generation is temporarily unavailable. Please try again shortly.",
            externalFailure?.RetryAfter is { } retryAfter
                ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                : null,
            externalFailure
        )
    {
        ExternalFailure = externalFailure;
    }

    public ExternalServiceException? ExternalFailure { get; }
}
