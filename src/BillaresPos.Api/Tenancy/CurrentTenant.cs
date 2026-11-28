using BillaresPos.Application.Common.Abstractions;

namespace BillaresPos.Api.Tenancy;

/// <summary>
/// Negocio (tenant) de la petición actual. Lo llena <see cref="TenantResolutionMiddleware"/> a partir del JWT;
/// si no se resuelve, usa por defecto zona horaria America/Bogota y moneda COP.
/// </summary>
public sealed class CurrentTenant : ICurrentTenant
{
    public Guid? TenantId { get; private set; }
    public string? Slug { get; private set; }
    public string TimeZoneId { get; private set; } = "America/Bogota";
    public string Currency { get; private set; } = "COP";
    public bool IsResolved => TenantId.HasValue;

    /// <summary>
    /// Fija los datos del negocio resuelto para el resto de la petición (id, slug, zona horaria y moneda).
    /// </summary>
    public void Set(Guid tenantId, string? slug, string timeZoneId, string currency)
    {
        TenantId = tenantId;
        Slug = slug;
        TimeZoneId = timeZoneId;
        Currency = currency;
    }
}
