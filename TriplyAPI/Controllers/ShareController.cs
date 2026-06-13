using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TriplyApi.Contracts.Trips;
using TriplyApi.Errors;
using TriplyApi.Observability;
using TriplyApi.Storage;

namespace TriplyApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ShareController : ControllerBase
{
    private readonly ITripStore _store;
    private readonly ILogger<ShareController> _log;
    private readonly TriplyMetrics _metrics;

    public ShareController(ITripStore store, ILogger<ShareController> log, TriplyMetrics metrics)
    {
        _store = store;
        _log = log;
        _metrics = metrics;
    }

    [AllowAnonymous]
    [HttpGet("{token}")]
    public async Task<ActionResult<SharedTripDetailResponse>> GetByToken(
        [FromRoute] string token,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return BadRequest(new ApiErrorResponse
            {
                Error = "invalid_share_token",
                Message = "Share token is required.",
                TraceId = HttpContext.TraceIdentifier
            });
        }

        var normalizedToken = token.Trim();
        var tokenHash = Sha256Hex(normalizedToken);
        var trip = await _store.GetByShareTokenAsync(normalizedToken, ct);

        if (trip is null)
        {
            LogShareLookup(tokenHash, "not_found", null);
            return NotFound(new ApiErrorResponse
            {
                Error = "share_link_not_found",
                Message = "Share link not found.",
                TraceId = HttpContext.TraceIdentifier
            });
        }

        if (trip.ExpiresAt is { } expiresAt && ToUtc(expiresAt) <= DateTime.UtcNow)
        {
            LogShareLookup(tokenHash, "expired", trip.Id);
            return StatusCode(StatusCodes.Status410Gone, new ApiErrorResponse
            {
                Error = "share_link_expired",
                Message = "Share link has expired.",
                TraceId = HttpContext.TraceIdentifier
            });
        }

        LogShareLookup(tokenHash, "ok", trip.Id);
        return Ok(TripContractMapper.ToSharedDetailResponse(trip));
    }

    private void LogShareLookup(string tokenHash, string outcome, Guid? tripId)
    {
        _metrics.RecordShareLookup(outcome);
        _log.LogInformation(
            "ShareLinkAccessed TraceId={TraceId} UserId={UserId} TokenHash={TokenHash} Outcome={Outcome} TripId={TripId}",
            HttpContext.TraceIdentifier,
            RequestContext.GetUserId(HttpContext),
            tokenHash,
            outcome,
            tripId
        );
    }

    private static DateTime ToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    private static string Sha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
