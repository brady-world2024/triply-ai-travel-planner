using TriplyApi.Integrations.TripGeneration;

namespace TriplyApi.Services.TripGeneration;

public interface ITripGenerationOrchestrator
{
    Task<TripGenerationExecutionResult<T>> ExecuteAsync<T>(
        StructuredTripGenerationRequest request,
        Func<StructuredTripGenerationResult, T> materialize,
        CancellationToken ct
    );
}

public sealed class TripGenerationExecutionResult<T>
{
    public required T Value { get; init; }
    public required string ProviderName { get; init; }
    public string? Model { get; init; }
    public string? FinishReason { get; init; }
    public bool FallbackUsed { get; init; }
}
