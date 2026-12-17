namespace TakeGift.Services;

/// <summary>
/// Anonymous visitor identity for the public page. It is only used to let
/// the person who claimed an item undo their own claim.
/// </summary>
public static class VisitorCookie
{
    public const string Name = "takegift_visitor";

    public static string? Read(HttpRequest request)
    {
        var value = request.Cookies[Name];
        return TokenGenerator.IsWellFormed(value) ? value : null;
    }

    /// <summary>Returns the existing visitor token, or issues a new one.</summary>
    public static string GetOrCreate(HttpContext context)
    {
        var existing = Read(context.Request);
        if (existing is not null)
        {
            return existing;
        }

        var token = TokenGenerator.Create();
        context.Response.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddYears(1)
        });
        return token;
    }
}
