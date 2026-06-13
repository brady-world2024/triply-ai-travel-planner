using System.ComponentModel.DataAnnotations;

namespace TriplyApi.Integrations.Common;

public abstract class ExternalProviderOptions
{
    [Required]
    public string BaseUrl { get; set; } = "";

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 10;

    [Range(0, 5)]
    public int MaxRetryAttempts { get; set; } = 2;

    [Range(50, 10_000)]
    public int RetryBaseDelayMs { get; set; } = 300;

    public bool EnableCircuitBreaker { get; set; }

    [Range(0.01, 1)]
    public double CircuitBreakerFailureRatio { get; set; } = 0.5;

    [Range(1, 1_000)]
    public int CircuitBreakerMinimumThroughput { get; set; } = 5;

    [Range(1, 300)]
    public int CircuitBreakerSamplingDurationSeconds { get; set; } = 30;

    [Range(1, 300)]
    public int CircuitBreakerBreakDurationSeconds { get; set; } = 30;
}
