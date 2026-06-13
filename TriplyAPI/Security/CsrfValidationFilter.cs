using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;
using TriplyApi.Errors;
using TriplyApi.Observability;

namespace TriplyApi.Security;

public sealed class CsrfValidationFilter : IAsyncAuthorizationFilter, IOrderedFilter
{
    private readonly IAntiforgery _antiforgery;
    private readonly ILogger<CsrfValidationFilter> _log;
    private readonly TriplyMetrics _metrics;

    public CsrfValidationFilter(
        IAntiforgery antiforgery,
        ILogger<CsrfValidationFilter> log,
        TriplyMetrics metrics
    )
    {
        _antiforgery = antiforgery;
        _log = log;
        _metrics = metrics;
    }

    public int Order => 1000;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.Result is not null)
        {
            return;
        }

        if (IsSafeMethod(context.HttpContext.Request.Method))
        {
            return;
        }

        if (
            EndpointRequiresAuthorization(context)
            && context.HttpContext.User.Identity?.IsAuthenticated != true
        )
        {
            return;
        }

        try
        {
            await _antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException ex)
        {
            _metrics.RecordSecurityEvent("csrf_validation", "failure", "invalid_token");
            _log.LogWarning(
                ex,
                "CsrfValidationFailed Method={Method} Path={Path} TraceId={TraceId} UserId={UserId}",
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path.Value ?? "",
                context.HttpContext.TraceIdentifier,
                RequestContext.GetUserId(context.HttpContext)
            );
            throw new CsrfValidationException(ex);
        }
    }

    private static bool IsSafeMethod(string method)
    {
        return HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
            || HttpMethods.IsTrace(method);
    }

    private static bool EndpointRequiresAuthorization(AuthorizationFilterContext context)
    {
        var endpointMetadata = context.ActionDescriptor.EndpointMetadata;
        var allowsAnonymous =
            context.Filters.OfType<IAllowAnonymousFilter>().Any()
            || endpointMetadata.OfType<IAllowAnonymous>().Any();
        if (allowsAnonymous)
        {
            return false;
        }

        return context.Filters.OfType<IAuthorizeData>().Any()
            || endpointMetadata.OfType<IAuthorizeData>().Any();
    }
}
