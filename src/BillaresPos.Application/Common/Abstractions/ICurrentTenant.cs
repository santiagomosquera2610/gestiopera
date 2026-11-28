namespace BillaresPos.Application.Common.Abstractions;

/// <summary>
/// Negocio (tenant) de la petición en curso. AppDbContext lo usa para filtrar los datos por tenant.
/// </summary>
public interface ICurrentTenant
{
    /// <summary>Id del negocio; null si la petición aún no tiene tenant resuelto.</summary>
    Guid? TenantId { get; }
    string? Slug { get; }
    /// <summary>Zona horaria del negocio para calcular fechas locales.</summary>
    string TimeZoneId { get; }
    string Currency { get; }
    /// <summary>True cuando ya se identificó el negocio de la petición.</summary>
    bool IsResolved { get; }
}
