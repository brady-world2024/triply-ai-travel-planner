namespace TriplyApi.Integrations.OpenAI;

public interface IOpenAiClient
{
    Task<OpenAiStructuredChatResult> CompleteStructuredChatAsync(
        OpenAiStructuredChatRequest request,
        CancellationToken ct
    );
}
