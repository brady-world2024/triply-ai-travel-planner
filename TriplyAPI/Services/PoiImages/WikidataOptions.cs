using System.ComponentModel.DataAnnotations;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Services.PoiImages;

public sealed class WikidataOptions : ExternalProviderOptions
{
    public const string SectionName = "Wikidata";

    [Range(1, 20)]
    public int SearchLimit { get; set; } = 5;

    public string Language { get; set; } = "en";

    public string UserAgent { get; set; } = "TriplyApi/1.0 (+https://triply.local)";
}
