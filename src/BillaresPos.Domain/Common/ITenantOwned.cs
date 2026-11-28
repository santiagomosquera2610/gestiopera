namespace BillaresPos.Domain.Common;

/// <summary>
/// Marca una entidad como perteneciente a un negocio (tenant). AppDbContext configura en cada una
/// un filtro global para que solo se lean los datos del tenant actual.
/// </summary>
public interface ITenantOwned
{
    /// <summary>Negocio dueño del registro.</summary>
    Guid TenantId { get; }
}
