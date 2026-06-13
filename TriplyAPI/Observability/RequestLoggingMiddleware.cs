using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace TriplyApi.Observability;

public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _log;
    private readonly IOptions<RequestLoggingOptions> _options;
    private readonly TriplyMetrics _metrics;

    public RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestLoggingMiddleware> log,
        IOptions<RequestLoggingOptions> options,
        TriplyMetrics metrics
    )
    {
        _next = next;
        _log = log;
        _options = options;
        _metrics = metrics;
    }

    public async Task Invoke(HttpContext context)
    {
        var options = _options.Value;
        var sw = Stopwatch.StartNew();
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "";
        var traceId = context.TraceIdentifier;
        var userId = RequestContext.GetUserId(context);
        var loggingEnabled = options.Enabled;
        var excludedFromLogs = IsExcludedPath(path, options.ExcludePaths);

        _metrics.ChangeHttpRequestsInFlight(1);

        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _metrics.RecordHttpRequest(
                context,
                StatusCodes.Status500InternalServerError,
                sw.Elapsed.TotalMilliseconds
            );
            if (loggingEnabled)
            {
                _log.LogError(
                    ex,
                    "HttpRequestUnhandledException Method={Method} Path={Path} Status={Status} DurationMs={DurationMs} TraceId={TraceId} UserId={UserId}",
                    method,
                    path,
                    StatusCodes.Status500InternalServerError,
                    sw.ElapsedMilliseconds,
                    traceId,
                    userId
                );
            }
            throw;
        }
        finally
        {
            _metrics.ChangeHttpRequestsInFlight(-1);
        }

        sw.Stop();
        var status = context.Response.StatusCode;
        var elapsedMs = sw.ElapsedMilliseconds;
        _metrics.RecordHttpRequest(context, status, sw.Elapsed.TotalMilliseconds);

        if (!loggingEnabled || excludedFromLogs)
        {
            return;
        }

        if (status >= 500)
        {
            _log.LogError(
                "HttpRequestFailed Method={Method} Path={Path} Status={Status} DurationMs={DurationMs} TraceId={TraceId} UserId={UserId}",
                method,
                path,
                status,
                elapsedMs,
                traceId,
                userId
            );
            return;
        }

        if ((status == StatusCodes.Status401Unauthorized || status == StatusCodes.Status403Forbidden) && options.LogAuthFailures)
        {
            _log.LogWarning(
                "HttpRequestAuthFailure Method={Method} Path={Path} Status={Status} DurationMs={DurationMs} TraceId={TraceId} UserId={UserId}",
                method,
                path,
                status,
                elapsedMs,
                traceId,
                userId
            );
            return;
        }

        if (elapsedMs >= Math.Max(0, options.SlowRequestThresholdMs))
        {
            _log.LogWarning(
                "HttpRequestSlow Method={Method} Path={Path} Status={Status} DurationMs={DurationMs} TraceId={TraceId} UserId={UserId}",
                method,
                path,
                status,
                elapsedMs,
                traceId,
                userId
            );
            return;
        }

        if (!options.LogSuccessfulRequests) return;
        if (!ShouldSampleSuccess(options.SampleRate)) return;

        _log.LogDebug(
            "HttpRequestCompleted Method={Method} Path={Path} Status={Status} DurationMs={DurationMs} TraceId={TraceId} UserId={UserId}",
            method,
            path,
            status,
            elapsedMs,
            traceId,
            userId
        );
    }

    private static bool IsExcludedPath(string path, IReadOnlyCollection<string>? excludedPaths)
    {
        if (string.IsNullOrWhiteSpace(path) || excludedPaths is null || excludedPaths.Count == 0)
        {
            return false;
        }

        foreach (var candidate in excludedPaths)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            if (path.StartsWith(candidate.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ShouldSampleSuccess(double sampleRate)
    {
        var normalized = Math.Clamp(sampleRate, 0, 1);
        if (normalized <= 0) return false;
        if (normalized >= 1) return true;
        return Random.Shared.NextDouble() < normalized;
    }
}
