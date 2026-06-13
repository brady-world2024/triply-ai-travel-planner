using Microsoft.AspNetCore.Http;

namespace TriplyApi.Integrations.Common;

public sealed class OutboundCorrelationIdHandler : DelegatingHandler
{
    public const string HeaderName = "x-correlation-id";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public OutboundCorrelationIdHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var traceId = _httpContextAccessor.HttpContext?.TraceIdentifier;
        if (!string.IsNullOrWhiteSpace(traceId) && !request.Headers.Contains(HeaderName))
        {
            request.Headers.TryAddWithoutValidation(HeaderName, traceId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
