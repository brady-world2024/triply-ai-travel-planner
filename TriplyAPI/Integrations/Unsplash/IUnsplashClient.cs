using TriplyApi.Services.PoiImages;

namespace TriplyApi.Integrations.Unsplash;

public interface IUnsplashClient
{
    Task<IReadOnlyList<PoiImageResultItem>> SearchAsync(string query, CancellationToken ct);
}
