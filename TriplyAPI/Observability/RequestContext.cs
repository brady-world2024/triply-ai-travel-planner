using System.Security.Claims;

namespace TriplyApi.Observability;

public static class RequestContext
{
    public const string CorrelationIdHeader = "x-correlation-id";
    public const string TraceIdHeader = "x-trace-id";

    public static string? GetUserId(HttpContext context)
        => context.User.FindFirstValue(ClaimTypes.NameIdentifier);
}

