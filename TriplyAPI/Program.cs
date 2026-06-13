// Program.cs
using System;
using System.Security.Claims;
using System.Text;
using System.Net.Http.Headers;
using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using TriplyApi.Auth;
using TriplyApi.Configuration;
using TriplyApi.Integrations.Common;
using TriplyApi.Integrations.Gemini;
using TriplyApi.Integrations.OpenAI;
using TriplyApi.Integrations.TripGeneration;
using TriplyApi.Integrations.Pexels;
using TriplyApi.Integrations.Unsplash;
using TriplyApi.Observability;
using TriplyApi.Security;
using TriplyApi.Services;
using TriplyApi.Services.PoiImages;
using TriplyApi.Services.TripGeneration;
using TriplyApi.Storage;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    LoadDevelopmentEnvironmentFile(builder.Environment.ContentRootPath, "environment.dev");
}

builder.Logging.ClearProviders();
builder.Logging.Configure(options =>
{
    options.ActivityTrackingOptions =
        ActivityTrackingOptions.SpanId
        | ActivityTrackingOptions.TraceId
        | ActivityTrackingOptions.ParentId
        | ActivityTrackingOptions.Tags
        | ActivityTrackingOptions.Baggage;
});
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    options.UseUtcTimestamp = true;
});

builder.Configuration
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
    .AddJsonFile(
        $"appsettings.{builder.Environment.EnvironmentName}.json",
        optional: true,
        reloadOnChange: true)
    .AddEnvironmentVariables(prefix: "TRIPLY_")
    .AddUserSecrets<Program>(optional: true);

builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<OutboundCorrelationIdHandler>();
builder.Services.AddScoped<CsrfValidationFilter>();
builder.Services.AddScoped<ITripStore, PostgresTripStore>();
builder.Services
    .AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("Application is running."), tags: ["live"])
    .AddCheck<PostgresReadinessHealthCheck>("postgres", tags: ["ready"]);
builder.Services.AddSingleton<AuthMetrics>();
builder.Services.AddSingleton<TriplyMetrics>();
builder.Services.Configure<RequestLoggingOptions>(
    builder.Configuration.GetSection(RequestLoggingOptions.SectionName)
);
builder.Services
    .AddOptions<OpenTelemetryMetricsOptions>()
    .Bind(builder.Configuration.GetSection(OpenTelemetryMetricsOptions.SectionName))
    .Validate(
        options => !options.Enabled || options.ExportIntervalMilliseconds > 0,
        "Observability:OpenTelemetry:ExportIntervalMilliseconds must be greater than 0 when telemetry is enabled."
    )
    .Validate(
        options => !options.Enabled || Uri.TryCreate(options.OtlpEndpoint, UriKind.Absolute, out _),
        "Observability:OpenTelemetry:OtlpEndpoint must be an absolute URL when telemetry is enabled."
    )
    .Validate(
        options => !options.Enabled || (options.TraceSampleRatio >= 0 && options.TraceSampleRatio <= 1),
        "Observability:OpenTelemetry:TraceSampleRatio must be between 0 and 1 when telemetry is enabled."
    )
    .ValidateOnStart();
var openTelemetryOptions =
    builder.Configuration.GetSection(OpenTelemetryMetricsOptions.SectionName)
        .Get<OpenTelemetryMetricsOptions>()
    ?? new OpenTelemetryMetricsOptions();
