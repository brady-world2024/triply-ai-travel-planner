using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Services.PoiImages;

namespace TriplyApi.Integrations.Pexels;

public sealed class PexelsClient : IPexelsClient
{
    private const string ProviderName = "Pexels";
    private const string OperationName = "search.photos";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly PexelsOptions _options;

    public PexelsClient(HttpClient httpClient, IOptions<PexelsOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<PoiImageResultItem>> SearchAsync(string query, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            ct.ThrowIfCancellationRequested();
        }

        try
        {
            if (string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                throw new ExternalServiceException(
                    ProviderName,
                    OperationName,
                    ExternalFailureCategory.AuthenticationFailure,
                    "Pexels API key is missing."
                );
            }

            var path =
                $"v1/search?per_page={_options.ResultsPerPage}&orientation={Uri.EscapeDataString(_options.Orientation)}&query={Uri.EscapeDataString(query)}";
            using var response = await _httpClient.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadErrorAsync(response, ct);
                throw ExternalFailureClassifier.FromResponse(
                    ProviderName,
                    OperationName,
                    response,
                    error
                );
            }

            var payload = await response.Content.ReadFromJsonAsync<PexelsSearchResponseDto>(
                JsonOptions,
                ct
            );
            if (payload?.Photos is null)
            {
                return [];
            }

            return payload.Photos
                .Select(photo =>
                {
                    var imageUrl = photo.Src?.Large2x ?? photo.Src?.Large ?? photo.Src?.Original;
                    if (string.IsNullOrWhiteSpace(imageUrl))
                    {
                        return null;
                    }

                    var attribution = string.IsNullOrWhiteSpace(photo.Photographer)
                        ? "Photo from Pexels"
                        : $"Photo by {photo.Photographer} on Pexels";

                    return new PoiImageResultItem
                    {
                        Url = imageUrl,
                        Source = "stock",
                        PageUrl = photo.Url,
                        Author = photo.Photographer,
                        AttributionText = attribution
                    };
                })
                .Where(item => item is not null)
                .Cast<PoiImageResultItem>()
                .ToList();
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
            throw ExternalFailureClassifier.FromException(ProviderName, OperationName, ex);
        }
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var payload = await response.Content.ReadFromJsonAsync<PexelsErrorResponseDto>(JsonOptions, ct);
            return payload?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class PexelsSearchResponseDto
    {
        [JsonPropertyName("photos")]
        public IReadOnlyList<PexelsPhotoDto>? Photos { get; init; }
    }

    private sealed class PexelsPhotoDto
    {
        [JsonPropertyName("url")]
        public string? Url { get; init; }

        [JsonPropertyName("photographer")]
        public string? Photographer { get; init; }

        [JsonPropertyName("src")]
        public PexelsPhotoSourceDto? Src { get; init; }
    }

    private sealed class PexelsPhotoSourceDto
    {
        [JsonPropertyName("large2x")]
        public string? Large2x { get; init; }

        [JsonPropertyName("large")]
        public string? Large { get; init; }

        [JsonPropertyName("original")]
        public string? Original { get; init; }
    }

    private sealed class PexelsErrorResponseDto
    {
        [JsonPropertyName("error")]
        public string? Error { get; init; }
    }
}
