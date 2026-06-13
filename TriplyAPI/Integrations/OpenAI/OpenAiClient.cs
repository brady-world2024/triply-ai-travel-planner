using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.TripGeneration;

namespace TriplyApi.Integrations.OpenAI;

public sealed class OpenAiClient : IOpenAiClient, IStructuredTripGenerationClient
{
    private const string ProviderName = "OpenAI";
    private const string OperationName = "chat.completions";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly OpenAIOptions _options;

    public OpenAiClient(HttpClient httpClient, IOptions<OpenAIOptions> options)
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
        var result = await CompleteStructuredChatAsync(
            new OpenAiStructuredChatRequest
            {
                Model = _options.Model,
                JsonSchemaName = request.JsonSchemaName,
                JsonSchema = request.JsonSchema,
                Temperature = request.Temperature,
                MaxOutputTokens = request.MaxOutputTokens,
                Messages = request.Messages
                    .Select(message => new OpenAiChatMessage
                    {
                        Role = message.Role,
                        Content = message.Content
                    })
                    .ToArray()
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

    public async Task<OpenAiStructuredChatResult> CompleteStructuredChatAsync(
        OpenAiStructuredChatRequest request,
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
                    "OpenAI API key is missing."
                );
            }

            using var schemaDocument = JsonDocument.Parse(request.JsonSchema);
            var payload = new OpenAiChatCompletionRequestDto
            {
                Model = string.IsNullOrWhiteSpace(request.Model) ? _options.Model : request.Model!,
                Messages = request.Messages
                    .Select(message => new OpenAiChatCompletionMessageDto
                    {
                        Role = message.Role,
                        Content = message.Content
                    })
                    .ToArray(),
                Temperature = request.Temperature,
                MaxCompletionTokens = request.MaxOutputTokens,
                ResponseFormat = new OpenAiResponseFormatDto
                {
                    Type = "json_schema",
                    JsonSchema = new OpenAiJsonSchemaDto
                    {
                        Name = request.JsonSchemaName,
                        Strict = true,
                        Schema = schemaDocument.RootElement.Clone()
                    }
                }
            };

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions")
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
                var classified = ExternalFailureClassifier.FromResponse(
                    ProviderName,
                    OperationName,
                    response,
                    error.Message,
                    error.Code
                );
                throw classified;
            }

            var parsed = await response.Content.ReadFromJsonAsync<OpenAiChatCompletionResponseDto>(
                JsonOptions,
                ct
            );

            var content = parsed?.Choices?
                .FirstOrDefault()?
                .Message?
                .Content?
                .Trim();

            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ExternalServiceException(
                    ProviderName,
                    OperationName,
                    ExternalFailureCategory.ResponseParseFailed,
                    "OpenAI response did not contain structured content."
                );
            }

            return new OpenAiStructuredChatResult
            {
                Content = content,
                Model = parsed?.Model,
                FinishReason = parsed?.Choices?.FirstOrDefault()?.FinishReason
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
            var errorResponse = await response.Content.ReadFromJsonAsync<OpenAiErrorEnvelopeDto>(
                JsonOptions,
                ct
            );
            return (errorResponse?.Error?.Message, errorResponse?.Error?.Code);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private sealed class OpenAiChatCompletionRequestDto
    {
        [JsonPropertyName("model")]
        public string Model { get; init; } = "";

        [JsonPropertyName("messages")]
        public IReadOnlyList<OpenAiChatCompletionMessageDto> Messages { get; init; } = [];

        [JsonPropertyName("temperature")]
        public float Temperature { get; init; }

        [JsonPropertyName("max_completion_tokens")]
        public int? MaxCompletionTokens { get; init; }

        [JsonPropertyName("response_format")]
        public OpenAiResponseFormatDto ResponseFormat { get; init; } = new();
    }

    private sealed class OpenAiChatCompletionMessageDto
    {
        [JsonPropertyName("role")]
        public string Role { get; init; } = "";

        [JsonPropertyName("content")]
        public string Content { get; init; } = "";
    }

    private sealed class OpenAiResponseFormatDto
    {
        [JsonPropertyName("type")]
        public string Type { get; init; } = "json_schema";

        [JsonPropertyName("json_schema")]
        public OpenAiJsonSchemaDto JsonSchema { get; init; } = new();
    }

    private sealed class OpenAiJsonSchemaDto
    {
        [JsonPropertyName("name")]
        public string Name { get; init; } = "";

        [JsonPropertyName("strict")]
        public bool Strict { get; init; } = true;

        [JsonPropertyName("schema")]
        public JsonElement Schema { get; init; }
    }

    private sealed class OpenAiChatCompletionResponseDto
    {
        [JsonPropertyName("model")]
        public string? Model { get; init; }

        [JsonPropertyName("choices")]
        public IReadOnlyList<OpenAiChoiceDto>? Choices { get; init; }
    }

    private sealed class OpenAiChoiceDto
    {
        [JsonPropertyName("message")]
        public OpenAiResponseMessageDto? Message { get; init; }

        [JsonPropertyName("finish_reason")]
        public string? FinishReason { get; init; }
    }

    private sealed class OpenAiResponseMessageDto
    {
        [JsonPropertyName("content")]
        public string? Content { get; init; }
    }

    private sealed class OpenAiErrorEnvelopeDto
    {
        [JsonPropertyName("error")]
        public OpenAiErrorDto? Error { get; init; }
    }

    private sealed class OpenAiErrorDto
    {
        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("code")]
        public string? Code { get; init; }
    }
}
