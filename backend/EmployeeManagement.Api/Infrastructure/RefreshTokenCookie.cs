namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// The refresh token lives only in this cookie: HttpOnly (no JavaScript access), Secure, SameSite=Strict (not sent on
/// cross-site requests) and scoped to <c>/api/auth</c>, so it is never sent to other endpoints (PLAN D-20, §8 S14).
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "ems_refresh";
    public const string Path = "/api/auth";

    public static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    public static void Append(HttpResponse response, string refreshToken, DateTime expiresAtUtc)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Append(Name, refreshToken, CreateOptions(new DateTimeOffset(expiresAtUtc, TimeSpan.Zero)));
    }

    public static void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(Name, CreateOptions(expires: null));
    }

    private static CookieOptions CreateOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires,
        IsEssential = true,
    };
}
