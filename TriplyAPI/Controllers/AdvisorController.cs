using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TriplyApi.Contracts.Trips;
using TriplyApi.Errors;
using TriplyApi.Integrations.Common;
using TriplyApi.Models;
using TriplyApi.Observability;
using TriplyApi.Services;
using TriplyApi.Storage;

namespace TriplyApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AdvisorController : ControllerBase
{
    private readonly ITravelAdvisorService _svc;
    private readonly ITripStore _store;
    private readonly ILogger<AdvisorController> _log;
    private readonly string _appBaseUrl;

    public AdvisorController(
        ITravelAdvisorService svc,
        ITripStore store,
        ILogger<AdvisorController> log,
        IConfiguration cfg
    )
    {
        _svc = svc;
        _store = store;
        _log = log;
        _appBaseUrl = (cfg["App:BaseUrl"] ?? "http://localhost:3000").TrimEnd('/');
    }

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicyNames.OpenAiGeneration)]
    public async Task<ActionResult<TripCreatedResponse>> PostAsync(
        [FromBody] TravelRequest request,
        CancellationToken ct
    )
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var sw = Stopwatch.StartNew();
        try
        {
            var result = await _svc.GetAdviceAsync(request, ct);
            var createdTrip = await _store.SaveAsync(userId, request, result, ct);
            var response = TripContractMapper.ToCreatedResponse(createdTrip, request, result, _appBaseUrl);

            sw.Stop();
            _log.LogInformation(
                "TripCreated TraceId={TraceId} UserId={UserId} TripId={TripId} Destination={Destination} DurationMs={DurationMs}",
                HttpContext.TraceIdentifier,
                userId,
                createdTrip.TripId,
                request.Destination,
                sw.ElapsedMilliseconds
            );

            return Ok(response);
        }
        catch (Exception ex)
        {
            sw.Stop();
            var errorCategory = GetTripErrorCategory(ex, ct);
            var provider = GetUpstreamProvider(ex);
            var upstreamStatus = GetUpstreamStatusCode(ex);

            if (ex is TripGenerationUnavailableException)
            {
                _log.LogWarning(
                    ex,
                    "TripGenerateFailed TraceId={TraceId} UserId={UserId} Destination={Destination} ErrorCategory={ErrorCategory} UpstreamProvider={UpstreamProvider} UpstreamStatus={UpstreamStatus} DurationMs={DurationMs}",
                    HttpContext.TraceIdentifier,
                    userId,
                    request.Destination,
                    errorCategory,
                    provider,
                    upstreamStatus,
                    sw.ElapsedMilliseconds
                );
            }
            else
            {
                _log.LogError(
                    ex,
                    "TripGenerateFailed TraceId={TraceId} UserId={UserId} Destination={Destination} ErrorCategory={ErrorCategory} UpstreamProvider={UpstreamProvider} UpstreamStatus={UpstreamStatus} DurationMs={DurationMs}",
                    HttpContext.TraceIdentifier,
                    userId,
                    request.Destination,
                    errorCategory,
                    provider,
                    upstreamStatus,
                    sw.ElapsedMilliseconds
                );
            }
            throw;
        }
    }

    private static string GetTripErrorCategory(Exception ex, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || ex is OperationCanceledException)
            return "cancelled";
        if (TryGetExternalFailure(ex) is { } externalFailure)
            return $"upstream_{ToSnakeCase(externalFailure.Category.ToString())}";
        if (ex is TimeoutException || ex is TaskCanceledException)
            return "timeout";
        if (ex is HttpRequestException)
            return "upstreamHttp";
        if (ex is InvalidOperationException)
            return "configurationOrState";
        return "unhandled";
    }

    private static string? GetUpstreamProvider(Exception ex)
        => TryGetExternalFailure(ex)?.Provider;

    private static int? GetUpstreamStatusCode(Exception ex)
        => TryGetExternalFailure(ex)?.StatusCode is { } statusCode
            ? (int)statusCode
            : null;

    private static ExternalServiceException? TryGetExternalFailure(Exception ex)
    {
        return ex switch
        {
            TripGenerationUnavailableException { ExternalFailure: not null } tripFailure
                => tripFailure.ExternalFailure,
            ExternalServiceException externalFailure => externalFailure,
            _ => ex.InnerException as ExternalServiceException
        };
    }

    private static string ToSnakeCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "unknown";
        }

        var chars = new List<char>(value.Length + 8);
        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];
            if (char.IsUpper(current) && index > 0)
            {
                chars.Add('_');
            }

            chars.Add(char.ToLowerInvariant(current));
        }

        return new string(chars.ToArray());
    }
}
