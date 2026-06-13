using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.OpenAI;

namespace TriplyApi.Tests;

public sealed class OpenAiClientTests
{
    [Fact]
    public async Task CompleteStructuredChatAsync_ReturnsStructuredContent()
    {
        using var httpClient = CreateHttpClient(
            HttpStatusCode.OK,
            """
            {
              "model": "gpt-4o",
              "choices": [
                {
                  "message": {
                    "content": "{\"advice\":\"Test\",\"itinerary\":[]}"
                  },
                  "finish_reason": "stop"
                }
              ]
            }
            """
        );
        var sut = new OpenAiClient(
            httpClient,
            Options.Create(new OpenAIOptions
            {
                ApiKey = "test-key",
                BaseUrl = "https://api.openai.com/",
                Model = "gpt-4o"
            })
        );

        var result = await sut.CompleteStructuredChatAsync(
            new OpenAiStructuredChatRequest
            {
                JsonSchemaName = "travelPlan",
                JsonSchema = """{"type":"object"}""",
                Temperature = 0.2f,
                MaxOutputTokens = 512,
                Messages =
                [
                    new OpenAiChatMessage
                    {
                        Role = "system",
                        Content = "Return JSON only."
                    }
                ]
            },
            CancellationToken.None
        );

        Assert.Equal("{\"advice\":\"Test\",\"itinerary\":[]}", result.Content);
        Assert.Equal("gpt-4o", result.Model);
    }

    [Fact]
    public async Task CompleteStructuredChatAsync_Maps429ToRateLimitedFailure()
    {
        using var httpClient = CreateHttpClient(
            HttpStatusCode.TooManyRequests,
            """{"error":{"message":"Too many requests","code":"rate_limit"}}""",
            retryAfterSeconds: 17
        );
        var sut = new OpenAiClient(
            httpClient,
            Options.Create(new OpenAIOptions
            {
                ApiKey = "test-key",
                BaseUrl = "https://api.openai.com/",
                Model = "gpt-4o"
            })
        );

        var ex = await Assert.ThrowsAsync<ExternalServiceException>(() =>
            sut.CompleteStructuredChatAsync(
                new OpenAiStructuredChatRequest
                {
                    JsonSchemaName = "travelPlan",
                    JsonSchema = """{"type":"object"}""",
                    Temperature = 0.2f,
                    Messages =
                    [
                        new OpenAiChatMessage
                        {
                            Role = "user",
                            Content = "Plan a trip."
                        }
                    ]
                },
                CancellationToken.None
            ));

        Assert.Equal(ExternalFailureCategory.UpstreamRateLimited, ex.Category);
        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Equal(17, (int?)ex.RetryAfter?.TotalSeconds);
    }

    private static HttpClient CreateHttpClient(
        HttpStatusCode statusCode,
        string json,
        int? retryAfterSeconds = null
    )
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            if (retryAfterSeconds is > 0)
            {
                response.Headers.RetryAfter =
                    new System.Net.Http.Headers.RetryConditionHeaderValue(
                        TimeSpan.FromSeconds(retryAfterSeconds.Value)
                    );
            }

            return response;
        });

        return new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.openai.com/")
        };
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        {
            _responseFactory = responseFactory;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            return Task.FromResult(_responseFactory(request));
        }
    }
}