var serviceName = FirstNonEmpty(
    openTelemetryOptions.ServiceName,
    builder.Environment.ApplicationName,
    TriplyTelemetry.ServiceName
);
var serviceVersion = FirstNonEmpty(
    openTelemetryOptions.ServiceVersion,
    typeof(Program).Assembly.GetName().Version?.ToString(),
    "1.0.0"
);
if (openTelemetryOptions.Enabled)
{
    builder.Services
        .AddOpenTelemetry()
        .ConfigureResource(resource => ConfigureOpenTelemetryResource(
            resource,
            serviceName,
            serviceVersion,
            builder.Environment.EnvironmentName
        ))
        .WithMetrics(metrics =>
        {
            metrics.AddMeter(TriplyMetrics.MeterName);
            metrics.AddOtlpExporter((exporterOptions, metricReaderOptions) =>
            {
                exporterOptions.Endpoint = CreateUri(openTelemetryOptions.OtlpEndpoint!);
                metricReaderOptions.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds =
                    openTelemetryOptions.ExportIntervalMilliseconds;
            });
        })
        .WithTracing(tracing =>
        {
            tracing
                .AddSource(TriplyTelemetry.ActivitySourceName)
                .SetSampler(new TraceIdRatioBasedSampler(openTelemetryOptions.TraceSampleRatio))
                .AddAspNetCoreInstrumentation(options =>
                {
                    options.RecordException = true;
                    options.Filter = httpContext =>
                        !httpContext.Request.Path.StartsWithSegments("/favicon.ico");
                })
                .AddHttpClientInstrumentation(options =>
                {
                    options.RecordException = true;
                })
                .AddOtlpExporter(exporterOptions =>
                {
                    exporterOptions.Endpoint = CreateUri(openTelemetryOptions.OtlpEndpoint!);
                });
        });

    builder.Logging.AddOpenTelemetry(options =>
    {
        options.IncludeFormattedMessage = true;
        options.IncludeScopes = true;
        options.ParseStateValues = true;
        options.SetResourceBuilder(
            CreateOpenTelemetryResourceBuilder(
                serviceName,
                serviceVersion,
                builder.Environment.EnvironmentName
            )
        );
        options.AddOtlpExporter(exporterOptions =>
        {
            exporterOptions.Endpoint = CreateUri(openTelemetryOptions.OtlpEndpoint!);
        });
    });
}
builder.Services
    .AddOptions<CsrfOptions>()
    .Bind(builder.Configuration.GetSection(CsrfOptions.SectionName))
    .PostConfigure(options =>
    {

        options.CookieName = FirstNonEmpty(options.CookieName, "triply.csrf");
        options.HeaderName = FirstNonEmpty(options.HeaderName, "X-CSRF-TOKEN");
        options.TokenEndpointPath = FirstNonEmpty(options.TokenEndpointPath, "/api/Csrf/token");
        options.CookieSameSite = FirstNonEmpty(
            options.CookieSameSite,
            builder.Environment.IsDevelopment() ? "Lax" : "Strict"
        );
    })
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddAntiforgery(options =>
{
    var csrfOptions =
        builder.Configuration.GetSection(CsrfOptions.SectionName).Get<CsrfOptions>()
        ?? new CsrfOptions();

    options.HeaderName = FirstNonEmpty(csrfOptions.HeaderName, "X-CSRF-TOKEN");
    options.Cookie.Name = FirstNonEmpty(csrfOptions.CookieName, "triply.csrf");
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Path = "/";
    options.Cookie.SameSite = ParseSameSite(
        FirstNonEmpty(
            csrfOptions.CookieSameSite,
            builder.Environment.IsDevelopment() ? "Lax" : "Strict"
        )
    );
    options.Cookie.SecurePolicy =
        builder.Configuration.GetValue("Security:Csrf:CookieSecure", !builder.Environment.IsDevelopment())
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.None;
});
builder.Services
    .AddOptions<OpenAIOptions>()
    .Bind(builder.Configuration.GetSection(OpenAIOptions.SectionName))
    .PostConfigure(options =>
    {
        var openAiModelOverride = Environment.GetEnvironmentVariable("OPENAI_MODEL");

        options.BaseUrl = FirstNonEmpty(
            options.BaseUrl,
            builder.Configuration["OpenAI:Endpoint"],
            "https://api.openai.com/"
        );
        options.Model = FirstNonEmpty(openAiModelOverride, options.Model, "gpt-4o");
        options.UserAgent = FirstNonEmpty(options.UserAgent, "TriplyApi/1.0");
    })
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
        "OpenAI:BaseUrl must be an absolute URL."
    )
    .ValidateOnStart();
builder.Services
    .AddOptions<GeminiOptions>()
    .Bind(builder.Configuration.GetSection(GeminiOptions.SectionName))
    .PostConfigure(options =>
    {
        options.BaseUrl = FirstNonEmpty(options.BaseUrl, "https://generativelanguage.googleapis.com/");
        options.Model = FirstNonEmpty(options.Model, "gemini-2.5-flash");
        options.UserAgent = FirstNonEmpty(options.UserAgent, "TriplyApi/1.0");
    })
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
        "Gemini:BaseUrl must be an absolute URL."
    )
    .ValidateOnStart();
