namespace TriplyApi.Integrations.Gemini;

public sealed class GeminiStructuredGenerationRequest
{
    public string? Model { get; init; }
    public required string JsonSchema { get; init; }
    public float Temperature { get; init; }
    public int? MaxOutputTokens { get; init; }
    public string? SystemInstruction { get; init; }
    public IReadOnlyList<GeminiTextMessage> Messages { get; init; } = [];
}

public sealed class GeminiTextMessage
{
    public required string Role { get; init; }
    public required string Text { get; init; }
}

public sealed class GeminiStructuredGenerationResult
{
    public string Content { get; init; } = "";
    public string? Model { get; init; }
    public string? FinishReason { get; init; }
}
