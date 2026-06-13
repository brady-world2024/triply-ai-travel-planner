using System.Diagnostics;
using System.Text.RegularExpressions;

namespace TriplyApi.Observability;

public sealed class CorrelationIdMiddleware
{
    private static readonly Regex AllowedPattern =
        new("^[a-zA-Z0-9_.:-]{8,128}$", RegexOptions.Compiled);

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task Invoke(HttpContext context)
    {
        var incoming = context.Request.Headers[RequestContext.CorrelationIdHeader]
            .FirstOrDefault();

        var traceId = IsValidCorrelationId(incoming)
            ? incoming!
            : CreateTraceId();

        context.TraceIdentifier = traceId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[RequestContext.TraceIdHeader] = traceId;
            return Task.CompletedTask;
        });

        return _next(context);
    }

    private static bool IsValidCorrelationId(string? value)
        => !string.IsNullOrWhiteSpace(value) && AllowedPattern.IsMatch(value);

    private static string CreateTraceId()
    {
        if (Activity.Current is { } activity)
        {
            var fromActivity = activity.TraceId.ToString();
            if (!string.IsNullOrWhiteSpace(fromActivity))
            {
                return fromActivity;
            }
        }

        return Guid.NewGuid().ToString("n");
    }
}

