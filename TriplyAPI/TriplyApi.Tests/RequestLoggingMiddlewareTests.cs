using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TriplyApi.Observability;

namespace TriplyApi.Tests;

public sealed class RequestLoggingMiddlewareTests
{
    [Fact]
    public async Task SuccessRequest_IsNotLogged_WhenDisabledByConfig()
    {
        var logger = new ListLogger<RequestLoggingMiddleware>();
        var options = Options.Create(new RequestLoggingOptions
        {
            Enabled = true,
            LogSuccessfulRequests = false,
            SlowRequestThresholdMs = 10_000
        });
        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            },
            log: logger,
            options: options,
            metrics: new TriplyMetrics()
        );

        var context = BuildContext("/api/Me");

        await middleware.Invoke(context);

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task SlowRequest_LogsWarning()
    {
        var logger = new ListLogger<RequestLoggingMiddleware>();
        var options = Options.Create(new RequestLoggingOptions
        {
            Enabled = true,
            LogSuccessfulRequests = false,
            SlowRequestThresholdMs = 0
        });
        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            },
            log: logger,
            options: options,
            metrics: new TriplyMetrics()
        );

        var context = BuildContext("/api/Advisor");

        await middleware.Invoke(context);

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message.Contains("HttpRequestSlow", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerError_LogsError()
    {
        var logger = new ListLogger<RequestLoggingMiddleware>();
        var options = Options.Create(new RequestLoggingOptions
        {
            Enabled = true,
            LogSuccessfulRequests = false,
            SlowRequestThresholdMs = 10_000
        });
        var middleware = new RequestLoggingMiddleware(
            next: ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Task.CompletedTask;
            },
            log: logger,
            options: options,
            metrics: new TriplyMetrics()
        );

        var context = BuildContext("/api/Advisor");

        await middleware.Invoke(context);

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Error && e.Message.Contains("HttpRequestFailed", StringComparison.Ordinal));
    }

    private static DefaultHttpContext BuildContext(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.TraceIdentifier = Guid.NewGuid().ToString("N");
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-1")], "test")
        );
        return context;
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NoopScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }

    private sealed class NoopScope : IDisposable
    {
        public static readonly NoopScope Instance = new();
        public void Dispose() { }
    }
}
