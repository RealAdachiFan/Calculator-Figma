using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Calculator2.Web.Services;

/// <summary>
/// Выдача JWT-токенов (HS256).
/// Клеймы: sub (id пользователя), email, login, role (может быть несколько).
/// Токен возвращается в ответе на login/register и передаётся клиентом
/// в заголовке Authorization: Bearer &lt;token&gt; каждого авторизуемого запроса.
/// </summary>
public sealed class JwtTokenService(JwtOptions options)
{
    public (string Token, DateTime ExpiresUtc) CreateToken(
        int userId,
        string email,
        string login,
        IEnumerable<string> roles)
    {
        var expiresUtc = DateTime.UtcNow.AddMinutes(options.ExpireMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new("login", login),
        };
        // «role» — конвенционный клейм (не входит в JWT-зарегистрированные имена)
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            expires: expiresUtc,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresUtc);
    }
}
