using System.ComponentModel.DataAnnotations;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Integrations.OpenAI;

public sealed class OpenAIOptions : ExternalProviderOptions
{
    public const string SectionName = "OpenAI";

    [Required]
    public string ApiKey { get; set; } = "";

    [Required]
    public string Model { get; set; } = "gpt-4o";

    public string UserAgent { get; set; } = "TriplyApi/1.0";
}
