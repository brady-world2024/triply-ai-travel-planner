using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TriplyApi.Contracts.Trips;
using TriplyApi.Errors;
using TriplyApi.Storage;

namespace TriplyApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TripsController : ControllerBase
{
    private readonly ITripStore _store;
    private readonly string _appBaseUrl;

    public TripsController(ITripStore store, IConfiguration cfg)
    {
        _store = store;
        _appBaseUrl = (cfg["App:BaseUrl"] ?? "http://localhost:3000").TrimEnd('/');
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OwnerTripDetailResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var trip = await _store.GetAsync(userId, id, ct);
        if (trip is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Error = "trip_not_found",
                Message = "Trip not found.",
                TraceId = HttpContext.TraceIdentifier
            });
        }

        return Ok(TripContractMapper.ToOwnerDetailResponse(trip, _appBaseUrl));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OwnerTripListItemResponse>>> ListAsync(
        [FromQuery] int take = 20,
        CancellationToken ct = default
    )
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        take = Math.Clamp(take, 1, 100);
        var items = await _store.ListAsync(userId, take, ct);
        return Ok(TripContractMapper.ToOwnerListResponse(items, _appBaseUrl));
    }
}
