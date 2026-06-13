using System.ComponentModel.DataAnnotations;

namespace TriplyApi.Services.PoiImages;

public sealed class PoiImagesOptions
{
    public const string SectionName = "PoiImages";

    [Range(1, 365)]
    public int TtlDays { get; set; } = 30;

    public string Provider { get; set; } = "pexels";
}
