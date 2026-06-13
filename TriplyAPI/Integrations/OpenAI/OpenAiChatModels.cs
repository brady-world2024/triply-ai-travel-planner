namespace TriplyApi.Integrations.OpenAI;

public sealed class OpenAiStructuredChatRequest
{
    public string? Model { get; init; }
    public required string JsonSchemaName { get; init; }
    public required string JsonSchema { get; init; }
    public float Temperature { get; init; }
    public int? MaxOutputTokens { get; init; }
    public IReadOnlyList<OpenAiChatMessage> Messages { get; init; } = [];
}

public sealed class OpenAiChatMessage
{
    public required string Role { get; init; }
    public required string Content { get; init; }
}

public sealed class OpenAiStructuredChatResult
{
    public string Content { get; init; } = "";
    public string? Model { get; init; }
    public string? FinishReason { get; init; }
}
