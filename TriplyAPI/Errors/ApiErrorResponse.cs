using System.Text.Json.Serialization;

namespace TriplyApi.Errors;

public sealed class ApiErrorResponse
{
    public string Error { get; init; } = "";

    public string Message { get; init; } = "";

    public string TraceId { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RetryAfterSeconds { get; init; }
}
