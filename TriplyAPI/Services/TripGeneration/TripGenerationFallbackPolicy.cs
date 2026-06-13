using TriplyApi.Integrations.Common;

namespace TriplyApi.Services.TripGeneration;

public static class TripGenerationFallbackPolicy
{
    private static readonly HashSet<ExternalFailureCategory> FallbackEligibleCategories =
    [
        ExternalFailureCategory.UpstreamTimeout,
        ExternalFailureCategory.UpstreamRateLimited,
        ExternalFailureCategory.UpstreamServerError,
        ExternalFailureCategory.NetworkFailure,
        ExternalFailureCategory.ResponseParseFailed,
        ExternalFailureCategory.CircuitBreakerOpen,
        ExternalFailureCategory.ProviderUnavailable
    ];

    public static bool IsEligible(ExternalServiceException failure)
        => FallbackEligibleCategories.Contains(failure.Category);

    public static IReadOnlySet<ExternalFailureCategory> EligibleCategories => FallbackEligibleCategories;
}
