using System.ComponentModel.DataAnnotations;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Integrations.Gemini;

public sealed class GeminiOptions : ExternalProviderOptions
{
    public const string SectionName = "Gemini";

    [Required]
    public string ApiKey { get; set; } = "";

    [Required]
    public string Model { get; set; } = "gemini-2.5-flash";

    public string UserAgent { get; set; } = "TriplyApi/1.0";
}
