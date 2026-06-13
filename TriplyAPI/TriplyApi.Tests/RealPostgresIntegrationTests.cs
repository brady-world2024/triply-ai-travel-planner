using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using TriplyApi.Auth;
using TriplyApi.Models;
using TriplyApi.Services;

namespace TriplyApi.Tests;

public sealed class RealPostgresIntegrationTests
{
    [Fact]
    [Trait("Category", "PostgresIntegration")]
    public async Task Advisor_Trips_And_Share_Routes_Use_Real_Postgres_Persistence()
    {
        await using var factory = await PostgresApiFactory.CreateInitializedAsync();
        using var owner = factory.CreateCookieClient();
        SetUser(owner, "user-a");
        await owner.ApplyCsrfTokenAsync();

        var createResponse = await owner.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest("Wellington"));
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<TripCreatedPayload>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.TripId);
        Assert.StartsWith("http://localhost:3000/share/", created.ShareUrl, StringComparison.Ordinal);

        var listResponse = await owner.GetAsync("/api/Trips?take=20");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var items = await listResponse.Content.ReadFromJsonAsync<List<OwnerTripListItemPayload>>();
        Assert.NotNull(items);
        var listItem = Assert.Single(items);
        Assert.Equal(created.TripId, listItem.Id);
        Assert.Equal("Wellington", listItem.Destination);
        Assert.NotNull(listItem.ShareUrl);

        var detailResponse = await owner.GetAsync($"/api/Trips/{created.TripId}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        var detail = await detailResponse.Content.ReadFromJsonAsync<OwnerTripDetailPayload>();
        Assert.NotNull(detail);
        Assert.Equal(created.TripId, detail.TripId);
        Assert.Equal("Wellington", detail.Destination);
        Assert.Equal(created.ShareUrl, detail.ShareUrl);

        using var anonymous = factory.CreateCookieClient();
        var token = created.ShareUrl.Split('/').Last();
        var shareResponse = await anonymous.GetAsync($"/api/Share/{token}");
        Assert.Equal(HttpStatusCode.OK, shareResponse.StatusCode);

        using var sharedJson = JsonDocument.Parse(await shareResponse.Content.ReadAsStringAsync());
        var root = sharedJson.RootElement;
        Assert.Equal("Wellington", root.GetProperty("destination").GetString());
        Assert.True(root.TryGetProperty("advice", out _));
        Assert.False(root.TryGetProperty("tripId", out _));
        Assert.False(root.TryGetProperty("shareUrl", out _));
        Assert.False(root.TryGetProperty("createdAt", out _));
    }

    [Fact]
    [Trait("Category", "PostgresIntegration")]
    public async Task Trips_Routes_Enforce_Owner_Isolation_And_Latest_First_Order_In_Real_Postgres()
    {
        await using var factory = await PostgresApiFactory.CreateInitializedAsync();

        using var ownerA = factory.CreateCookieClient();
        SetUser(ownerA, "user-a");
        await ownerA.ApplyCsrfTokenAsync();

        var firstTrip = await CreateTripAsync(ownerA, "Wellington");
        await Task.Delay(25);
        var secondTrip = await CreateTripAsync(ownerA, "Tokyo");

        using var ownerB = factory.CreateCookieClient();
        SetUser(ownerB, "user-b");
        await ownerB.ApplyCsrfTokenAsync();
        var hiddenTrip = await CreateTripAsync(ownerB, "Queenstown");

        var listResponse = await ownerA.GetAsync("/api/Trips?take=1");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var items = await listResponse.Content.ReadFromJsonAsync<List<OwnerTripListItemPayload>>();
        Assert.NotNull(items);
        var latest = Assert.Single(items);
        Assert.Equal(secondTrip.TripId, latest.Id);
        Assert.Equal("Tokyo", latest.Destination);

        var hiddenResponse = await ownerA.GetAsync($"/api/Trips/{hiddenTrip.TripId}");
        Assert.Equal(HttpStatusCode.NotFound, hiddenResponse.StatusCode);

        var hiddenPayload = await hiddenResponse.Content.ReadFromJsonAsync<ApiErrorPayload>();
        Assert.NotNull(hiddenPayload);
        Assert.Equal("trip_not_found", hiddenPayload.Error);

        Assert.NotEqual(firstTrip.TripId, hiddenTrip.TripId);
    }

    [Fact]
    [Trait("Category", "PostgresIntegration")]
    public async Task Health_And_Ready_Endpoints_Report_Healthy_When_Postgres_Is_Reachable()
    {
        await using var factory = await PostgresApiFactory.CreateInitializedAsync();
        using var client = factory.CreateCookieClient();

        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var healthPayload = await health.Content.ReadFromJsonAsync<HealthPayload>();
        Assert.NotNull(healthPayload);
        Assert.Equal("Healthy", healthPayload.Status);
        Assert.Contains("self", healthPayload.Checks.Keys);

        var ready = await client.GetAsync("/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        var readyPayload = await ready.Content.ReadFromJsonAsync<HealthPayload>();
        Assert.NotNull(readyPayload);
        Assert.Equal("Healthy", readyPayload.Status);
        Assert.Contains("postgres", readyPayload.Checks.Keys);
        Assert.Equal("Healthy", readyPayload.Checks["postgres"].Status);
    }

    private static async Task<TripCreatedPayload> CreateTripAsync(HttpClient client, string destination)
    {
        var response = await client.PostAsJsonAsync("/api/Advisor", CreateAdvisorRequest(destination));
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<TripCreatedPayload>();
        return payload ?? throw new InvalidOperationException("Trip create payload missing.");
    }

    private static object CreateAdvisorRequest(string destination) => new
    {
        destination,
        departTime = "2030-03-20",
        returnTime = "2030-03-24",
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
        public Guid TripId { get; set; }
        public string ShareUrl { get; set; } = "";
    }

    private sealed class OwnerTripListItemPayload
    {
        public Guid Id { get; set; }
        public string Destination { get; set; } = "";
        public string? ShareUrl { get; set; }
    }

    private sealed class OwnerTripDetailPayload
    {
        public Guid TripId { get; set; }
        public string Destination { get; set; } = "";
        public string? ShareUrl { get; set; }
    }

    private sealed class ApiErrorPayload
    {
        public string Error { get; set; } = "";
        public string Message { get; set; } = "";
    }

    private sealed class HealthPayload
    {
        public string Status { get; set; } = "";
        public Dictionary<string, HealthCheckEntryPayload> Checks { get; set; } = [];
    }

    private sealed class HealthCheckEntryPayload
    {
        public string Status { get; set; } = "";
        public string? Description { get; set; }
    }

    private sealed class PostgresApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName;
        private readonly string _adminConnectionString;
        private readonly string _testConnectionString;

        private PostgresApiFactory()
        {
            var configuration = BuildTestConfiguration();
            var baseConnectionString = Configuration.DatabaseConnectionStringResolver.Resolve(configuration);
            var baseBuilder = new NpgsqlConnectionStringBuilder(baseConnectionString)
            {
                Pooling = false
            };

            _databaseName = $"{baseBuilder.Database}_it_{Guid.NewGuid():N}".ToLowerInvariant();
            _adminConnectionString = new NpgsqlConnectionStringBuilder(baseBuilder.ConnectionString)
            {
                Database = "postgres",
                Pooling = false
            }.ConnectionString;
            _testConnectionString = new NpgsqlConnectionStringBuilder(baseBuilder.ConnectionString)
            {
                Database = _databaseName,
                Pooling = false
            }.ConnectionString;
        }

        public static async Task<PostgresApiFactory> CreateInitializedAsync()
        {
            var factory = new PostgresApiFactory();
            await factory.InitializeDatabaseAsync();
            return factory;
        }

        public HttpClient CreateCookieClient()
        {
            return CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    HandleCookies = true
                }
            );
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configBuilder) =>
            {
                configBuilder.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:TriplyDb"] = _testConnectionString,
                        ["Jwt:Issuer"] = "TriplyApi.Tests",
                        ["Jwt:Audience"] = "TriplyApi.Tests",
                        ["Jwt:Key"] = "THIS_IS_A_TEST_KEY_WITH_32_PLUS_CHARS",
                        ["App:BaseUrl"] = "http://localhost:3000",
                        ["Gemini:ApiKey"] = "test-gemini-key",
                        ["Gemini:BaseUrl"] = "https://generativelanguage.googleapis.com/",
                        ["Gemini:Model"] = "gemini-2.5-flash",
                        ["OpenAI:ApiKey"] = "test-openai-key",
                        ["OpenAI:BaseUrl"] = "https://api.openai.com/",
                        ["OpenAI:Model"] = "gpt-4o",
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
                services.AddScoped<ITravelAdvisorService, FakeTravelAdvisorService>();
            });
        }

        public async Task InitializeDatabaseAsync()
        {
            try
            {
                await using var adminConnection = new NpgsqlConnection(_adminConnectionString);
                await adminConnection.OpenAsync();
                await using (var createCommand = adminConnection.CreateCommand())
                {
                    createCommand.CommandText = $"""create database "{_databaseName}" """;
                    await createCommand.ExecuteNonQueryAsync();
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Failed to create the real PostgreSQL integration database. Start PostgreSQL first with `docker compose -f docker-compose.postgres.yml up -d` and ensure TRIPLY_POSTGRES_PASSWORD (or .env) is configured.",
                    ex
                );
            }

            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();

            var bootstrapSqlPath = Path.GetFullPath(
                Path.Combine(AppContext.BaseDirectory, "../../../../SQL.txt")
            );
            var bootstrapSql = await File.ReadAllTextAsync(bootstrapSqlPath);
            if (!string.IsNullOrWhiteSpace(bootstrapSql))
            {
                await db.Database.ExecuteSqlRawAsync(bootstrapSql);
            }

            await SeedUserAsync(scope.ServiceProvider, "user-a");
            await SeedUserAsync(scope.ServiceProvider, "user-b");
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();

            await using var adminConnection = new NpgsqlConnection(_adminConnectionString);
            await adminConnection.OpenAsync();
            await using (var terminateCommand = adminConnection.CreateCommand())
            {
                terminateCommand.CommandText =
                    """
                    select pg_terminate_backend(pid)
                    from pg_stat_activity
                    where datname = @databaseName
                      and pid <> pg_backend_pid();
                    """;
                terminateCommand.Parameters.AddWithValue("databaseName", _databaseName);
                await terminateCommand.ExecuteNonQueryAsync();
            }

            await using var dropCommand = adminConnection.CreateCommand();
            dropCommand.CommandText = $"""drop database if exists "{_databaseName}" """;
            await dropCommand.ExecuteNonQueryAsync();
        }

        private static IConfiguration BuildTestConfiguration()
        {
            var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            var envPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.env"));
            if (File.Exists(envPath))
            {
                foreach (var rawLine in File.ReadAllLines(envPath))
                {
                    var line = rawLine.Trim();
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                    {
                        continue;
                    }

                    var separatorIndex = line.IndexOf('=');
                    if (separatorIndex <= 0)
                    {
                        continue;
                    }

                    var key = line[..separatorIndex].Trim();
                    var value = line[(separatorIndex + 1)..].Trim().Trim('"');

                    if (key.StartsWith("TRIPLY_", StringComparison.OrdinalIgnoreCase))
                    {
                        key = key["TRIPLY_".Length..];
                    }

                    key = key.Replace("__", ":", StringComparison.Ordinal);
                    values[key] = value;
                }
            }

            return new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .AddEnvironmentVariables(prefix: "TRIPLY_")
                .Build();
        }

        private static async Task SeedUserAsync(IServiceProvider services, string userId)
        {
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            if (await userManager.FindByIdAsync(userId) is not null)
            {
                return;
            }

            var email = $"{userId}@example.com";
            var createResult = await userManager.CreateAsync(
                new ApplicationUser
                {
                    Id = userId,
                    UserName = email,
                    Email = email
                },
                "Abcd1234!"
            );

            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to seed test user {userId}: {string.Join(", ", createResult.Errors.Select(x => x.Description))}"
                );
            }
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
            return Task.FromResult(
                new TravelResponse
                {
                    Advice = $"Test itinerary for {req.Destination}",
                    Itinerary =
                    [
                        new DayPlan
                        {
                            Day = 1,
                            Date = "2030-03-20",
                            Summary = $"Explore {req.Destination} at a relaxed pace.",
                            Schedule =
                            [
                                new ScheduleItem
                                {
                                    Time = "09:00",
                                    Title = $"{req.Destination} highlights",
                                    Category = EventCategory.Landmark,
                                    TransportMode = TransportMode.Walk,
                                    DurationMinutes = 90,
                                    Transfer = "Walk nearby.",
                                    Place = new PlaceInfo
                                    {
                                        Name = $"{req.Destination} Central"
                                    }
                                }
                            ]
                        }
                    ]
                }
            );
        }
    }
}
