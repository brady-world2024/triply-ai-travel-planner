using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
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

public sealed class TripShareFlowTests
{
    [Fact]
    public async Task Advisor_Returns_PublicShareUrl_And_PublicShareRoute_Uses_ReadOnlyContract()
    {
        await using var factory = new TripShareFlowFactory();
        using var owner = factory.CreateClient();
        SetUser(owner, "user-a");
        await owner.ApplyCsrfTokenAsync();

        var createResponse = await owner.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<TripCreatedPayload>();
        Assert.NotNull(created);
        Assert.False(string.IsNullOrWhiteSpace(created.TripId));
        Assert.StartsWith("http://localhost:3000/share/", created.ShareUrl, StringComparison.Ordinal);
        Assert.DoesNotContain("/trip/", created.ShareUrl, StringComparison.Ordinal);

        var token = created.ShareUrl.Split('/').Last();
        using var anonymous = factory.CreateClient();
        var sharedResponse = await anonymous.GetAsync($"/api/Share/{token}");
        Assert.Equal(HttpStatusCode.OK, sharedResponse.StatusCode);

        using var sharedJson = JsonDocument.Parse(await sharedResponse.Content.ReadAsStringAsync());
        var root = sharedJson.RootElement;
        Assert.Equal("Wellington", root.GetProperty("destination").GetString());
        Assert.True(root.TryGetProperty("advice", out _));
        Assert.True(root.TryGetProperty("itinerary", out _));
        Assert.False(root.TryGetProperty("tripId", out _));
        Assert.False(root.TryGetProperty("shareUrl", out _));
        Assert.False(root.TryGetProperty("createdAt", out _));
    }

    [Fact]
    public async Task ShareLookup_Returns_NotFound_For_UnknownToken()
    {
        await using var factory = new TripShareFlowFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/Share/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiErrorPayload>();
        Assert.NotNull(payload);
        Assert.Equal("share_link_not_found", payload.Error);
    }

    [Fact]
    public async Task ShareLookup_Returns_Gone_For_ExpiredTrip()
    {
        await using var factory = new TripShareFlowFactory();
        var store = factory.Services.GetRequiredService<ITripStore>() as InMemoryTripStore;
        Assert.NotNull(store);

        store.SeedTrip(
            userId: "user-a",
            shareToken: "expired-share-token",
            expiresAt: DateTime.UtcNow.AddMinutes(-5)
        );

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/Share/expired-share-token");
        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiErrorPayload>();
        Assert.NotNull(payload);
        Assert.Equal("share_link_expired", payload.Error);
    }

    [Fact]
    public async Task OwnerTripRoute_Remains_Protected_And_Separate_From_PublicShareRoute()
    {
        await using var factory = new TripShareFlowFactory();
        using var owner = factory.CreateClient();
        SetUser(owner, "user-a");
        await owner.ApplyCsrfTokenAsync();

        var createResponse = await owner.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());
        var created = await createResponse.Content.ReadFromJsonAsync<TripCreatedPayload>();
        Assert.NotNull(created);

