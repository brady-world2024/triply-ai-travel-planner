using TriplyApi.Services.PoiImages;

namespace TriplyApi.Tests;

public sealed class CacheKeyServiceTests
{
    [Fact]
    public void BuildCacheKey_IsDeterministic_AndCaseInsensitive()
    {
        var sut = new CacheKeyService();

        var key1 = sut.BuildCacheKey(
            destination: "Tokyo",
            canonicalName: "Senso-ji Temple",
            name: "Sensoji",
            placeType: "Temple",
            category: "Landmark"
        );

        var key2 = sut.BuildCacheKey(
            destination: " tokyo ",
            canonicalName: "senso-ji temple",
            name: "SENSOJI",
            placeType: "temple",
            category: "landmark"
        );

        Assert.Equal(key1, key2);
        Assert.Equal(64, key1.Length);
    }
}
