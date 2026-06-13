using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace TriplyApi.Observability;

public sealed class TriplyMetrics : IDisposable
{
    public const string MeterName = "Triply.Api";
    public const string MeterVersion = "1.0.0";

    private readonly Meter _meter;
    private readonly Counter<long> _httpServerRequests;
    private readonly Histogram<double> _httpServerDurationMs;
    private readonly UpDownCounter<long> _httpServerInFlight;
    private readonly Counter<long> _authEvents;
    private readonly Counter<long> _securityEvents;
    private readonly Counter<long> _rateLimitRejections;
    private readonly Counter<long> _tripGenerationRequests;
    private readonly Histogram<double> _tripGenerationDurationMs;
    private readonly Counter<long> _tripGenerationProviderCalls;
    private readonly Histogram<double> _tripGenerationProviderDurationMs;
    private readonly Counter<long> _tripGenerationFallbacks;
    private readonly Histogram<long> _tripGenerationItineraryDays;
    private readonly Histogram<long> _tripGenerationScheduleItems;
    private readonly Counter<long> _tripStoreOperations;
    private readonly Histogram<double> _tripStoreDurationMs;
    private readonly Histogram<long> _tripStoreListSize;
    private readonly Counter<long> _shareLookups;

    public TriplyMetrics()
    {
        _meter = new Meter(MeterName, MeterVersion);
        _httpServerRequests = _meter.CreateCounter<long>(
            "triply.http.server.requests",
            unit: "{request}",
            description: "Total HTTP requests processed by the API."
        );
        _httpServerDurationMs = _meter.CreateHistogram<double>(
            "triply.http.server.duration",
            unit: "ms",
            description: "HTTP request duration in milliseconds."
        );
        _httpServerInFlight = _meter.CreateUpDownCounter<long>(
            "triply.http.server.in_flight",
            unit: "{request}",
            description: "Current in-flight HTTP requests."
        );
        _authEvents = _meter.CreateCounter<long>(
            "triply.auth.events",
            unit: "{event}",
            description: "Authentication lifecycle events."
        );
        _securityEvents = _meter.CreateCounter<long>(
            "triply.security.events",
            unit: "{event}",
            description: "Security-related events such as CSRF failures or refresh-token reuse."
        );
        _rateLimitRejections = _meter.CreateCounter<long>(
            "triply.rate_limit.rejections",
            unit: "{event}",
            description: "Rate-limit rejections handled by the API."
        );
        _tripGenerationRequests = _meter.CreateCounter<long>(
            "triply.trip_generation.requests",
            unit: "{request}",
            description: "Trip-generation requests by final outcome."
        );
        _tripGenerationDurationMs = _meter.CreateHistogram<double>(
            "triply.trip_generation.duration",
            unit: "ms",
            description: "End-to-end trip-generation duration in milliseconds."
        );
        _tripGenerationProviderCalls = _meter.CreateCounter<long>(
            "triply.trip_generation.provider.calls",
            unit: "{call}",
            description: "Structured trip-generation provider calls."
        );
        _tripGenerationProviderDurationMs = _meter.CreateHistogram<double>(
            "triply.trip_generation.provider.duration",
            unit: "ms",
            description: "Structured trip-generation provider call duration in milliseconds."
        );
        _tripGenerationFallbacks = _meter.CreateCounter<long>(
            "triply.trip_generation.fallbacks",
            unit: "{event}",
            description: "Fallback transitions between trip-generation providers."
        );
        _tripGenerationItineraryDays = _meter.CreateHistogram<long>(
            "triply.trip_generation.itinerary.days",
            unit: "{day}",
            description: "Number of day plans returned by successful trip generation."
        );
        _tripGenerationScheduleItems = _meter.CreateHistogram<long>(
            "triply.trip_generation.schedule.items",
            unit: "{item}",
            description: "Number of schedule items returned by successful trip generation."
        );
        _tripStoreOperations = _meter.CreateCounter<long>(
            "triply.trip_store.operations",
            unit: "{operation}",
            description: "Trip-store operations and outcomes."
        );
        _tripStoreDurationMs = _meter.CreateHistogram<double>(
            "triply.trip_store.duration",
            unit: "ms",
            description: "Trip-store operation duration in milliseconds."
        );
        _tripStoreListSize = _meter.CreateHistogram<long>(
            "triply.trip_store.list_size",
            unit: "{item}",
            description: "Number of trips returned by list operations."
        );
        _shareLookups = _meter.CreateCounter<long>(
            "triply.share.lookups",
            unit: "{lookup}",
            description: "Share-link lookup outcomes."
        );
    }

    public void ChangeHttpRequestsInFlight(long delta)
    {
        _httpServerInFlight.Add(delta);
    }

    public void RecordHttpRequest(HttpContext context, int statusCode, double durationMs)
    {
        var tags = new TagList
        {
            { "http.request.method", context.Request.Method },
            { "http.route", ResolveRoute(context) },
            { "http.response.status_code", statusCode },
            { "http.status_class", ToStatusClass(statusCode) }
        };

        _httpServerRequests.Add(1, tags);
        _httpServerDurationMs.Record(durationMs, tags);
    }

    public void RecordAuthEvent(string action, string outcome, string? reason = null)
    {
        var tags = new TagList
        {
            { "auth.action", NormalizeTagValue(action) },
            { "auth.outcome", NormalizeTagValue(outcome) }
        };
        AddOptionalTag(ref tags, "auth.reason", reason);
        _authEvents.Add(1, tags);
    }

