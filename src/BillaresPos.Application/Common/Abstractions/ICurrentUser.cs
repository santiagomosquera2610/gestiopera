namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Usuario autenticado de la petición en curso. AppDbContext lo usa para registrar quién hizo cada cambio.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Id del usuario; null si la petición es anónima.</summary>
    Guid? UserId { get; }
    /// <summary>Negocio al que pertenece el usuario según su token.</summary>
    Guid? TenantId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    /// <summary>Indica si el usuario tiene el rol dado (ver RoleNames).</summary>
    bool IsInRole(string role);
}
