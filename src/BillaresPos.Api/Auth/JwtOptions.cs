namespace BillaresPos.Api.Auth;

/// <summary>
/// Configuración de los tokens JWT, leída de la sección "Jwt" del appsettings:
/// emisor, audiencia, llave de firma y duración del access token (minutos) y del refresh token (días).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "BillaresPos";
    public string Audience { get; set; } = "BillaresPos.Api";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}
