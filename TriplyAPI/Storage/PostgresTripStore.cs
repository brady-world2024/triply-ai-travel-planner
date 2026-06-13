using System.Data;
using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;
using TriplyApi.Configuration;
using TriplyApi.Models;
using TriplyApi.Observability;

namespace TriplyApi.Storage;

public sealed class PostgresTripStore : ITripStore
{
    private readonly string _connString;
    private readonly TriplyMetrics _metrics;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public PostgresTripStore(IConfiguration cfg, TriplyMetrics metrics)
    {
        _connString = DatabaseConnectionStringResolver.Resolve(cfg);
        _metrics = metrics;
    }

    private IDbConnection Open() => new NpgsqlConnection(_connString);

    public async Task<CreatedTripRecord> SaveAsync(
        string userId,
        TravelRequest request,
        TravelResponse response,
        CancellationToken ct
    )
    {
        var sw = Stopwatch.StartNew();
        const string sql = """
insert into trips (user_id, destination, depart_date, return_date, request_json, response_json, share_token)
values (@userId, @destination, @departDate, @returnDate, @requestJson::jsonb, @responseJson::jsonb, @shareToken)
returning id as "TripId", share_token as "ShareToken";
""";

        var requestJson = JsonSerializer.Serialize(request, JsonOpts);
        var responseJson = JsonSerializer.Serialize(response, JsonOpts);
        var shareToken = Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant();

        using var conn = Open();
        var cmd = new CommandDefinition(
            sql,
            new
            {
                userId,
                destination = request.Destination,
                departDate = request.DepartTime.Date,
                returnDate = request.ReturnTime.Date,
                requestJson,
                responseJson,
                shareToken,
            },
            cancellationToken: ct
        );

        try
        {
            var row = await conn.QuerySingleAsync<CreatedTripRow>(cmd);
            sw.Stop();
            _metrics.RecordTripStoreOperation("save", "success", sw.Elapsed.TotalMilliseconds);
            return new CreatedTripRecord(row.TripId, row.ShareToken);
        }
        catch
        {
            sw.Stop();
            _metrics.RecordTripStoreOperation("save", "failure", sw.Elapsed.TotalMilliseconds);
            throw;
        }
    }

    public async Task<StoredTrip?> GetAsync(string userId, Guid id, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        const string sql = """
select id as "Id",
       user_id as "UserId",
       coalesce(destination, '') as "Destination",
       depart_date as "DepartDate",
       return_date as "ReturnDate",
       created_at as "CreatedAt",
       expires_at as "ExpiresAt",
       share_token as "ShareToken",
       response_json::text as "ResponseJson"
from trips
where id = @id
  and user_id = @userId;
""";

        using var conn = Open();
        var cmd = new CommandDefinition(sql, new { id, userId }, cancellationToken: ct);
        try
        {
            var row = await conn.QuerySingleOrDefaultAsync<StoredTripRow>(cmd);
            sw.Stop();
            _metrics.RecordTripStoreOperation(
                "get",
                row is null ? "miss" : "hit",
                sw.Elapsed.TotalMilliseconds
            );
            return row is null ? null : MapTrip(row);
        }
        catch
        {
            sw.Stop();
            _metrics.RecordTripStoreOperation("get", "failure", sw.Elapsed.TotalMilliseconds);
            throw;
        }
    }

    public async Task<StoredTrip?> GetByShareTokenAsync(string shareToken, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        const string sql = """
select id as "Id",
       user_id as "UserId",
       coalesce(destination, '') as "Destination",
       depart_date as "DepartDate",
       return_date as "ReturnDate",
       created_at as "CreatedAt",
       expires_at as "ExpiresAt",
       share_token as "ShareToken",
       response_json::text as "ResponseJson"
from trips
where share_token = @shareToken
limit 1;
""";

        using var conn = Open();
        var cmd = new CommandDefinition(sql, new { shareToken }, cancellationToken: ct);
        try
        {
            var row = await conn.QuerySingleOrDefaultAsync<StoredTripRow>(cmd);
            sw.Stop();
            _metrics.RecordTripStoreOperation(
                "get_by_share_token",
                row is null ? "miss" : "hit",
                sw.Elapsed.TotalMilliseconds
            );
            return row is null ? null : MapTrip(row);
        }
        catch
        {
            sw.Stop();
            _metrics.RecordTripStoreOperation(
                "get_by_share_token",
                "failure",
                sw.Elapsed.TotalMilliseconds
            );
            throw;
        }
    }

    public async Task<IReadOnlyList<StoredTripSummary>> ListAsync(
        string userId,
        int take,
        CancellationToken ct
    )
    {
        var sw = Stopwatch.StartNew();
        const string sql = """
select id as "Id",
       coalesce(destination, '') as "Destination",
       depart_date as "DepartDate",
       return_date as "ReturnDate",
       created_at as "CreatedAt",
       share_token as "ShareToken"
from trips
where user_id = @userId
order by created_at desc
limit @take;
""";

        using var conn = Open();
        var cmd = new CommandDefinition(sql, new { userId, take }, cancellationToken: ct);
        try
        {
            var rows = await conn.QueryAsync<StoredTripSummaryRow>(cmd);
            var mapped = rows.Select(MapSummary).ToArray();
            sw.Stop();
            _metrics.RecordTripStoreOperation(
                "list",
                "success",
                sw.Elapsed.TotalMilliseconds,
                mapped.Length
            );
            return mapped;
        }
        catch
        {
            sw.Stop();
            _metrics.RecordTripStoreOperation("list", "failure", sw.Elapsed.TotalMilliseconds);
            throw;
        }
    }

    private static StoredTrip MapTrip(StoredTripRow row)
    {
        return new StoredTrip(
            row.Id,
            row.UserId,
            row.Destination,
            row.DepartDate,
            row.ReturnDate,
            row.CreatedAt,
            row.ExpiresAt,
            row.ShareToken,
            DeserializeResponse(row.ResponseJson)
        );
    }

    private static StoredTripSummary MapSummary(StoredTripSummaryRow row)
    {
        return new StoredTripSummary(
            row.Id,
            row.Destination,
            row.DepartDate,
            row.ReturnDate,
            row.CreatedAt,
            row.ShareToken
        );
    }

    private static TravelResponse DeserializeResponse(string json)
    {
        return JsonSerializer.Deserialize<TravelResponse>(json, JsonOpts) ?? new TravelResponse();
    }

    private sealed class CreatedTripRow
    {
        public Guid TripId { get; init; }
        public string ShareToken { get; init; } = string.Empty;
    }

    private sealed class StoredTripRow
    {
        public Guid Id { get; init; }
        public string UserId { get; init; } = string.Empty;
        public string Destination { get; init; } = string.Empty;
        public DateTime? DepartDate { get; init; }
        public DateTime? ReturnDate { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? ExpiresAt { get; init; }
        public string? ShareToken { get; init; }
        public string ResponseJson { get; init; } = string.Empty;
    }

    private sealed class StoredTripSummaryRow
    {
        public Guid Id { get; init; }
        public string Destination { get; init; } = string.Empty;
        public DateTime? DepartDate { get; init; }
        public DateTime? ReturnDate { get; init; }
        public DateTime CreatedAt { get; init; }
        public string? ShareToken { get; init; }
    }
}
