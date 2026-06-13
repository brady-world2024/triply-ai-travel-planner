using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.Gemini;

namespace TriplyApi.Tests;

public sealed class GeminiClientTests
{
    [Fact]
    public async Task GenerateStructuredContentAsync_ReturnsStructuredContent()
    {
        using var httpClient = CreateHttpClient(
            HttpStatusCode.OK,
            """
            {
              "modelVersion": "gemini-2.5-flash",
              "candidates": [
                {
                  "finishReason": "STOP",
                  "content": {
                    "parts": [
                      {
                        "text": "{\"advice\":\"Test\",\"itinerary\":[]}"
                      }
                    ]
                  }
                }
              ]
            }
            """
        );

        var sut = new GeminiClient(
            httpClient,
            Options.Create(new GeminiOptions
            {
                ApiKey = "test-key",
                BaseUrl = "https://generativelanguage.googleapis.com/",
                Model = "gemini-2.5-flash"
            })
        );

        var result = await sut.GenerateStructuredContentAsync(
            new GeminiStructuredGenerationRequest
            {
                Model = "gemini-2.5-flash",
                JsonSchema = """{"type":"object"}""",
                Temperature = 0.2f,
                MaxOutputTokens = 512,
                SystemInstruction = "Return JSON only.",
                Messages =
                [
                    new GeminiTextMessage
                    {
                        Role = "user",
                        Text = "Plan a trip."
                    }
                ]
            },
            CancellationToken.None
        );

        Assert.Equal("""{"advice":"Test","itinerary":[]}""", result.Content);
        Assert.Equal("gemini-2.5-flash", result.Model);
    }

    [Fact]
    public async Task GenerateStructuredContentAsync_Maps429ToRateLimitedFailure()
    {
        using var httpClient = CreateHttpClient(
            HttpStatusCode.TooManyRequests,
            """{"error":{"message":"Too many requests","status":"RESOURCE_EXHAUSTED"}}""",
            retryAfterSeconds: 11
        );

        var sut = new GeminiClient(
            httpClient,
            Options.Create(new GeminiOptions
            {
                ApiKey = "test-key",
                BaseUrl = "https://generativelanguage.googleapis.com/",
                Model = "gemini-2.5-flash"
            })
        );

        var ex = await Assert.ThrowsAsync<ExternalServiceException>(() =>
            sut.GenerateStructuredContentAsync(
                new GeminiStructuredGenerationRequest
                {
                    Model = "gemini-2.5-flash",
                    JsonSchema = """{"type":"object"}""",
                    Temperature = 0.2f,
                    Messages =
                    [
                        new GeminiTextMessage
                        {
                            Role = "user",
                            Text = "Plan a trip."
                        }
                    ]
                },
                CancellationToken.None
            ));

        Assert.Equal(ExternalFailureCategory.UpstreamRateLimited, ex.Category);
        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Equal(11, (int?)ex.RetryAfter?.TotalSeconds);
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
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/")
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
