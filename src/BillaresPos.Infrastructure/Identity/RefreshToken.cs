using BillaresPos.Domain.Common;

namespace BillaresPos.Infrastructure.Identity;

/// <summary>
/// Token de renovación de sesión (refresh token). Se guarda solo su hash y se rota en cada uso.
/// </summary>
public sealed class RefreshToken : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    /// <summary>Hash del token; el valor original nunca se guarda en la base de datos.</summary>
    public required string TokenHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Cuándo se revocó; null si sigue vigente.</summary>
    public DateTimeOffset? RevokedAt { get; set; }
    /// <summary>Hash del token que lo reemplazó al rotarlo.</summary>
    public string? ReplacedByTokenHash { get; set; }
    /// <summary>True si no está revocado ni vencido (calculado, no se guarda en la base).</summary>
    public bool IsActive => RevokedAt is null && ExpiresAt > DateTimeOffset.UtcNow;
}
