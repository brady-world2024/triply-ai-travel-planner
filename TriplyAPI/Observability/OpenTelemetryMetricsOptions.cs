namespace TriplyApi.Observability;

public sealed class OpenTelemetryMetricsOptions
{
    public const string SectionName = "Observability:OpenTelemetry";

    public bool Enabled { get; set; }
    public string? ServiceName { get; set; }
    public string? ServiceVersion { get; set; }
    public string? OtlpEndpoint { get; set; }
    public int ExportIntervalMilliseconds { get; set; } = 10000;
    public double TraceSampleRatio { get; set; } = 1.0;
}
