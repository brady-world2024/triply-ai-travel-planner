using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TriplyApi.Services.PoiImages;

namespace TriplyApi.Tests;

public sealed class PoiImageEnrichmentServiceTests
{
    [Fact]
    public async Task CacheHit_UsesCachedImages_WithoutExternalCalls()
    {
        var repo = new FakeCacheRepository
        {
            CacheToReturn = new PoiImageCacheRecord
            {
                CacheKey = "cached-key",
                Destination = "Tokyo",
                Name = "Senso-ji",
                CachedAt = DateTimeOffset.UtcNow.AddMinutes(-10),
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(2),
                Images =
                [
                    new PoiImageResultItem
                    {
                        Url = "https://example.com/1.jpg",
                        Source = "wikimedia"
                    }
                ]
            }
        };

        var wikidata = new FakeWikidataClient();
        var stock = new FakeStockImageClient();
        var builder = new WikimediaUrlBuilder();
        var sut = CreateSut(repo, wikidata, stock, builder);

        var response = await sut.GetPoiImagesAsync(new PoiImageLookupRequest
        {
            Destination = "Tokyo",
            Name = "Senso-ji",
            Category = "landmark"
        }, CancellationToken.None);

        Assert.Single(response.Images);
        Assert.Equal(0, wikidata.Calls);
        Assert.Equal(0, stock.Calls);
    }

    [Fact]
    public async Task ExpiredCache_RefreshesFromProviders()
    {
        var repo = new FakeCacheRepository
        {
            CacheToReturn = new PoiImageCacheRecord
            {
                CacheKey = "expired",
                Destination = "Tokyo",
                Name = "Senso-ji",
                CachedAt = DateTimeOffset.UtcNow.AddDays(-31),
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1),
                Images =
                [
                    new PoiImageResultItem
                    {
                        Url = "https://example.com/old.jpg",
                        Source = "stock"
                    }
                ]
            }
        };

        var wikidata = new FakeWikidataClient
        {
            Result = new WikidataLookupResult
            {
                Qid = "Q123",
                ImageFileNames = ["NewImage.jpg"]
            }
        };
        var stock = new FakeStockImageClient();
        var builder = new WikimediaUrlBuilder();
        var sut = CreateSut(repo, wikidata, stock, builder);

        var response = await sut.GetPoiImagesAsync(new PoiImageLookupRequest
        {
            Destination = "Tokyo",
            Name = "Senso-ji",
            Category = "landmark",
            PlaceType = "museum"
        }, CancellationToken.None);

        Assert.Single(response.Images);
        Assert.Equal(1, wikidata.Calls);
        Assert.Equal(0, stock.Calls);
        Assert.NotNull(repo.LastUpsert);
    }

    [Fact]
    public async Task FoodCategory_UsesStockFirstRouting()
    {
        var repo = new FakeCacheRepository();
        var wikidata = new FakeWikidataClient
        {
            Result = new WikidataLookupResult
            {
                Qid = "Q1",
                ImageFileNames = ["Fallback.jpg"]
            }
        };
        var stock = new FakeStockImageClient
        {
            Result =
            [
                new PoiImageResultItem
                {
                    Url = "https://stock/image.jpg",
                    Source = "stock"
                }
            ]
        };
        var builder = new WikimediaUrlBuilder();
        var sut = CreateSut(repo, wikidata, stock, builder);

        var response = await sut.GetPoiImagesAsync(new PoiImageLookupRequest
        {
            Destination = "Tokyo",
            Name = "Ichiran",
            Category = "food",
            PlaceType = "restaurant"
        }, CancellationToken.None);

        Assert.Single(response.Images);
        Assert.Equal("stock", response.Images[0].Source);
        Assert.Equal(1, stock.Calls);
        Assert.Equal(0, wikidata.Calls);
        Assert.Equal("stockFirst", repo.LastUpsert?.SourcePreference);
    }

    [Fact]
    public async Task LandmarkCategory_UsesWikimediaFirstRouting()
    {
        var repo = new FakeCacheRepository();
        var wikidata = new FakeWikidataClient
        {
            Result = new WikidataLookupResult
            {
                Qid = "Q42",
                ImageFileNames = ["Landmark.jpg"]
            }
        };
        var stock = new FakeStockImageClient
        {
            Result =
            [
                new PoiImageResultItem
                {
                    Url = "https://stock/unused.jpg",
                    Source = "stock"
                }
            ]
        };
        var builder = new WikimediaUrlBuilder();
        var sut = CreateSut(repo, wikidata, stock, builder);

        var response = await sut.GetPoiImagesAsync(new PoiImageLookupRequest
        {
            Destination = "Paris",
            Name = "Eiffel Tower",
            Category = "landmark",
            PlaceType = "tower"
        }, CancellationToken.None);

        Assert.Single(response.Images);
        Assert.Equal("wikimedia", response.Images[0].Source);
        Assert.Equal(1, wikidata.Calls);
        Assert.Equal(0, stock.Calls);
        Assert.Equal("wikimediaFirst", repo.LastUpsert?.SourcePreference);
    }

    private static PoiImageEnrichmentService CreateSut(
        IPoiImageCacheRepository repo,
        IWikidataClient wikidata,
        IStockImageClient stock,
        IWikimediaUrlBuilder builder
    )
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["POI_IMAGES_TTL_DAYS"] = "30"
            })
            .Build();

        return new PoiImageEnrichmentService(
            new CacheKeyService(),
            repo,
            wikidata,
            builder,
            stock,
            Options.Create(new PoiImagesOptions
            {
                TtlDays = int.Parse(config["POI_IMAGES_TTL_DAYS"] ?? "30"),
                Provider = "pexels"
            }),
            NullLogger<PoiImageEnrichmentService>.Instance
        );
    }

    private sealed class FakeCacheRepository : IPoiImageCacheRepository
    {
        public PoiImageCacheRecord? CacheToReturn { get; set; }
        public PoiImageCacheRecord? LastUpsert { get; private set; }

        public Task<PoiImageCacheRecord?> GetCacheAsync(string cacheKey, CancellationToken ct)
            => Task.FromResult(CacheToReturn);

        public Task UpsertCacheAsync(PoiImageCacheRecord cache, CancellationToken ct)
        {
            LastUpsert = cache;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeWikidataClient : IWikidataClient
    {
        public int Calls { get; private set; }
        public WikidataLookupResult Result { get; set; } = new();

        public Task<WikidataLookupResult> LookupImageFileNamesAsync(
            string query,
            string destination,
            CancellationToken ct
        )
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeStockImageClient : IStockImageClient
    {
        public int Calls { get; private set; }
        public IReadOnlyList<PoiImageResultItem> Result { get; set; } = [];

        public Task<IReadOnlyList<PoiImageResultItem>> SearchAsync(PoiImageLookupRequest request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }
}
