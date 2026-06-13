namespace TriplyApi.Services.PoiImages;

public interface IStockImageClient
{
    Task<IReadOnlyList<PoiImageResultItem>> SearchAsync(PoiImageLookupRequest request, CancellationToken ct);
}