builder.Services
    .AddOptions<WikidataOptions>()
    .Bind(builder.Configuration.GetSection(WikidataOptions.SectionName))
    .PostConfigure(options =>
    {
        options.BaseUrl = FirstNonEmpty(options.BaseUrl, "https://www.wikidata.org/");
        options.UserAgent = FirstNonEmpty(
            options.UserAgent,
            builder.Configuration["WIKIMEDIA_USER_AGENT"],
            "TriplyApi/1.0 (+https://triply.local)"
        );
    })
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
        "Wikidata:BaseUrl must be an absolute URL."
    )
    .ValidateOnStart();
builder.Services
    .AddOptions<PexelsOptions>()
    .Bind(builder.Configuration.GetSection(PexelsOptions.SectionName))
    .PostConfigure(options =>
    {
        options.BaseUrl = FirstNonEmpty(options.BaseUrl, "https://api.pexels.com/");
        options.ApiKey = FirstNonEmpty(options.ApiKey, builder.Configuration["PEXELS_API_KEY"]);
    })
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
        "Pexels:BaseUrl must be an absolute URL."
    )
    .ValidateOnStart();
builder.Services
    .AddOptions<UnsplashOptions>()
    .Bind(builder.Configuration.GetSection(UnsplashOptions.SectionName))
    .PostConfigure(options =>
    {
        options.BaseUrl = FirstNonEmpty(options.BaseUrl, "https://api.unsplash.com/");
        options.AccessKey = FirstNonEmpty(
            options.AccessKey,
            builder.Configuration["UNSPLASH_ACCESS_KEY"]
        );
    })
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
        "Unsplash:BaseUrl must be an absolute URL."
    )
    .ValidateOnStart();
builder.Services
    .AddOptions<PoiImagesOptions>()
    .Bind(builder.Configuration.GetSection(PoiImagesOptions.SectionName))
    .PostConfigure(options =>
    {
        options.Provider = FirstNonEmpty(
            options.Provider,
            builder.Configuration["IMAGE_PROVIDER"],
            "pexels"
        );
        var legacyTtl = builder.Configuration.GetValue<int?>("POI_IMAGES_TTL_DAYS");
        if (options.TtlDays <= 0 && legacyTtl.HasValue)
        {
            options.TtlDays = legacyTtl.Value;
        }
    })
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services
    .AddOptions<OpenAiGenerationRateLimitOptions>()
    .Bind(builder.Configuration.GetSection(OpenAiGenerationRateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.PolicyName),
        "Rate limiting policy name is required."
    )
    .ValidateOnStart();

