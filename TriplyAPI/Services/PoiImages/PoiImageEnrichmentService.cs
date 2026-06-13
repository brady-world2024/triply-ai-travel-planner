using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Services.PoiImages;

public sealed class PoiImageEnrichmentService : IPoiImageEnrichmentService
{
    private static readonly HashSet<string> LandmarkTypes =
    [
        "museum",
        "monument",
        "church",
        "cathedral",
        "temple",
        "palace",
        "castle",
        "bridge",
        "tower",
        "square"
    ];

    private static readonly HashSet<string> NatureTypes =
    [
        "park",
        "garden",
        "lake",
        "mountain",
        "beach",
        "viewpoint",
        "trail"
    ];

    private static readonly HashSet<string> FoodTypes =
    [
        "restaurant",
        "cafe",
        "bar",
        "foodcourt"
    ];

    private static readonly HashSet<string> ShoppingTypes =
    [
        "mall",
        "market",
        "shoppingstreet"
    ];

    private static readonly HashSet<string> AreaTypes =
    [
        "neighborhood",
        "district",
        "area"
    ];

    private readonly ICacheKeyService _cacheKeyService;
    private readonly IPoiImageCacheRepository _cacheRepository;
    private readonly IWikidataClient _wikidataClient;
    private readonly IWikimediaUrlBuilder _wikimediaUrlBuilder;
    private readonly IStockImageClient _stockImageClient;
    private readonly ILogger<PoiImageEnrichmentService> _log;
    private readonly int _ttlDays;

    public PoiImageEnrichmentService(
        ICacheKeyService cacheKeyService,
        IPoiImageCacheRepository cacheRepository,
        IWikidataClient wikidataClient,
        IWikimediaUrlBuilder wikimediaUrlBuilder,
        IStockImageClient stockImageClient,
        IOptions<PoiImagesOptions> options,
        ILogger<PoiImageEnrichmentService> log
    )
    {
        _cacheKeyService = cacheKeyService;
        _cacheRepository = cacheRepository;
        _wikidataClient = wikidataClient;
        _wikimediaUrlBuilder = wikimediaUrlBuilder;
        _stockImageClient = stockImageClient;
        _log = log;
        _ttlDays = Math.Clamp(options.Value.TtlDays, 1, 365);
    }

    public async Task<PoiImageLookupResponse> GetPoiImagesAsync(PoiImageLookupRequest request, CancellationToken ct)
    {
        var normalized = NormalizeRequest(request);
        var cacheKey = _cacheKeyService.BuildCacheKey(
            normalized.Destination,
            normalized.CanonicalName,
            normalized.Name,
            normalized.PlaceType,
            normalized.Category
        );

        var now = DateTimeOffset.UtcNow;
        var cache = await _cacheRepository.GetCacheAsync(cacheKey, ct);
        if (cache is not null && now < cache.ExpiresAt && cache.Images.Count >= 1)
        {
            return ToLookupResponse(cache);
        }

        var route = DecideRoute(normalized.PlaceType, normalized.Category);
        var sourcePreference = route == RoutingStrategy.StockFirst ? "stockFirst" : "wikimediaFirst";

        var wikidataQid = cache?.WikidataQid;
        var images = new List<PoiImageResultItem>();

        if (route == RoutingStrategy.WikimediaFirst)
        {
            var wikimediaResult = await FetchWikimediaImagesAsync(normalized, ct);
            wikidataQid = wikimediaResult.Qid;
            images.AddRange(wikimediaResult.Images);

            if (images.Count == 0)
            {
                images.AddRange(await _stockImageClient.SearchAsync(normalized, ct));
            }
        }
        else
        {
            images.AddRange(await _stockImageClient.SearchAsync(normalized, ct));

            if (images.Count == 0)
            {
                var wikimediaResult = await FetchWikimediaImagesAsync(normalized, ct);
                wikidataQid = wikimediaResult.Qid;
                images.AddRange(wikimediaResult.Images);
            }
        }

        var persistent = new PoiImageCacheRecord
        {
            CacheKey = cacheKey,
            Destination = normalized.Destination,
            Name = normalized.Name,
            CanonicalName = normalized.CanonicalName,
            PlaceType = normalized.PlaceType,
            Category = normalized.Category,
            CachedAt = now,
            ExpiresAt = now.AddDays(_ttlDays),
            WikidataQid = wikidataQid,
            SourcePreference = sourcePreference,
            Images = images
        };

        try
        {
            await _cacheRepository.UpsertCacheAsync(persistent, ct);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Failed to persist POI image cache for {CacheKey}", cacheKey);
        }

        return ToLookupResponse(persistent);
    }

    private async Task<(string? Qid, IReadOnlyList<PoiImageResultItem> Images)> FetchWikimediaImagesAsync(
        PoiImageLookupRequest request,
        CancellationToken ct
    )
    {
        var query = FirstNonEmpty(request.CanonicalName, request.Name);
        WikidataLookupResult lookup;
        try
        {
            lookup = await _wikidataClient.LookupImageFileNamesAsync(query, request.Destination, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (ExternalServiceException ex)
        {
            _log.LogWarning(
                ex,
                "PoiImageProviderFailed Provider={Provider} Category={Category} Destination={Destination} Name={Name}",
                ex.Provider,
                ex.Category,
                request.Destination,
                request.Name
            );
            return (null, []);
        }

        if (lookup.ImageFileNames.Count == 0)
        {
            return (lookup.Qid, []);
        }

        var images = lookup.ImageFileNames
            .Select(_wikimediaUrlBuilder.BuildFromFileName)
            .Where(i => !string.IsNullOrWhiteSpace(i.Url))
            .Take(8)
            .ToList();

        return (lookup.Qid, images);
    }

    private static PoiImageLookupRequest NormalizeRequest(PoiImageLookupRequest request)
    {
        return new PoiImageLookupRequest
        {
            Destination = request.Destination.Trim(),
            Name = request.Name.Trim(),
            CanonicalName = NormalizeOptional(request.CanonicalName),
            PlaceType = NormalizeOptional(request.PlaceType),
            Category = NormalizeOptional(request.Category)
        };
    }

    private static string? NormalizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return value.Trim();
    }

    private static PoiImageLookupResponse ToLookupResponse(PoiImageCacheRecord cache)
    {
        return new PoiImageLookupResponse
        {
            CacheKey = cache.CacheKey,
            Destination = cache.Destination,
            Name = cache.Name,
            CanonicalName = cache.CanonicalName,
            PlaceType = cache.PlaceType,
            Category = cache.Category,
            Images = cache.Images,
            CachedAt = cache.CachedAt,
            ExpiresAt = cache.ExpiresAt
        };
    }

    private static RoutingStrategy DecideRoute(string? placeTypeRaw, string? categoryRaw)
    {
        var placeType = NormalizeKey(placeTypeRaw);
        var category = NormalizeKey(categoryRaw);

        if (category is "landmark" or "nature" || LandmarkTypes.Contains(placeType) || NatureTypes.Contains(placeType))
        {
            return RoutingStrategy.WikimediaFirst;
        }

        if (category == "food"
            || FoodTypes.Contains(placeType)
            || ShoppingTypes.Contains(placeType)
            || AreaTypes.Contains(placeType))
        {
            return RoutingStrategy.StockFirst;
        }

        return RoutingStrategy.WikimediaFirst;
    }

    private static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return new string(value.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return "";
    }

    private enum RoutingStrategy
    {
        WikimediaFirst,
        StockFirst
    }
}
