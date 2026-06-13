using System.Net.Http.Json;

namespace TriplyApi.Tests;

internal static class CsrfTestClientExtensions
{
    public static async Task<CsrfTokenPayload> GetCsrfTokenAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/Csrf/token");
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<CsrfTokenPayload>();
        if (payload is null || string.IsNullOrWhiteSpace(payload.RequestToken))
        {
            throw new InvalidOperationException("CSRF token payload was not returned.");
        }

        return payload;
    }

    public static async Task ApplyCsrfTokenAsync(this HttpClient client)
    {
        var payload = await client.GetCsrfTokenAsync();
        client.DefaultRequestHeaders.Remove(payload.HeaderName);
        client.DefaultRequestHeaders.Add(payload.HeaderName, payload.RequestToken);
    }
}

internal sealed class CsrfTokenPayload
{
    public string RequestToken { get; set; } = "";
    public string HeaderName { get; set; } = "";
}
