namespace TriplyApi.Services.PoiImages;

public interface ICacheKeyService
{
    string BuildCacheKey(
        string destination,
        string? canonicalName,
        string name,
        string? placeType,
        string? category
    );
}
