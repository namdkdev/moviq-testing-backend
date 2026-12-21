using System.Security.Cryptography;
using System.Text;

namespace Seats.Api.Infrastructure.Security;

public static class AnonymousSession
{
    public const string CookieName = "seats_session";
    public static string Hash(HttpContext context, bool create = false)
    {
        if (context.Items.TryGetValue(CookieName, out var cached)) return (string)cached!;
        var token = context.Request.Cookies[CookieName];
        if (token is null || token.Length != 64 || token.Any(c => !Uri.IsHexDigit(c)))
        {
            if (!create) return "";
            token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            var origin = context.RequestServices.GetRequiredService<IConfiguration>()["AppOrigin"]!;
            context.Response.Cookies.Append(CookieName, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Secure = origin.StartsWith("https://", StringComparison.OrdinalIgnoreCase),
                MaxAge = TimeSpan.FromDays(30),
                IsEssential = true
            });
        }
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        context.Items[CookieName] = hash;
        return hash;
    }
}
