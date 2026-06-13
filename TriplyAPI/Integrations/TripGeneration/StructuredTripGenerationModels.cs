namespace TriplyApi.Integrations.TripGeneration;

public static class TripGenerationProviderNames
{
    public const string OpenAI = "OpenAI";
    public const string Gemini = "Gemini";
}

public sealed class StructuredTripGenerationRequest
{
    public required string JsonSchemaName { get; init; }
    public required string JsonSchema { get; init; }
    public float Temperature { get; init; }
    public int? MaxOutputTokens { get; init; }
    public IReadOnlyList<StructuredTripGenerationMessage> Messages { get; init; } = [];
}

public sealed class StructuredTripGenerationMessage
{
    public required string Role { get; init; }
    public required string Content { get; init; }
}

public sealed class StructuredTripGenerationResult
{
    public required string ProviderName { get; init; }
    public string Content { get; init; } = "";
    public string? Model { get; init; }
    public string? FinishReason { get; init; }
}