var openAiRateLimitOptions =
    builder.Configuration.GetSection(OpenAiGenerationRateLimitOptions.SectionName)
        .Get<OpenAiGenerationRateLimitOptions>()
    ?? new OpenAiGenerationRateLimitOptions();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var retryAfterSeconds = openAiRateLimitOptions.WindowMinutes * 60;
        if (
            context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            && retryAfter > TimeSpan.Zero
        )
        {
            retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        }

        var httpContext = context.HttpContext;
        var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var triplyMetrics = httpContext.RequestServices.GetRequiredService<TriplyMetrics>();
        var logger = httpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("RateLimiting");
        var policyName = httpContext.GetEndpoint()
            ?.Metadata
            .GetMetadata<EnableRateLimitingAttribute>()
            ?.PolicyName
            ?? openAiRateLimitOptions.PolicyName;

        logger.LogWarning(
            "OpenAiGenerationRateLimitExceeded Policy={Policy} UserId={UserId} Path={Path} TraceId={TraceId} RetryAfterSeconds={RetryAfterSeconds}",
            policyName,
            userId,
            httpContext.Request.Path.Value ?? "",
            httpContext.TraceIdentifier,
            retryAfterSeconds
        );
        triplyMetrics.RecordRateLimitRejection(policyName, httpContext);

        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        httpContext.Response.ContentType = "application/json";
        httpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString();
        httpContext.Response.Headers["X-RateLimit-Policy"] = policyName;

        await httpContext.Response.WriteAsJsonAsync(
            new RateLimitExceededResponse
            {
                Message = "You have reached the trip creation limit. Please wait a moment before creating another trip.",
                RetryAfterSeconds = retryAfterSeconds
            },
            cancellationToken: cancellationToken
        );
    };

    options.AddPolicy(openAiRateLimitOptions.PolicyName, httpContext =>
    {
        var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return RateLimitPartition.GetNoLimiter("open-ai-generation-anonymous");
        }

        return RateLimitPartition.GetFixedWindowLimiter(
            $"open-ai-generation:{userId}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = openAiRateLimitOptions.PermitLimit,
                Window = TimeSpan.FromMinutes(openAiRateLimitOptions.WindowMinutes),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = openAiRateLimitOptions.QueueLimit,
                AutoReplenishment = true
            }
        );
    });
});
builder.Services.AddScoped<ITripGenerationOrchestrator, TripGenerationOrchestrator>();
builder.Services.AddScoped<ITravelAdvisorService, TravelAdvisorService>();
builder.Services.AddScoped<ICacheKeyService, CacheKeyService>();
builder.Services.AddScoped<IPoiImageCacheRepository, PoiImageCacheRepository>();
builder.Services.AddSingleton<IWikimediaUrlBuilder, WikimediaUrlBuilder>();
builder.Services.AddScoped<IStockImageClient, StockImageClient>();
builder.Services.AddScoped<IPoiImageEnrichmentService, PoiImageEnrichmentService>();
builder.Services
    .AddHttpClient<IOpenAiClient, OpenAiClient>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenAIOptions>>().Value;
        client.BaseAddress = CreateUri(options.BaseUrl);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json")
        );
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", options.ApiKey);
        }
    })
    .AddHttpMessageHandler<OutboundCorrelationIdHandler>()
    .AddExternalProviderResilience<OpenAIOptions>("OpenAI");
builder.Services
    .AddHttpClient<IGeminiClient, GeminiClient>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeminiOptions>>().Value;
        client.BaseAddress = CreateUri(options.BaseUrl);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json")
        );
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("x-goog-api-key", options.ApiKey);
        }
    })
    .AddHttpMessageHandler<OutboundCorrelationIdHandler>()
    .AddExternalProviderResilience<GeminiOptions>("Gemini");
builder.Services
    .AddHttpClient<IWikidataClient, WikidataClient>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<WikidataOptions>>().Value;
        client.BaseAddress = CreateUri(options.BaseUrl);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json")
        );
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    })
    .AddHttpMessageHandler<OutboundCorrelationIdHandler>()
    .AddExternalProviderResilience<WikidataOptions>("Wikidata");
builder.Services
    .AddHttpClient<IPexelsClient, PexelsClient>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<PexelsOptions>>().Value;
        client.BaseAddress = CreateUri(options.BaseUrl);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json")
        );
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", options.ApiKey);
        }
    })
    .AddHttpMessageHandler<OutboundCorrelationIdHandler>()
    .AddExternalProviderResilience<PexelsOptions>("Pexels");
builder.Services
    .AddHttpClient<IUnsplashClient, UnsplashClient>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<UnsplashOptions>>().Value;
        client.BaseAddress = CreateUri(options.BaseUrl);
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json")
        );
        if (!string.IsNullOrWhiteSpace(options.AccessKey))
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "Authorization",
                $"Client-ID {options.AccessKey}"
            );
        }
    })
    .AddHttpMessageHandler<OutboundCorrelationIdHandler>()
    .AddExternalProviderResilience<UnsplashOptions>("Unsplash");

builder.Services.AddTransient<IStructuredTripGenerationClient>(serviceProvider =>
    (IStructuredTripGenerationClient)serviceProvider.GetRequiredService<IOpenAiClient>()
);
builder.Services.AddTransient<IStructuredTripGenerationClient>(serviceProvider =>
    (IStructuredTripGenerationClient)serviceProvider.GetRequiredService<IGeminiClient>()
);

builder.Services.AddDbContext<AppDbContext>(opt =>
{
    var conn = DatabaseConnectionStringResolver.Resolve(builder.Configuration);
    opt.UseNpgsql(conn);
});

