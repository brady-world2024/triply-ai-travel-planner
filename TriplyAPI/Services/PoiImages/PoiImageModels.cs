namespace TriplyApi.Services.PoiImages;

public sealed class PoiImageLookupRequest
{
    public string Destination { get; init; } = "";
    public string Name { get; init; } = "";
    public string? CanonicalName { get; init; }
    public string? PlaceType { get; init; }
    public string? Category { get; init; }
}

public sealed class PoiImageResultItem
{
    public string Url { get; init; } = "";
    public string Source { get; init; } = "";
    public string? PageUrl { get; init; }
    public string? License { get; init; }
    public string? Author { get; init; }
    public string? AttributionText { get; init; }
}

public sealed class PoiImageLookupResponse
{
    public string CacheKey { get; init; } = "";
    public string Destination { get; init; } = "";
    public string Name { get; init; } = "";
    public string? CanonicalName { get; init; }
    public string? PlaceType { get; init; }
    public string? Category { get; init; }
    public IReadOnlyList<PoiImageResultItem> Images { get; init; } = [];
    public DateTimeOffset CachedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}

public sealed class PoiImageCacheRecord
{
    public string CacheKey { get; init; } = "";
    public string Destination { get; init; } = "";
    public string Name { get; init; } = "";
    public string? CanonicalName { get; init; }
    public string? PlaceType { get; init; }
    public string? Category { get; init; }
    public DateTimeOffset CachedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public string? WikidataQid { get; init; }
    public string? SourcePreference { get; init; }
    public IReadOnlyList<PoiImageResultItem> Images { get; init; } = [];
}
