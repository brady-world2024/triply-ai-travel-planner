using System.ComponentModel.DataAnnotations;

namespace TriplyApi.Security;

public sealed class CsrfOptions
{
    public const string SectionName = "Security:Csrf";

    [Required]
    public string CookieName { get; set; } = "triply.csrf";

    [Required]
    public string HeaderName { get; set; } = "X-CSRF-TOKEN";

    [Required]
    public string TokenEndpointPath { get; set; } = "/api/Csrf/token";

    [Required]
    public string CookieSameSite { get; set; } = "Lax";

    public bool CookieSecure { get; set; }
}
