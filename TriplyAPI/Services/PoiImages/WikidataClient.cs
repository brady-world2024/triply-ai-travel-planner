using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;

namespace TriplyApi.Services.PoiImages;

public sealed class WikidataClient : IWikidataClient
{
    private const string ProviderName = "Wikidata";
    private const string SearchOperation = "wbsearchentities";
    private const string EntitiesOperation = "wbgetentities";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly WikidataOptions _options;
    private readonly ILogger<WikidataClient> _log;

    public WikidataClient(
        HttpClient http,
        IOptions<WikidataOptions> options,
        ILogger<WikidataClient> log
    )
    {
        _http = http;
        _options = options.Value;
        _log = log;
    }

    public async Task<WikidataLookupResult> LookupImageFileNamesAsync(
        string query,
        string destination,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new WikidataLookupResult();
        }

        try
        {
            var qid = await SearchBestQidAsync(query, destination, ct);
            if (string.IsNullOrWhiteSpace(qid))
            {
                return new WikidataLookupResult();
            }

            var filenames = await FetchImageFileNamesAsync(qid, ct);
            return new WikidataLookupResult
            {
                Qid = qid,
                ImageFileNames = filenames
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (ExternalServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.LogWarning(
                ex,
                "ExternalApiRequestFailed Provider={Provider} Operation={Operation} Category={Category} Query={Query}",
                ProviderName,
                SearchOperation,
                ExternalFailureClassifier.FromException(ProviderName, SearchOperation, ex).Category,
                query
            );
            throw ExternalFailureClassifier.FromException(ProviderName, SearchOperation, ex);
        }
    }

    private async Task<string?> SearchBestQidAsync(string query, string destination, CancellationToken ct)
    {
        var path =
            $"w/api.php?action=wbsearchentities&format=json&language={Uri.EscapeDataString(_options.Language)}&limit={_options.SearchLimit}&search={Uri.EscapeDataString(query)}";

        using var response = await _http.GetAsync(
            path,
            HttpCompletionOption.ResponseHeadersRead,
            ct
        );
        if (!response.IsSuccessStatusCode)
        {
            throw ExternalFailureClassifier.FromResponse(ProviderName, SearchOperation, response);
        }

        var payload = await response.Content.ReadFromJsonAsync<WikidataSearchResponseDto>(
            JsonOptions,
            ct
        );
        if (payload?.Search is null)
        {
            throw new ExternalServiceException(
                ProviderName,
                SearchOperation,
                ExternalFailureCategory.ResponseParseFailed,
                "Wikidata search response did not contain a search array."
            );
        }

        var normalizedQuery = query.Trim();
        var normalizedDestination = destination.Trim().ToLowerInvariant();
        var bestScore = int.MinValue;
        string? bestQid = null;

        foreach (var item in payload.Search)
        {
            var id = item.Id;
            if (string.IsNullOrWhiteSpace(id)) continue;

            var label = item.Label ?? "";
            var description = item.Description ?? "";

            var score = ScoreCandidate(normalizedQuery, label, description, normalizedDestination);
            if (score > bestScore)
            {
                bestScore = score;
                bestQid = id;
            }
        }

        return bestQid;
    }

    private async Task<IReadOnlyList<string>> FetchImageFileNamesAsync(string qid, CancellationToken ct)
    {
        var path =
            $"w/api.php?action=wbgetentities&format=json&ids={Uri.EscapeDataString(qid)}&props=claims";

        using var response = await _http.GetAsync(
            path,
            HttpCompletionOption.ResponseHeadersRead,
            ct
        );
        if (!response.IsSuccessStatusCode)
        {
            throw ExternalFailureClassifier.FromResponse(ProviderName, EntitiesOperation, response);
        }

        var payload = await response.Content.ReadFromJsonAsync<WikidataEntitiesResponseDto>(
            JsonOptions,
            ct
        );

        if (payload?.Entities is null)
        {
            throw new ExternalServiceException(
                ProviderName,
                EntitiesOperation,
                ExternalFailureCategory.ResponseParseFailed,
                "Wikidata entity response did not contain entities."
            );
        }

        if (!payload.Entities.TryGetValue(qid, out var entity)
            || entity?.Claims is null
            || !entity.Claims.TryGetValue("P18", out var p18Claims)
            || p18Claims is null)
        {
            return [];
        }

        var names = new List<string>();
        foreach (var claim in p18Claims)
        {
            var fileName = claim.MainSnak?.DataValue?.Value;
            if (string.IsNullOrWhiteSpace(fileName)) continue;
            names.Add(fileName);
        }

        return names
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToList();
    }

    private static int ScoreCandidate(
        string query,
        string label,
        string description,
        string destinationLower
    )
    {
        var score = 0;
        var labelLower = label.Trim().ToLowerInvariant();
        var queryLower = query.Trim().ToLowerInvariant();
        var descriptionLower = description.Trim().ToLowerInvariant();

        if (labelLower == queryLower) score += 50;
        else if (labelLower.StartsWith(queryLower, StringComparison.Ordinal)) score += 20;
        else if (labelLower.Contains(queryLower, StringComparison.Ordinal)) score += 10;

        if (!string.IsNullOrWhiteSpace(destinationLower)
            && descriptionLower.Contains(destinationLower, StringComparison.Ordinal))
        {
            score += 10;
        }

        return score;
    }

    private sealed class WikidataSearchResponseDto
    {
        [JsonPropertyName("search")]
        public IReadOnlyList<WikidataSearchItemDto>? Search { get; init; }
    }

    private sealed class WikidataSearchItemDto
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("label")]
        public string? Label { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }
    }

    private sealed class WikidataEntitiesResponseDto
    {
        [JsonPropertyName("entities")]
        public Dictionary<string, WikidataEntityDto>? Entities { get; init; }
    }

    private sealed class WikidataEntityDto
    {
        [JsonPropertyName("claims")]
        public Dictionary<string, IReadOnlyList<WikidataClaimDto>>? Claims { get; init; }
    }

    private sealed class WikidataClaimDto
    {
        [JsonPropertyName("mainsnak")]
        public WikidataMainSnakDto? MainSnak { get; init; }
    }

    private sealed class WikidataMainSnakDto
    {
        [JsonPropertyName("datavalue")]
        public WikidataDataValueDto? DataValue { get; init; }
    }

    private sealed class WikidataDataValueDto
    {
        [JsonPropertyName("value")]
        public string? Value { get; init; }
    }
}
