using System.Diagnostics;

namespace TriplyApi.Observability;

public static class TriplyTelemetry
{
    public const string ServiceName = "TriplyApi";
    public const string ActivitySourceName = "Triply.Api";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName, "1.0.0");
}
