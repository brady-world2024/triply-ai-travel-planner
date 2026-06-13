using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.TripGeneration;

namespace TriplyApi.Integrations.Gemini;

public sealed class GeminiClient : IGeminiClient, IStructuredTripGenerationClient
{
    private const string ProviderName = TripGenerationProviderNames.Gemini;
    private const string OperationName = "generateContent";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;

    public GeminiClient(HttpClient httpClient, IOptions<GeminiOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    string IStructuredTripGenerationClient.ProviderName => ProviderName;

    public async Task<StructuredTripGenerationResult> GenerateStructuredTripAsync(
        StructuredTripGenerationRequest request,
        CancellationToken ct
    )
    {
        var systemInstruction = string.Join(
            "\n\n",
            request.Messages
                .Where(message => string.Equals(message.Role, "system", StringComparison.OrdinalIgnoreCase))
                .Select(message => message.Content.Trim())
                .Where(content => !string.IsNullOrWhiteSpace(content))
        );

        var messages = request.Messages
            .Where(message => !string.Equals(message.Role, "system", StringComparison.OrdinalIgnoreCase))
            .Select(message => new GeminiTextMessage
            {
                Role = string.Equals(message.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "model"
                    : "user",
                Text = message.Content
            })
            .ToArray();

        var result = await GenerateStructuredContentAsync(
            new GeminiStructuredGenerationRequest
            {
                Model = _options.Model,
                JsonSchema = request.JsonSchema,
                Temperature = request.Temperature,
                MaxOutputTokens = request.MaxOutputTokens,
                SystemInstruction = string.IsNullOrWhiteSpace(systemInstruction)
                    ? null
                    : systemInstruction,
                Messages = messages
            },
            ct
        );

        return new StructuredTripGenerationResult
        {
            ProviderName = ProviderName,
            Content = result.Content,
            Model = result.Model,
            FinishReason = result.FinishReason
        };
    }

    public async Task<GeminiStructuredGenerationResult> GenerateStructuredContentAsync(
        GeminiStructuredGenerationRequest request,
        CancellationToken ct
    )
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
                    "Gemini API key is missing."
                );
            }

            using var schemaDocument = JsonDocument.Parse(request.JsonSchema);
            var payload = new GeminiGenerateContentRequestDto
            {
                SystemInstruction = string.IsNullOrWhiteSpace(request.SystemInstruction)
                    ? null
                    : new GeminiContentDto
                    {
                        Parts =
                        [
                            new GeminiPartDto
                            {
                                Text = request.SystemInstruction
                            }
                        ]
                    },
                Contents = request.Messages
                    .Select(message => new GeminiContentDto
                    {
                        Role = message.Role,
                        Parts =
                        [
                            new GeminiPartDto
                            {
                                Text = message.Text
                            }
                        ]
                    })
                    .ToArray(),
                GenerationConfig = new GeminiGenerationConfigDto
                {
                    Temperature = request.Temperature,
                    MaxOutputTokens = request.MaxOutputTokens,
                    ResponseMimeType = "application/json",
                    ResponseJsonSchema = schemaDocument.RootElement.Clone()
                }
            };

            var model = string.IsNullOrWhiteSpace(request.Model) ? _options.Model : request.Model!;
            using var httpRequest = new HttpRequestMessage(
                HttpMethod.Post,
                $"v1beta/models/{Uri.EscapeDataString(model)}:generateContent"
            )
            {
                Content = JsonContent.Create(payload, options: JsonOptions)
            };

            using var response = await _httpClient.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                ct
            );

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

            var parsed = await response.Content.ReadFromJsonAsync<GeminiGenerateContentResponseDto>(
                JsonOptions,
                ct
            );

            var content = parsed?.Candidates?
                .FirstOrDefault()?
                .Content?
                .Parts?
                .Select(part => part.Text?.Trim())
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));

            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ExternalServiceException(
                    ProviderName,
                    OperationName,
                    ExternalFailureCategory.ResponseParseFailed,
                    "Gemini response did not contain structured content."
                );
            }

            return new GeminiStructuredGenerationResult
            {
                Content = content,
                Model = parsed?.ModelVersion ?? model,
                FinishReason = parsed?.Candidates?.FirstOrDefault()?.FinishReason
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
            var errorResponse = await response.Content.ReadFromJsonAsync<GeminiErrorEnvelopeDto>(
                JsonOptions,
                ct
            );
            return (errorResponse?.Error?.Message, errorResponse?.Error?.Status);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private sealed class GeminiGenerateContentRequestDto
    {
        [JsonPropertyName("systemInstruction")]
        public GeminiContentDto? SystemInstruction { get; init; }

        [JsonPropertyName("contents")]
        public IReadOnlyList<GeminiContentDto> Contents { get; init; } = [];

        [JsonPropertyName("generationConfig")]
        public GeminiGenerationConfigDto GenerationConfig { get; init; } = new();
    }

    private sealed class GeminiContentDto
    {
        [JsonPropertyName("role")]
        public string? Role { get; init; }

        [JsonPropertyName("parts")]
        public IReadOnlyList<GeminiPartDto> Parts { get; init; } = [];
    }

    private sealed class GeminiPartDto
    {
        [JsonPropertyName("text")]
        public string? Text { get; init; }
    }

    private sealed class GeminiGenerationConfigDto
    {
        [JsonPropertyName("temperature")]
        public float Temperature { get; init; }

        [JsonPropertyName("maxOutputTokens")]
        public int? MaxOutputTokens { get; init; }

        [JsonPropertyName("responseMimeType")]
        public string ResponseMimeType { get; init; } = "application/json";

        [JsonPropertyName("responseJsonSchema")]
        public JsonElement ResponseJsonSchema { get; init; }
    }

    private sealed class GeminiGenerateContentResponseDto
    {
        [JsonPropertyName("candidates")]
        public IReadOnlyList<GeminiCandidateDto>? Candidates { get; init; }

        [JsonPropertyName("modelVersion")]
        public string? ModelVersion { get; init; }
    }

    private sealed class GeminiCandidateDto
    {
        [JsonPropertyName("content")]
        public GeminiResponseContentDto? Content { get; init; }

        [JsonPropertyName("finishReason")]
        public string? FinishReason { get; init; }
    }

    private sealed class GeminiResponseContentDto
    {
        [JsonPropertyName("parts")]
        public IReadOnlyList<GeminiPartDto>? Parts { get; init; }
    }

    private sealed class GeminiErrorEnvelopeDto
    {
        [JsonPropertyName("error")]
        public GeminiErrorDto? Error { get; init; }
    }

    private sealed class GeminiErrorDto
    {
        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("status")]
        public string? Status { get; init; }
    }
}
