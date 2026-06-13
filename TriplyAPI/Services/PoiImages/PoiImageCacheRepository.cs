using System.Data;
using Dapper;
using Npgsql;
using TriplyApi.Configuration;

namespace TriplyApi.Services.PoiImages;

public sealed class PoiImageCacheRepository : IPoiImageCacheRepository
{
    private readonly string _connString;

    public PoiImageCacheRepository(IConfiguration cfg)
    {
        _connString = DatabaseConnectionStringResolver.Resolve(cfg);
    }

    private IDbConnection Open() => new NpgsqlConnection(_connString);

    public async Task<PoiImageCacheRecord?> GetCacheAsync(string cacheKey, CancellationToken ct)
    {
        const string cacheSql = """
select cache_key as "CacheKey",
       destination as "Destination",
       name as "Name",
       canonical_name as "CanonicalName",
       place_type as "PlaceType",
       category as "Category",
       cached_at as "CachedAt",
       expires_at as "ExpiresAt",
       wikidata_qid as "WikidataQid",
       source_preference as "SourcePreference"
from poi_image_cache
where cache_key = @cacheKey;
""";

        const string itemsSql = """
select url as "Url",
       source as "Source",
       page_url as "PageUrl",
       license as "License",
       author as "Author",
       attribution_text as "AttributionText"
from poi_image_cache_items
where cache_key = @cacheKey
order by created_at asc;
""";

        using var conn = Open();
        var cache = await conn.QuerySingleOrDefaultAsync<PoiImageCacheRow>(
            new CommandDefinition(cacheSql, new { cacheKey }, cancellationToken: ct)
        );
        if (cache is null) return null;

        var items = (await conn.QueryAsync<PoiImageResultItem>(
            new CommandDefinition(itemsSql, new { cacheKey }, cancellationToken: ct)
        )).AsList();

        return new PoiImageCacheRecord
        {
            CacheKey = cache.CacheKey,
            Destination = cache.Destination,
            Name = cache.Name,
            CanonicalName = cache.CanonicalName,
            PlaceType = cache.PlaceType,
            Category = cache.Category,
            CachedAt = cache.CachedAt,
            ExpiresAt = cache.ExpiresAt,
            WikidataQid = cache.WikidataQid,
            SourcePreference = cache.SourcePreference,
            Images = items
        };
    }

    public async Task UpsertCacheAsync(PoiImageCacheRecord cache, CancellationToken ct)
    {
        const string upsertCacheSql = """
insert into poi_image_cache (
    cache_key, destination, name, canonical_name, place_type, category,
    cached_at, expires_at, wikidata_qid, source_preference
)
values (
    @CacheKey, @Destination, @Name, @CanonicalName, @PlaceType, @Category,
    @CachedAt, @ExpiresAt, @WikidataQid, @SourcePreference
)
on conflict (cache_key) do update set
    destination = excluded.destination,
    name = excluded.name,
    canonical_name = excluded.canonical_name,
    place_type = excluded.place_type,
    category = excluded.category,
    cached_at = excluded.cached_at,
    expires_at = excluded.expires_at,
    wikidata_qid = excluded.wikidata_qid,
    source_preference = excluded.source_preference;
""";

        const string deleteItemsSql = """
delete from poi_image_cache_items
where cache_key = @cacheKey;
""";

        const string insertItemSql = """
insert into poi_image_cache_items (
    id, cache_key, url, source, page_url, license, author, attribution_text, created_at
)
values (
    @Id, @CacheKey, @Url, @Source, @PageUrl, @License, @Author, @AttributionText, @CreatedAt
);
""";

        await using var conn = new NpgsqlConnection(_connString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await conn.ExecuteAsync(
            new CommandDefinition(upsertCacheSql, cache, transaction: tx, cancellationToken: ct)
        );

        await conn.ExecuteAsync(
            new CommandDefinition(deleteItemsSql, new { cacheKey = cache.CacheKey }, transaction: tx, cancellationToken: ct)
        );

        var now = DateTimeOffset.UtcNow;
        foreach (var item in cache.Images)
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    insertItemSql,
                    new
                    {
                        Id = Guid.NewGuid(),
                        CacheKey = cache.CacheKey,
                        item.Url,
                        item.Source,
                        item.PageUrl,
                        item.License,
                        item.Author,
                        item.AttributionText,
                        CreatedAt = now
                    },
                    transaction: tx,
                    cancellationToken: ct
                )
            );
        }

        await tx.CommitAsync(ct);
    }

    private sealed class PoiImageCacheRow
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
    }
}
