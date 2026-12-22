namespace PersonalFinance.API.Infrastructure;

/// <summary>
/// The refresh token lives only in this cookie, never in a response body:
/// - HttpOnly: page scripts cannot read it, so a cross-site scripting bug cannot steal it.
/// - Secure: sent over HTTPS only.
/// - SameSite=Strict: other sites cannot make the browser send it (CSRF).
/// - Path=/api/auth: sent only to refresh and logout, not with every API call.
///
/// SameSite=Strict needs the web app and the API on the same site, such as
/// app.example.com and api.example.com. See docs/DEPLOYMENT.md.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "refresh_token";
    public const string Path = "/api/auth";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, string refreshToken, DateTime expiresAt) =>
        response.Cookies.Append(Name, refreshToken, Options(expiresAt));

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(expires: null));

    private static CookieOptions Options(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires is { } value ? new DateTimeOffset(value, TimeSpan.Zero) : null,
        IsEssential = true
    };
}
