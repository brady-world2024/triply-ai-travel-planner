namespace TriplyApi.Integrations.Gemini;

public interface IGeminiClient
{
    Task<GeminiStructuredGenerationResult> GenerateStructuredContentAsync(
        GeminiStructuredGenerationRequest request,
        CancellationToken ct
    );
}
