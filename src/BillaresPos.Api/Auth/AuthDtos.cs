namespace BillaresPos.Api.Auth;

/// <summary>
/// Solicitud de inicio de sesión: slug del negocio (opcional), correo y contraseña.
/// </summary>
public sealed record LoginRequest(string? TenantSlug, string Email, string Password);
/// <summary>
/// Solicitud para renovar la sesión usando el refresh token emitido en el login.
/// </summary>
public sealed record RefreshTokenRequest(string RefreshToken);
/// <summary>
/// Respuesta de autenticación: access token JWT, refresh token en claro, vencimiento del access token y perfil del usuario.
/// </summary>
public sealed record AuthResponse(string AccessToken, string RefreshToken, DateTimeOffset AccessTokenExpiresAt, UserProfile User);
/// <summary>
/// Perfil básico del usuario autenticado, con su negocio (tenant) y sus roles.
/// </summary>
public sealed record UserProfile(Guid Id, Guid TenantId, string Email, string FullName, string[] Roles);
