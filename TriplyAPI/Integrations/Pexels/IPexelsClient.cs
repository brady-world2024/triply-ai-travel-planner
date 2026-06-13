using TriplyApi.Services.PoiImages;

namespace TriplyApi.Integrations.Pexels;

public interface IPexelsClient
{
    Task<IReadOnlyList<PoiImageResultItem>> SearchAsync(string query, CancellationToken ct);
}