builder.Services
    .AddIdentityCore<ApplicationUser>(opt =>
    {
        opt.User.RequireUniqueEmail = true;
        opt.Password.RequiredLength = 8;
        opt.Password.RequireUppercase = true;
        opt.Password.RequireLowercase = true;
        opt.Password.RequireDigit = true;
        opt.Password.RequireNonAlphanumeric = true;
        opt.Password.RequiredUniqueChars = 1;

        opt.Lockout.AllowedForNewUsers = true;
        opt.Lockout.MaxFailedAccessAttempts = 5;
        opt.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

var jwtIssuer = RequireSetting(builder.Configuration, "Jwt:Issuer");
var jwtAudience = RequireSetting(builder.Configuration, "Jwt:Audience");
var jwtKey = RequireSetting(builder.Configuration, "Jwt:Key");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey =
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        opt.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (
                    string.IsNullOrWhiteSpace(context.Token)
                    && context.Request.Cookies.TryGetValue(
                        AuthCookieNames.AccessToken,
                        out var cookieToken
                    )
                    && !string.IsNullOrWhiteSpace(cookieToken)
                )
                {
                    context.Token = cookieToken;
                }

                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                if (context.Handled) return;

                var metrics = context.HttpContext.RequestServices.GetRequiredService<AuthMetrics>();
                var count401 = metrics.IncrementUnauthorized();
                var triplyMetrics = context.HttpContext.RequestServices.GetRequiredService<TriplyMetrics>();
                triplyMetrics.RecordAuthEvent("challenge", "failure", "unauthorized");
                var authLogger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("AuthMetrics");
                authLogger.LogWarning(
                    "AuthUnauthorized Status=401 TraceId={TraceId} UserId={UserId} Path={Path} Count401={Count401}",
                    context.HttpContext.TraceIdentifier,
                    context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier),
                    context.HttpContext.Request.Path.Value ?? "",
                    count401
                );

                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { message = "Unauthorized" });
            },
            OnForbidden = async context =>
            {
                var metrics = context.HttpContext.RequestServices.GetRequiredService<AuthMetrics>();
                var count403 = metrics.IncrementForbidden();
                var triplyMetrics = context.HttpContext.RequestServices.GetRequiredService<TriplyMetrics>();
                triplyMetrics.RecordAuthEvent("forbidden", "failure", "authorization_failed");
                var authLogger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("AuthMetrics");
                authLogger.LogWarning(
                    "AuthForbidden Status=403 TraceId={TraceId} UserId={UserId} Path={Path} Count403={Count403}",
                    context.HttpContext.TraceIdentifier,
                    context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier),
                    context.HttpContext.Request.Path.Value ?? "",
                    count403
                );

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { message = "Forbidden" });
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services
    .AddControllers(options =>
    {
        options.Filters.AddService<CsrfValidationFilter>();
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        o.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase)
        );
        o.JsonSerializerOptions.DefaultIgnoreCondition =
            JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Triply API", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter: Bearer {your JWT token}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var allowedOrigins =
    builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? Array.Empty<string>();
if (allowedOrigins.Length == 0)
{
    allowedOrigins = ["http://localhost:3000"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "Frontend",
        policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
    );
});

var app = builder.Build();
var useHttpsRedirection = builder.Configuration.GetValue("Security:UseHttpsRedirection", false);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Triply API v1")
    );
}
else if (useHttpsRedirection)
{
    app.UseHsts();
}

if (useHttpsRedirection)
{
    app.UseHttpsRedirection();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<ExceptionLoggingMiddleware>();

app.UseCors("Frontend");

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseAntiforgery();

if (!app.Environment.IsEnvironment("Testing"))
{
    await InitializeDatabaseAsync(app);
}

app.MapHealthChecks(
        "/health",
        new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("live"),
            ResponseWriter = WriteHealthCheckResponseAsync
        }
    )
    .AllowAnonymous();
app.MapHealthChecks(
        "/ready",
        new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready"),
            ResponseWriter = WriteHealthCheckResponseAsync
        }
    )
    .AllowAnonymous();
app.MapControllers();
app.Run();

