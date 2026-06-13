namespace TriplyApi.Integrations.Common;

public enum ExternalFailureCategory
{
    UpstreamTimeout,
    UpstreamRateLimited,
    UpstreamServerError,
    NetworkFailure,
    AuthenticationFailure,
    PermissionFailure,
    NotFound,
    ResponseParseFailed,
    SchemaValidationFailed,
    CircuitBreakerOpen,
    ProviderUnavailable,
    Unknown
}
