using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TriplyApi.Auth;
using TriplyApi.Models;
using TriplyApi.Services;
using TriplyApi.Storage;

namespace TriplyApi.Tests;

public sealed class CsrfProtectionTests
{
    [Fact]
    public async Task CsrfTokenEndpoint_ReturnsTokenPayload_AndCookie()
    {
        await using var factory = new CsrfApiFactory();
        using var client = CreateCookieClient(factory);

        var response = await client.GetAsync("/api/Csrf/token");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            response.Headers,
            header => header.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)
        );

        var payload = await response.Content.ReadFromJsonAsync<CsrfTokenPayload>();
        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.RequestToken));
        Assert.Equal("X-CSRF-TOKEN", payload.HeaderName);
    }

    [Fact]
    public async Task Advisor_RejectsAuthenticatedPost_WithoutCsrfToken()
    {
        await using var factory = new CsrfApiFactory();
        using var client = CreateCookieClient(factory);
        SetUser(client, "user-a");

        var response = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ApiErrorPayload>();
        Assert.NotNull(payload);
        Assert.Equal("csrf_validation_failed", payload.Error);
        Assert.False(string.IsNullOrWhiteSpace(payload.TraceId));
    }

    [Fact]
    public async Task Advisor_AcceptsAuthenticatedPost_WithCsrfToken()
    {
        await using var factory = new CsrfApiFactory();
        using var client = CreateCookieClient(factory);
        SetUser(client, "user-a");
        await client.ApplyCsrfTokenAsync();

        var response = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_Refresh_And_Logout_RejectMissingCsrfToken()
    {
        await using var factory = new CsrfApiFactory();
        using var client = CreateCookieClient(factory);

        var login = await client.PostAsJsonAsync("/api/Auth/login", new
        {
            email = "csrf@example.com",
            password = "Abcd1234!"
        });
        var refresh = await client.PostAsync("/api/Auth/refresh", content: null);
        var logout = await client.PostAsync("/api/Auth/logout", content: null);

        await AssertCsrfFailureAsync(login);
        await AssertCsrfFailureAsync(refresh);
        await AssertCsrfFailureAsync(logout);
    }

    [Fact]
    public async Task Login_Refresh_And_Logout_Succeed_WithValidCsrfTokens()
    {
        await using var factory = new CsrfApiFactory();
        await SeedUserAsync(factory, "csrf@example.com", "Abcd1234!");
        using var client = CreateCookieClient(factory);

        await client.ApplyCsrfTokenAsync();
        var login = await client.PostAsJsonAsync("/api/Auth/login", new
        {
            email = "csrf@example.com",
            password = "Abcd1234!"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        await client.ApplyCsrfTokenAsync();
        var refresh = await client.PostAsync("/api/Auth/refresh", content: null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        await client.ApplyCsrfTokenAsync();
        var logout = await client.PostAsync("/api/Auth/logout", content: null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
    }

    private static HttpClient CreateCookieClient(WebApplicationFactory<Program> factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true
            }
        );
    }

    private static async Task SeedUserAsync(
        WebApplicationFactory<Program> factory,
        string email,
        string password
    )
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            return;
        }

        var result = await users.CreateAsync(
            new ApplicationUser
            {
                UserName = email,
                Email = email
            },
            password
        );

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Failed to seed user: {string.Join(", ", result.Errors.Select(x => x.Description))}"
            );
        }
    }

    private static async Task AssertCsrfFailureAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ApiErrorPayload>();
        Assert.NotNull(payload);
        Assert.Equal("csrf_validation_failed", payload.Error);
        Assert.False(string.IsNullOrWhiteSpace(payload.TraceId));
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

    private sealed class ApiErrorPayload
    {
        public string Error { get; set; } = "";
        public string TraceId { get; set; } = "";
    }

    private sealed class CsrfApiFactory : WebApplicationFactory<Program>
    {
        private readonly InMemoryDatabaseRoot _databaseRoot = new();
        private readonly IServiceProvider _inMemoryProvider =
            new ServiceCollection().AddEntityFrameworkInMemoryDatabase().BuildServiceProvider();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configBuilder) =>
            {
                configBuilder.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Jwt:Issuer"] = "TriplyApi.Tests",
                        ["Jwt:Audience"] = "TriplyApi.Tests",
                        ["Jwt:Key"] = "THIS_IS_A_TEST_KEY_WITH_32_PLUS_CHARS",
                        ["App:BaseUrl"] = "http://localhost:3000",
                        ["ConnectionStrings:TriplyDb"] = "Host=localhost;Database=ignored;Username=ignored;Password=ignored",
                        ["Gemini:ApiKey"] = "test-gemini-key",
                        ["Gemini:BaseUrl"] = "https://generativelanguage.googleapis.com/",
                        ["Gemini:Model"] = "gemini-2.5-flash",
                        ["OpenAI:ApiKey"] = "test-key",
                        ["OpenAI:BaseUrl"] = "https://api.openai.com/",
                        ["Security:Csrf:CookieName"] = "triply.csrf",
                        ["Security:Csrf:HeaderName"] = "X-CSRF-TOKEN",
                        ["Security:Csrf:TokenEndpointPath"] = "/api/Csrf/token",
                        ["Security:Csrf:CookieSecure"] = "false",
                        ["Security:Csrf:CookieSameSite"] = "Lax"
                    }
                );
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<AppDbContext>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.AddDbContext<AppDbContext>(options =>
                    options
                        .UseInMemoryDatabase("csrf-tests", _databaseRoot)
                        .UseInternalServiceProvider(_inMemoryProvider)
                );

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
        public Task<CreatedTripRecord> SaveAsync(
            string userId,
            TravelRequest request,
            TravelResponse response,
            CancellationToken ct
        ) => Task.FromResult(new CreatedTripRecord(Guid.NewGuid(), "share-token"));

        public Task<StoredTrip?> GetAsync(string userId, Guid id, CancellationToken ct)
            => Task.FromResult<StoredTrip?>(null);

        public Task<StoredTrip?> GetByShareTokenAsync(string shareToken, CancellationToken ct)
            => Task.FromResult<StoredTrip?>(null);

        public Task<IReadOnlyList<StoredTripSummary>> ListAsync(
            string userId,
            int take,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlyList<StoredTripSummary>>([]);
    }
}