    public void RecordSecurityEvent(string eventName, string outcome, string? reason = null)
    {
        var tags = new TagList
        {
            { "security.event", NormalizeTagValue(eventName) },
            { "security.outcome", NormalizeTagValue(outcome) }
        };
        AddOptionalTag(ref tags, "security.reason", reason);
        _securityEvents.Add(1, tags);
    }

    public void RecordRateLimitRejection(string policyName, HttpContext context)
    {
        var tags = new TagList
        {
            { "rate_limit.policy", NormalizeTagValue(policyName) },
            { "http.route", ResolveRoute(context) },
            { "auth.authenticated", (context.User.Identity?.IsAuthenticated == true).ToString().ToLowerInvariant() }
        };
        _rateLimitRejections.Add(1, tags);
    }

    public void RecordTripGenerationRequest(
        string outcome,
        string? provider,
        bool fallbackUsed,
        string? reason,
        double durationMs,
        int? dayCount = null,
        int? itemCount = null
    )
    {
        var tags = new TagList
        {
            { "trip_generation.outcome", NormalizeTagValue(outcome) },
            { "trip_generation.fallback_used", fallbackUsed.ToString().ToLowerInvariant() }
        };
        AddOptionalTag(ref tags, "ai.provider", provider);
        AddOptionalTag(ref tags, "error.category", reason);

        _tripGenerationRequests.Add(1, tags);
        _tripGenerationDurationMs.Record(durationMs, tags);

        if (string.Equals(outcome, "success", StringComparison.OrdinalIgnoreCase))
        {
            if (dayCount.HasValue)
            {
                _tripGenerationItineraryDays.Record(dayCount.Value, tags);
            }

            if (itemCount.HasValue)
            {
                _tripGenerationScheduleItems.Record(itemCount.Value, tags);
            }
        }
    }

    public void RecordTripGenerationProviderCall(
        string provider,
        string outcome,
        bool isFallback,
        double durationMs,
        string? failureCategory = null
    )
    {
        var tags = new TagList
        {
            { "ai.provider", NormalizeTagValue(provider) },
            { "trip_generation.outcome", NormalizeTagValue(outcome) },
            { "trip_generation.is_fallback", isFallback.ToString().ToLowerInvariant() }
        };
        AddOptionalTag(ref tags, "error.category", failureCategory);

        _tripGenerationProviderCalls.Add(1, tags);
        _tripGenerationProviderDurationMs.Record(durationMs, tags);
    }

    public void RecordTripGenerationFallback(
        string fromProvider,
        string toProvider,
        string failureCategory
    )
    {
        var tags = new TagList
        {
            { "trip_generation.from_provider", NormalizeTagValue(fromProvider) },
            { "trip_generation.to_provider", NormalizeTagValue(toProvider) },
            { "error.category", NormalizeTagValue(failureCategory) }
        };

        _tripGenerationFallbacks.Add(1, tags);
    }

    public void RecordTripStoreOperation(
        string operation,
        string outcome,
        double durationMs,
        int? resultCount = null
    )
    {
        var tags = new TagList
        {
            { "trip_store.operation", NormalizeTagValue(operation) },
            { "trip_store.outcome", NormalizeTagValue(outcome) }
        };

        _tripStoreOperations.Add(1, tags);
        _tripStoreDurationMs.Record(durationMs, tags);

        if (string.Equals(operation, "list", StringComparison.OrdinalIgnoreCase) && resultCount.HasValue)
        {
            _tripStoreListSize.Record(resultCount.Value, tags);
        }
    }

    public void RecordShareLookup(string outcome)
    {
        var tags = new TagList
        {
            { "share.outcome", NormalizeTagValue(outcome) }
        };
        _shareLookups.Add(1, tags);
    }

    public static string ResolveRoute(HttpContext context)
    {
        if (context.GetEndpoint() is RouteEndpoint endpoint)
        {
            var rawText = endpoint.RoutePattern.RawText;
            if (!string.IsNullOrWhiteSpace(rawText))
            {
                return rawText.StartsWith('/') ? rawText : $"/{rawText}";
            }
        }

        var path = context.Request.Path.Value ?? "/";
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        var segments = path
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeRouteSegment);

        return "/" + string.Join('/', segments);
    }

    public static string NormalizeTagValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unknown";
        }

        var chars = new List<char>(value.Length + 8);
        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];

            if (char.IsWhiteSpace(current) || current is '-' or '.' or '/')
            {
                if (chars.Count == 0 || chars[^1] == '_')
                {
                    continue;
                }

                chars.Add('_');
                continue;
            }

            if (char.IsUpper(current) && index > 0 && chars.Count > 0 && chars[^1] != '_')
            {
                chars.Add('_');
            }

            chars.Add(char.ToLowerInvariant(current));
        }

        var normalized = new string(chars.ToArray()).Trim('_');
        return string.IsNullOrWhiteSpace(normalized) ? "unknown" : normalized;
    }

    public void Dispose()
    {
        _meter.Dispose();
    }

    private static void AddOptionalTag(ref TagList tags, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            tags.Add(key, NormalizeTagValue(value));
        }
    }

    private static string NormalizeRouteSegment(string segment)
    {
        if (Guid.TryParse(segment, out _))
        {
            return "{guid}";
        }

        if (LooksLikeHexToken(segment))
        {
            return "{token}";
        }

        return segment;
    }

    private static bool LooksLikeHexToken(string segment)
    {
        if (segment.Length is < 24 or > 64)
        {
            return false;
        }

        foreach (var ch in segment)
        {
            if (!Uri.IsHexDigit(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static string ToStatusClass(int statusCode)
    {
        if (statusCode < 100)
        {
            return "unknown";
        }

        return $"{statusCode / 100}xx";
    }
}
