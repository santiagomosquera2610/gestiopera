namespace BillaresPos.Domain.Tenancy;

/// <summary>
/// Negocio (cliente del sistema). Todos los datos operativos pertenecen a un tenant
/// y quedan aislados de los demás negocios.
/// </summary>
public sealed class Tenant
{
    public Guid Id { get; set; }
    /// <summary>Nombre comercial que aparece en recibos y reportes.</summary>
    public required string Name { get; set; }
    /// <summary>Identificador corto, legible y único del negocio (estilo URL).</summary>
    public required string Slug { get; set; }
    /// <summary>Zona horaria IANA del negocio, usada para fechas locales y cortes de día.</summary>
    public string TimeZoneId { get; set; } = "America/Bogota";
    public string Currency { get; set; } = "COP";
    /// <summary>Logo guardado como data URL (imagen en base64) para mostrarlo en la interfaz.</summary>
    public string? LogoDataUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

