namespace TriplyApi.Services.PoiImages;

public interface IPoiImageCacheRepository
{
    Task<PoiImageCacheRecord?> GetCacheAsync(string cacheKey, CancellationToken ct);
    Task UpsertCacheAsync(PoiImageCacheRecord cache, CancellationToken ct);
}
