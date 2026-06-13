using System.Security.Cryptography;
using System.Text;

namespace TriplyApi.Services.PoiImages;

public sealed class CacheKeyService : ICacheKeyService
{
    public string BuildCacheKey(
        string destination,
        string? canonicalName,
        string name,
        string? placeType,
        string? category
    )
    {
        var canonicalNameOrName = Normalize(canonicalName);
        if (string.IsNullOrWhiteSpace(canonicalNameOrName))
        {
            canonicalNameOrName = Normalize(name);
        }

        var placeTypeOrCategoryFallback = Normalize(placeType);
        if (string.IsNullOrWhiteSpace(placeTypeOrCategoryFallback))
        {
            placeTypeOrCategoryFallback = Normalize(category);
        }

        if (string.IsNullOrWhiteSpace(placeTypeOrCategoryFallback))
        {
            placeTypeOrCategoryFallback = "other";
        }

        var input = string.Join(
            "|",
            Normalize(destination),
            canonicalNameOrName,
            placeTypeOrCategoryFallback
        );

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string Normalize(string? value)
        => value?.Trim().ToLowerInvariant() ?? "";
}
