using Microsoft.AspNetCore.Mvc.Filters;
using PersonalFinance.API.Exceptions;

namespace PersonalFinance.API.Infrastructure;

/// <summary>
/// CSRF protection for endpoints that use the refresh token cookie, on top of SameSite=Strict.
///
/// Browsers add an Origin header to every POST made from a script or a form. If it names a site that is
/// neither this API nor a configured Cors:AllowedOrigins entry, the request is refused with 403.
/// Requests without an Origin header come from non-browser clients (curl, Postman, tests), which
/// cannot be tricked into sending a victim's cookie, so they are allowed.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TrustedOriginAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin))
        {
            return;
        }

        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var allowed = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var self = $"{request.Scheme}://{request.Host}";

        if (!Matches(origin, self) && !allowed.Any(a => Matches(origin, a)))
        {
            throw new ForbiddenException("Requests from this website are not allowed.");
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }

    private static bool Matches(string origin, string allowed) =>
        string.Equals(origin.TrimEnd('/'), allowed.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
}
