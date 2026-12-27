using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BlogApi;

public class Tokens(SymmetricSecurityKey key, bool secure)
{
    public const string Cookie = "token";

    private CookieOptions Options(TimeSpan? maxAge = null) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = secure,
        MaxAge = maxAge,
    };

    public void SignIn(HttpResponse response, int userId)
    {
        var lifetime = TimeSpan.FromDays(7);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("sub", userId.ToString())]),
            Expires = DateTime.UtcNow.Add(lifetime),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        });
        response.Cookies.Append(Cookie, token, Options(lifetime));
    }

    public void SignOut(HttpResponse response) => response.Cookies.Delete(Cookie, Options());
}

public static class UserExtensions
{
    public static int? Id(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst("sub")?.Value, out var id) ? id : null;
}
