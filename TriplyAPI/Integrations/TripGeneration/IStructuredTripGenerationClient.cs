namespace TriplyApi.Integrations.TripGeneration;

public interface IStructuredTripGenerationClient
{
    string ProviderName { get; }

    Task<StructuredTripGenerationResult> GenerateStructuredTripAsync(
        StructuredTripGenerationRequest request,
        CancellationToken ct
    );
}
