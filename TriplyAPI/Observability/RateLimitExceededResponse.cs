namespace TriplyApi.Observability;

public sealed class RateLimitExceededResponse
{
    public string Error { get; init; } = "rate_limit_exceeded";
    public string Message { get; init; } =
        "You have reached the trip creation limit. Please wait a moment before creating another trip.";
    public int RetryAfterSeconds { get; init; }
}
