using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.TripGeneration;
using TriplyApi.Observability;
using TriplyApi.Services.TripGeneration;

namespace TriplyApi.Tests;

public sealed class TripGenerationOrchestratorTests
{
    [Fact]
    public async Task OpenAiSuccess_DoesNotCallGemini()
    {
        var openAi = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.OpenAI,
            new StructuredTripGenerationResult
            {
                ProviderName = TripGenerationProviderNames.OpenAI,
                Content = """{"advice":"Test","itinerary":[]}""",
                Model = "gpt-4o"
            }
        );
        var gemini = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.Gemini,
            new StructuredTripGenerationResult
            {
                ProviderName = TripGenerationProviderNames.Gemini,
                Content = """{"advice":"Gemini","itinerary":[]}""",
                Model = "gemini-2.5-flash"
            }
        );
        var sut = CreateSut(openAi, gemini);

        var result = await sut.ExecuteAsync(
            CreateRequest(),
            static completion => completion.Content,
            CancellationToken.None
        );

        Assert.Equal(TripGenerationProviderNames.OpenAI, result.ProviderName);
        Assert.False(result.FallbackUsed);
        Assert.Equal(1, openAi.CallCount);
        Assert.Equal(0, gemini.CallCount);
    }

    [Fact]
    public async Task FallbackEligibleOpenAiFailure_CallsGemini()
    {
        var openAi = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.OpenAI,
            new ExternalServiceException(
                TripGenerationProviderNames.OpenAI,
                "chat.completions",
                ExternalFailureCategory.UpstreamTimeout,
                "OpenAI timed out."
            )
        );
        var gemini = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.Gemini,
            new StructuredTripGenerationResult
            {
                ProviderName = TripGenerationProviderNames.Gemini,
                Content = """{"advice":"Gemini","itinerary":[]}""",
                Model = "gemini-2.5-flash"
            }
        );
        var sut = CreateSut(openAi, gemini);

        var result = await sut.ExecuteAsync(
            CreateRequest(),
            static completion => completion.Content,
            CancellationToken.None
        );

        Assert.Equal(TripGenerationProviderNames.Gemini, result.ProviderName);
        Assert.True(result.FallbackUsed);
        Assert.Equal(1, openAi.CallCount);
        Assert.Equal(1, gemini.CallCount);
    }

    [Fact]
    public async Task NonFallbackEligibleOpenAiFailure_DoesNotCallGemini()
    {
        var openAi = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.OpenAI,
            new ExternalServiceException(
                TripGenerationProviderNames.OpenAI,
                "chat.completions",
                ExternalFailureCategory.AuthenticationFailure,
                "OpenAI API key is invalid."
            )
        );
        var gemini = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.Gemini,
            new StructuredTripGenerationResult
            {
                ProviderName = TripGenerationProviderNames.Gemini,
                Content = """{"advice":"Gemini","itinerary":[]}""",
                Model = "gemini-2.5-flash"
            }
        );
        var sut = CreateSut(openAi, gemini);

        var ex = await Assert.ThrowsAsync<ExternalServiceException>(() =>
            sut.ExecuteAsync(
                CreateRequest(),
                static completion => completion.Content,
                CancellationToken.None
            ));

        Assert.Equal(ExternalFailureCategory.AuthenticationFailure, ex.Category);
        Assert.Equal(1, openAi.CallCount);
        Assert.Equal(0, gemini.CallCount);
    }

    [Fact]
    public async Task OpenAiStructuredOutputParseFailure_CallsGemini()
    {
        var openAi = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.OpenAI,
            new StructuredTripGenerationResult
            {
                ProviderName = TripGenerationProviderNames.OpenAI,
                Content = "not-json",
                Model = "gpt-4o"
            }
        );
        var gemini = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.Gemini,
            new StructuredTripGenerationResult
            {
                ProviderName = TripGenerationProviderNames.Gemini,
                Content = """{"advice":"Gemini","itinerary":[]}""",
                Model = "gemini-2.5-flash"
            }
        );
        var sut = CreateSut(openAi, gemini);

        var result = await sut.ExecuteAsync(
            CreateRequest(),
            completion =>
            {
                if (!completion.Content.StartsWith('{'))
                {
                    throw new ExternalServiceException(
                        completion.ProviderName,
                        "structured_trip_generation",
                        ExternalFailureCategory.ResponseParseFailed,
                        $"{completion.ProviderName} returned invalid itinerary JSON."
                    );
                }

                return completion.Content;
            },
            CancellationToken.None
        );

        Assert.Equal(TripGenerationProviderNames.Gemini, result.ProviderName);
        Assert.True(result.FallbackUsed);
        Assert.Equal(1, openAi.CallCount);
        Assert.Equal(1, gemini.CallCount);
    }

    [Fact]
    public async Task WhenBothProvidersFail_ThrowsFallbackFailure()
    {
        var openAi = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.OpenAI,
            new ExternalServiceException(
                TripGenerationProviderNames.OpenAI,
                "chat.completions",
                ExternalFailureCategory.UpstreamServerError,
                "OpenAI is unavailable."
            )
        );
        var gemini = new FakeStructuredTripGenerationClient(
            TripGenerationProviderNames.Gemini,
            new ExternalServiceException(
                TripGenerationProviderNames.Gemini,
                "generateContent",
                ExternalFailureCategory.UpstreamTimeout,
                "Gemini timed out."
            )
        );
        var sut = CreateSut(openAi, gemini);

        var ex = await Assert.ThrowsAsync<ExternalServiceException>(() =>
            sut.ExecuteAsync(
                CreateRequest(),
                static completion => completion.Content,
                CancellationToken.None
            ));

        Assert.Equal(TripGenerationProviderNames.Gemini, ex.Provider);
        Assert.Equal(ExternalFailureCategory.UpstreamTimeout, ex.Category);
        Assert.Equal(1, openAi.CallCount);
        Assert.Equal(1, gemini.CallCount);
    }

    private static StructuredTripGenerationRequest CreateRequest() => new()
    {
        JsonSchemaName = "travelPlan",
        JsonSchema = """{"type":"object"}""",
        Messages =
        [
            new StructuredTripGenerationMessage
            {
                Role = "system",
                Content = "Return JSON only."
            },
            new StructuredTripGenerationMessage
            {
                Role = "user",
                Content = "Plan a trip."
            }
        ]
    };

    private static TripGenerationOrchestrator CreateSut(
        params IStructuredTripGenerationClient[] providers
    )
    {
        return new TripGenerationOrchestrator(
            providers,
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    TraceIdentifier = "trace-test"
                }
            },
            NullLogger<TripGenerationOrchestrator>.Instance,
            new TriplyMetrics()
        );
    }

    private sealed class FakeStructuredTripGenerationClient : IStructuredTripGenerationClient
    {
        private readonly StructuredTripGenerationResult? _result;
        private readonly ExternalServiceException? _failure;

        public FakeStructuredTripGenerationClient(
            string providerName,
            StructuredTripGenerationResult result
        )
        {
            ProviderName = providerName;
            _result = result;
        }

        public FakeStructuredTripGenerationClient(
            string providerName,
            ExternalServiceException failure
        )
        {
            ProviderName = providerName;
            _failure = failure;
        }

        public string ProviderName { get; }

        public int CallCount { get; private set; }

        public Task<StructuredTripGenerationResult> GenerateStructuredTripAsync(
            StructuredTripGenerationRequest request,
            CancellationToken ct
        )
        {
            CallCount++;
            if (_failure is not null)
            {
                throw _failure;
            }

            return Task.FromResult(_result!);
        }
    }
}
