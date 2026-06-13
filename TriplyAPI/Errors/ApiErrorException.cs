namespace TriplyApi.Errors;

public abstract class ApiErrorException : Exception
{
    protected ApiErrorException(
        int statusCode,
        string error,
        string clientMessage,
        int? retryAfterSeconds = null,
        Exception? innerException = null
    ) : base(clientMessage, innerException)
    {
        StatusCode = statusCode;
        Error = error;
        ClientMessage = clientMessage;
        RetryAfterSeconds = retryAfterSeconds;
    }

    public int StatusCode { get; }

    public string Error { get; }

    public string ClientMessage { get; }

    public int? RetryAfterSeconds { get; }
}
