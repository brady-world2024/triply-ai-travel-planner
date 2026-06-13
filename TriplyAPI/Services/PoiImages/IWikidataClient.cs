namespace TriplyApi.Services.PoiImages;

public interface IWikidataClient
{
    Task<WikidataLookupResult> LookupImageFileNamesAsync(
        string query,
        string destination,
        CancellationToken ct
    );
}

public sealed class WikidataLookupResult
{
    public string? Qid { get; init; }
    public IReadOnlyList<string> ImageFileNames { get; init; } = [];
}
