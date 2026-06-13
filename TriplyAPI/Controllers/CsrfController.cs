using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TriplyApi.Security;

namespace TriplyApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CsrfController : ControllerBase
{
    private readonly IAntiforgery _antiforgery;
    private readonly CsrfOptions _options;

    public CsrfController(IAntiforgery antiforgery, IOptions<CsrfOptions> options)
    {
        _antiforgery = antiforgery;
        _options = options.Value;
    }

    [AllowAnonymous]
    [HttpGet("token")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public ActionResult<CsrfTokenResponse> GetToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        if (string.IsNullOrWhiteSpace(tokens.RequestToken))
        {
            throw new InvalidOperationException("Antiforgery request token was not generated.");
        }

        Response.Headers.CacheControl = "no-store, no-cache, max-age=0";
        Response.Headers.Pragma = "no-cache";

        return Ok(new CsrfTokenResponse
        {
            RequestToken = tokens.RequestToken,
            HeaderName = _options.HeaderName
        });
    }
}
