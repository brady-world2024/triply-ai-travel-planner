using System.Net;
using System.Net.Http.Headers;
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
using TriplyApi.Models;
using TriplyApi.Services;
using TriplyApi.Storage;

namespace TriplyApi.Tests;

public sealed class OpenAiGenerationRateLimitTests
{
    [Fact]
    public async Task AuthenticatedUser_CanCreateTrips_UpToConfiguredLimit()
    {
        await using var factory = new TriplyApiFactory();
        using var client = factory.CreateClient();
        SetUser(client, "user-a");
        await client.ApplyCsrfTokenAsync();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task NextRequest_IsRejectedWith429_AndRetryAfterPayload()
    {
        await using var factory = new TriplyApiFactory();
        using var client = factory.CreateClient();
        SetUser(client, "user-a");
        await client.ApplyCsrfTokenAsync();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var blocked = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.TryGetValues("Retry-After", out var retryAfterValues));

        var payload = await blocked.Content.ReadFromJsonAsync<RateLimitPayload>();
        Assert.NotNull(payload);
        Assert.Equal("rate_limit_exceeded", payload.Error);
        Assert.False(string.IsNullOrWhiteSpace(payload.Message));
        Assert.True(payload.RetryAfterSeconds > 0);
        Assert.Equal(payload.RetryAfterSeconds.ToString(), retryAfterValues!.Single());
    }

    [Fact]
    public async Task DifferentUsers_AreRateLimitedIndependently()
    {
        await using var factory = new TriplyApiFactory();
        using var userA = factory.CreateClient();
        using var userB = factory.CreateClient();
        SetUser(userA, "user-a");
        SetUser(userB, "user-b");
        await userA.ApplyCsrfTokenAsync();
        await userB.ApplyCsrfTokenAsync();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var response = await userA.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var blocked = await userA.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);

        var userBResponse = await userB.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
        Assert.Equal(HttpStatusCode.OK, userBResponse.StatusCode);
    }

    [Fact]
    public async Task UnrelatedEndpoints_AreNotAffectedByAdvisorRateLimit()
    {
        await using var factory = new TriplyApiFactory();
        using var client = factory.CreateClient();
        SetUser(client, "user-a");
        await client.ApplyCsrfTokenAsync();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
        }

        var meResponse = await client.GetAsync("/api/Me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
    }

    [Fact]
    public async Task UnauthenticatedAdvisorRequest_RemainsUnauthorized()
    {
        await using var factory = new TriplyApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static object CreateAdvisorRequest() => new
    {
        destination = "Wellington",
        departTime = "2030-03-20",
        returnTime = "2030-03-20",
        preference = "CompactTravel",
        theme = "LeisureTravel",
        localTravel = "SelfDriving"
    };

    private static void SetUser(HttpClient client, string userId)
    {
        client.DefaultRequestHeaders.Remove(TestAuthHandler.UserHeaderName);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, userId);
    }

    private sealed class RateLimitPayload
    {
        public string Error { get; set; } = "";
        public string Message { get; set; } = "";
        public int RetryAfterSeconds { get; set; }
    }

    private sealed class TriplyApiFactory : WebApplicationFactory<Program>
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
                    ["RateLimiting:OpenAiGeneration:PermitLimit"] = "3",
                    ["RateLimiting:OpenAiGeneration:WindowMinutes"] = "5",
                    ["RateLimiting:OpenAiGeneration:QueueLimit"] = "0",
                    ["RateLimiting:OpenAiGeneration:PolicyName"] = "open_ai_generation"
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

                services.AddScoped<ITravelAdvisorService, FakeTravelAdvisorService>();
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

    private sealed class FakeTravelAdvisorService : ITravelAdvisorService
    {
        public Task<TravelResponse> GetAdviceAsync(TravelRequest req, CancellationToken ct)
        {
            return Task.FromResult(new TravelResponse
            {
                Advice = "Test itinerary",
                Itinerary =
                [
                    new DayPlan
                    {
                        Day = 1,
                        Date = "2030-03-20",
                        Schedule =
                        [
                            new ScheduleItem
                            {
                                Time = "09:00",
                                Title = "Coffee stop",
                                DurationMinutes = 30,
                                Transfer = "Walk nearby.",
                                Place = new PlaceInfo
                                {
                                    Name = "Test Cafe"
                                }
                            }
                        ]
                    }
                ]
            });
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
