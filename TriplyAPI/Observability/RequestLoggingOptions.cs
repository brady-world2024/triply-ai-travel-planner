namespace TriplyApi.Observability;

public sealed class RequestLoggingOptions
{
    public const string SectionName = "Observability:RequestLogging";

    public bool Enabled { get; set; } = true;
    public bool LogSuccessfulRequests { get; set; } = false;
    public double SampleRate { get; set; } = 0.05;
    public int SlowRequestThresholdMs { get; set; } = 1000;
    public bool LogAuthFailures { get; set; } = true;
    public string[] ExcludePaths { get; set; } = [];
}
