using BillaresPos.Domain.Common;

namespace BillaresPos.Domain.Auditing;

/// <summary>
/// Registro de auditoría de una operación de negocio relevante (venta, compra, caja, billar, etc.).
/// AppDbContext lo genera automáticamente en SaveChangesAsync.
/// </summary>
public sealed class AuditLog : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>Usuario que hizo el cambio (la auditoría automática solo se genera si hay usuario autenticado).</summary>
    public Guid? UserId { get; set; }
    /// <summary>Código de la acción, por ejemplo "SALE_CREATED", "SALE_CANCELLED" o "CASH_SHIFT_CLOSED".</summary>
    public string Action { get; set; } = string.Empty;
    /// <summary>Nombre del tipo de entidad modificada.</summary>
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    /// <summary>Valores anteriores de las propiedades modificadas, en JSON; null cuando la entidad es nueva.</summary>
    public string? OldValuesJson { get; set; }
    /// <summary>Valores nuevos en JSON (todas las propiedades si es nueva, solo las modificadas si es una edición).</summary>
    public string? NewValuesJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}