namespace TriplyApi.Security;

public sealed class CsrfTokenResponse
{
    public string RequestToken { get; init; } = "";

    public string HeaderName { get; init; } = "";
}
