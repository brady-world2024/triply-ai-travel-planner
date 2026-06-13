using System.ComponentModel.DataAnnotations;

namespace TriplyApi.Observability;

public sealed class OpenAiGenerationRateLimitOptions
{
    public const string SectionName = "RateLimiting:OpenAiGeneration";

    [Range(1, 100)]
    public int PermitLimit { get; set; } = 3;

    [Range(1, 1440)]
    public int WindowMinutes { get; set; } = 5;

    [Range(0, 100)]
    public int QueueLimit { get; set; } = 0;

    public string PolicyName { get; set; } = RateLimitPolicyNames.OpenAiGeneration;
}
