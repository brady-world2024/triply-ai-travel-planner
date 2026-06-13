namespace TriplyApi.Errors;

public sealed class CsrfValidationException : ApiErrorException
{
    public CsrfValidationException(Exception? innerException = null)
        : base(
            StatusCodes.Status400BadRequest,
            "csrf_validation_failed",
            "Your session request could not be validated. Please refresh and try again.",
            innerException: innerException
        )
    {
    }
}
