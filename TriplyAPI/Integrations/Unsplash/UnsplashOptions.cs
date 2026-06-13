using System.ComponentModel.DataAnnotations;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Integrations.Unsplash;

public sealed class UnsplashOptions : ExternalProviderOptions
{
    public const string SectionName = "Unsplash";

    public string AccessKey { get; set; } = "";

    [Range(1, 50)]
    public int ResultsPerPage { get; set; } = 3;

    public string Orientation { get; set; } = "landscape";
}