        using var anonymous = factory.CreateClient();
        var unauthorizedOwnerRoute = await anonymous.GetAsync($"/api/Trips/{created.TripId}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedOwnerRoute.StatusCode);

        var ownerTripResponse = await owner.GetAsync($"/api/Trips/{created.TripId}");
        Assert.Equal(HttpStatusCode.OK, ownerTripResponse.StatusCode);

        using var ownerJson = JsonDocument.Parse(await ownerTripResponse.Content.ReadAsStringAsync());
        var ownerRoot = ownerJson.RootElement;
        Assert.True(ownerRoot.TryGetProperty("tripId", out _));
        Assert.True(ownerRoot.TryGetProperty("shareUrl", out _));
        Assert.True(ownerRoot.TryGetProperty("createdAt", out _));

        var token = created.ShareUrl.Split('/').Last();
        var sharedResponse = await anonymous.GetAsync($"/api/Share/{token}");
        Assert.Equal(HttpStatusCode.OK, sharedResponse.StatusCode);

        using var sharedJson = JsonDocument.Parse(await sharedResponse.Content.ReadAsStringAsync());
        var sharedRoot = sharedJson.RootElement;
        Assert.False(sharedRoot.TryGetProperty("tripId", out _));
        Assert.False(sharedRoot.TryGetProperty("shareUrl", out _));
        Assert.False(sharedRoot.TryGetProperty("createdAt", out _));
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

    private sealed class TripCreatedPayload
    {
        public string TripId { get; set; } = "";
        public string ShareUrl { get; set; } = "";
    }

    private sealed class ApiErrorPayload
    {
        public string Error { get; set; } = "";
        public string Message { get; set; } = "";
        public string TraceId { get; set; } = "";
    }

    private sealed class TripShareFlowFactory : WebApplicationFactory<Program>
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
                    ["App:BaseUrl"] = "http://localhost:3000"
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

                services.AddSingleton<ITravelAdvisorService, FakeTravelAdvisorService>();
                services.AddSingleton<ITripStore, InMemoryTripStore>();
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
            return Task.FromResult(BuildResponse());
        }
    }

    private sealed class InMemoryTripStore : ITripStore
    {
        private readonly object _gate = new();
        private readonly List<StoredTrip> _trips = [];
        private int _shareCounter;

        public Task<CreatedTripRecord> SaveAsync(string userId, TravelRequest request, TravelResponse response, CancellationToken ct)
        {
            var id = Guid.NewGuid();
            var shareToken = $"share-{Interlocked.Increment(ref _shareCounter):D4}";
            var trip = new StoredTrip(
                id,
                userId,
                request.Destination,
                request.DepartTime.Date,
                request.ReturnTime.Date,
                DateTime.UtcNow,
                null,
                shareToken,
                response
            );

            lock (_gate)
            {
                _trips.Add(trip);
            }

            return Task.FromResult(new CreatedTripRecord(id, shareToken));
        }

        public Task<StoredTrip?> GetAsync(string userId, Guid id, CancellationToken ct)
        {
            lock (_gate)
            {
                return Task.FromResult(_trips.LastOrDefault(trip => trip.Id == id && trip.UserId == userId));
            }
        }

        public Task<StoredTrip?> GetByShareTokenAsync(string shareToken, CancellationToken ct)
        {
            lock (_gate)
            {
                return Task.FromResult(_trips.LastOrDefault(trip => trip.ShareToken == shareToken));
            }
        }

        public Task<IReadOnlyList<StoredTripSummary>> ListAsync(string userId, int take, CancellationToken ct)
        {
            lock (_gate)
            {
                var items = _trips
                    .Where(trip => trip.UserId == userId)
                    .OrderByDescending(trip => trip.CreatedAt)
                    .Take(take)
                    .Select(trip => new StoredTripSummary(
                        trip.Id,
                        trip.Destination,
                        trip.DepartDate,
                        trip.ReturnDate,
                        trip.CreatedAt,
                        trip.ShareToken
                    ))
                    .ToArray();

                return Task.FromResult<IReadOnlyList<StoredTripSummary>>(items);
            }
        }

        public StoredTrip SeedTrip(string userId, string shareToken, DateTime? expiresAt)
        {
            var trip = new StoredTrip(
                Guid.NewGuid(),
                userId,
                "Wellington",
                new DateTime(2030, 3, 20),
                new DateTime(2030, 3, 20),
                DateTime.UtcNow,
                expiresAt,
                shareToken,
                BuildResponse()
            );

            lock (_gate)
            {
                _trips.Add(trip);
            }

            return trip;
        }
    }

    private static TravelResponse BuildResponse()
    {
        return new TravelResponse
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
                            Category = EventCategory.Food,
                            TransportMode = TransportMode.Walk,
                            Transfer = "Walk nearby.",
                            DurationMinutes = 30,
                            Place = new PlaceInfo
                            {
                                Name = "Test Cafe",
                                CanonicalName = "Test Cafe",
                                PlaceType = PlaceType.Cafe,
                                MapQuery = "Test Cafe Wellington"
                            }
                        }
                    ]
                }
            ]
        };
    }
}
