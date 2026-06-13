namespace TriplyApi.Services.PoiImages;

public interface IPoiImageEnrichmentService
{
    Task<PoiImageLookupResponse> GetPoiImagesAsync(PoiImageLookupRequest request, CancellationToken ct);
}
