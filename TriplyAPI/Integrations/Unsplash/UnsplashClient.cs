using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Services.PoiImages;

namespace TriplyApi.Integrations.Unsplash;

public sealed class UnsplashClient : IUnsplashClient
{
    private const string ProviderName = "Unsplash";
    private const string OperationName = "search.photos";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly UnsplashOptions _options;

    public UnsplashClient(HttpClient httpClient, IOptions<UnsplashOptions> options)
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
            if (string.IsNullOrWhiteSpace(_options.AccessKey))
            {
                throw new ExternalServiceException(
                    ProviderName,
                    OperationName,
                    ExternalFailureCategory.AuthenticationFailure,
                    "Unsplash access key is missing."
                );
            }

            var path =
                $"search/photos?per_page={_options.ResultsPerPage}&orientation={Uri.EscapeDataString(_options.Orientation)}&query={Uri.EscapeDataString(query)}";
            using var response = await _httpClient.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadErrorAsync(response, ct);
                throw ExternalFailureClassifier.FromResponse(
                    ProviderName,
                    OperationName,
                    response,
                    error.Message,
                    error.Code
                );
            }

            var payload = await response.Content.ReadFromJsonAsync<UnsplashSearchResponseDto>(
                JsonOptions,
                ct
            );
            if (payload?.Results is null)
            {
                return [];
            }

            return payload.Results
                .Select(photo =>
                {
                    var imageUrl = photo.Urls?.Regular ?? photo.Urls?.Full;
                    if (string.IsNullOrWhiteSpace(imageUrl))
                    {
                        return null;
                    }

                    var author = photo.User?.Name;
                    var attribution = string.IsNullOrWhiteSpace(author)
                        ? "Photo from Unsplash"
                        : $"Photo by {author} on Unsplash";

                    return new PoiImageResultItem
                    {
                        Url = imageUrl,
                        Source = "stock",
                        PageUrl = photo.Links?.Html,
                        Author = author,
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

    private static async Task<(string? Message, string? Code)> ReadErrorAsync(
        HttpResponseMessage response,
        CancellationToken ct
    )
    {
        try
        {
            var payload = await response.Content.ReadFromJsonAsync<UnsplashErrorResponseDto>(
                JsonOptions,
                ct
            );
            return (payload?.Errors?.FirstOrDefault(), null);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private sealed class UnsplashSearchResponseDto
    {
        [JsonPropertyName("results")]
        public IReadOnlyList<UnsplashPhotoDto>? Results { get; init; }
    }

    private sealed class UnsplashPhotoDto
    {
        [JsonPropertyName("urls")]
        public UnsplashUrlsDto? Urls { get; init; }

        [JsonPropertyName("links")]
        public UnsplashLinksDto? Links { get; init; }

        [JsonPropertyName("user")]
        public UnsplashUserDto? User { get; init; }
    }

    private sealed class UnsplashUrlsDto
    {
        [JsonPropertyName("regular")]
        public string? Regular { get; init; }

        [JsonPropertyName("full")]
        public string? Full { get; init; }
    }

    private sealed class UnsplashLinksDto
    {
        [JsonPropertyName("html")]
        public string? Html { get; init; }
    }

    private sealed class UnsplashUserDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; init; }
    }

    private sealed class UnsplashErrorResponseDto
    {
        [JsonPropertyName("errors")]
        public IReadOnlyList<string>? Errors { get; init; }
    }
}
