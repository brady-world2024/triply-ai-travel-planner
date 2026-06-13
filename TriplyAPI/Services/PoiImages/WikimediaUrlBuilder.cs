namespace TriplyApi.Services.PoiImages;

public sealed class WikimediaUrlBuilder : IWikimediaUrlBuilder
{
    public PoiImageResultItem BuildFromFileName(string fileName)
    {
        var trimmed = fileName?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return new PoiImageResultItem
            {
                Url = "",
                Source = "wikimedia"
            };
        }

        var encoded = Uri.EscapeDataString(trimmed);
        var filePageUrl = $"https://commons.wikimedia.org/wiki/File:{encoded}";
        var displayUrl = $"https://commons.wikimedia.org/wiki/Special:FilePath/{encoded}?width=1200";

        return new PoiImageResultItem
        {
            Url = displayUrl,
            Source = "wikimedia",
            PageUrl = filePageUrl,
            AttributionText = $"Source: Wikimedia Commons — {filePageUrl}"
        };
    }
}
