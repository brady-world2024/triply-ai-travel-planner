using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.Pexels;
using TriplyApi.Integrations.Unsplash;

namespace TriplyApi.Services.PoiImages;

public sealed class StockImageClient : IStockImageClient
{
    private static readonly HashSet<string> FoodTypes =
    [
        "restaurant",
        "cafe",
        "bar",
        "foodcourt",
        "foodCourt"
    ];

    private static readonly HashSet<string> AreaTypes =
    [
        "neighborhood",
        "district",
        "area"
    ];

    private readonly IPexelsClient _pexelsClient;
    private readonly IUnsplashClient _unsplashClient;
    private readonly ILogger<StockImageClient> _log;
    private readonly string _provider;

    public StockImageClient(
        IPexelsClient pexelsClient,
        IUnsplashClient unsplashClient,
        IOptions<PoiImagesOptions> options,
        ILogger<StockImageClient> log
    )
    {
        _pexelsClient = pexelsClient;
        _unsplashClient = unsplashClient;
        _log = log;

        _provider = (options.Value.Provider ?? "pexels")
            .Trim()
            .ToLowerInvariant();
    }

    public async Task<IReadOnlyList<PoiImageResultItem>> SearchAsync(
        PoiImageLookupRequest request,
        CancellationToken ct
    )
    {
        try
        {
            var query = BuildStockQuery(request);
            if (_provider == "unsplash")
            {
                return await _unsplashClient.SearchAsync(query, ct);
            }

            if (_provider != "pexels")
            {
                _log.LogWarning(
                    "Unknown stock image provider '{Provider}'. Falling back to Pexels.",
                    _provider
                );
            }

            return await _pexelsClient.SearchAsync(query, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (ExternalServiceException ex)
        {
            _log.LogWarning(
                ex,
                "StockImageProviderFailed Provider={Provider} Category={Category}",
                ex.Provider,
                ex.Category
            );
            return [];
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Stock image search failed.");
            return [];
        }
    }

    private static string BuildStockQuery(PoiImageLookupRequest request)
    {
        var canonicalNameOrName = FirstNonEmpty(request.CanonicalName, request.Name);
        var destination = request.Destination.Trim();
        var placeType = (request.PlaceType ?? "").Trim();
        var placeTypeLower = placeType.ToLowerInvariant();
        var categoryLower = (request.Category ?? "").Trim().ToLowerInvariant();

        if (categoryLower == "food" || FoodTypes.Contains(placeType) || FoodTypes.Contains(placeTypeLower))
        {
            return $"{canonicalNameOrName} {destination} restaurant";
        }

        if (AreaTypes.Contains(placeTypeLower))
        {
            return $"{canonicalNameOrName} {destination} streets";
        }

        return $"{canonicalNameOrName} {destination} landmark";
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
}
