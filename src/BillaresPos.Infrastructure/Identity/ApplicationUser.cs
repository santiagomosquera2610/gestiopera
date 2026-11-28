using BillaresPos.Domain.Common;
using BillaresPos.Domain.Tenancy;
using Microsoft.AspNetCore.Identity;

namespace BillaresPos.Infrastructure.Identity;

/// <summary>
/// Usuario del sistema (ASP.NET Identity) que pertenece a un negocio; su rol define qué puede hacer.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    /// <summary>Nombre para mostrar (por ejemplo en recibos como cajero).</summary>
    public string FullName { get; set; } = string.Empty;
    /// <summary>Si es false, el usuario está desactivado.</summary>
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
