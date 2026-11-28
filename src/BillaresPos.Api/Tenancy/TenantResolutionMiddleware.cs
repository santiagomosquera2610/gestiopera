using BillaresPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BillaresPos.Api.Tenancy;

/// <summary>
/// Middleware que resuelve el negocio (tenant) de cada petición a partir del claim "tenant_id" del JWT
/// y lo deja disponible en <see cref="CurrentTenant"/> para los filtros globales de EF.
/// </summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    /// <summary>
    /// Si el claim tenant_id es un Guid válido y el negocio existe y está activo, carga sus datos en <see cref="CurrentTenant"/>.
    /// Si no, deja el tenant sin resolver. En ambos casos continúa con el siguiente middleware (no corta la petición).
    /// </summary>
    public async Task InvokeAsync(HttpContext context, AppDbContext dbContext, CurrentTenant currentTenant)
    {
        var tenantClaim = context.User.FindFirst("tenant_id")?.Value;
        if (Guid.TryParse(tenantClaim, out var tenantId))
        {
            var tenant = await dbContext.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == tenantId && x.IsActive, context.RequestAborted);
            if (tenant is not null)
            {
                currentTenant.Set(tenant.Id, tenant.Slug, tenant.TimeZoneId, tenant.Currency);
            }
        }

        await next(context);
    }
}