static string RequireSetting(IConfiguration cfg, string key)
{
    return cfg[key]
        ?? throw new InvalidOperationException($"Missing configuration: {key}");
}

static Uri CreateUri(string raw)
{
    return new Uri(raw, UriKind.Absolute);
}

static string FirstNonEmpty(params string?[] values)
{
    foreach (var value in values)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value.Trim();
        }
    }

    return "";
}

static SameSiteMode ParseSameSite(string? raw)
{
    return raw?.Trim().ToLowerInvariant() switch
    {
        "none" => SameSiteMode.None,
        "strict" => SameSiteMode.Strict,
        _ => SameSiteMode.Lax
    };
}

static async Task InitializeDatabaseAsync(WebApplication app)
{
    const int maxAttempts = 5;
    var delay = TimeSpan.FromSeconds(2);
    var logger = app.Services
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("DatabaseBootstrap");
    Exception? lastError = null;

    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await db.Database.MigrateAsync();

            var bootstrapSqlPath = Path.Combine(app.Environment.ContentRootPath, "SQL.txt");
            if (File.Exists(bootstrapSqlPath))
            {
                var bootstrapSql = await File.ReadAllTextAsync(bootstrapSqlPath);
                if (!string.IsNullOrWhiteSpace(bootstrapSql))
                {
                    await db.Database.ExecuteSqlRawAsync(bootstrapSql);
                }
            }

            logger.LogInformation("Database initialization completed.");
            return;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            lastError = ex;
            logger.LogWarning(
                "Database initialization attempt {Attempt}/{MaxAttempts} failed: {Error}. Retrying in {DelaySeconds}s.",
                attempt,
                maxAttempts,
                ex.Message,
                delay.TotalSeconds);

            await Task.Delay(delay);
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 15));
        }
        catch (Exception ex)
        {
            lastError = ex;
            break;
        }
    }

    throw new InvalidOperationException("Database initialization failed.", lastError);
}

static async Task WriteHealthCheckResponseAsync(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";

    await context.Response.WriteAsync(
        JsonSerializer.Serialize(
            new
            {
                status = report.Status.ToString(),
                checks = report.Entries.ToDictionary(
                    entry => entry.Key,
                    entry => new
                    {
                        status = entry.Value.Status.ToString(),
                        description = entry.Value.Description,
                        duration = entry.Value.Duration.TotalMilliseconds
                    }
                )
            }
        )
    );
}

static ResourceBuilder CreateOpenTelemetryResourceBuilder(
    string serviceName,
    string serviceVersion,
    string environmentName
)
{
    var resource = ResourceBuilder.CreateDefault();
    ConfigureOpenTelemetryResource(resource, serviceName, serviceVersion, environmentName);
    return resource;
}

static void ConfigureOpenTelemetryResource(
    ResourceBuilder resource,
    string serviceName,
    string serviceVersion,
    string environmentName
)
{
    resource
        .AddService(serviceName, serviceVersion: serviceVersion)
        .AddAttributes(
            new[]
            {
                new KeyValuePair<string, object>("deployment.environment.name", environmentName)
            }
        );
}


static void LoadDevelopmentEnvironmentFile(string contentRootPath, string fileName)
{
    var envFilePath = Path.Combine(contentRootPath, fileName);
    if (!File.Exists(envFilePath))
    {
        return;
    }

    foreach (var rawLine in File.ReadAllLines(envFilePath))
    {
        var line = rawLine.Trim();
        if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
        {
            continue;
        }

        if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
        {
            line = line["export ".Length..].Trim();
        }

        var separatorIndex = line.IndexOf('=');
        if (separatorIndex <= 0)
        {
            continue;
        }

        var key = line[..separatorIndex].Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            continue;
        }

        var value = line[(separatorIndex + 1)..].Trim();
        if (value.Length >= 2)
        {
            var isDoubleQuoted = value.StartsWith(""") && value.EndsWith(""");
            var isSingleQuoted = value.StartsWith("'") && value.EndsWith("'");
            if (isDoubleQuoted || isSingleQuoted)
            {
                value = value[1..^1];
            }
        }

        Environment.SetEnvironmentVariable(key, value);
    }
}

public partial class Program { }
