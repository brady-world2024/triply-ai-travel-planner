using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using TriplyApi.Errors;

namespace TriplyApi.Observability;

public sealed class ExceptionLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionLoggingMiddleware> _log;

    public ExceptionLoggingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionLoggingMiddleware> log
    )
    {
        _next = next;
        _log = log;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ApiErrorException ex)
        {
            var traceId = context.TraceIdentifier;
            var userId = RequestContext.GetUserId(context);

            _log.LogWarning(
                ex,
                "HandledApiException Method={Method} Path={Path} Status={Status} Error={Error} TraceId={TraceId} UserId={UserId}",
                context.Request.Method,
                context.Request.Path.Value ?? "",
                ex.StatusCode,
                ex.Error,
                traceId,
                userId
            );

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = ex.StatusCode;
            context.Response.ContentType = MediaTypeNames.Application.Json;

            if (ex.RetryAfterSeconds is > 0)
            {
                context.Response.Headers.RetryAfter = ex.RetryAfterSeconds.Value.ToString();
            }

            await context.Response.WriteAsJsonAsync(new ApiErrorResponse
            {
                Error = ex.Error,
                Message = ex.ClientMessage,
                TraceId = traceId,
                RetryAfterSeconds = ex.RetryAfterSeconds
            });
        }
        catch (Exception ex)
        {
            var traceId = context.TraceIdentifier;
            var userId = RequestContext.GetUserId(context);

            _log.LogError(
                ex,
                "UnhandledException Method={Method} Path={Path} TraceId={TraceId} UserId={UserId}",
                context.Request.Method,
                context.Request.Path.Value ?? "",
                traceId,
                userId
            );

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = MediaTypeNames.Application.Json;

            var problem = new ProblemDetails
            {
                Title = "Internal Server Error",
                Status = StatusCodes.Status500InternalServerError,
                Detail = "An unexpected error occurred."
            };
            problem.Extensions["traceId"] = traceId;
            problem.Extensions["userId"] = userId;

            await context.Response.WriteAsJsonAsync(problem);
        }
    }
}
