namespace Calculator2.Web.Services;

/// <summary>
/// Параметры JWT-токенов (секция appsettings.json «Auth:Jwt»).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Auth:Jwt";

    /// <summary>
    /// Ключ подписи (HS256). Не менее 32 символов;
    /// в Production — из секретного хранилища, а не из appsettings.
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    public string Issuer { get; set; } = "Calculator2.Web";

    public string Audience { get; set; } = "Calculator2.Client";

    /// <summary>Срок жизни токена, минут (по умолчанию 60).</summary>
    public int ExpireMinutes { get; set; } = 60;
}
