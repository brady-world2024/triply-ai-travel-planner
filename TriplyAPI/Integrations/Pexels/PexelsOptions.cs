using System.ComponentModel.DataAnnotations;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Integrations.Pexels;

public sealed class PexelsOptions : ExternalProviderOptions
{
    public const string SectionName = "Pexels";

    public string ApiKey { get; set; } = "";

    [Range(1, 50)]
    public int ResultsPerPage { get; set; } = 3;

    public string Orientation { get; set; } = "landscape";
}
