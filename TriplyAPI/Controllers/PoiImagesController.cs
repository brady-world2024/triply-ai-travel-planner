using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TriplyApi.Services.PoiImages;

namespace TriplyApi.Controllers;

[ApiController]
[Route("api/poi-images")]
[Authorize]
public class PoiImagesController : ControllerBase
{
    private readonly IPoiImageEnrichmentService _poiImageEnrichmentService;

    public PoiImagesController(IPoiImageEnrichmentService poiImageEnrichmentService)
    {
        _poiImageEnrichmentService = poiImageEnrichmentService;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? destination,
        [FromQuery] string? name,
        [FromQuery] string? canonicalName,
        [FromQuery] string? placeType,
        [FromQuery] string? category,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(destination))
        {
            ModelState.AddModelError("destination", "destination is required");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            ModelState.AddModelError("name", "name is required");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var request = new PoiImageLookupRequest
        {
            Destination = destination!.Trim(),
            Name = name!.Trim(),
            CanonicalName = string.IsNullOrWhiteSpace(canonicalName) ? null : canonicalName.Trim(),
            PlaceType = string.IsNullOrWhiteSpace(placeType) ? null : placeType.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim()
        };

        var response = await _poiImageEnrichmentService.GetPoiImagesAsync(request, ct);
        return Ok(response);
    }
}
