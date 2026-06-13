using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TriplyApi.Errors;
using TriplyApi.Integrations.Common;
using TriplyApi.Models;
using TriplyApi.Services;
using TriplyApi.Storage;

namespace TriplyApi.Tests;

public sealed class TripGenerationUnavailableApiTests
{
    [Fact]
    public async Task Advisor_ReturnsControlled503_WhenTripGenerationProviderIsUnavailable()
    {
        await using var factory = new TripGenerationUnavailableFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "user-a");
        await client.ApplyCsrfTokenAsync();

        var response = await client.PostAsJsonAsync("/api/Advisor", new
        {
            destination = "Wellington",
            departTime = "2030-03-20",
            returnTime = "2030-03-20",
            preference = "CompactTravel",
            theme = "LeisureTravel",
            localTravel = "SelfDriving"
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiErrorPayload>();
        Assert.NotNull(payload);
        Assert.Equal("trip_generation_unavailable", payload.Error);
        Assert.False(string.IsNullOrWhiteSpace(payload.Message));
        Assert.False(string.IsNullOrWhiteSpace(payload.TraceId));
    }

    private sealed class ApiErrorPayload
    {
        public string Error { get; set; } = "";
        public string Message { get; set; } = "";
        public string TraceId { get; set; } = "";
    }

    private sealed class TripGenerationUnavailableFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configBuilder) =>
            {
                configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Issuer"] = "TriplyApi.Tests",
                    ["Jwt:Audience"] = "TriplyApi.Tests",
                    ["Jwt:Key"] = "THIS_IS_A_TEST_KEY_WITH_32_PLUS_CHARS",
                    ["App:BaseUrl"] = "http://localhost:3000",
                    ["Gemini:ApiKey"] = "test-gemini-key",
                    ["Gemini:BaseUrl"] = "https://generativelanguage.googleapis.com/",
                    ["Gemini:Model"] = "gemini-2.5-flash",
                    ["OpenAI:ApiKey"] = "test-key",
                    ["OpenAI:BaseUrl"] = "https://api.openai.com/"
                });
            });

            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                    TestAuthHandler.SchemeName,
                    _ => { }
                );

                services.RemoveAll<ITravelAdvisorService>();
                services.RemoveAll<ITripStore>();

                services.AddScoped<ITravelAdvisorService, FailingTravelAdvisorService>();
                services.AddScoped<ITripStore, FakeTripStore>();
            });
        }
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "Test";
        public const string UserHeaderName = "X-Test-UserId";

        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder
        ) : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeaderName, out var values))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var userId = values.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Email, $"{userId}@example.com")
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }

    private sealed class FailingTravelAdvisorService : ITravelAdvisorService
    {
        public Task<TravelResponse> GetAdviceAsync(TravelRequest req, CancellationToken ct)
        {
            throw new TripGenerationUnavailableException(
                new ExternalServiceException(
                    "OpenAI",
                    "chat.completions",
                    ExternalFailureCategory.UpstreamServerError,
                    "OpenAI temporarily unavailable.",
                    statusCode: HttpStatusCode.ServiceUnavailable
                )
            );
        }
    }

    private sealed class FakeTripStore : ITripStore
    {
        public Task<CreatedTripRecord> SaveAsync(string userId, TravelRequest request, TravelResponse response, CancellationToken ct)
            => Task.FromResult(new CreatedTripRecord(Guid.NewGuid(), "share-token"));

        public Task<StoredTrip?> GetAsync(string userId, Guid id, CancellationToken ct)
            => Task.FromResult<StoredTrip?>(null);

        public Task<StoredTrip?> GetByShareTokenAsync(string shareToken, CancellationToken ct)
            => Task.FromResult<StoredTrip?>(null);

        public Task<IReadOnlyList<StoredTripSummary>> ListAsync(string userId, int take, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<StoredTripSummary>>([]);
    }
}
